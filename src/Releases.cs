using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace ImmLock
{
    internal sealed class ReleasePackage
    {
        internal Version Version;
        internal byte[] Bytes, Signature;
    }

    internal static class Releases
    {
        internal static readonly Version Current = new Version(Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
        internal static readonly string Repository = Resource("repository.txt");
        internal static readonly bool Configured = Regex.IsMatch(Repository, @"\A[a-zA-Z0-9][a-zA-Z0-9-]{0,38}/[A-Za-z0-9][A-Za-z0-9_.-]{0,99}\z");
        internal static string Page { get { return "https://github.com/" + Repository + "/releases"; } }
        internal static string ProgramPath { get { return Assembly.GetExecutingAssembly().Location; } }
        const string Binary = "IMM-Lock.exe";
        const int MaxSize = 64 * 1024 * 1024;
        static readonly HttpClient Client = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect = false, UseCookies = false, SslProtocols = System.Security.Authentication.SslProtocols.Tls12
        });

        static string Resource(string name)
        {
            using (var stream = UI.Asset(name))
            {
                if (stream == null) return "";
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd().Trim();
            }
        }
        internal static bool Trusted(Uri address)
        {
            if (address == null || !address.IsAbsoluteUri || address.Scheme != "https" ||
                !address.IsDefaultPort || address.UserInfo != "") return false;
            switch (address.Host)
            {
                case "api.github.com": case "github.com":
                case "release-assets.githubusercontent.com": case "objects.githubusercontent.com":
                    return true;
                default: return false;
            }
        }
        static async Task<byte[]> Fetch(string url, int limit, CancellationToken token)
        {
            Uri uri = new Uri(url);
            for (int redirects = 0; redirects < 5 && Trusted(uri); redirects++)
            {
                using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
                {
                    request.Headers.UserAgent.ParseAdd("IMM-Lock/" + Current);
                    using (var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                    {
                        if ((int)response.StatusCode / 100 == 3 && response.Headers.Location != null)
                        {
                            uri = new Uri(uri, response.Headers.Location);
                            continue;
                        }
                        if (response.StatusCode == HttpStatusCode.NotFound) throw new FileNotFoundException();
                        if (response.StatusCode == HttpStatusCode.Forbidden || (int)response.StatusCode == 429)
                            throw new InvalidOperationException("GitHub 暂时限制了访问，请稍后再试");
                        response.EnsureSuccessStatusCode();
                        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException();
                        using (token.Register(response.Dispose))
                        using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var output = new MemoryStream())
                        {
                            var buffer = new byte[65536];
                            int n;
                            while ((n = await input.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) > 0)
                            {
                                if (output.Length + n > limit) throw new InvalidDataException();
                                output.Write(buffer, 0, n);
                            }
                            if (output.Length == 0) throw new InvalidDataException();
                            return output.ToArray();
                        }
                    }
                }
            }
            throw new InvalidDataException();
        }

        sealed class Metadata
        {
            public string tag_name { get; set; }
            public bool draft { get; set; }
            public bool prerelease { get; set; }
        }
        internal static Version Parse(string json)
        {
            var meta = new JavaScriptSerializer { MaxJsonLength = 1048576, RecursionLimit = 32 }.Deserialize<Metadata>(json);
            Version version;
            if (meta == null || meta.prerelease || meta.draft || meta.tag_name == null ||
                !Regex.IsMatch(meta.tag_name, @"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z") ||
                !Version.TryParse(meta.tag_name.Substring(1), out version) || "v" + version != meta.tag_name)
                throw new InvalidDataException();
            return version;
        }
        internal static async Task<Version> Latest(CancellationToken token)
        {
            if (!Configured) throw new InvalidOperationException("此构建未设置更新仓库");
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                var bytes = await Fetch("https://api.github.com/repos/" + Repository + "/releases/latest", 1048576, timeout.Token).ConfigureAwait(false);
                return Parse(Encoding.UTF8.GetString(bytes));
            }
        }
        internal static async Task<ReleasePackage> Download(Version version, CancellationToken token)
        {
            if (!Configured || version <= Current) throw new InvalidDataException();
            string url = Page + "/download/v" + version + "/" + Binary;
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromMinutes(3));
                var signature = await Fetch(url + ".sig", 1024, timeout.Token).ConfigureAwait(false);
                var bytes = await Fetch(url, MaxSize, timeout.Token).ConfigureAwait(false);
                var package = new ReleasePackage { Version = version, Bytes = bytes, Signature = signature };
                Verify(package, Repository, Resource("update-key.xml"));
                return package;
            }
        }
        internal static byte[] SignedContent(string repo, Version version, byte[] binary)
        {
            using (var sha = SHA256.Create())
            {
                string hash = BitConverter.ToString(sha.ComputeHash(binary)).Replace("-", "");
                return Encoding.UTF8.GetBytes(repo + "\nv" + version + "\n" + hash);
            }
        }
        internal static void Verify(ReleasePackage package, string repository, string publicKey)
        {
            if (package.Version <= Current || package.Bytes.Length < 1024 || package.Bytes.Length > MaxSize)
                throw new InvalidDataException();
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.PersistKeyInCsp = false;
                rsa.FromXmlString(publicKey);
                var data = SignedContent(repository, package.Version, package.Bytes);
                if (!rsa.VerifyData(data, "SHA256", package.Signature))
                    throw new CryptographicException("更新签名无效");
            }
        }
        internal static void Install(ReleasePackage package)
        {
            Verify(package, Repository, Resource("update-key.xml"));
            string target = ProgramPath;
            string staged = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(package.Bytes, 0, package.Bytes.Length);
                    file.Flush(true);
                }
                var info = FileVersionInfo.GetVersionInfo(staged);
                if (info.ProductName != "IMM Lock" || info.FileVersion != package.Version + ".0")
                    throw new InvalidDataException();
                Replace(staged, target);
            }
            finally { if (File.Exists(staged)) File.Delete(staged); }
        }
        // Only replace the on-disk file. The active lock and the current process remain in memory.
        internal static void Replace(string staged, string target)
        {
            string previous = target + ".previous";
            File.Replace(staged, target, previous);
        }
    }
}

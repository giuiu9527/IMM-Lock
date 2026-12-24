using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace ImmLock
{
    public sealed class Settings
    {
        public string Secret;
        public int PasswordLength;
        public bool Instant = true;
        public bool Light;
        public int Wallpaper;
        public string CustomFile = "";
        public int Darkness = 16;
        public int Blur;
        public string Message = "";
        public bool Clock = true;
        public bool Seconds;
        public bool Mute;
        public bool Tray = true;
        public bool LeftClickLock = true;
        public bool AutoUpdate = true;
        public bool Idle;
        public int Minutes = 5;
        public bool Daily;
        public int Time = 18 * 60;
        public int Days = 31;
        public int[] Keys = DefaultKeys();

        [XmlIgnore]
        public bool Ready { get { return !string.IsNullOrEmpty(Secret); } }

        internal static int[] DefaultKeys() { return new[] { 0x34C, 0x342, 0x350 }; }
        internal static string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IMMLock");
        internal static string FileName { get { return Path.Combine(Folder, "settings.xml"); } }

        internal static Settings Load()
        {
            if (!File.Exists(FileName)) return new Settings();
            Settings s;
            using (var reader = XmlReader.Create(FileName, new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 32768 }))
                s = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(reader);
            if (s.Keys == null || s.Keys.Length != DefaultKeys().Length) s.Keys = DefaultKeys();
            if (s.Minutes < 1 || s.Minutes > 240) s.Minutes = 5;
            if (s.Time < 0 || s.Time > 1439) s.Time = 1080;
            s.Days &= 127;
            if (s.Days == 0) s.Days = 31;
            if (s.Wallpaper < 0 || s.Wallpaper > 6) s.Wallpaper = 0;
            s.Darkness = Math.Max(0, Math.Min(80, s.Darkness));
            s.Blur = Math.Max(0, Math.Min(60, s.Blur));
            if (s.Ready && (s.PasswordLength < 4 || s.PasswordLength > 64 || Convert.FromBase64String(s.Secret).Length != 48))
                throw new InvalidDataException("密码数据无效");
            if (!s.Ready) s.Idle = s.Daily = false;
            return s;
        }

        internal void Save()
        {
            Directory.CreateDirectory(Folder);
            string temp = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    new XmlSerializer(typeof(Settings)).Serialize(file, this);
                if (File.Exists(FileName)) File.Replace(temp, FileName, null);
                else File.Move(temp, FileName);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal bool IsDue(DateTime now)
        {
            int weekday = ((int)now.DayOfWeek + 6) % 7;
            return Daily && (Days & (1 << weekday)) != 0 && now.Hour * 60 + now.Minute == Time;
        }

        internal static bool Valid(string password)
        {
            if (password.Length < 4 || password.Length > 64 || string.IsNullOrWhiteSpace(password)) return false;
            foreach (char c in password) if (c < 32 || c > 126) return false;
            return true;
        }

        // A fresh 128-bit salt per password. Only the salt and derived key are persisted.
        static byte[] Derive(string password, byte[] salt)
        {
            using (var kdf = new Rfc2898DeriveBytes(password, salt, 210000, HashAlgorithmName.SHA256))
                return kdf.GetBytes(32);
        }

        internal static string Hash(string password)
        {
            byte[] salt = new byte[16], data = new byte[48];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(salt);
            Buffer.BlockCopy(salt, 0, data, 0, 16);
            Buffer.BlockCopy(Derive(password, salt), 0, data, 16, 32);
            return Convert.ToBase64String(data);
        }

        internal bool Verify(string password)
        {
            if (!Ready) return false;
            var data = Convert.FromBase64String(Secret);
            var salt = new byte[16];
            Buffer.BlockCopy(data, 0, salt, 0, 16);
            byte[] key = Derive(password, salt);
            int diff = 0;
            for (int i = 0; i < 32; i++) diff |= key[i] ^ data[i + 16];
            return diff == 0;
        }
    }
}

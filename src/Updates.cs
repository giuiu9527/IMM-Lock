using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Threading;

namespace ImmLock
{
    internal sealed partial class Shell
    {
        readonly DispatcherTimer updateTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(24) };
        readonly CancellationTokenSource stopUpdates = new CancellationTokenSource();
        ReleasePackage pendingPackage;
        Version available;
        bool checking, updated;
        string updateStatus = Releases.Configured ? "通过 GitHub Releases 获取稳定版" : "此构建尚未绑定 GitHub 仓库";

        void StartUpdates()
        {
            if (!Releases.Configured) return;
            updateTimer.Tick += delegate { if (s.AutoUpdate) CheckForUpdate(true); };
            updateTimer.Start();
            if (s.AutoUpdate) CheckForUpdate(true);
        }
        void UpdateCards()
        {
            string label = updated ? "重启生效" : checking ? "正在处理…" :
                pendingPackage != null ? "等待解锁" : available != null ? "立即更新" : "检查更新";
            var button = ActionButton(label, delegate {
                if (updated) RestartUpdated();
                else CheckForUpdate(false);
            }, true);
            button.IsEnabled = Releases.Configured && !checking && pendingPackage == null;
            Setting(185, "undo", "Accent", "GitHub 更新", updateStatus, Size(button, 128, 39));
            var toggle = Switch(s.AutoUpdate && Releases.Configured, "自动更新", delegate(bool on) {
                s.AutoUpdate = on;
                if (!Save()) { s.AutoUpdate = !on; return false; }
                if (on) CheckForUpdate(true);
                return true;
            });
            toggle.IsEnabled = Releases.Configured;
            Setting(281, "clock", "Green", "自动更新", "启动时及每 24 小时检查并安装已验证的稳定版，重启应用后生效", toggle);
        }
        void OpenReleases()
        {
            try { Process.Start(new ProcessStartInfo(Releases.Page) { UseShellExecute = true }); }
            catch (Exception) { Say("无法打开默认浏览器"); }
        }
        void UpdateStatus(string status)
        {
            updateStatus = status;
            if (!ending && current == 6 && modal == null) Go(6, false);
        }
        async void CheckForUpdate(bool automatic)
        {
            if (checking || updated || pendingPackage != null || ending || !Releases.Configured) return;
            bool install = automatic || available != null;
            checking = true;
            UpdateStatus("正在检查 GitHub 上的最新版本…");
            try
            {
                var version = await Releases.Latest(stopUpdates.Token);
                if (ending) return;
                available = version > Releases.Current ? version : null;
                if (available == null) { updateStatus = "已是最新版本  ·  " + DateTime.Now.ToString("MM-dd HH:mm") + " 检查"; return; }
                updateStatus = "发现新版本 v" + version;
                if (!install || (automatic && !s.AutoUpdate)) return;
                UpdateStatus("正在下载并验证 v" + version + "…");
                var package = await Releases.Download(version, stopUpdates.Token);
                if (ending) return;
                if (automatic && !s.AutoUpdate) { updateStatus = "已暂停自动更新"; return; }
                pendingPackage = package;
                if (SafeToInstall()) ApplyPackage();
                else updateStatus = "已验证 v" + version + "，等待解锁后安装";
            }
            catch (FileNotFoundException) { updateStatus = "暂未找到稳定版本或发布附件，请稍后再试"; }
            catch (OperationCanceledException) { updateStatus = "连接超时，请稍后重试"; }
            catch (HttpRequestException) { updateStatus = "无法连接 GitHub，请检查网络"; }
            catch (CryptographicException) { updateStatus = "更新签名验证失败，已拒绝安装"; }
            catch (InvalidOperationException ex) { updateStatus = ex.Message; }
            catch (Exception) { updateStatus = "无法读取 GitHub 更新，请稍后重试"; }
            finally
            {
                checking = false;
                if (!ending) UpdateStatus(updateStatus);
            }
        }
        bool SafeToInstall()
        {
            return !ending && !busy && !sessionLocked && cover == null && !dialogOpen && modal == null;
        }
        void ApplyPackage()
        {
            var package = pendingPackage;
            pendingPackage = null;
            try
            {
                Releases.Install(package);
                updated = true;
                UpdateStatus("已安装 v" + package.Version + "，下次启动应用时生效");
                Say("IMM Lock 已更新至 v" + package.Version + "，重启应用后生效");
            }
            catch (CryptographicException) { UpdateStatus("签名异常，已拒绝更新"); }
            catch (InvalidDataException) { UpdateStatus("安装文件与版本不符，已拒绝更新"); }
            catch (Exception) { UpdateStatus("无法替换程序，请检查目录权限或从发布页手动下载"); }
        }
        void RestartUpdated()
        {
            if (!updated || !SafeToInstall() || (saveTimer.IsEnabled && !Save())) return;
            try
            {
                Process.Start(new ProcessStartInfo(Releases.ProgramPath, "--updated") { UseShellExecute = false });
                Exit();
            }
            catch (Exception) { Say("重启失败，请退出后重新打开应用"); }
        }
    }
}

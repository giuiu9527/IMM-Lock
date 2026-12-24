using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ImmLock
{
    internal sealed partial class Shell
    {
        Grid Dialog(string name, int height)
        {
            modal = new Grid { Background = B("#98050815") };
            var body = new Grid();
            var card = Size(Box(B("Panel"), 20, body, B("Edge")), 436, height);
            card.Effect = new DropShadowEffect { ShadowDepth = 8, Opacity = .32, BlurRadius = 34 };
            modal.Children.Add(card);
            main.IsEnabled = false;
            scene.Children.Add(modal);
            Add(body, T(name, 20, "Text", true), 29, 23);
            Add(body, Hint(Btn(Icon("close", 17, "Dim"), Dismiss), "关闭"), 382, 21, 32, 32);
            Fade(modal);
            return body;
        }
        void Dismiss()
        {
            if (modal == null || busy) return;
            if (closeModal != null) closeModal();
            closeModal = null;
            captureKey = null;
            scene.Children.Remove(modal); modal = null;
            main.IsEnabled = true;
            window.Focus();
        }
        void PasswordDialog(Action after, bool lockNext = false)
        {
            bool change = s.Ready;
            int extra = change ? 84 : 0;
            var body = Dialog(change ? "修改解锁密码" : "设置解锁密码", 389 + extra);
            Add(body, T("使用 4–64 位数字、英文字母或英文符号，区分大小写。", 13, "Soft"), 29, 63);
            var old = Password(); var entry = Password(); var repeat = Password();
            if (change)
            {
                Add(body, T("当前密码", 13, "Soft"), 29, 104);
                Add(body, old, 29, 131, 376);
            }
            Add(body, T(change ? "新密码" : "解锁密码", 13, "Soft"), 29, 104 + extra);
            Add(body, entry, 29, 131 + extra, 376);
            Add(body, T("确认密码", 13, "Soft"), 29, 188 + extra);
            Add(body, repeat, 29, 215 + extra, 376);
            var error = T("", 13, "Orange");
            Add(body, error, 29, 273 + extra);
            var submit = ActionButton(lockNext ? "设置并锁屏" : "保存密码", delegate {}, true);
            Add(body, ActionButton("取消", Dismiss), 29, 317 + extra, 130, 44);
            Add(body, submit, 171, 317 + extra, 234, 44);
            submit.IsDefault = true;
            submit.Click += async delegate {
                if (busy) return;
                string password = entry.Password, previous = old.Password;
                if (!Settings.Valid(password)) { error.Text = "请使用 4–64 位英文字符、数字或符号"; entry.Focus(); return; }
                if (password != repeat.Password) { error.Text = "两次输入的密码不一致"; repeat.Focus(); repeat.SelectAll(); return; }
                busy = true; body.IsEnabled = false; error.Text = "正在保存…";
                bool success = false;
                try
                {
                    string hash = await Task.Run(delegate {
                        if (change && !s.Verify(previous)) return null;
                        return Settings.Hash(password);
                    });
                    if (hash == null) { error.Text = "当前密码不正确"; return; }
                    string before = s.Secret; int length = s.PasswordLength;
                    s.Secret = hash; s.PasswordLength = password.Length;
                    success = Save();
                    if (!success) { s.Secret = before; s.PasswordLength = length; error.Text = "无法保存密码"; }
                }
                catch (Exception) { error.Text = "密码设置失败，请重试"; }
                finally { busy = false; body.IsEnabled = true; }
                if (!success) return;
                old.Clear(); entry.Clear(); repeat.Clear();
                Dismiss();
                if (after != null) after();
                Go(current, false);
                if (!lockNext) Say("解锁密码已保存");
            };
            (change ? old : entry).Focus();
        }
        void TimeDialog()
        {
            var body = Dialog("锁屏时间", 259);
            Add(body, T("请输入 24 小时制时间，例如 18:30", 13, "Soft"), 29, 63);
            var time = Input(string.Format("{0:00}:{1:00}", s.Time / 60, s.Time % 60), 5);
            Add(body, time, 29, 99, 376);
            var warning = T("", 12, "Orange");
            Add(body, warning, 29, 147);
            var submit = ActionButton("保存", delegate {
                DateTime result;
                if (!DateTime.TryParseExact(time.Text, new[] { "H:mm", "HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
                { warning.Text = "请输入 00:00 至 23:59 之间的时间"; return; }
                s.Time = result.Hour * 60 + result.Minute; lastSchedule = DateTime.MinValue;
                Save(); Dismiss(); Go(3, false);
            }, true);
            submit.IsDefault = true;
            Add(body, submit, 29, 183, 376, 44);
            time.Focus(); time.SelectAll();
        }
        static bool IsShortcutKey(Key key, ModifierKeys mods)
        {
            if ((mods & ModifierKeys.Windows) != 0) return false;
            if (key >= Key.F1 && key <= Key.F12) return true;
            return (mods & (ModifierKeys.Control | ModifierKeys.Alt)) != 0 &&
                ((key >= Key.A && key <= Key.Z) || (key >= Key.D0 && key <= Key.D9));
        }
        void KeyDialog(int index)
        {
            var body = Dialog(KeyLabels[index] + "快捷键", 279);
            Add(body, T("F1–F12 可单独使用；字母和数字需搭配 Ctrl 或 Alt，可加 Shift。", 13, "Soft"), 29, 65);
            int value = s.Keys[index];
            var text = T(KeyName(value), 20, "Accent", true);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            Add(body, Box(B("Field"), 12, text, B("Edge")), 29, 100, 376, 58);
            var warning = T("", 12, "Orange");
            Add(body, warning, 29, 166);
            for (int i = 0; i < 3; i++) Unregister(i);
            closeModal = RegisterAll;
            captureKey = delegate(KeyEventArgs e)
            {
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                var mods = Keyboard.Modifiers;
                if (!IsShortcutKey(key, mods)) return;
                value = ((int)mods << 8) | KeyInterop.VirtualKeyFromKey(key);
                text.Text = KeyName(value); warning.Text = "";
            };
            Add(body, ActionButton("停用", delegate { s.Keys[index] = 0; Save(); Dismiss(); Go(4, false); }), 29, 205, 122, 44);
            Add(body, ActionButton("保存", delegate {
                for (int i = 0; i < s.Keys.Length; i++)
                    if (i != index && s.Keys[i] == value && value != 0) { warning.Text = "与「" + KeyLabels[i] + "」的快捷键重复"; return; }
                if (!Register(index, value)) { warning.Text = "该快捷键已被占用，请更换"; return; }
                Unregister(index);
                s.Keys[index] = value; Save(); Dismiss(); Go(4, false);
            }, true), 165, 205, 240, 44);
            body.Focusable = true; body.Focus();
        }
    }
}

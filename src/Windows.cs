using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ImmLock
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        struct InputInfo { public uint Size, Tick; }

        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref InputInfo info);
        [DllImport("user32.dll")] internal static extern bool LockWorkStation();
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr handle, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr handle, int id);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        internal static uint IdleMilliseconds()
        {
            InputInfo info = new InputInfo { Size = (uint)Marshal.SizeOf(typeof(InputInfo)) };
            return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.Tick) : 0;
        }

        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        internal static bool Startup
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(Run))
                    return key != null && (key.GetValue("IMM Lock") as string) == StartCommand;
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(Run))
                {
                    if (value) key.SetValue("IMM Lock", StartCommand);
                    else key.DeleteValue("IMM Lock", false);
                }
            }
        }
        static string StartCommand
        {
            get { return "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --tray"; }
        }
    }

    // Core Audio: keep a reference to the exact output device we muted.
    internal sealed class QuietMode : IDisposable
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class Enumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices
        {
            void EnumAudioEndpoints();
            void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            void Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEndpoint
        {
            void RegisterControlChangeNotify();
            void UnregisterControlChangeNotify();
            void GetChannelCount();
            void SetMasterVolumeLevel();
            void SetMasterVolumeLevelScalar();
            void GetMasterVolumeLevel();
            void GetMasterVolumeLevelScalar();
            void SetChannelVolumeLevel();
            void SetChannelVolumeLevelScalar();
            void GetChannelVolumeLevel();
            void GetChannelVolumeLevelScalar();
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }
        IEndpoint endpoint;
        bool changed;
        internal bool Start()
        {
            IDevice output = null;
            IDevices devices = null;
            try
            {
                devices = (IDevices)new Enumerator();
                devices.GetDefaultAudioEndpoint(0, 1, out output);
                var id = typeof(IEndpoint).GUID;
                object result;
                output.Activate(ref id, 23, IntPtr.Zero, out result);
                endpoint = (IEndpoint)result;
                bool muted;
                endpoint.GetMute(out muted);
                if (!muted) { endpoint.SetMute(true, IntPtr.Zero); changed = true; }
                return true;
            }
            catch (COMException) { return false; }
            finally
            {
                if (output != null) Marshal.ReleaseComObject(output);
                if (devices != null) Marshal.ReleaseComObject(devices);
            }
        }
        public void Dispose()
        {
            if (endpoint == null) return;
            try { if (changed) endpoint.SetMute(false, IntPtr.Zero); }
            catch (COMException) { }
            finally { Marshal.ReleaseComObject(endpoint); endpoint = null; changed = false; }
        }
    }
}

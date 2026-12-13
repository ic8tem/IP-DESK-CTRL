using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace IpDeskCtrl.Screen
{
    /// <summary>
    /// (miglioria di Claude) Le finestre dei programmi aperti sul PC comandato (Windows): elenco e spostamento su un
    /// monitor, per «Sposta un programma su un nuovo monitor virtuale».
    /// </summary>
    public static class WinWindows
    {
        public sealed record Item(long Handle, string Title, string App);

        private delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int idx);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);

        private const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, DWMWA_CLOAKED = 14;
        private const int SW_RESTORE = 9, SW_MAXIMIZE = 3;
        private const uint GW_OWNER = 4, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

        /// <summary>Le finestre principali visibili (come quelle della barra delle applicazioni).</summary>
        public static List<Item> List()
        {
            var list = new List<Item>();
            if (!OperatingSystem.IsWindows()) return list;
            uint self = (uint)Environment.ProcessId;
            EnumWindows((h, _) =>
            {
                try
                {
                    if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;
                    if ((GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0) return true;
                    if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true;
                    var sb = new StringBuilder(512);
                    GetWindowText(h, sb, sb.Capacity);
                    string title = sb.ToString().Trim();
                    if (title.Length == 0) return true;
                    var cls = new StringBuilder(128);
                    GetClassName(h, cls, cls.Capacity);
                    string c = cls.ToString();
                    if (c is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return true;
                    GetWindowThreadProcessId(h, out uint pid);
                    if (pid == self) return true;
                    string app = "";
                    try { app = Process.GetProcessById((int)pid).ProcessName; } catch { }
                    list.Add(new Item(h.ToInt64(), title, app));
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            return list;
        }

        /// <summary>Porta la finestra sul monitor (x, y, w, h in pixel) e la ingrandisce a tutto il monitor.</summary>
        public static bool MoveTo(long handle, int x, int y, int w, int h)
        {
            if (!OperatingSystem.IsWindows()) return false;
            var hw = new IntPtr(handle);
            if (!IsWindow(hw)) return false;
            // una finestra ingrandita o ridotta non si sposta: prima la si rimette normale
            ShowWindow(hw, SW_RESTORE);
            bool ok = SetWindowPos(hw, IntPtr.Zero, x + 40, y + 40, Math.Max(400, w - 80), Math.Max(300, h - 80), SWP_NOZORDER | SWP_NOACTIVATE);
            ShowWindow(hw, SW_MAXIMIZE);
            SetForegroundWindow(hw);
            return ok;
        }
    }
}

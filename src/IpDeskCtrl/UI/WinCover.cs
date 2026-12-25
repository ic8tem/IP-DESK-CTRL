using System;
using System.Runtime.InteropServices;

namespace IpDeskCtrl.UI
{
    /// <summary>
    /// (miglioria di Claude) Windows: la finestra è coperta del tutto da altre finestre? Si guardano 9 punti al suo
    /// interno: se in nessuno la finestra più in alto è la nostra, non si vede (serve alla chiusura per inattività).
    /// </summary>
    internal static class WinCover
    {
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT p, uint flags);

        private const uint GA_ROOT = 2, MONITOR_DEFAULTTONULL = 0;

        public static bool IsCovered(IntPtr hwnd)
        {
            if (!OperatingSystem.IsWindows() || hwnd == IntPtr.Zero) return false;
            if (IsIconic(hwnd)) return true;
            if (!GetWindowRect(hwnd, out var r) || r.Right - r.Left < 20 || r.Bottom - r.Top < 20) return false;
            IntPtr root = GetAncestor(hwnd, GA_ROOT);
            if (root == IntPtr.Zero) root = hwnd;
            int seen = 0;
            for (int i = 1; i <= 3; i++)
                for (int j = 1; j <= 3; j++)
                {
                    var p = new POINT { X = r.Left + (r.Right - r.Left) * i / 4, Y = r.Top + (r.Bottom - r.Top) * j / 4 };
                    if (MonitorFromPoint(p, MONITOR_DEFAULTTONULL) == IntPtr.Zero) continue;   // punto fuori da ogni schermo
                    seen++;
                    IntPtr top = WindowFromPoint(p);
                    if (top == IntPtr.Zero) continue;
                    IntPtr topRoot = GetAncestor(top, GA_ROOT);
                    if (topRoot == root || top == hwnd) return false;                        // almeno un pezzo si vede
                }
            return seen > 0;
        }
    }
}

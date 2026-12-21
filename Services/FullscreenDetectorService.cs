using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using WinForms = System.Windows.Forms;

namespace ActionRing.Services
{
    public static class FullscreenDetectorService
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        public static bool IsForegroundFullscreen()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                if (fg == GetDesktopWindow() || fg == GetShellWindow()) return false;

                GetWindowThreadProcessId(fg, out uint pid);
                if (pid == 0) return false;

                using (var proc = Process.GetProcessById((int)pid))
                {
                    string name = (proc.ProcessName ?? "").ToLowerInvariant();
                    if (name == "explorer" || name == "actionring" || name == "shellexperiencehost" || name == "searchhost")
                        return false;
                }

                if (!GetWindowRect(fg, out RECT r)) return false;
                var screen = WinForms.Screen.FromHandle(fg).Bounds;

                return r.Left <= screen.Left + 2 &&
                       r.Top <= screen.Top + 2 &&
                       r.Right >= screen.Right - 2 &&
                       r.Bottom >= screen.Bottom - 2;
            }
            catch
            {
                return false;
            }
        }
    }
}
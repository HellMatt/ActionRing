using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WinForms = System.Windows.Forms;

namespace ActionRing.Services
{
    public static class WindowToolsService
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYERED = 0x80000;
        private const int WS_EX_TOPMOST = 0x00008;
        private const uint LWA_ALPHA = 0x2;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_SHOWWINDOW = 0x0040;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        private static readonly HashSet<IntPtr> TransparentWindows = new HashSet<IntPtr>();

        public static void ToggleTopMost(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            bool isTop = (exStyle & WS_EX_TOPMOST) != 0;
            SetWindowPos(hwnd, isTop ? HWND_NOTOPMOST : HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
        }

        public static void CenterWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            if (!GetWindowRect(hwnd, out RECT rect)) return;

            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;
            var screen = WinForms.Screen.FromHandle(hwnd).WorkingArea;

            int targetX = screen.Left + (screen.Width - w) / 2;
            int targetY = screen.Top + (screen.Height - h) / 2;
            SetWindowPos(hwnd, IntPtr.Zero, targetX, targetY, w, h, SWP_NOSIZE | SWP_SHOWWINDOW);
        }

        public static void ToggleOpacity(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            if ((exStyle & WS_EX_LAYERED) == 0)
                SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_LAYERED);

            if (TransparentWindows.Contains(hwnd))
            {
                SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA);
                TransparentWindows.Remove(hwnd);
            }
            else
            {
                SetLayeredWindowAttributes(hwnd, 0, 192, LWA_ALPHA);
                TransparentWindows.Add(hwnd);
            }
        }
    }
}
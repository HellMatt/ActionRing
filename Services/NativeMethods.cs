using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ActionRing.Services
{
    public static class NativeMethods
    {
        public const int WH_KEYBOARD_LL = 13;
        public const int WH_MOUSE_LL = 14;

        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;

        public const int WM_MBUTTONDOWN = 0x0207;
        public const int WM_MBUTTONUP = 0x0208;
        public const int WM_XBUTTONDOWN = 0x020B;
        public const int WM_XBUTTONUP = 0x020C;
        public const int WM_MOUSEHWHEEL = 0x020E;

        public const uint LLKHF_INJECTED = 0x10;

        public const uint INPUT_KEYBOARD = 1;
        public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        public const uint KEYEVENTF_KEYUP = 0x0002;

        public const int SW_RESTORE = 9;

        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        public delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool LockWorkStation();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hwnd);

        public static double GetScaleForWindow(IntPtr hwnd)
        {
            try
            {
                if (hwnd != IntPtr.Zero)
                {
                    uint dpi = GetDpiForWindow(hwnd);
                    if (dpi > 0) return dpi / 96.0;
                }
            }
            catch (EntryPointNotFoundException)
            {
            }
            return 1.0;
        }

        private static readonly HashSet<ushort> ExtendedKeys = new HashSet<ushort>
        {
            0x5B, 0x5C,
            0x21, 0x22, 0x23, 0x24,
            0x25, 0x26, 0x27, 0x28,
            0x2D, 0x2E,
            0xAD, 0xAE, 0xAF, 0xB0, 0xB1, 0xB2, 0xB3
        };

        private static INPUT CreateKeyInput(ushort vk, bool keyUp)
        {
            uint flags = keyUp ? KEYEVENTF_KEYUP : 0;
            if (ExtendedKeys.Contains(vk))
                flags |= KEYEVENTF_EXTENDEDKEY;

            return new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = vk,
                        wScan = 0,
                        dwFlags = flags,
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
        }

        public static void SendKeyTap(ushort vk)
        {
            INPUT[] inputs = new INPUT[]
            {
                CreateKeyInput(vk, false),
                CreateKeyInput(vk, true)
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void SendHotkeyString(string combo)
        {
            if (string.IsNullOrWhiteSpace(combo)) return;

            string[] tokens = combo.ToUpperInvariant()
                .Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);

            var modifiers = new List<ushort>();
            ushort mainKey = 0;

            foreach (string raw in tokens)
            {
                string t = raw.Trim();
                if (t == "CTRL" || t == "CONTROL") modifiers.Add(0x11);
                else if (t == "ALT" || t == "MENU") modifiers.Add(0x12);
                else if (t == "SHIFT" || t == "MAJ") modifiers.Add(0x10);
                else if (t == "WIN" || t == "WINDOWS") modifiers.Add(0x5B);
                else mainKey = ParseVirtualKey(t);
            }

            if (mainKey == 0 && modifiers.Count == 0) return;

            var list = new List<INPUT>();
            foreach (ushort mod in modifiers)
                list.Add(CreateKeyInput(mod, false));

            if (mainKey != 0)
            {
                list.Add(CreateKeyInput(mainKey, false));
                list.Add(CreateKeyInput(mainKey, true));
            }

            for (int i = modifiers.Count - 1; i >= 0; i--)
                list.Add(CreateKeyInput(modifiers[i], true));

            SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }

        public static ushort ParseVirtualKey(string token)
        {
            switch (token)
            {
                case "ENTER":
                case "RETURN": return 0x0D;
                case "TAB": return 0x09;
                case "ESC":
                case "ESCAPE": return 0x1B;
                case "SPACE":
                case "ESPACE": return 0x20;
                case "BACK":
                case "BACKSPACE": return 0x08;
                case "DEL":
                case "DELETE":
                case "SUPPR": return 0x2E;
                case "INS":
                case "INSERT": return 0x2D;
                case "HOME": return 0x24;
                case "END": return 0x23;
                case "PGUP": return 0x21;
                case "PGDN": return 0x22;
                case "LEFT": return 0x25;
                case "UP": return 0x26;
                case "RIGHT": return 0x27;
                case "DOWN": return 0x28;
                case "PRTSC": return 0x2C;
                case "PLUS":
                case "=": return 0xBB;
                case "MINUS":
                case "-": return 0xBD;
                case "PERIOD":
                case ".":
                case ";": return 0xBE;
                case "COMMA":
                case ",": return 0xBC;
                case "VOLUME_MUTE": return 0xAD;
                case "VOLUME_DOWN": return 0xAE;
                case "VOLUME_UP": return 0xAF;
                case "MEDIA_NEXT": return 0xB0;
                case "MEDIA_PREV": return 0xB1;
                case "MEDIA_STOP": return 0xB2;
                case "MEDIA_PLAY_PAUSE": return 0xB3;
                case "[": return 0xDB;
                case "]": return 0xDD;
            }

            if (token.Length == 1)
            {
                char c = token[0];
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                    return (ushort)c;
            }

            if (token.StartsWith("F") && int.TryParse(token.Substring(1), out int fNum) && fNum >= 1 && fNum <= 24)
            {
                return (ushort)(0x6F + fNum);
            }

            return 0;
        }

        public static string GetKeyDisplayName(int vk)
        {
            if (vk >= 'A' && vk <= 'Z') return ((char)vk).ToString();
            if (vk >= '0' && vk <= '9') return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);

            return vk switch
            {
                0x20 => "Espace",
                0x0D => "Entrée",
                0x09 => "Tab",
                0x1B => "Échap",
                0x08 => "Retour arrière",
                0x2E => "Suppr",
                0x2D => "Inser",
                0x24 => "Début",
                0x23 => "Fin",
                0x21 => "PgPréc",
                0x22 => "PgSuiv",
                0x25 => "Gauche",
                0x26 => "Haut",
                0x27 => "Droite",
                0x28 => "Bas",
                0xC0 => "²",
                0xBA => "$",
                0xBB => "=",
                0xBC => ",",
                0xBD => "-",
                0xBE => ";",
                0xBF => ":",
                0xDC => "*",
                _ => $"Touche (0x{vk:X2})"
            };
        }
    }
}
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using ActionRing.Models;

namespace ActionRing.Services
{
    public class TriggerEventArgs : EventArgs
    {
        public IntPtr TargetWindow { get; set; }
        public string ProcessName { get; set; } = "";
        public bool IsWheelTilt { get; set; }
    }

    public class CaptureResult
    {
        public string TriggerType { get; set; } = "Mouse";
        public string MouseButton { get; set; } = "XButton1";
        public int KeyVk { get; set; }
        public bool Ctrl { get; set; }
        public bool Alt { get; set; }
        public bool Shift { get; set; }
        public bool Cancelled { get; set; }
    }

    public class GlobalHookService : IDisposable
    {
        private readonly NativeMethods.LowLevelKeyboardProc _keyboardProc;
        private readonly NativeMethods.LowLevelMouseProc _mouseProc;
        private IntPtr _keyboardHook = IntPtr.Zero;
        private IntPtr _mouseHook = IntPtr.Zero;
        private AppConfig _config;

        private bool _swallowMiddleUp;
        private bool _swallowX1Up;
        private bool _swallowX2Up;
        private int _swallowedVk = -1;
        private long _lastTiltTick = 0;

        private Action<CaptureResult> _captureCallback;

        public event EventHandler<TriggerEventArgs> Triggered;
        public event EventHandler TriggerReleased;

        public GlobalHookService(AppConfig config)
        {
            _config = config;
            _keyboardProc = KeyboardHookCallback;
            _mouseProc = MouseHookCallback;
        }

        public void UpdateConfig(AppConfig config) => _config = config;

        public void Start()
        {
            IntPtr mod = NativeMethods.GetModuleHandle(null);
            if (_keyboardHook == IntPtr.Zero)
                _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, mod, 0);
            if (_mouseHook == IntPtr.Zero)
                _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, mod, 0);
        }

        public void BeginCapture(Action<CaptureResult> callback)
        {
            _captureCallback = callback;
        }

        public void CancelCapture()
        {
            _captureCallback = null;
        }

        private void RaiseTriggerAsync(bool isWheelTilt = false)
        {
            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            string procName = GetProcessName(hwnd);
            var args = new TriggerEventArgs
            {
                TargetWindow = hwnd,
                ProcessName = procName,
                IsWheelTilt = isWheelTilt
            };

            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                Triggered?.Invoke(this, args);
            }));
        }

        private void RaiseReleaseAsync()
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                TriggerReleased?.Invoke(this, EventArgs.Empty);
            }));
        }

        private static string GetProcessName(IntPtr hwnd)
        {
            try
            {
                if (hwnd == IntPtr.Zero) return "";
                NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == 0) return "";
                using var proc = Process.GetProcessById((int)pid);
                return proc.ProcessName ?? "";
            }
            catch
            {
                return "";
            }
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                var info = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);

                // Inclinaison laterale de la molette (gauche / droite)
                if (msg == NativeMethods.WM_MOUSEHWHEEL)
                {
                    short delta = (short)((info.mouseData >> 16) & 0xFFFF);
                    string tiltBtn = delta < 0 ? "TiltLeft" : (delta > 0 ? "TiltRight" : "");

                    if (!string.IsNullOrEmpty(tiltBtn))
                    {
                        if (_captureCallback != null)
                        {
                            var cb = _captureCallback;
                            _captureCallback = null;
                            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                                cb(new CaptureResult { TriggerType = "Mouse", MouseButton = tiltBtn })));
                            return (IntPtr)1;
                        }

                        if (_config.TriggerType == "Mouse" &&
                            string.Equals(_config.TriggerMouseButton, tiltBtn, StringComparison.OrdinalIgnoreCase))
                        {
                            // Anti-rebond (la molette laterale envoie plusieurs crans rapides)
                            long now = Environment.TickCount64;
                            if (now - _lastTiltTick > 220)
                            {
                                _lastTiltTick = now;
                                RaiseTriggerAsync(isWheelTilt: true);
                            }
                            return (IntPtr)1;
                        }
                    }
                }
                else if (msg == NativeMethods.WM_MBUTTONDOWN || msg == NativeMethods.WM_XBUTTONDOWN)
                {
                    string btn = "";
                    if (msg == NativeMethods.WM_MBUTTONDOWN) btn = "Middle";
                    else
                    {
                        ushort xBtn = (ushort)((info.mouseData >> 16) & 0xFFFF);
                        btn = xBtn == 1 ? "XButton1" : (xBtn == 2 ? "XButton2" : "");
                    }

                    if (!string.IsNullOrEmpty(btn))
                    {
                        if (_captureCallback != null)
                        {
                            var cb = _captureCallback;
                            _captureCallback = null;
                            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                                cb(new CaptureResult { TriggerType = "Mouse", MouseButton = btn })));
                            return (IntPtr)1;
                        }

                        if (_config.TriggerType == "Mouse" && string.Equals(_config.TriggerMouseButton, btn, StringComparison.OrdinalIgnoreCase))
                        {
                            if (btn == "Middle") _swallowMiddleUp = true;
                            else if (btn == "XButton1") _swallowX1Up = true;
                            else if (btn == "XButton2") _swallowX2Up = true;

                            RaiseTriggerAsync(isWheelTilt: false);
                            return (IntPtr)1;
                        }
                    }
                }
                else if (msg == NativeMethods.WM_MBUTTONUP && _swallowMiddleUp)
                {
                    _swallowMiddleUp = false;
                    RaiseReleaseAsync();
                    return (IntPtr)1;
                }
                else if (msg == NativeMethods.WM_XBUTTONUP)
                {
                    ushort xBtn = (ushort)((info.mouseData >> 16) & 0xFFFF);
                    if (xBtn == 1 && _swallowX1Up) { _swallowX1Up = false; RaiseReleaseAsync(); return (IntPtr)1; }
                    if (xBtn == 2 && _swallowX2Up) { _swallowX2Up = false; RaiseReleaseAsync(); return (IntPtr)1; }
                }
            }

            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);

                if ((info.flags & NativeMethods.LLKHF_INJECTED) != 0)
                    return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);

                int vk = (int)info.vkCode;
                bool isKeyDown = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
                bool isKeyUp = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;

                if (isKeyDown)
                {
                    bool ctrl = IsDown(0x11) || IsDown(0xA2) || IsDown(0xA3);
                    bool alt = IsDown(0x12) || IsDown(0xA4) || IsDown(0xA5);
                    bool shift = IsDown(0x10) || IsDown(0xA0) || IsDown(0xA1);

                    if (_captureCallback != null)
                    {
                        if (IsModifierVk(vk))
                            return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);

                        var cb = _captureCallback;
                        _captureCallback = null;
                        if (vk == 0x1B)
                        {
                            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                                cb(new CaptureResult { Cancelled = true })));
                        }
                        else
                        {
                            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                                cb(new CaptureResult
                                {
                                    TriggerType = "Key",
                                    KeyVk = vk,
                                    Ctrl = ctrl,
                                    Alt = alt,
                                    Shift = shift
                                })));
                        }
                        return (IntPtr)1;
                    }

                    if (_config.TriggerType == "Key" &&
                        vk == _config.TriggerKeyVk &&
                        ctrl == _config.TriggerCtrl &&
                        alt == _config.TriggerAlt &&
                        shift == _config.TriggerShift)
                    {
                        _swallowedVk = vk;
                        RaiseTriggerAsync(isWheelTilt: false);
                        return (IntPtr)1;
                    }
                }
                else if (isKeyUp && vk == _swallowedVk)
                {
                    _swallowedVk = -1;
                    RaiseReleaseAsync();
                    return (IntPtr)1;
                }
            }

            return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }

        private static bool IsDown(int vk) => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;

        private static bool IsModifierVk(int vk) =>
            vk == 0x10 || vk == 0x11 || vk == 0x12 ||
            vk == 0xA0 || vk == 0xA1 || vk == 0xA2 || vk == 0xA3 ||
            vk == 0xA4 || vk == 0xA5 || vk == 0x5B || vk == 0x5C;

        public void Dispose()
        {
            if (_keyboardHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }
            if (_mouseHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }
    }
}
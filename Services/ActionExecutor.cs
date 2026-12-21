using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using ActionRing.Models;

namespace ActionRing.Services
{
    public class ActionExecutor
    {
        public void Execute(ActionItem item, IntPtr targetHwnd)
        {
            if (item == null || item.IsEmpty) return;

            Task.Run(async () =>
            {
                try
                {
                    await ExecuteSingleAsync(item.ActionType, item.Value, item.Arguments, targetHwnd);
                }
                catch
                {
                }
            });
        }

        private static async Task ExecuteSingleAsync(string actionType, string value, string arguments, IntPtr targetHwnd)
        {
            switch ((actionType ?? "").ToLowerInvariant())
            {
                case "media":
                    ushort mediaVk = NativeMethods.ParseVirtualKey((value ?? "").ToUpperInvariant());
                    if (mediaVk != 0) NativeMethods.SendKeyTap(mediaVk);
                    break;

                case "hotkey":
                    await RestoreFocusAsync(targetHwnd);
                    NativeMethods.SendHotkeyString(value);
                    break;

                case "text":
                    Application.Current?.Dispatcher.Invoke(() => Clipboard.SetText(value ?? ""));
                    await RestoreFocusAsync(targetHwnd);
                    NativeMethods.SendHotkeyString("CTRL+V");
                    break;

                case "system":
                    ExecuteSystemAction(value ?? "", targetHwnd);
                    break;

                case "url":
                case "folder":
                case "file":
                case "app":
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = value,
                            Arguments = arguments ?? "",
                            UseShellExecute = true
                        });
                    }
                    break;

                case "command":
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = "cmd.exe",
                            Arguments = "/c " + value,
                            CreateNoWindow = true,
                            UseShellExecute = false
                        });
                    }
                    break;

                case "plugin_script":
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        string args = File.Exists(value)
                            ? $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{value}\" {arguments}"
                            : $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"{value.Replace("\"", "\\\"")}\"";

                        Process.Start(new ProcessStartInfo
                        {
                            FileName = "powershell.exe",
                            Arguments = args,
                            CreateNoWindow = true,
                            UseShellExecute = false
                        });
                    }
                    break;

                case "macro":
                    await ExecuteMacroAsync(value ?? "", targetHwnd);
                    break;
            }
        }

        private static async Task ExecuteMacroAsync(string script, IntPtr targetHwnd)
        {
            string[] lines = script.Split(new[] { "\r\n", "\n", ";" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;

                int sep = line.IndexOf(':');
                if (sep <= 0)
                {
                    await ExecuteSingleAsync("hotkey", line, "", targetHwnd);
                    await Task.Delay(60);
                    continue;
                }

                string stepType = line.Substring(0, sep).Trim().ToLowerInvariant();
                string stepVal = line.Substring(sep + 1).Trim();

                if (stepType == "delay" || stepType == "wait" || stepType == "pause")
                {
                    if (int.TryParse(stepVal, out int ms))
                        await Task.Delay(Math.Clamp(ms, 10, 10000));
                }
                else
                {
                    await ExecuteSingleAsync(stepType, stepVal, "", targetHwnd);
                    await Task.Delay(60);
                }
            }
        }

        private static async Task RestoreFocusAsync(IntPtr targetHwnd)
        {
            if (targetHwnd != IntPtr.Zero)
            {
                if (NativeMethods.IsIconic(targetHwnd))
                    NativeMethods.ShowWindow(targetHwnd, NativeMethods.SW_RESTORE);
                NativeMethods.SetForegroundWindow(targetHwnd);
                await Task.Delay(80);
            }
            else
            {
                await Task.Delay(40);
            }
        }

        private static void ExecuteSystemAction(string name, IntPtr targetHwnd)
        {
            switch (name.ToLowerInvariant())
            {
                case "lock":
                    NativeMethods.LockWorkStation();
                    break;
                case "emoji":
                    NativeMethods.SendHotkeyString("WIN+PERIOD");
                    break;
                case "screenshot":
                    NativeMethods.SendHotkeyString("WIN+SHIFT+S");
                    break;
                case "desktop":
                    NativeMethods.SendHotkeyString("WIN+D");
                    break;
                case "settings":
                    Process.Start(new ProcessStartInfo("ms-settings:") { UseShellExecute = true });
                    break;
                case "explorer":
                    Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
                    break;
                case "taskmgr":
                    Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true });
                    break;
                case "win_topmost":
                    WindowToolsService.ToggleTopMost(targetHwnd);
                    break;
                case "win_center":
                    WindowToolsService.CenterWindow(targetHwnd);
                    break;
                case "win_opacity":
                    WindowToolsService.ToggleOpacity(targetHwnd);
                    break;
                case "terminal":
                    try
                    {
                        Process.Start(new ProcessStartInfo("wt.exe") { UseShellExecute = true });
                    }
                    catch
                    {
                        Process.Start(new ProcessStartInfo("powershell.exe") { UseShellExecute = true });
                    }
                    break;
            }
        }
    }
}
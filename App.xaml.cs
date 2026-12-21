using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using ActionRing.Models;
using ActionRing.Services;
using ActionRing.Views;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace ActionRing
{
    public partial class App : Application
    {
        private Mutex _singleInstanceMutex;
        private ConfigService _configService;
        private PluginService _pluginService;
        private IconService _iconService;
        private GlobalHookService _hooks;
        private ActionExecutor _executor;
        private WinForms.NotifyIcon _trayIcon;
        private Drawing.Icon _customTrayIcon;
        private RadialOverlayWindow _activeOverlay;
        private SettingsWindow _settingsWindow;
        private bool _isPaused;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            DispatcherUnhandledException += (_, args) =>
            {
                try
                {
                    File.AppendAllText(
                        Path.Combine(AppContext.BaseDirectory, "error.log"),
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {args.Exception}\n\n");
                }
                catch { }
                args.Handled = true;
            };

            _singleInstanceMutex = new Mutex(true, "ActionRing_SingleInstance_Mutex_v1", out bool isNew);
            if (!isNew)
            {
                MessageBox.Show("ActionRing tourne déjà en arrière-plan (icône à côté de l'heure).", "ActionRing", MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }

            _configService = new ConfigService();
            AppConfig cfg = _configService.Load();

            _pluginService = new PluginService();
            var plugins = _pluginService.LoadAll();
            _configService.SyncPluginProfiles(plugins);

            _iconService = new IconService();
            _iconService.EnsureDirectory();

            _executor = new ActionExecutor();
            _hooks = new GlobalHookService(cfg);
            _hooks.Triggered += (_, args) => OpenOverlay(args.TargetWindow, args.ProcessName);
            _hooks.TriggerReleased += (_, _) => _activeOverlay?.CommitSelectionOnRelease();
            _hooks.Start();

            CreateTrayIcon();
        }

        private void CreateTrayIcon()
        {
            string icoFile = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            _customTrayIcon = File.Exists(icoFile) ? new Drawing.Icon(icoFile) : BuildRingTrayIcon();

            var menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("Ouvrir l'anneau ici", null, (_, _) => OpenOverlay(NativeMethods.GetForegroundWindow(), ""));
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("Réglages & Éditeur", null, (_, _) => OpenSettings("editor"));
            menu.Items.Add("Apparence", null, (_, _) => OpenSettings("appearance"));
            menu.Items.Add("Plugins", null, (_, _) => OpenSettings("plugins"));
            menu.Items.Add("Dossier des icônes", null, (_, _) =>
            {
                _iconService.EnsureDirectory();
                Process.Start(new ProcessStartInfo("explorer.exe", _iconService.IconsDirectory) { UseShellExecute = true });
            });
            menu.Items.Add("Recharger les plugins", null, (_, _) =>
            {
                var p = _pluginService.LoadAll();
                _configService.SyncPluginProfiles(p);
                _trayIcon?.ShowBalloonTip(1800, "ActionRing", $"{p.Count} plugin(s) rechargé(s).", WinForms.ToolTipIcon.Info);
            });
            var miPause = new WinForms.ToolStripMenuItem("Mettre en pause") { CheckOnClick = true };
            miPause.Click += (_, _) => _isPaused = miPause.Checked;
            menu.Items.Add(miPause);
            menu.Items.Add("Exporter la config (.zip)...", null, (_, _) =>
            {
                using var sfd = new WinForms.SaveFileDialog { Filter = "Archive ZIP (*.zip)|*.zip", FileName = "ActionRing_Backup.zip" };
                if (sfd.ShowDialog() == WinForms.DialogResult.OK)
                {
                    BackupService.ExportToZip(sfd.FileName, _configService, _pluginService, _iconService);
                    _trayIcon?.ShowBalloonTip(2000, "ActionRing", "Configuration export\u00e9e.", WinForms.ToolTipIcon.Info);
                }
            });
            menu.Items.Add("Importer une config (.zip)...", null, (_, _) =>
            {
                using var ofd = new WinForms.OpenFileDialog { Filter = "Archive ZIP (*.zip)|*.zip" };
                if (ofd.ShowDialog() == WinForms.DialogResult.OK)
                {
                    BackupService.ImportFromZip(ofd.FileName, _configService, _pluginService, _iconService);
                    _hooks.UpdateConfig(_configService.Config);
                    _trayIcon?.ShowBalloonTip(2000, "ActionRing", "Configuration import\u00e9e.", WinForms.ToolTipIcon.Info);
                }
            });
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("Quitter", null, (_, _) => ExitApp());

            _trayIcon = new WinForms.NotifyIcon
            {
                Icon = _customTrayIcon,
                Text = "ActionRing — Menu radial",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (_, _) => OpenSettings("editor");
            _trayIcon.ShowBalloonTip(2500, "ActionRing actif", "Cliquez droit sur l'icône près de l'heure pour configurer l'anneau.", WinForms.ToolTipIcon.Info);
        }

        private static Drawing.Icon BuildRingTrayIcon()
        {
            using var bmp = new Drawing.Bitmap(32, 32);
            using var g = Drawing.Graphics.FromImage(bmp);
            g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Drawing.Color.Transparent);

            using var bgBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(24, 24, 24));
            g.FillEllipse(bgBrush, 1, 1, 30, 30);

            using var ringPen = new Drawing.Pen(Drawing.Color.FromArgb(43, 228, 214), 2.5f);
            g.DrawEllipse(ringPen, 5, 5, 22, 22);

            using var dotBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(230, 230, 230));
            for (int i = 0; i < 6; i++)
            {
                double a = (-90 + i * 60) * Math.PI / 180.0;
                float x = (float)(16 + 10.5 * Math.Cos(a)) - 2.2f;
                float y = (float)(16 + 10.5 * Math.Sin(a)) - 2.2f;
                g.FillEllipse(dotBrush, x, y, 4.4f, 4.4f);
            }

            using var centerBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(140, 29, 40));
            g.FillEllipse(centerBrush, 12, 12, 8, 8);

            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using var temp = Drawing.Icon.FromHandle(hIcon);
                return (Drawing.Icon)temp.Clone();
            }
            finally
            {
                NativeMethods.DestroyIcon(hIcon);
            }
        }

        private void OpenOverlay(IntPtr targetHwnd, string activeProcess)
        {
            if (_isPaused) return;
            if (_configService.Config.PauseInFullscreen && FullscreenDetectorService.IsForegroundFullscreen())
                return;
            if (_activeOverlay != null)
            {
                try { _activeOverlay.Close(); } catch { }
                _activeOverlay = null;
            }

            var profile = _configService.ResolveProfile(activeProcess, _configService.Config.EnableAutoProfiles);
            _activeOverlay = new RadialOverlayWindow(_configService.Config, profile, targetHwnd, activeProcess, _executor, _iconService);
            _activeOverlay.Closed += (_, _) => _activeOverlay = null;
            _activeOverlay.ShowAtCursor();
        }

        private void OpenSettings(string tab)
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.SwitchTab(tab);
                if (_settingsWindow.WindowState == WindowState.Minimized)
                    _settingsWindow.WindowState = WindowState.Normal;
                _settingsWindow.Activate();
                return;
            }

            _settingsWindow = new SettingsWindow(
                _configService,
                _pluginService,
                _hooks,
                _executor,
                _iconService,
                onConfigSaved: () => _hooks.UpdateConfig(_configService.Config),
                onTestRing: () => OpenOverlay(IntPtr.Zero, ""),
                initialTab: tab);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }

        private void ExitApp()
        {
            _hooks?.Dispose();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            _customTrayIcon?.Dispose();
            _singleInstanceMutex?.Dispose();
            Shutdown();
        }
    }
}
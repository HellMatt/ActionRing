using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ActionRing.Models;
using ActionRing.Services;
using WinForms = System.Windows.Forms;

namespace ActionRing.Views
{
    public partial class RadialOverlayWindow : Window
    {
        private class RingLevel
        {
            public string Title { get; set; } = "";
            public List<ActionItem> Slots { get; set; }
            public int BubbleCount { get; set; }
            public bool IsRoot { get; set; }
            public bool IsPluginProfile { get; set; }
            public int CurrentPage { get; set; } = 0;
        }

        private class BubbleVisualRef
        {
            public int SlotIndex { get; set; }
            public ActionItem Item { get; set; }
            public Border Chrome { get; set; }
            public ScaleTransform Scale { get; set; }
            public double CenterX { get; set; }
            public double CenterY { get; set; }
            public double AngleRad { get; set; }
        }

        private readonly AppConfig _config;
        private readonly RingProfile _profile;
        private readonly IntPtr _targetHwnd;
        private readonly string _activeProcess;
        private readonly ActionExecutor _executor;
        private readonly IconService _iconService;
        private readonly ClipboardHistoryService _clipboardService;
        private readonly Stack<RingLevel> _navStack = new Stack<RingLevel>();
        private readonly List<BubbleVisualRef> _bubbleRefs = new List<BubbleVisualRef>();

        private BitmapSource _backdrop;
        private int _backdropOriginPxX;
        private int _backdropOriginPxY;
        private double _dpiScale = 1.0;
        private bool _isClosing;

        private int _selectedIndex = -1;
        private bool _isGlassActive;
        private Brush _bubbleBgBrush;
        private Brush _bubbleHoverBrush;

        private TextBlock _hoverLabelText;
        private Grid _hoverLabelHost;
        private Rectangle _hoverLabelGlassBg;
        private Border _hoverLabelChrome;
        private Canvas _flyoutLayer;
        private int _openFlyoutParentIndex = -1;
        private readonly List<BubbleVisualRef> _flyoutRefs = new List<BubbleVisualRef>();

        public RadialOverlayWindow(
            AppConfig config,
            RingProfile profile,
            IntPtr targetHwnd,
            string activeProcess,
            ActionExecutor executor,
            IconService iconService,
            ClipboardHistoryService clipboardService = null)
        {
            InitializeComponent();
            _config = config;
            _profile = profile;
            _targetHwnd = targetHwnd;
            _activeProcess = activeProcess;
            _executor = executor;
            _iconService = iconService;
            _clipboardService = clipboardService;

            _navStack.Push(new RingLevel
            {
                Title = profile.Name,
                Slots = profile.Slots,
                BubbleCount = Math.Clamp(config.BubbleCount, 1, 12),
                IsRoot = true,
                IsPluginProfile = profile.Id != "global",
                CurrentPage = 0
            });

            MouseRightButtonUp += Window_MouseRightButtonUp;
            MouseMove += Window_MouseMove;
            MouseWheel += Window_MouseWheel;
        }

        public void ShowAtCursor()
        {
            var ap = _config.Appearance;
            double radius = Math.Clamp(_config.RingRadius, 60, 260);
            double bSize = Math.Clamp(_config.BubbleSize, 40, 120);

            double margin = 110;
            double totalSize = (radius + bSize / 2.0 + margin) * 2.0;
            Width = totalSize;
            Height = totalSize;

            var cursorPx = WinForms.Cursor.Position;
            var screenAreaPx = WinForms.Screen.FromPoint(cursorPx).WorkingArea;

            IntPtr hwnd = new WindowInteropHelper(this).EnsureHandle();
            _dpiScale = NativeMethods.GetScaleForWindow(hwnd);

            double cx = cursorPx.X / _dpiScale;
            double cy = cursorPx.Y / _dpiScale;
            double sLeft = screenAreaPx.Left / _dpiScale;
            double sTop = screenAreaPx.Top / _dpiScale;
            double sRight = screenAreaPx.Right / _dpiScale;
            double sBottom = screenAreaPx.Bottom / _dpiScale;

            double left = cx - totalSize / 2.0;
            double top = cy - totalSize / 2.0;

            if (left < sLeft) left = sLeft;
            if (top < sTop) top = sTop;
            if (left + totalSize > sRight) left = Math.Max(sLeft, sRight - totalSize);
            if (top + totalSize > sBottom) top = Math.Max(sTop, sBottom - totalSize);

            Left = left;
            Top = top;

            if (ap.IsGlassEnabled)
            {
                _backdropOriginPxX = (int)Math.Floor(left * _dpiScale);
                _backdropOriginPxY = (int)Math.Floor(top * _dpiScale);
                int capW = Math.Max(1, (int)Math.Ceiling(totalSize * _dpiScale));
                int capH = Math.Max(1, (int)Math.Ceiling(totalSize * _dpiScale));
                _backdrop = GlassEffectService.CaptureScreenRegion(_backdropOriginPxX, _backdropOriginPxY, capW, capH);
            }
            else
            {
                _backdrop = null;
            }

            BuildCurrentLevel(false);

            Show();
            Activate();

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var dur = TimeSpan.FromMilliseconds(130);

            RootScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.65, 1.0, dur) { EasingFunction = ease });
            RootScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.65, 1.0, dur) { EasingFunction = ease });
            RootGrid.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, Math.Clamp(ap.Opacity, 0.25, 1.0), dur) { EasingFunction = ease });
        }

        public void CommitSelectionOnRelease()
        {
            if (_isClosing) return;
            if (!string.Equals(_config.TriggerMode, "HoldRelease", StringComparison.OrdinalIgnoreCase))
                return;

            // Aucune selection ou curseur dans la zone morte -> fermeture propre sans action
            if (_selectedIndex < 0 || _selectedIndex >= _bubbleRefs.Count)
            {
                SafeClose();
                return;
            }

            var chosen = _bubbleRefs[_selectedIndex].Item;
            if (chosen == null || chosen.IsEmpty)
            {
                SafeClose();
                return;
            }

            if (string.Equals(chosen.ActionType, "clipboard_ring", StringComparison.OrdinalIgnoreCase) && _clipboardService != null)
            {
                NavigateIntoSubRing(_clipboardService.BuildDynamicSubRing(chosen.Label));
                return;
            }
            if (chosen.IsSubRing)
            {
                NavigateIntoSubRing(chosen);
                return;
            }

            SafeClose();
            _executor.Execute(chosen, _targetHwnd);
        }

        private void NavigateIntoSubRing(ActionItem subRingItem)
        {
            if (subRingItem.SubSlots == null)
                subRingItem.SubSlots = new List<ActionItem>();
            ConfigService.NormalizeSlots(subRingItem.SubSlots, 4);

            int subCount = subRingItem.SubBubbleCount > 0
                ? Math.Clamp(subRingItem.SubBubbleCount, 1, 12)
                : Math.Clamp(_config.BubbleCount, 1, 12);

            _navStack.Push(new RingLevel
            {
                Title = string.IsNullOrWhiteSpace(subRingItem.Label) ? "Sous-anneau" : subRingItem.Label,
                Slots = subRingItem.SubSlots,
                BubbleCount = subCount,
                IsRoot = false,
                IsPluginProfile = false,
                CurrentPage = 0
            });

            BuildCurrentLevel(true);
        }

        private void NavigateBack()
        {
            if (_navStack.Count > 1)
            {
                _navStack.Pop();
                BuildCurrentLevel(true);
            }
            else
            {
                SafeClose();
            }
        }

        private static bool HasAnyPage2Item(List<ActionItem> slots)
        {
            if (slots == null) return false;
            for (int i = ConfigService.PageSize; i < slots.Count; i++)
            {
                if (slots[i] != null && !slots[i].IsEmpty)
                    return true;
            }
            return false;
        }

        private void Window_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_config.EnableWheelPagination) return;
            var level = _navStack.Peek();
            bool hasPage2 = HasAnyPage2Item(level.Slots) || level.CurrentPage > 0;
            if (!hasPage2) return;

            int nextPage = level.CurrentPage == 0 ? 1 : 0;
            if (nextPage != level.CurrentPage)
            {
                level.CurrentPage = nextPage;
                BuildCurrentLevel(true);
                e.Handled = true;
            }
        }

        private void Window_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isClosing || _bubbleRefs.Count == 0) return;

            Point pos = e.GetPosition(RingCanvas);
            double centerX = Width / 2.0;
            double centerY = Height / 2.0;
            double dx = pos.X - centerX;
            double dy = pos.Y - centerY;
            double dist = Math.Sqrt(dx * dx + dy * dy);

            double deadZone = (_config.CenterButtonSize / 2.0) + Math.Clamp(_config.DeadZoneRadius, 0, 80);
            if (dist < deadZone)
            {
                SetSelectedBubble(-1);
                return;
            }

            // Selection directionnelle vers la bulle la plus proche en angle
            double mouseAngle = Math.Atan2(dy, dx);
            int bestIdx = -1;
            double bestDiff = double.MaxValue;

            for (int i = 0; i < _bubbleRefs.Count; i++)
            {
                double diff = Math.Abs(NormalizeAngle(mouseAngle - _bubbleRefs[i].AngleRad));
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    bestIdx = i;
                }
            }

            // Avec 1 seule bulle, exige de pointer vers elle (+/- 70 deg)
            if (_bubbleRefs.Count == 1 && bestDiff > (70.0 * Math.PI / 180.0))
                bestIdx = -1;

            SetSelectedBubble(bestIdx);
        }

        private static double NormalizeAngle(double rad)
        {
            while (rad > Math.PI) rad -= 2.0 * Math.PI;
            while (rad < -Math.PI) rad += 2.0 * Math.PI;
            return rad;
        }

        private void SetSelectedBubble(int index)
        {
            if (_selectedIndex == index) return;

            if (_selectedIndex >= 0 && _selectedIndex < _bubbleRefs.Count)
            {
                var prev = _bubbleRefs[_selectedIndex];
                prev.Chrome.Background = _isGlassActive ? GlassEffectService.CreateGlassSheenBrush(_config.Appearance, false) : _bubbleBgBrush;
                prev.Scale.ScaleX = 1.0;
                prev.Scale.ScaleY = 1.0;
            }

            _selectedIndex = index;

            if (_selectedIndex >= 0 && _selectedIndex < _bubbleRefs.Count)
            {
                var cur = _bubbleRefs[_selectedIndex];
                cur.Chrome.Background = _isGlassActive ? GlassEffectService.CreateGlassSheenBrush(_config.Appearance, true) : _bubbleHoverBrush;
                cur.Scale.ScaleX = 1.12;
                cur.Scale.ScaleY = 1.12;

                if (_config.ShowLabelsOnOverlay && cur.Item != null && !string.IsNullOrWhiteSpace(cur.Item.Label) && _hoverLabelHost != null)
                {
                    double bSize = Math.Clamp(_config.BubbleSize, 40, 120);
                    _hoverLabelText.Text = cur.Item.IsSubRing ? $"{cur.Item.Label}  \u25b8" : cur.Item.Label;

                    _hoverLabelHost.Visibility = Visibility.Visible;
                    _hoverLabelHost.Opacity = 1.0;

                    _hoverLabelChrome.Background = new SolidColorBrush(Color.FromArgb(245, 22, 26, 32));
                    _hoverLabelChrome.BorderBrush = new SolidColorBrush(Color.FromArgb(220, 210, 220, 232));
                    _hoverLabelChrome.BorderThickness = new Thickness(1);
                    _hoverLabelChrome.Padding = new Thickness(12, 5, 12, 5);
                    _hoverLabelGlassBg.Visibility = Visibility.Collapsed;

                    _hoverLabelHost.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    double lw = _hoverLabelHost.DesiredSize.Width;
                    double lh = _hoverLabelHost.DesiredSize.Height;
                    _hoverLabelChrome.CornerRadius = new CornerRadius(Math.Max(10, lh / 2.0));

                    double winW = ActualWidth > 0 ? ActualWidth : Width;
                    double winH = ActualHeight > 0 ? ActualHeight : Height;
                    double centerX = winW / 2.0;
                    double centerY = winH / 2.0;
                    double ringRadius = Math.Max(_config.RingRadius, bSize * 1.45);

                    // Position fixe centrée au-dessus de l'anneau complet (aucune bulle touchée)
                                        // Centrage géré directement par le layout WPF (aucun décalage lié à l'ancienne largeur)
                    _hoverLabelHost.Width = winW;
                    _hoverLabelHost.HorizontalAlignment = HorizontalAlignment.Stretch;
                    _hoverLabelChrome.HorizontalAlignment = HorizontalAlignment.Center;
                    _hoverLabelText.TextAlignment = TextAlignment.Center;

                    double ly = centerY - ringRadius - (bSize / 2.0) - lh - 18.0;
                    ly = Math.Clamp(ly, 8.0, Math.Max(8.0, winH - lh - 8.0));

                    Canvas.SetLeft(_hoverLabelHost, 0);
                    Canvas.SetTop(_hoverLabelHost, ly);
                }

                // Deploiement automatique au survol si c'est un Sous-anneau ou Presse-papiers dynamique
                if (cur.Item != null && (cur.Item.IsSubRing || string.Equals(cur.Item.ActionType, "clipboard_ring", StringComparison.OrdinalIgnoreCase)))
                {
                    if (_openFlyoutParentIndex != _selectedIndex)
                    {
                        _openFlyoutParentIndex = _selectedIndex;
                        ActionItem subItem = string.Equals(cur.Item.ActionType, "clipboard_ring", StringComparison.OrdinalIgnoreCase) && _clipboardService != null
                            ? _clipboardService.BuildDynamicSubRing(cur.Item.Label)
                            : cur.Item;
                        ShowFlyoutForBubble(cur, subItem);
                    }
                }
                else
                {
                    ClearFlyout();
                }
            }
            else if (_hoverLabelHost != null)
            {
                _hoverLabelHost.Opacity = 0;
            }
        }

        private BitmapSource BuildGlassAt(double canvasX, double canvasY, double w, double h, Color tint, double tintAlpha)
        {
            if (_backdrop == null) return null;
            double cropX = (Left + canvasX) * _dpiScale - _backdropOriginPxX;
            double cropY = (Top + canvasY) * _dpiScale - _backdropOriginPxY;
            int outW = Math.Max(4, (int)Math.Round(w * _dpiScale));
            int outH = Math.Max(4, (int)Math.Round(h * _dpiScale));
            return GlassEffectService.CreateGlassSurface(_backdrop, cropX, cropY, outW, outH, _config.Appearance, tint, tintAlpha);
        }

        private static DropShadowEffect CreateReadableTextShadow(Color textColor)
        {
            double luma = 0.299 * textColor.R + 0.587 * textColor.G + 0.114 * textColor.B;
            return new DropShadowEffect
            {
                Color = luma > 140 ? Colors.Black : Colors.White,
                BlurRadius = 7,
                ShadowDepth = 0,
                Opacity = luma > 140 ? 0.72 : 0.65
            };
        }

        private void BuildCurrentLevel(bool animateTransition)
        {
            var level = _navStack.Peek();
            var ap = _config.Appearance;
            bool isGlass = ap.IsGlassEnabled && _backdrop != null;
            _isGlassActive = isGlass;
            _selectedIndex = -1;
            _bubbleRefs.Clear();

            int count = Math.Clamp(level.BubbleCount, 1, 12);
            int pageOffset = level.CurrentPage * ConfigService.PageSize;
            double radius = Math.Clamp(_config.RingRadius, 60, 260);
            double bSize = Math.Clamp(_config.BubbleSize, 40, 120);
            double cSize = Math.Clamp(_config.CenterButtonSize, 30, 80);

            double centerX = Width / 2.0;
            double centerY = Height / 2.0;

            RingCanvas.Children.Clear();
            RingCanvas.Width = Width;
            RingCanvas.Height = Height;

            Color bubbleTint = ThemeService.ParseColor(ap.BubbleColor, Color.FromRgb(234, 234, 234));
            Color centerTint = ThemeService.ParseColor(ap.CenterColor, Color.FromRgb(140, 29, 40));
            Color iconTint = ThemeService.ParseColor(ap.BubbleTextColor, Color.FromRgb(24, 24, 24));
            Color labelTextCol = ThemeService.ParseColor(ap.LabelTextColor, Colors.White);

            _bubbleBgBrush = ParseBrush(ap.BubbleColor, "#EAEAEA");
            _bubbleHoverBrush = ParseBrush(ap.BubbleHoverColor, "#FFFFFF");
            Brush bubbleBorder = isGlass ? GlassEffectService.CreateGlassRimBrush(ap) : ParseBrush(ap.BubbleBorderColor, "#D0D0D0");
            Brush iconColor = new SolidColorBrush(iconTint);
            Brush centerBg = ParseBrush(ap.CenterColor, "#8C1D28");
            Brush centerHover = ParseBrush(ap.CenterHoverColor, "#B32635");
            Brush centerIcon = ParseBrush(ap.CenterIconColor, "#FFFFFF");
            Brush labelBg = ParseBrush(ap.LabelBgColor, "#E6161616");
            Brush labelFg = new SolidColorBrush(labelTextCol);
            Brush accentCyan = ParseBrush("#2BE4D6", "#2BE4D6");

            var shadow = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = isGlass ? 18 : 14,
                ShadowDepth = isGlass ? 4 : 2,
                Opacity = isGlass ? 0.36 : 0.45
            };

            // Anneau subtil de zone morte si superieure a 0
            if (_config.DeadZoneRadius > 4)
            {
                double dzDiam = (cSize / 2.0 + _config.DeadZoneRadius) * 2.0;
                var dzCircle = new Ellipse
                {
                    Width = dzDiam,
                    Height = dzDiam,
                    Stroke = ParseBrush("#33FFFFFF", "#33FFFFFF"),
                    StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 3, 4 },
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(dzCircle, centerX - dzDiam / 2.0);
                Canvas.SetTop(dzCircle, centerY - dzDiam / 2.0);
                RingCanvas.Children.Add(dzCircle);
            }

            // Bouton central
            var closeScale = new ScaleTransform(1, 1);
            var centerHost = new Grid
            {
                Width = cSize,
                Height = cSize,
                Cursor = Cursors.Hand,
                ToolTip = level.IsRoot ? "Fermer (\u00c9chap)" : "Retour (\u00c9chap / clic droit)",
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = closeScale,
                Effect = shadow
            };

            Border centerChrome;
            if (isGlass)
            {
                var cGlass = BuildGlassAt(centerX - cSize / 2.0, centerY - cSize / 2.0, cSize, cSize, centerTint, Math.Max(0.45, ap.GlassTintOpacity + 0.32));
                centerHost.Children.Add(new Ellipse
                {
                    Width = cSize,
                    Height = cSize,
                    Fill = cGlass != null ? new ImageBrush(cGlass) : centerBg
                });
                centerChrome = new Border
                {
                    Width = cSize,
                    Height = cSize,
                    CornerRadius = new CornerRadius(cSize / 2.0),
                    Background = GlassEffectService.CreateGlassSheenBrush(ap, false),
                    BorderBrush = level.IsRoot ? GlassEffectService.CreateGlassRimBrush(ap) : accentCyan,
                    BorderThickness = level.IsRoot ? new Thickness(Math.Max(1.0, ap.BorderThickness)) : new Thickness(2)
                };
            }
            else
            {
                centerChrome = new Border
                {
                    Width = cSize,
                    Height = cSize,
                    CornerRadius = new CornerRadius(cSize / 2.0),
                    Background = centerBg,
                    BorderBrush = level.IsRoot ? Brushes.Transparent : accentCyan,
                    BorderThickness = level.IsRoot ? new Thickness(0) : new Thickness(2)
                };
            }

            var centerText = new TextBlock
            {
                Text = level.IsRoot ? "\u00d7" : "\u2190",
                FontSize = level.IsRoot ? cSize * 0.46 : cSize * 0.42,
                FontWeight = FontWeights.SemiBold,
                Foreground = centerIcon,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -2, 0, 0)
            };
            if (isGlass) centerText.Effect = CreateReadableTextShadow(ThemeService.ParseColor(ap.CenterIconColor, Colors.White));
            centerChrome.Child = centerText;
            centerHost.Children.Add(centerChrome);

            centerHost.MouseEnter += (_, _) =>
            {
                SetSelectedBubble(-1);
                if (isGlass) centerChrome.Background = GlassEffectService.CreateGlassSheenBrush(ap, true);
                else centerChrome.Background = centerHover;
                closeScale.ScaleX = 1.1;
                closeScale.ScaleY = 1.1;
            };
            centerHost.MouseLeave += (_, _) =>
            {
                if (isGlass) centerChrome.Background = GlassEffectService.CreateGlassSheenBrush(ap, false);
                else centerChrome.Background = centerBg;
                closeScale.ScaleX = 1.0;
                closeScale.ScaleY = 1.0;
            };
            centerHost.MouseLeftButtonUp += (_, _) => NavigateBack();

            Canvas.SetLeft(centerHost, centerX - cSize / 2.0);
            Canvas.SetTop(centerHost, centerY - cSize / 2.0);
            RingCanvas.Children.Add(centerHost);

            // Points de pagination sous le centre si la page 2 contient au moins une action
            bool showPager = _config.EnableWheelPagination && (HasAnyPage2Item(level.Slots) || level.CurrentPage > 0);
            if (showPager)
            {
                var dots = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    IsHitTestVisible = false
                };
                for (int p = 0; p < 2; p++)
                {
                    dots.Children.Add(new Ellipse
                    {
                        Width = 7,
                        Height = 7,
                        Margin = new Thickness(3, 0, 3, 0),
                        Fill = p == level.CurrentPage ? accentCyan : ParseBrush("#66FFFFFF", "#66FFFFFF")
                    });
                }
                dots.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(dots, centerX - dots.DesiredSize.Width / 2.0);
                Canvas.SetTop(dots, centerY + cSize / 2.0 + 7);
                RingCanvas.Children.Add(dots);
            }

            // Etiquette flottante
            _hoverLabelText = new TextBlock
            {
                Foreground = labelFg,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            if (isGlass) _hoverLabelText.Effect = CreateReadableTextShadow(labelTextCol);

            _hoverLabelGlassBg = new Rectangle { RadiusX = 10, RadiusY = 10, Visibility = Visibility.Collapsed };
            _hoverLabelChrome = new Border
            {
                Background = isGlass ? GlassEffectService.CreateGlassSheenBrush(ap, false) : labelBg,
                BorderBrush = isGlass ? GlassEffectService.CreateGlassRimBrush(ap) : Brushes.Transparent,
                BorderThickness = isGlass ? new Thickness(1.1) : new Thickness(0),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(11, 5, 11, 5),
                Child = _hoverLabelText
            };
            _hoverLabelHost = new Grid
            {
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Effect = isGlass ? shadow : null
            };
            _hoverLabelHost.Children.Add(_hoverLabelGlassBg);
            _hoverLabelHost.Children.Add(_hoverLabelChrome);

            double maxBottom = centerY + cSize / 2.0;

            for (int i = 0; i < count; i++)
            {
                int slotIdx = pageOffset + i;
                ActionItem slot = (level.Slots != null && slotIdx < level.Slots.Count) ? level.Slots[slotIdx] : ActionItem.CreateEmpty();
                double angleRad = LayoutHelper.GetAngleRadians(i, count, _config);
                double bx = centerX + radius * Math.Cos(angleRad);
                double by = centerY + radius * Math.Sin(angleRad);
                double bLeft = bx - bSize / 2.0;
                double bTop = by - bSize / 2.0;

                if (by + bSize / 2.0 > maxBottom)
                    maxBottom = by + bSize / 2.0;

                var bScale = new ScaleTransform(1, 1);
                var bubbleHost = new Grid
                {
                    Width = bSize,
                    Height = bSize,
                    Background = Brushes.Transparent,
                    Opacity = slot.IsEmpty ? 0.52 : 1.0,
                    Cursor = slot.IsEmpty ? Cursors.Arrow : Cursors.Hand,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = bScale,
                    Effect = shadow
                };

                var iconEl = _iconService.CreateIconElement(slot, bSize, ap.IconFontSize, iconColor, emptyAsPlus: false);
                if (isGlass && iconEl is TextBlock iconTb)
                    iconTb.Effect = CreateReadableTextShadow(iconTint);

                Border bubbleChrome;
                if (isGlass)
                {
                    var glassBmp = BuildGlassAt(bLeft, bTop, bSize, bSize, bubbleTint, ap.GlassTintOpacity);
                    bubbleHost.Children.Add(new Ellipse
                    {
                        Width = bSize,
                        Height = bSize,
                        Fill = glassBmp != null ? new ImageBrush(glassBmp) : _bubbleBgBrush
                    });
                    bubbleChrome = new Border
                    {
                        Width = bSize,
                        Height = bSize,
                        CornerRadius = new CornerRadius(bSize / 2.0),
                        Background = GlassEffectService.CreateGlassSheenBrush(ap, false),
                        BorderBrush = bubbleBorder,
                        BorderThickness = new Thickness(ap.ShowBorder ? Math.Max(0.8, ap.BorderThickness) : 1.2),
                        Child = iconEl
                    };
                }
                else
                {
                    bubbleChrome = new Border
                    {
                        Width = bSize,
                        Height = bSize,
                        CornerRadius = new CornerRadius(bSize / 2.0),
                        Background = ap.Use3DStyle ? Create3DGlossBrush(bubbleTint, false) : _bubbleBgBrush,
                        BorderBrush = bubbleBorder,
                        BorderThickness = ap.ShowBorder ? new Thickness(Math.Max(0.5, ap.BorderThickness)) : new Thickness(0),
                        Child = iconEl
                    };
                }
                bubbleHost.Children.Add(bubbleChrome);

                if (slot.IsSubRing)
                {
                    double badgeSz = Math.Max(18, bSize * 0.28);
                    var subBadge = new Border
                    {
                        Width = badgeSz,
                        Height = badgeSz,
                        CornerRadius = new CornerRadius(badgeSz / 2.0),
                        Background = ParseBrush("#181818", "#181818"),
                        BorderBrush = accentCyan,
                        BorderThickness = new Thickness(1.5),
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(0, 0, -2, -2),
                        IsHitTestVisible = false,
                        Child = new TextBlock
                        {
                            Text = "\u25b8",
                            Foreground = accentCyan,
                            FontSize = badgeSz * 0.56,
                            FontWeight = FontWeights.Bold,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(1, -1, 0, 0)
                        }
                    };
                    bubbleHost.Children.Add(subBadge);
                }

                int capturedIdx = i;
                ActionItem captured = slot;

                bubbleHost.MouseEnter += (_, _) => SetSelectedBubble(capturedIdx);
                bubbleHost.MouseLeftButtonUp += (_, _) =>
                {
                    if (string.Equals(captured.ActionType, "clipboard_ring", StringComparison.OrdinalIgnoreCase) && _clipboardService != null)
                        NavigateIntoSubRing(_clipboardService.BuildDynamicSubRing(captured.Label));
                    else if (captured.IsSubRing)
                        NavigateIntoSubRing(captured);
                    else if (!captured.IsEmpty)
                    {
                        SafeClose();
                        _executor.Execute(captured, _targetHwnd);
                    }
                };

                _bubbleRefs.Add(new BubbleVisualRef
                {
                    SlotIndex = slotIdx,
                    Item = slot,
                    Chrome = bubbleChrome,
                    Scale = bScale,
                    CenterX = bx,
                    CenterY = by,
                    AngleRad = angleRad
                });

                Canvas.SetLeft(bubbleHost, bLeft);
                Canvas.SetTop(bubbleHost, bTop);
                RingCanvas.Children.Add(bubbleHost);

                // FanOutAnimation : jaillissement en eventail depuis le centre
                var fanTx = new TranslateTransform((centerX - bx) * 0.55, (centerY - by) * 0.55);
                var tg = new TransformGroup();
                tg.Children.Add(bScale);
                tg.Children.Add(fanTx);
                bubbleHost.RenderTransform = tg;
                var fanEase = new CubicEase { EasingMode = EasingMode.EaseOut };
                var delay = TimeSpan.FromMilliseconds(i * 14);
                var fanDur = TimeSpan.FromMilliseconds(160);
                fanTx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, fanDur) { BeginTime = delay, EasingFunction = fanEase });
                fanTx.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, fanDur) { BeginTime = delay, EasingFunction = fanEase });
            }

            _flyoutLayer = new Canvas { Width = Width, Height = Height };
            RingCanvas.Children.Add(_flyoutLayer);
            RingCanvas.Children.Add(_hoverLabelHost);

            var pathItems = _navStack.Reverse().ToList();
            string badgeText = "";
            if (!level.IsRoot)
            {
                var crumbs = pathItems.Count > 1 && !pathItems[0].IsPluginProfile
                    ? pathItems.Skip(1).Select(p => p.Title)
                    : pathItems.Select(p => p.Title);
                badgeText = "\u25ce " + string.Join(" \u203a ", crumbs);
            }
            else if (level.IsPluginProfile)
            {
                badgeText = $"\u25cf {level.Title}";
            }
            if (showPager)
            {
                badgeText = string.IsNullOrEmpty(badgeText)
                    ? $"Page {level.CurrentPage + 1}/2"
                    : $"{badgeText}  (P{level.CurrentPage + 1}/2)";
            }

            if (!string.IsNullOrEmpty(badgeText))
            {
                var badgeTxt = new TextBlock
                {
                    Text = badgeText,
                    Foreground = accentCyan,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold
                };
                if (isGlass) badgeTxt.Effect = CreateReadableTextShadow(Colors.White);

                var badgeChrome = new Border
                {
                    Background = isGlass ? GlassEffectService.CreateGlassSheenBrush(ap, false) : ParseBrush("#E61C1C1C", "#E61C1C1C"),
                    BorderBrush = accentCyan,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(10, 3, 10, 3),
                    Child = badgeTxt
                };
                var badgeHost = new Grid { IsHitTestVisible = false };
                if (isGlass)
                {
                    badgeChrome.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    double bw = badgeChrome.DesiredSize.Width;
                    double bh = badgeChrome.DesiredSize.Height;
                    double bx = Math.Clamp(centerX - bw / 2.0, 4, Width - bw - 4);
                    double by = Math.Min(Height - bh - 4, maxBottom + 20);
                    var bBmp = BuildGlassAt(bx, by, bw, bh, Color.FromRgb(18, 28, 38), Math.Max(0.32, ap.GlassTintOpacity + 0.14));
                    badgeHost.Children.Add(new Rectangle { Width = bw, Height = bh, RadiusX = 12, RadiusY = 12, Fill = bBmp != null ? new ImageBrush(bBmp) : Brushes.Transparent });
                    badgeHost.Children.Add(badgeChrome);
                    Canvas.SetLeft(badgeHost, bx);
                    Canvas.SetTop(badgeHost, by);
                }
                else
                {
                    badgeHost.Children.Add(badgeChrome);
                    badgeHost.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Canvas.SetLeft(badgeHost, Math.Clamp(centerX - badgeHost.DesiredSize.Width / 2.0, 4, Width - badgeHost.DesiredSize.Width - 4));
                    Canvas.SetTop(badgeHost, Math.Min(Height - badgeHost.DesiredSize.Height - 4, maxBottom + 20));
                }
                RingCanvas.Children.Add(badgeHost);
            }

            if (animateTransition)
            {
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                var dur = TimeSpan.FromMilliseconds(110);
                RootScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.84, 1.0, dur) { EasingFunction = ease });
                RootScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.84, 1.0, dur) { EasingFunction = ease });
            }
        }

        private void Window_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_navStack.Count > 1)
            {
                NavigateBack();
                e.Handled = true;
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                NavigateBack();
                e.Handled = true;
            }
            else if (e.Key == Key.Back && _navStack.Count > 1)
            {
                NavigateBack();
                e.Handled = true;
            }
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            SafeClose();
        }

                                public static Brush Create3DGlossBrush(Color baseColor, bool hovered)
        {
            byte lighten = hovered ? (byte)35 : (byte)15;
            Color top = Color.FromRgb(
                (byte)Math.Min(255, baseColor.R + 75 + lighten),
                (byte)Math.Min(255, baseColor.G + 45 + lighten),
                (byte)Math.Min(255, baseColor.B + 45 + lighten));
            Color mid = baseColor;
            Color dark = Color.FromRgb(
                (byte)Math.Max(0, baseColor.R * 0.42),
                (byte)Math.Max(0, baseColor.G * 0.42),
                (byte)Math.Max(0, baseColor.B * 0.42));

            var lg = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 0),
                EndPoint = new Point(0.5, 1)
            };
            lg.GradientStops.Add(new GradientStop(top, 0.0));
            lg.GradientStops.Add(new GradientStop(mid, 0.48));
            lg.GradientStops.Add(new GradientStop(dark, 1.0));
            return lg;
        }

        private void ClearFlyout()
        {
            if (_openFlyoutParentIndex >= 0 && _openFlyoutParentIndex < _bubbleRefs.Count)
            {
                var prevParent = _bubbleRefs[_openFlyoutParentIndex];
                if (prevParent?.Chrome != null)
                {
                    var ap = _config.Appearance;
                    prevParent.Chrome.BorderBrush = _isGlassActive
                        ? GlassEffectService.CreateGlassRimBrush(ap)
                        : ParseBrush(ap.BubbleBorderColor, "#D0D0D0");
                    prevParent.Chrome.BorderThickness = _isGlassActive
                        ? new Thickness(ap.ShowBorder ? Math.Max(0.8, ap.BorderThickness) : 1.2)
                        : (ap.ShowBorder ? new Thickness(Math.Max(0.5, ap.BorderThickness)) : new Thickness(0));
                    prevParent.Chrome.Background = _isGlassActive
                        ? GlassEffectService.CreateGlassSheenBrush(ap, false)
                        : _bubbleBgBrush;
                }
            }

            _openFlyoutParentIndex = -1;
            _flyoutRefs.Clear();
            if (_flyoutLayer != null)
                _flyoutLayer.Children.Clear();
        }

        private void ShowFlyoutForBubble(BubbleVisualRef parent, ActionItem subRingItem)
        {
            if (_flyoutLayer == null || subRingItem == null) return;
            _flyoutLayer.Children.Clear();
            _flyoutRefs.Clear();

            var slots = subRingItem.SubSlots;
            if (slots == null) return;

            var ap = _config.Appearance;
            bool isGlass = _isGlassActive;
            double parentSize = Math.Clamp(_config.BubbleSize, 40, 120);
            double bSize = parentSize * 0.84;

            // Colore la bulle sous-dossier ouverte (contour + teinte cyan)
            if (parent.Chrome != null)
            {
                Color accentColor = Color.FromRgb(43, 228, 214);
                parent.Chrome.BorderBrush = new SolidColorBrush(accentColor);
                parent.Chrome.BorderThickness = new Thickness(2.4);
                parent.Chrome.Background = isGlass
                    ? new SolidColorBrush(Color.FromArgb(90, 43, 228, 214))
                    : new SolidColorBrush(Color.FromRgb(22, 78, 76));
            }

            // Masque l'etiquette pour eviter qu'elle ne recouvre les bulles deployees
            if (_hoverLabelHost != null)
                _hoverLabelHost.Opacity = 0;

            int maxCount = subRingItem.SubBubbleCount > 0 ? Math.Clamp(subRingItem.SubBubbleCount, 1, 12) : Math.Clamp(_config.BubbleCount, 1, 12);
            var activeItems = new List<ActionItem>();
            for (int i = 0; i < Math.Min(maxCount, slots.Count); i++)
            {
                if (slots[i] != null && !slots[i].IsEmpty)
                    activeItems.Add(slots[i]);
            }
            if (activeItems.Count == 0)
            {
                activeItems.Add(new ActionItem { Label = "Sous-anneau vide", Icon = "\u2205", ActionType = "none" });
            }

                        // Agencement sur 1 arc (< 8 bulles) ou 2 arcs concentriques (>= 8 bulles)
            double baseAngle = parent.AngleRad;
            int totalCount = activeItems.Count;
            double minGap = 10.0;
            double bRadius = bSize * 0.5;
            double pRadius = parentSize * 0.5;

            var placements = new List<(ActionItem Item, double Angle, double Radius)>();

            if (totalCount < 8)
            {
                double r1 = pRadius + bRadius + 44.0;
                double minStep = 2.0 * Math.Asin(Math.Min(0.95, (bSize + minGap) / (2.0 * r1)));
                double spread = totalCount <= 1 ? 0 : Math.Min(Math.PI * 0.95, minStep * (totalCount - 1));
                double startA = baseAngle - (spread / 2.0);
                double stepA = totalCount > 1 ? spread / (totalCount - 1) : 0;

                for (int i = 0; i < totalCount; i++)
                    placements.Add((activeItems[i], startA + i * stepA, r1));
            }
            else
            {
                // Repartition equilibree sur 2 arcs : arc interieur puis arc exterieur
                int innerCount = totalCount / 2;
                int outerCount = totalCount - innerCount;

                double rInner = pRadius + bRadius + 44.0;
                double rOuter = rInner + bSize + minGap + 8.0;

                double stepInner = 2.0 * Math.Asin(Math.Min(0.95, (bSize + minGap) / (2.0 * rInner)));
                double spreadInner = innerCount <= 1 ? 0 : Math.Min(Math.PI * 0.92, stepInner * (innerCount - 1));
                double startInner = baseAngle - (spreadInner / 2.0);
                double realStepInner = innerCount > 1 ? spreadInner / (innerCount - 1) : 0;

                for (int i = 0; i < innerCount; i++)
                    placements.Add((activeItems[i], startInner + i * realStepInner, rInner));

                double stepOuter = 2.0 * Math.Asin(Math.Min(0.95, (bSize + minGap) / (2.0 * rOuter)));
                double spreadOuter = outerCount <= 1 ? 0 : Math.Min(Math.PI * 1.05, stepOuter * (outerCount - 1));
                double startOuter = baseAngle - (spreadOuter / 2.0);
                double realStepOuter = outerCount > 1 ? spreadOuter / (outerCount - 1) : 0;

                for (int i = 0; i < outerCount; i++)
                    placements.Add((activeItems[innerCount + i], startOuter + i * realStepOuter, rOuter));
            }

            Color bubbleTint = ThemeService.ParseColor(ap.BubbleColor, Color.FromRgb(234, 234, 234));
            Color iconTint = ThemeService.ParseColor(ap.BubbleTextColor, Color.FromRgb(24, 24, 24));
            Brush iconColor = new SolidColorBrush(iconTint);
            Brush borderBrush = isGlass ? GlassEffectService.CreateGlassRimBrush(ap) : ParseBrush(ap.BubbleBorderColor, "#D0D0D0");

            var shadow = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = isGlass ? 16 : 12,
                ShadowDepth = 2,
                Opacity = 0.45
            };

                        for (int idx = 0; idx < placements.Count; idx++)
            {
                double ang = placements[idx].Angle;
                double rad = placements[idx].Radius;
                double fx = parent.CenterX + Math.Cos(ang) * rad;
                double fy = parent.CenterY + Math.Sin(ang) * rad;
                double fLeft = Math.Clamp(fx - bSize / 2.0, 4, Width - bSize - 4);
                double fTop = Math.Clamp(fy - bSize / 2.0, 4, Height - bSize - 4);

                ActionItem item = placements[idx].Item;
                var scale = new ScaleTransform(1, 1);
                var host = new Grid
                {
                    Width = bSize,
                    Height = bSize,
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    ToolTip = item.Label,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    Effect = shadow
                };

                var iconEl = _iconService.CreateIconElement(item, bSize, Math.Max(14, ap.IconFontSize * 0.85), iconColor, emptyAsPlus: false);
                if (isGlass && iconEl is TextBlock itb)
                    itb.Effect = CreateReadableTextShadow(iconTint);

                Border chrome;
                if (isGlass)
                {
                    var glassBmp = BuildGlassAt(fLeft, fTop, bSize, bSize, bubbleTint, ap.GlassTintOpacity);
                    host.Children.Add(new Ellipse
                    {
                        Width = bSize,
                        Height = bSize,
                        Fill = glassBmp != null ? new ImageBrush(glassBmp) : _bubbleBgBrush
                    });
                    chrome = new Border
                    {
                        Width = bSize,
                        Height = bSize,
                        CornerRadius = new CornerRadius(bSize / 2.0),
                        Background = GlassEffectService.CreateGlassSheenBrush(ap, false),
                        BorderBrush = borderBrush,
                        BorderThickness = new Thickness(ap.ShowBorder ? Math.Max(0.8, ap.BorderThickness) : 1.2),
                        Child = iconEl
                    };
                }
                else
                {
                    chrome = new Border
                    {
                        Width = bSize,
                        Height = bSize,
                        CornerRadius = new CornerRadius(bSize / 2.0),
                        Background = ap.Use3DStyle ? Create3DGlossBrush(bubbleTint, false) : _bubbleBgBrush,
                        BorderBrush = borderBrush,
                        BorderThickness = ap.ShowBorder ? new Thickness(Math.Max(0.5, ap.BorderThickness)) : new Thickness(0),
                        Child = iconEl
                    };
                }
                host.Children.Add(chrome);

                host.MouseEnter += (_, _) =>
                {
                    chrome.Background = ap.Use3DStyle ? Create3DGlossBrush(bubbleTint, true) : (isGlass ? GlassEffectService.CreateGlassSheenBrush(ap, true) : _bubbleHoverBrush);
                    scale.ScaleX = 1.12;
                    scale.ScaleY = 1.12;
                };
                host.MouseLeave += (_, _) =>
                {
                    chrome.Background = ap.Use3DStyle ? Create3DGlossBrush(bubbleTint, false) : (isGlass ? GlassEffectService.CreateGlassSheenBrush(ap, false) : _bubbleBgBrush);
                    scale.ScaleX = 1.0;
                    scale.ScaleY = 1.0;
                };
                host.MouseLeftButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    if (item.IsSubRing)
                        NavigateIntoSubRing(item);
                    else if (!item.IsEmpty && item.ActionType != "none")
                    {
                        SafeClose();
                        _executor.Execute(item, _targetHwnd);
                    }
                };

                // Animation d'ouverture depuis le centre de la bulle parente vers l'arc
                var tx = new TranslateTransform(parent.CenterX - fx, parent.CenterY - fy);
                var tg = new TransformGroup();
                tg.Children.Add(scale);
                tg.Children.Add(tx);
                host.RenderTransform = tg;

                Canvas.SetLeft(host, fLeft);
                Canvas.SetTop(host, fTop);
                _flyoutLayer.Children.Add(host);

                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                var delay = TimeSpan.FromMilliseconds(idx * 16);
                var dur = TimeSpan.FromMilliseconds(160);
                tx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, dur) { BeginTime = delay, EasingFunction = ease });
                tx.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, dur) { BeginTime = delay, EasingFunction = ease });

                _flyoutRefs.Add(new BubbleVisualRef
                {
                    Item = item,
                    Chrome = chrome,
                    Scale = scale,
                    CenterX = fLeft + bSize / 2.0,
                    CenterY = fTop + bSize / 2.0,
                    AngleRad = ang
                });
            }
        }

        private void SafeClose()
        {
            if (_isClosing) return;
            _isClosing = true;
            _backdrop = null;
            try { Close(); } catch { }
        }

        public static Brush ParseBrush(string hex, string fallback = "#E3E3E3")
        {
            try
            {
                var obj = ColorConverter.ConvertFromString(hex);
                if (obj is Color c) return new SolidColorBrush(c);
            }
            catch { }
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(fallback));
        }
    }
}
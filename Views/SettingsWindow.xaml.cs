using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ActionRing.Models;
using ActionRing.Services;
using WinForms = System.Windows.Forms;

namespace ActionRing.Views
{
    public partial class SettingsWindow : Window
    {
        private readonly ConfigService _configService;
        private readonly PluginService _pluginService;
        private readonly GlobalHookService _hooks;
        private readonly ActionExecutor _executor;
        private readonly IconService _iconService;
        private readonly Action _onConfigSaved;
        private readonly Action _onTestRing;

        private bool _isReady;
        private RingProfile _selectedProfile;
        private readonly List<ActionItem> _editorSubPath = new List<ActionItem>();
        private Point _dragStartPoint;
        private ActionItem _dragAction;
        private int _dragSourceSlotIndex = -1;
        private int _editorCurrentPage = 0;

        private string _previewBgStyle = "waves";
        private BitmapSource _previewBackdrop;
        private BitmapSource _cardWaveBackdrop;
        private readonly Dictionary<string, Border> _themeCardBorders = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TextBlock> _themeCardTitles = new Dictionary<string, TextBlock>(StringComparer.OrdinalIgnoreCase);
        private Grid _customCardPillHost;

        public SettingsWindow(
            ConfigService configService,
            PluginService pluginService,
            GlobalHookService hooks,
            ActionExecutor executor,
            IconService iconService,
            Action onConfigSaved,
            Action onTestRing,
            string initialTab = "editor")
        {
            InitializeComponent();
            _configService = configService;
            _pluginService = pluginService;
            _hooks = hooks;
            _executor = executor;
            _iconService = iconService;
            _onConfigSaved = onConfigSaved;
            _onTestRing = onTestRing;

            _cardWaveBackdrop = ThemeService.CreatePreviewBackdrop(124, 86, "waves");
            LoadPreviewBackdrop("waves");

            LoadProfileCombo();
            BuildCatalogSidebar();
            LoadSettingsUI();
            BuildThemeCards();
            LoadAppearanceUI();
            BuildPluginsList();

            _isReady = true;
            SyncLayoutControls();
            RenderEditorRing();
            RenderAppearancePreview();
            RenderAppearancePreview();
            ApplyUiTheme(string.Equals(Cfg.UiTheme, "light", StringComparison.OrdinalIgnoreCase));
            SwitchTab(initialTab);
        }

        private AppConfig Cfg => _configService.Config;

        private bool IsEditingSubRing => _editorSubPath.Count > 0;

        private ActionItem CurrentSubRingItem => IsEditingSubRing ? _editorSubPath[_editorSubPath.Count - 1] : null;

        private List<ActionItem> CurrentEditorSlots
        {
            get
            {
                if (IsEditingSubRing)
                {
                    if (CurrentSubRingItem.SubSlots == null)
                        CurrentSubRingItem.SubSlots = new List<ActionItem>();
                    ConfigService.NormalizeSlots(CurrentSubRingItem.SubSlots, 4);
                    return CurrentSubRingItem.SubSlots;
                }
                ConfigService.NormalizeSlots(_selectedProfile);
                return _selectedProfile.Slots;
            }
        }

        private int CurrentEditorCount
        {
            get
            {
                if (IsEditingSubRing && CurrentSubRingItem.SubBubbleCount > 0)
                    return Math.Clamp(CurrentSubRingItem.SubBubbleCount, 1, 12);
                return Math.Clamp(Cfg.BubbleCount, 1, 12);
            }
        }

        #region Navigation Onglets
        private void NavTab_Click(object sender, RoutedEventArgs e)
        {
            if (sender == BtnTabEditor) SwitchTab("editor");
            else if (sender == BtnTabSettings) SwitchTab("settings");
            else if (sender == BtnTabAppearance) SwitchTab("appearance");
            else if (sender == BtnTabPlugins) SwitchTab("plugins");
        }

                private bool IsLightUi => string.Equals(Cfg.UiTheme, "light", StringComparison.OrdinalIgnoreCase);

        private void BtnToggleUiTheme_Click(object sender, RoutedEventArgs e)
        {
            Cfg.UiTheme = IsLightUi ? "dark" : "light";
            _configService.Save();
            ApplyUiTheme(IsLightUi);
            BuildCatalogSidebar();
            BuildPluginsList();
            RenderEditorRing();
            RenderAppearancePreview();
        }

        private void ApplyUiTheme(bool light)
        {
            Resources["UiWinBg"] = RadialOverlayWindow.ParseBrush(light ? "#F3F5F8" : "#21252B");
            Resources["UiTopBg"] = RadialOverlayWindow.ParseBrush(light ? "#FFFFFF" : "#1B1F26");
            Resources["UiSideBg"] = RadialOverlayWindow.ParseBrush(light ? "#EBEEF3" : "#1E2229");
            Resources["UiCardBg"] = RadialOverlayWindow.ParseBrush(light ? "#FFFFFF" : "#2B3038");
            Resources["UiRowBg"] = RadialOverlayWindow.ParseBrush(light ? "#F1F5F9" : "#313741");
            Resources["UiInputBg"] = RadialOverlayWindow.ParseBrush(light ? "#FFFFFF" : "#343A45");
            Resources["UiBtnBg"] = RadialOverlayWindow.ParseBrush(light ? "#FFFFFF" : "#343A45");
            Resources["UiBorder"] = RadialOverlayWindow.ParseBrush(light ? "#CBD5E1" : "#3A414D");
            Resources["UiBorderStrong"] = RadialOverlayWindow.ParseBrush(light ? "#94A3B8" : "#4F5868");
            Resources["UiText"] = RadialOverlayWindow.ParseBrush(light ? "#18202B" : "#EEF1F6");
            Resources["UiTextSub"] = RadialOverlayWindow.ParseBrush(light ? "#475569" : "#BAC3D0");
            Resources["UiAccent"] = RadialOverlayWindow.ParseBrush(light ? "#0F766E" : "#2BE4D6");
            Resources["UiSubBarBg"] = RadialOverlayWindow.ParseBrush(light ? "#E6FFFA" : "#142927");
            Resources["UiSubBarBorder"] = RadialOverlayWindow.ParseBrush(light ? "#0F766E" : "#24534F");

            Background = (Brush)Resources["UiWinBg"];
            Foreground = (Brush)Resources["UiText"];

            if (BtnToggleUiTheme != null)
            {
                BtnToggleUiTheme.Content = light ? "\u263e Sombre" : "\u2600 Clair";
                BtnToggleUiTheme.Background = RadialOverlayWindow.ParseBrush(light ? "#E2E8F0" : "#343A45");
                BtnToggleUiTheme.Foreground = (Brush)Resources["UiText"];
                BtnToggleUiTheme.BorderBrush = (Brush)Resources["UiBorder"];
            }

            HighlightNav(BtnTabEditor, PanelEditor.Visibility == Visibility.Visible);
            HighlightNav(BtnTabSettings, PanelSettings.Visibility == Visibility.Visible);
            HighlightNav(BtnTabAppearance, PanelAppearance.Visibility == Visibility.Visible);
            HighlightNav(BtnTabPlugins, PanelPlugins.Visibility == Visibility.Visible);

            HighlightQuickBtn(BtnPage1, _editorCurrentPage == 0);
            HighlightQuickBtn(BtnPage2, _editorCurrentPage == 1);
            SyncLayoutControls();
            RefreshThemeCardHighlights();
        }

        private void BtnGoSettings_Click(object sender, RoutedEventArgs e) => SwitchTab("settings");

        private void BtnPage_Click(object sender, RoutedEventArgs e)
        {
            if (int.TryParse((sender as Button)?.Tag as string, out int page))
            {
                _editorCurrentPage = Math.Clamp(page, 0, 1);
                HighlightQuickBtn(BtnPage1, _editorCurrentPage == 0);
                HighlightQuickBtn(BtnPage2, _editorCurrentPage == 1);
            SyncLayoutControls();
                RenderEditorRing();
            RenderAppearancePreview();
                RenderAppearancePreview();
            }
        }

        private void CmbTriggerMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isReady) return;
            Cfg.TriggerMode = (CmbTriggerMode.SelectedItem as ComboBoxItem)?.Tag as string ?? "HoldRelease";
        }

        public void SwitchTab(string tab)
        {
            PanelEditor.Visibility = tab == "editor" ? Visibility.Visible : Visibility.Collapsed;
            PanelSettings.Visibility = tab == "settings" ? Visibility.Visible : Visibility.Collapsed;
            PanelAppearance.Visibility = tab == "appearance" ? Visibility.Visible : Visibility.Collapsed;
            PanelPlugins.Visibility = tab == "plugins" ? Visibility.Visible : Visibility.Collapsed;

            HighlightNav(BtnTabEditor, tab == "editor");
            HighlightNav(BtnTabSettings, tab == "settings");
            HighlightNav(BtnTabAppearance, tab == "appearance");
            HighlightNav(BtnTabPlugins, tab == "plugins");
        }

        private void HighlightNav(Button btn, bool active)
        {
            if (btn == null) return;
            if (IsLightUi)
            {
                btn.Foreground = RadialOverlayWindow.ParseBrush(active ? "#0F172A" : "#334155");
                btn.BorderBrush = active ? RadialOverlayWindow.ParseBrush("#0F766E") : Brushes.Transparent;
            }
            else
            {
                btn.Foreground = RadialOverlayWindow.ParseBrush(active ? "#FFFFFF" : "#CBD5E1");
                btn.BorderBrush = active ? RadialOverlayWindow.ParseBrush("#2BE4D6") : Brushes.Transparent;
            }
        }
        #endregion

        #region Navigation Sous-anneaux dans l'editeur
        private void EnterSubRing(ActionItem item)
        {
            if (item == null) return;
            if (!item.IsSubRing)
            {
                item.ActionType = "subring";
                if (string.IsNullOrWhiteSpace(item.Label) || item.Label == "Vide")
                    item.Label = "Sous-anneau";
            }
            if (item.SubSlots == null)
                item.SubSlots = new List<ActionItem>();
            ConfigService.NormalizeSlots(item.SubSlots, 4);

            _editorSubPath.Add(item);
            SyncLayoutControls();
            RenderEditorRing();
            RenderAppearancePreview();
            RenderAppearancePreview();
        }

        private void BtnEditorBack_Click(object sender, RoutedEventArgs e)
        {
            if (_editorSubPath.Count > 0)
            {
                _editorSubPath.RemoveAt(_editorSubPath.Count - 1);
                SyncLayoutControls();
                RenderEditorRing();
            RenderAppearancePreview();
                RenderAppearancePreview();
            }
        }

        private void BtnEditorRoot_Click(object sender, RoutedEventArgs e)
        {
            _editorSubPath.Clear();
            SyncLayoutControls();
            RenderEditorRing();
            RenderAppearancePreview();
            RenderAppearancePreview();
        }

        private void UpdateSubBreadcrumb()
        {
            if (IsEditingSubRing)
            {
                PanelSubBreadcrumb.Visibility = Visibility.Visible;
                var names = new List<string> { _selectedProfile?.Name ?? "Global" };
                foreach (var s in _editorSubPath)
                    names.Add(string.IsNullOrWhiteSpace(s.Label) ? "Sous-anneau" : s.Label);
                TxtEditorBreadcrumb.Text = "◎ " + string.Join(" › ", names);
            }
            else
            {
                PanelSubBreadcrumb.Visibility = Visibility.Collapsed;
            }
        }
        #endregion

        #region Profils & Editeur radial (Drag & Drop)
        private void LoadProfileCombo()
        {
            bool prev = _isReady;
            _isReady = false;
            string currentId = _selectedProfile?.Id ?? "global";
            CmbProfile.ItemsSource = null;
            CmbProfile.ItemsSource = Cfg.Profiles;
            _selectedProfile = Cfg.Profiles.FirstOrDefault(p => p.Id == currentId) ?? Cfg.Profiles.FirstOrDefault();
            CmbProfile.SelectedItem = _selectedProfile;
            UpdateProfileProcessText();
            _isReady = prev;
        }

        private void UpdateProfileProcessText()
        {
            if (_selectedProfile == null || _selectedProfile.Id == "global")
                TxtProfileProc.Text = "Utilisé par défaut pour toutes les applications";
            else
                TxtProfileProc.Text = "Processus : " + string.Join(", ", _selectedProfile.ProcessNames);
        }

        private void CmbProfile_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isReady) return;
            _selectedProfile = CmbProfile.SelectedItem as RingProfile;
            _editorSubPath.Clear();
            UpdateProfileProcessText();
            BuildCatalogSidebar();
            SyncLayoutControls();
            RenderEditorRing();
            RenderAppearancePreview();
            RenderAppearancePreview();
        }

        private void BtnNewProfile_Click(object sender, RoutedEventArgs e)
        {
            SwitchTab("plugins");
            TxtNewPluginName.Focus();
        }

        private void RenderEditorRing()
        {
            if (_selectedProfile == null) return;
            var slots = CurrentEditorSlots;
            int count = CurrentEditorCount;

            UpdateSubBreadcrumb();
            RingEditorCanvas.Children.Clear();

            double centerX = RingEditorCanvas.Width / 2.0;
            double centerY = RingEditorCanvas.Height / 2.0;
            double radius = count > 9 ? 132 : 112;
            double bSize = count > 9 ? 54 : 62;
            double cSize = 42;

            Brush dashColor = RadialOverlayWindow.ParseBrush(IsLightUi ? "#0F766E" : "#7AE7DF");
            Brush dashHighlight = RadialOverlayWindow.ParseBrush(IsLightUi ? "#0D9488" : "#2BE4D6");
            Brush bubbleBg = RadialOverlayWindow.ParseBrush(IsLightUi ? "#FFFFFF" : "#2E343E");
            Brush labelBg = RadialOverlayWindow.ParseBrush(IsLightUi ? "#FFFFFF" : "#282D35");

            var centerBorder = new Border
            {
                Width = cSize,
                Height = cSize,
                CornerRadius = new CornerRadius(cSize / 2.0),
                Background = RadialOverlayWindow.ParseBrush(IsLightUi ? "#E2E8F0" : "#3A414D"),
                BorderBrush = IsEditingSubRing ? dashHighlight : Brushes.Transparent,
                BorderThickness = IsEditingSubRing ? new Thickness(1.5) : new Thickness(0),
                Cursor = IsEditingSubRing ? Cursors.Hand : Cursors.Arrow,
                ToolTip = IsEditingSubRing ? "Retour au niveau parent" : "Centre",
                Child = new TextBlock
                {
                    Text = IsEditingSubRing ? "←" : "×",
                    Foreground = IsEditingSubRing ? dashHighlight : Brushes.LightGray,
                    FontSize = 18,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            if (IsEditingSubRing)
            {
                centerBorder.MouseLeftButtonUp += (_, _) => BtnEditorBack_Click(null, null);
            }
            Canvas.SetLeft(centerBorder, centerX - cSize / 2.0);
            Canvas.SetTop(centerBorder, centerY - cSize / 2.0);
            RingEditorCanvas.Children.Add(centerBorder);

            for (int i = 0; i < count; i++)
            {
                int slotIdx = i;
                int realIdx = _editorCurrentPage * ConfigService.PageSize + slotIdx;
                ActionItem slot = slots[realIdx];
                double angleRad = LayoutHelper.GetAngleRadians(i, count, Cfg);
                double bx = centerX + radius * Math.Cos(angleRad);
                double by = centerY + radius * Math.Sin(angleRad);

                var dashEllipse = new Ellipse
                {
                    Width = bSize,
                    Height = bSize,
                    Stroke = dashColor,
                    StrokeThickness = 1.6,
                    StrokeDashArray = new DoubleCollection { 4, 3 },
                    Fill = bubbleBg
                };

                Brush iconFg = slot.IsEmpty ? RadialOverlayWindow.ParseBrush(IsLightUi ? "#94A3B8" : "#94A0B2") : RadialOverlayWindow.ParseBrush(IsLightUi ? "#18202B" : "#FFFFFF");
                var iconVisual = _iconService.CreateIconElement(slot, bSize, slot.IsEmpty ? 20 : 22, iconFg, emptyAsPlus: true);

                var slotGrid = new Grid
                {
                    Width = bSize,
                    Height = bSize,
                    Background = Brushes.Transparent,
                    AllowDrop = true,
                    Cursor = Cursors.Hand,
                    ToolTip = slot.IsSubRing
                        ? $"{slot.Label} (Sous-anneau) — Cliquez sur ▸ ou clic droit pour ouvrir • Double-clic pour modifier"
                        : $"{slot.Label} — Glisser une action ou un PNG ici • Double-clic pour modifier"
                };
                slotGrid.Children.Add(dashEllipse);
                slotGrid.Children.Add(iconVisual);

                double labelW = 148;
                double labelH = 30;
                var labelRect = new Rectangle
                {
                    RadiusX = 4,
                    RadiusY = 4,
                    Stroke = dashColor,
                    StrokeThickness = 1.4,
                    StrokeDashArray = new DoubleCollection { 4, 3 },
                    Fill = labelBg
                };
                var labelTxt = new TextBlock
                {
                    Text = slot.IsSubRing ? $"{slot.Label} ▸" : slot.Label,
                    Foreground = slot.IsEmpty ? RadialOverlayWindow.ParseBrush(IsLightUi ? "#64748B" : "#B0BAC9") : (slot.IsSubRing ? dashHighlight : RadialOverlayWindow.ParseBrush(IsLightUi ? "#18202B" : "#FFFFFF")),
                    FontSize = 11.5,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 8, 0)
                };
                var labelGrid = new Grid
                {
                    Width = labelW,
                    Height = labelH,
                    Background = Brushes.Transparent,
                    AllowDrop = true,
                    Cursor = Cursors.Hand
                };
                labelGrid.Children.Add(labelRect);
                labelGrid.Children.Add(labelTxt);

                double cosA = Math.Cos(angleRad);
                double sinA = Math.Sin(angleRad);
                double lx = bx + cosA * (bSize / 2.0 + 38) - labelW / 2.0;
                double ly = by + sinA * (bSize / 2.0 + 34) - labelH / 2.0;

                if (Math.Abs(cosA) > 0.35)
                    lx += cosA > 0 ? labelW * 0.42 : -labelW * 0.42;

                lx = Math.Clamp(lx, 6, RingEditorCanvas.Width - labelW - 6);
                ly = Math.Clamp(ly, 6, RingEditorCanvas.Height - labelH - 6);

                AttachDropHandlers(slotGrid, dashEllipse, labelRect, realIdx, dashColor, dashHighlight);
                AttachDropHandlers(labelGrid, dashEllipse, labelRect, realIdx, dashColor, dashHighlight);
                AttachSlotInteractions(slotGrid, realIdx);
                AttachSlotInteractions(labelGrid, realIdx);

                Canvas.SetLeft(slotGrid, bx - bSize / 2.0);
                Canvas.SetTop(slotGrid, by - bSize / 2.0);
                Canvas.SetLeft(labelGrid, lx);
                Canvas.SetTop(labelGrid, ly);

                RingEditorCanvas.Children.Add(slotGrid);
                RingEditorCanvas.Children.Add(labelGrid);

                if (slot.IsSubRing)
                {
                    ActionItem capturedSub = slot;
                    var badgeBtn = new Border
                    {
                        Width = 24,
                        Height = 24,
                        CornerRadius = new CornerRadius(12),
                        Background = RadialOverlayWindow.ParseBrush("#151515", "#151515"),
                        BorderBrush = dashHighlight,
                        BorderThickness = new Thickness(1.6),
                        Cursor = Cursors.Hand,
                        ToolTip = $"Ouvrir le sous-anneau « {slot.Label} »",
                        Child = new TextBlock
                        {
                            Text = "▸",
                            Foreground = dashHighlight,
                            FontSize = 13,
                            FontWeight = FontWeights.Bold,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(1, -1, 0, 0)
                        }
                    };
                    badgeBtn.MouseEnter += (_, _) => badgeBtn.Background = RadialOverlayWindow.ParseBrush("#234240", "#234240");
                    badgeBtn.MouseLeave += (_, _) => badgeBtn.Background = RadialOverlayWindow.ParseBrush("#151515", "#151515");
                    badgeBtn.PreviewMouseLeftButtonDown += (_, e) =>
                    {
                        e.Handled = true;
                        EnterSubRing(capturedSub);
                    };

                    Canvas.SetLeft(badgeBtn, bx + bSize * 0.34 - 12);
                    Canvas.SetTop(badgeBtn, by + bSize * 0.34 - 12);
                    RingEditorCanvas.Children.Add(badgeBtn);
                }
            }
        }

        private void AttachDropHandlers(FrameworkElement target, Ellipse circle, Rectangle rect, int slotIndex, Brush normalBrush, Brush hoverBrush)
        {
            if (slotIndex == _selectedSlotIndex)
            {
                if (circle != null)
                {
                    circle.StrokeThickness = 3.2;
                    circle.Stroke = RadialOverlayWindow.ParseBrush("#2BE4D6");
                }
                if (rect != null)
                {
                    rect.StrokeThickness = 2.4;
                    rect.Stroke = RadialOverlayWindow.ParseBrush("#2BE4D6");
                }
            }
            target.DragEnter += (_, e) =>
            {
                if (e.Data.GetDataPresent("ActionRingItem") ||
                    e.Data.GetDataPresent("ActionRingSlotIndex") ||
                    e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    circle.Stroke = hoverBrush;
                    circle.StrokeThickness = 2.8;
                    circle.Fill = RadialOverlayWindow.ParseBrush(IsLightUi ? "#CCFBF1" : "#243A3A");
                    rect.Stroke = hoverBrush;
                    rect.StrokeThickness = 2.4;
                    e.Effects = DragDropEffects.Copy;
                    e.Handled = true;
                }
            };
            target.DragOver += (_, e) =>
            {
                if (e.Data.GetDataPresent("ActionRingItem") ||
                    e.Data.GetDataPresent("ActionRingSlotIndex") ||
                    e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Effects = DragDropEffects.Copy;
                    e.Handled = true;
                }
            };
            target.DragLeave += (_, _) =>
            {
                circle.Stroke = normalBrush;
                circle.StrokeThickness = 1.6;
                circle.Fill = RadialOverlayWindow.ParseBrush(IsLightUi ? "#FFFFFF" : "#2E343E");
                rect.Stroke = normalBrush;
                rect.StrokeThickness = 1.4;
            };
            target.Drop += (_, e) =>
            {
                var slots = CurrentEditorSlots;
                if (e.Data.GetDataPresent("ActionRingSlotIndex"))
                {
                    int fromIdx = (int)e.Data.GetData("ActionRingSlotIndex");
                    if (fromIdx != slotIndex && fromIdx >= 0 && fromIdx < slots.Count)
                    {
                        var temp = slots[slotIndex];
                        slots[slotIndex] = slots[fromIdx];
                        slots[fromIdx] = temp;
                        _configService.Save();
                        RenderEditorRing();
            RenderAppearancePreview();
                        RenderAppearancePreview();
                    }
                    e.Handled = true;
                }
                else if (e.Data.GetDataPresent("ActionRingItem"))
                {
                    if (e.Data.GetData("ActionRingItem") is ActionItem dropped)
                    {
                        var clone = dropped.Clone();
                        if (clone.IsSubRing)
                            ConfigService.NormalizeSlots(clone.SubSlots, 4);
                        slots[slotIndex] = clone;
                        _configService.Save();
                        RenderEditorRing();
            RenderAppearancePreview();
                        RenderAppearancePreview();
                    }
                    e.Handled = true;
                }
                else if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                    {
                        if (IconService.IsSupportedImageFile(files[0]))
                        {
                            try
                            {
                                string rel = _iconService.ImportIcon(files[0]);
                                slots[slotIndex].IconImagePath = rel;
                                _configService.Save();
                                RenderEditorRing();
            RenderAppearancePreview();
                                RenderAppearancePreview();
                            }
                            catch (Exception ex)
                            {
                                MessageBox.Show(ex.Message, "ActionRing", MessageBoxButton.OK, MessageBoxImage.Warning);
                            }
                        }
                        else
                        {
                            MessageBox.Show("Seules les images PNG, JPG, ICO, BMP ou GIF peuvent être déposées directement comme icône.", "ActionRing", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                    }
                    e.Handled = true;
                }
            };
        }

        private void AttachSlotInteractions(FrameworkElement element, int slotIndex)
        {
            element.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount == 2)
                {
                    EditSlot(slotIndex);
                    e.Handled = true;
                    return;
                }
                _dragStartPoint = e.GetPosition(null);
                _selectedSlotIndex = slotIndex;
                _dragSourceSlotIndex = slotIndex;
                RenderEditorRing();
                _dragAction = null;
            };

            element.PreviewMouseMove += (_, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed && _dragSourceSlotIndex == slotIndex)
                {
                    Point pos = e.GetPosition(null);
                    if (Math.Abs(pos.X - _dragStartPoint.X) > SystemParameters.MinimumHorizontalDragDistance ||
                        Math.Abs(pos.Y - _dragStartPoint.Y) > SystemParameters.MinimumVerticalDragDistance)
                    {
                        var data = new DataObject("ActionRingSlotIndex", slotIndex);
                        DragDrop.DoDragDrop(element, data, DragDropEffects.Copy);
                        _dragSourceSlotIndex = -1;
                    }
                }
            };

            var slots = CurrentEditorSlots;
            var currentItem = slots[slotIndex];

            var menu = new ContextMenu();
            if (currentItem.IsSubRing)
            {
                var miOpenSub = new MenuItem { Header = "Ouvrir le sous-anneau ▸", FontWeight = FontWeights.Bold };
                miOpenSub.Click += (_, _) => EnterSubRing(CurrentEditorSlots[slotIndex]);
                menu.Items.Add(miOpenSub);
                menu.Items.Add(new Separator());
            }

            var miEdit = new MenuItem { Header = "Modifier l'action / icône..." };
            miEdit.Click += (_, _) => EditSlot(slotIndex);
            var miImportPng = new MenuItem { Header = "Importer une icône PNG..." };
            miImportPng.Click += (_, _) => QuickImportIcon(slotIndex);
            menu.Items.Add(miEdit);
            menu.Items.Add(miImportPng);

            if (!currentItem.IsSubRing && !currentItem.IsEmpty)
            {
                var miTest = new MenuItem { Header = "Tester cette action" };
                miTest.Click += (_, _) => _executor.Execute(CurrentEditorSlots[slotIndex], IntPtr.Zero);
                menu.Items.Add(miTest);
            }

            var miClear = new MenuItem { Header = "Vider la bulle" };
            miClear.Click += (_, _) =>
            {
                CurrentEditorSlots[slotIndex] = ActionItem.CreateEmpty();
                _configService.Save();
                RenderEditorRing();
            RenderAppearancePreview();
                RenderAppearancePreview();
            };
            menu.Items.Add(new Separator());
            menu.Items.Add(miClear);
            element.ContextMenu = menu;
        }

        private void QuickImportIcon(int slotIndex)
        {
            using var ofd = new WinForms.OpenFileDialog
            {
                Title = "Choisir une image d'icône",
                Filter = "Images (*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif|Tous les fichiers (*.*)|*.*"
            };
            if (ofd.ShowDialog() != WinForms.DialogResult.OK) return;

            try
            {
                string rel = _iconService.ImportIcon(ofd.FileName);
                CurrentEditorSlots[slotIndex].IconImagePath = rel;
                _configService.Save();
                RenderEditorRing();
            RenderAppearancePreview();
                RenderAppearancePreview();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "ActionRing", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void EditSlot(int slotIndex)
        {
            var slots = CurrentEditorSlots;
            var dlg = new ActionSlotEditDialog(
                slots[slotIndex],
                _iconService,
                Math.Clamp(Cfg.BubbleCount, 1, 12),
                Cfg.Appearance.BubbleColor,
                Cfg.Appearance.BubbleTextColor)
            {
                Owner = this
            };
            if (dlg.ShowDialog() == true)
            {
                slots[slotIndex] = dlg.ResultItem;
                _configService.Save();
                RenderEditorRing();
            RenderAppearancePreview();
                RenderAppearancePreview();
            }
        }

        private void BtnOpenIconsDir_Click(object sender, RoutedEventArgs e)
        {
            _iconService.EnsureDirectory();
            Process.Start(new ProcessStartInfo("explorer.exe", _iconService.IconsDirectory) { UseShellExecute = true });
        }
        #endregion

        #region Barre laterale d'actions (Source Drag)
        private void BuildCatalogSidebar()
        {
            CatalogPanel.Children.Clear();
            var categories = new Dictionary<string, List<ActionItem>>();

            if (_selectedProfile != null && _selectedProfile.Id.StartsWith("plugin:"))
            {
                string pid = _selectedProfile.Id.Substring("plugin:".Length);
                var activePlugin = _pluginService.Plugins.FirstOrDefault(p => p.Id == pid);
                if (activePlugin != null && activePlugin.Actions.Count > 0)
                    categories[$"PLUGIN : {activePlugin.Name.ToUpperInvariant()}"] = activePlugin.Actions;
            }

            foreach (var kv in ActionCatalog.GetBuiltInCategories())
                categories[kv.Key] = kv.Value;

            foreach (var plugin in _pluginService.Plugins.Where(p => p.Enabled))
            {
                string key = $"PLUGIN : {plugin.Name.ToUpperInvariant()}";
                if (!categories.ContainsKey(key) && plugin.Actions.Count > 0)
                    categories[key] = plugin.Actions;
            }

            int idx = 0;
            foreach (var kv in categories)
            {
                bool expandDefault = idx == 0 || kv.Key == "SOUS-ANNEAUX" || kv.Key == "OUVRIR";
                var listStack = new StackPanel { Margin = new Thickness(4, 6, 4, 8) };

                foreach (var act in kv.Value)
                    listStack.Children.Add(CreateDraggableActionCard(act));

                var exp = new Expander
                {
                    Header = new TextBlock
                    {
                        Text = kv.Key,
                        Foreground = (kv.Key.StartsWith("PLUGIN") || kv.Key == "SOUS-ANNEAUX")
                            ? RadialOverlayWindow.ParseBrush("#2BE4D6", "#2BE4D6")
                            : RadialOverlayWindow.ParseBrush(IsLightUi ? "#18202B" : "#FFFFFF"),
                        FontSize = 12,
                        FontWeight = FontWeights.Bold
                    },
                    IsExpanded = expandDefault,
                    Background = RadialOverlayWindow.ParseBrush(IsLightUi ? "#FFFFFF" : "#282D35"),
                    BorderBrush = RadialOverlayWindow.ParseBrush("#343A45", "#343A45"),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 0, 8),
                    Padding = new Thickness(6, 4, 6, 4),
                    Content = listStack
                };

                CatalogPanel.Children.Add(exp);
                idx++;
            }
        }

        private Border CreateDraggableActionCard(ActionItem item)
        {
            var iconHolder = new Border
            {
                Width = 24,
                Height = 20,
                Margin = new Thickness(0, 0, 6, 0),
                Child = _iconService.CreateIconElement(item, 18, 14, RadialOverlayWindow.ParseBrush(IsLightUi ? "#18202B" : "#FFFFFF"), emptyAsPlus: false, isCompactIcon: true)
            };

            var card = new Border
            {
                Background = RadialOverlayWindow.ParseBrush(IsLightUi ? "#F4F6FA" : "#2E343E"),
                BorderBrush = RadialOverlayWindow.ParseBrush(IsLightUi ? "#CBD5E1" : "#3A414D"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 5),
                Cursor = Cursors.SizeAll,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        iconHolder,
                        new TextBlock
                        {
                            Text = item.Label,
                            FontSize = 12.5,
                            Foreground = RadialOverlayWindow.ParseBrush(IsLightUi ? "#18202B" : "#EEF1F6"),
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    }
                }
            };

            card.MouseEnter += (_, _) => { card.BorderBrush = RadialOverlayWindow.ParseBrush(IsLightUi ? "#0F766E" : "#2BE4D6"); card.Background = RadialOverlayWindow.ParseBrush(IsLightUi ? "#E6FFFA" : "#273030"); };
            card.MouseLeave += (_, _) => { card.BorderBrush = RadialOverlayWindow.ParseBrush(IsLightUi ? "#CBD5E1" : "#3A414D"); card.Background = RadialOverlayWindow.ParseBrush(IsLightUi ? "#F4F6FA" : "#2E343E"); };
            card.PreviewMouseLeftButtonDown += (_, e) =>
            {
                _dragStartPoint = e.GetPosition(null);
                _dragAction = item;
                _dragSourceSlotIndex = -1;
            };
            card.PreviewMouseMove += (_, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed && _dragAction == item)
                {
                    Point pos = e.GetPosition(null);
                    if (Math.Abs(pos.X - _dragStartPoint.X) > SystemParameters.MinimumHorizontalDragDistance ||
                        Math.Abs(pos.Y - _dragStartPoint.Y) > SystemParameters.MinimumVerticalDragDistance)
                    {
                        var data = new DataObject("ActionRingItem", item.Clone());
                        DragDrop.DoDragDrop(card, data, DragDropEffects.Copy);
                        _dragAction = null;
                    }
                }
            };

            return card;
        }
        #endregion

        #region Reglages & Dispositions 1..12
        private void LoadSettingsUI()
        {
            bool prev = _isReady;
            _isReady = false;
            SldRadius.Value = Cfg.RingRadius;
            SldBubbleSize.Value = Cfg.BubbleSize;
            TxtRadiusVal.Text = $"{Cfg.RingRadius:0} px";
            if (SldAppRadius != null) { SldAppRadius.Value = Cfg.RingRadius; TxtAppRadiusVal.Text = $"{Cfg.RingRadius:0} px"; }
            TxtBubbleSizeVal.Text = $"{Cfg.BubbleSize:0} px";
            Cfg.DeadZoneRadius = SldDeadZone.Value;
            TxtDeadZoneVal.Text = $"{Cfg.DeadZoneRadius:0} px";

            ChkAutoProfiles.IsChecked = Cfg.EnableAutoProfiles;
            ChkShowLabels.IsChecked = Cfg.ShowLabelsOnOverlay;
            ChkStartWithWindows.IsChecked = Cfg.StartWithWindows;
            ChkPauseFullscreen.IsChecked = Cfg.PauseInFullscreen;
            ChkWheelPagination.IsChecked = Cfg.EnableWheelPagination;
            SldDeadZone.Value = Math.Clamp(Cfg.DeadZoneRadius, 0, 80);
            TxtDeadZoneVal.Text = $"{SldDeadZone.Value:0} px";
            string tm = string.IsNullOrWhiteSpace(Cfg.TriggerMode) ? "HoldRelease" : Cfg.TriggerMode;
            foreach (ComboBoxItem ci in CmbTriggerMode.Items) { if ((string)ci.Tag == tm) { CmbTriggerMode.SelectedItem = ci; break; } }
            if (CmbTriggerMode.SelectedItem == null) CmbTriggerMode.SelectedIndex = 0;
            HighlightQuickBtn(BtnPage1, _editorCurrentPage == 0);
            HighlightQuickBtn(BtnPage2, _editorCurrentPage == 1);
            SyncLayoutControls();
            UpdateTriggerLabel();
            _isReady = prev;

            SyncLayoutControls();
        }

        private void SyncLayoutControls()
        {
            bool prev = _isReady;
            _isReady = false;

            int globalCount = Math.Clamp(Cfg.BubbleCount, 1, 12);
            Cfg.BubbleCount = globalCount;

            int editorCount = CurrentEditorCount;

            SldBubbleCount.Value = globalCount;
            TxtBubbleCountVal.Text = globalCount.ToString();
            TxtLayoutSummary.Text = "— " + LayoutHelper.GetLayoutSummary(globalCount, Cfg);

            TxtCountLabel.Text = IsEditingSubRing ? "Bulles (sous-anneau) :" : "Bulles :";
            TxtEditorCount.Text = editorCount.ToString();

            if (IsEditingSubRing)
            {
                bool inherits = CurrentSubRingItem.SubBubbleCount <= 0;
                BtnSubCountGlobal.Visibility = Visibility.Visible;
                BtnSubCountGlobal.Content = inherits ? $"Auto ({globalCount})" : "Utiliser global";
                HighlightQuickBtn(BtnSubCountGlobal, inherits);
            }
            else
            {
                BtnSubCountGlobal.Visibility = Visibility.Collapsed;
            }

            bool is2V = string.Equals(Cfg.Layout2Bubbles, "Vertical", StringComparison.OrdinalIgnoreCase);
            bool is3Down = string.Equals(Cfg.Layout3Bubbles, "Down", StringComparison.OrdinalIgnoreCase);
            bool is4Square = string.Equals(Cfg.Layout4Bubbles, "Square", StringComparison.OrdinalIgnoreCase);

            Rb2Horizontal.IsChecked = !is2V;
            Rb2Vertical.IsChecked = is2V;
            Rb3Up.IsChecked = !is3Down;
            Rb3Down.IsChecked = is3Down;
            Rb4Diamond.IsChecked = !is4Square;
            Rb4Square.IsChecked = is4Square;

            HighlightLayoutRow(RowLayout2, globalCount == 2);
            HighlightLayoutRow(RowLayout3, globalCount == 3);
            HighlightLayoutRow(RowLayout4, globalCount == 4);

            PanelQuick2.Visibility = editorCount == 2 ? Visibility.Visible : Visibility.Collapsed;
            PanelQuick3.Visibility = editorCount == 3 ? Visibility.Visible : Visibility.Collapsed;
            PanelQuick4.Visibility = editorCount == 4 ? Visibility.Visible : Visibility.Collapsed;

            HighlightQuickBtn(BtnQuick2H, !is2V);
            HighlightQuickBtn(BtnQuick2V, is2V);
            HighlightQuickBtn(BtnQuick3Up, !is3Down);
            HighlightQuickBtn(BtnQuick3Down, is3Down);
            HighlightQuickBtn(BtnQuick4Diamond, !is4Square);
            HighlightQuickBtn(BtnQuick4Square, is4Square);

            _isReady = prev;
        }

        private void HighlightLayoutRow(Border row, bool active)
        {
            if (row == null) return;
            if (IsLightUi)
            {
                row.Background = RadialOverlayWindow.ParseBrush(active ? "#CCFBF1" : "#F1F5F9");
                row.BorderBrush = RadialOverlayWindow.ParseBrush(active ? "#0F766E" : "#CBD5E1");
            }
            else
            {
                row.Background = RadialOverlayWindow.ParseBrush(active ? "#1B2A29" : "#313741");
                row.BorderBrush = RadialOverlayWindow.ParseBrush(active ? "#2BE4D6" : "#434B59");
            }
        }

        private static void HighlightQuickBtn(Button btn, bool active)
        {
            btn.Background = RadialOverlayWindow.ParseBrush(active ? "#1D3C3A" : "#343A45", "#343A45");
            btn.BorderBrush = RadialOverlayWindow.ParseBrush(active ? "#2BE4D6" : "#3D3D3D", "#3D3D3D");
            btn.Foreground = RadialOverlayWindow.ParseBrush(active ? "#2BE4D6" : "#EAEAEA", "#EAEAEA");
        }

        private void BtnCountMinus_Click(object sender, RoutedEventArgs e)
        {
            if (IsEditingSubRing)
            {
                int current = CurrentEditorCount;
                CurrentSubRingItem.SubBubbleCount = Math.Clamp(current - 1, 1, 12);
            }
            else
            {
                Cfg.BubbleCount = Math.Clamp(Cfg.BubbleCount - 1, 1, 12);
            }
            SyncLayoutControls();
            _configService.Save();
            RenderEditorRing();
            RenderAppearancePreview();
            RenderAppearancePreview();
        }

        private void BtnCountPlus_Click(object sender, RoutedEventArgs e)
        {
            if (IsEditingSubRing)
            {
                int current = CurrentEditorCount;
                CurrentSubRingItem.SubBubbleCount = Math.Clamp(current + 1, 1, 12);
            }
            else
            {
                Cfg.BubbleCount = Math.Clamp(Cfg.BubbleCount + 1, 1, 12);
            }
            SyncLayoutControls();
            _configService.Save();
            RenderEditorRing();
            RenderAppearancePreview();
            RenderAppearancePreview();
        }

        private void BtnSubCountGlobal_Click(object sender, RoutedEventArgs e)
        {
            if (!IsEditingSubRing) return;
            CurrentSubRingItem.SubBubbleCount = 0;
            SyncLayoutControls();
            _configService.Save();
            RenderEditorRing();
            RenderAppearancePreview();
            RenderAppearancePreview();
        }

        private void BtnQuickLayout_Click(object sender, RoutedEventArgs e)
        {
            string tag = (sender as Button)?.Tag as string ?? "";
            ApplyLayoutTag(tag);
        }

        private void LayoutRadio_Checked(object sender, RoutedEventArgs e)
        {
            if (!_isReady) return;
            string tag = (sender as RadioButton)?.Tag as string ?? "";
            ApplyLayoutTag(tag);
        }

        private void ApplyLayoutTag(string tag)
        {
            switch (tag)
            {
                case "2:Horizontal": Cfg.Layout2Bubbles = "Horizontal"; break;
                case "2:Vertical": Cfg.Layout2Bubbles = "Vertical"; break;
                case "3:Up": Cfg.Layout3Bubbles = "Up"; break;
                case "3:Down": Cfg.Layout3Bubbles = "Down"; break;
                case "4:Diamond": Cfg.Layout4Bubbles = "Diamond"; break;
                case "4:Square": Cfg.Layout4Bubbles = "Square"; break;
                default: return;
            }

            SyncLayoutControls();
            _configService.Save();
            RenderEditorRing();
            RenderAppearancePreview();
            RenderAppearancePreview();
        }

        private void UpdateTriggerLabel()
        {
            if (Cfg.TriggerType == "Mouse")
            {
                string label = Cfg.TriggerMouseButton switch
                {
                    "Middle" => "Bouton central (molette)",
                    "XButton1" => "Bouton latéral 1 (Précédent)",
                    "TiltLeft" => "Molette lat\u00e9rale gauche",
                    "TiltRight" => "Molette lat\u00e9rale droite",
                    "XButton2" => "Bouton latéral 2 (Suivant)",
                    _ => Cfg.TriggerMouseButton
                };
                TxtCurrentTrigger.Text = $"Souris : {label}";
            }
            else
            {
                var parts = new List<string>();
                if (Cfg.TriggerCtrl) parts.Add("Ctrl");
                if (Cfg.TriggerAlt) parts.Add("Alt");
                if (Cfg.TriggerShift) parts.Add("Shift");
                parts.Add(NativeMethods.GetKeyDisplayName(Cfg.TriggerKeyVk));
                TxtCurrentTrigger.Text = $"Clavier : {string.Join(" + ", parts)}";
            }
        }

        private void SettingsSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_isReady) return;
            Cfg.BubbleCount = Math.Clamp((int)SldBubbleCount.Value, 1, 12);
            Cfg.RingRadius = SldRadius.Value;
            Cfg.BubbleSize = SldBubbleSize.Value;
            TxtRadiusVal.Text = $"{Cfg.RingRadius:0} px";
            if (SldAppRadius != null) { SldAppRadius.Value = Cfg.RingRadius; TxtAppRadiusVal.Text = $"{Cfg.RingRadius:0} px"; }
            TxtBubbleSizeVal.Text = $"{Cfg.BubbleSize:0} px";
            Cfg.DeadZoneRadius = SldDeadZone.Value;
            TxtDeadZoneVal.Text = $"{Cfg.DeadZoneRadius:0} px";
            SyncLayoutControls();
            RenderEditorRing();
            RenderAppearancePreview();
            RenderAppearancePreview();
        }

        private void SettingsCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isReady) return;
            Cfg.EnableAutoProfiles = ChkAutoProfiles.IsChecked == true;
            Cfg.ShowLabelsOnOverlay = ChkShowLabels.IsChecked == true;
            Cfg.StartWithWindows = ChkStartWithWindows.IsChecked == true;
            Cfg.PauseInFullscreen = ChkPauseFullscreen.IsChecked == true;
            Cfg.EnableWheelPagination = ChkWheelPagination.IsChecked == true;
            StartupService.SetEnabled(Cfg.StartWithWindows);
        }

        private void BtnCaptureTrigger_Click(object sender, RoutedEventArgs e)
        {
            BtnCaptureTrigger.Content = "Appuyez sur une touche ou bouton (Échap : annuler)...";
            BtnCaptureTrigger.IsEnabled = false;

            _hooks.BeginCapture(res =>
            {
                BtnCaptureTrigger.Content = "Capturer une touche / bouton souris";
                BtnCaptureTrigger.IsEnabled = true;

                if (!res.Cancelled)
                {
                    Cfg.TriggerType = res.TriggerType;
                    if (res.TriggerType == "Mouse")
                        Cfg.TriggerMouseButton = res.MouseButton;
                    else
                    {
                        Cfg.TriggerKeyVk = res.KeyVk;
                        Cfg.TriggerCtrl = res.Ctrl;
                        Cfg.TriggerAlt = res.Alt;
                        Cfg.TriggerShift = res.Shift;
                    }
                    UpdateTriggerLabel();
                    _configService.Save();
                    _hooks.UpdateConfig(Cfg);
                }
            });
        }

        private void BtnPresetMiddle_Click(object sender, RoutedEventArgs e)
        {
            Cfg.TriggerType = "Mouse";
            Cfg.TriggerMouseButton = "Middle";
            UpdateTriggerLabel();
        }

        private void BtnPresetX1_Click(object sender, RoutedEventArgs e)
        {
            Cfg.TriggerType = "Mouse";
            Cfg.TriggerMouseButton = "XButton1";
            UpdateTriggerLabel();
        }

        private void BtnPresetX2_Click(object sender, RoutedEventArgs e)
        {
            Cfg.TriggerType = "Mouse";
            Cfg.TriggerMouseButton = "XButton2";
            UpdateTriggerLabel();
        }

        private void BtnPresetTiltLeft_Click(object sender, RoutedEventArgs e)
        {
            Cfg.TriggerType = "Mouse";
            Cfg.TriggerMouseButton = "TiltLeft";
            UpdateTriggerLabel();
        }

        private void BtnPresetTiltRight_Click(object sender, RoutedEventArgs e)
        {
            Cfg.TriggerType = "Mouse";
            Cfg.TriggerMouseButton = "TiltRight";
            UpdateTriggerLabel();
        }

        private void BtnPresetKey_Click(object sender, RoutedEventArgs e)
        {
            Cfg.TriggerType = "Key";
            Cfg.TriggerCtrl = true;
            Cfg.TriggerAlt = true;
            Cfg.TriggerShift = false;
            Cfg.TriggerKeyVk = 0x20;
            UpdateTriggerLabel();
        }
        #endregion

        #region Apparence & 5 Styles visuels
        private void LoadPreviewBackdrop(string style)
        {
            _previewBgStyle = style;
            _previewBackdrop = ThemeService.CreatePreviewBackdrop(460, 460, style);
            PreviewBgImage.Source = _previewBackdrop;
            HighlightQuickBtn(BtnBgWaves, style == "waves");
            HighlightQuickBtn(BtnBgDark, style == "dark");
            HighlightQuickBtn(BtnBgLight, style == "light");
        }

        private void BtnPreviewBg_Click(object sender, RoutedEventArgs e)
        {
            string style = (sender as Button)?.Tag as string ?? "waves";
            LoadPreviewBackdrop(style);
            RenderAppearancePreview();
        }

        private void BuildThemeCards()
        {
            ThemeCardsPanel.Children.Clear();
            _themeCardBorders.Clear();
            _themeCardTitles.Clear();
            _customCardPillHost = null;

            foreach (var theme in ThemeService.AvailableThemes)
            {
                var cardImgGrid = new Grid { Width = 124, Height = 86 };
                cardImgGrid.Children.Add(new Image
                {
                    Source = _cardWaveBackdrop,
                    Width = 124,
                    Height = 86,
                    Stretch = Stretch.Fill
                });

                var pillHost = new Grid
                {
                    Width = 86,
                    Height = 36,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (theme.Id == "custom")
                {
                    _customCardPillHost = pillHost;
                    RenderPillSample(pillHost, Cfg.Appearance, isCustomBadge: true);
                }
                else
                {
                    RenderPillSample(pillHost, ThemeService.CreatePreset(theme.Id), isCustomBadge: false);
                }

                cardImgGrid.Children.Add(pillHost);
                cardImgGrid.Clip = new RectangleGeometry(new Rect(0, 0, 124, 86), 14, 14);

                var frame = new Border
                {
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(2),
                    BorderThickness = new Thickness(2.5),
                    BorderBrush = Brushes.Transparent,
                    Background = RadialOverlayWindow.ParseBrush("#1A1A1A", "#1A1A1A"),
                    Child = cardImgGrid
                };

                var title = new TextBlock
                {
                    Text = theme.Name,
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 5, 0, 0)
                };

                var stack = new StackPanel
                {
                    Margin = new Thickness(0, 0, 12, 4),
                    Cursor = Cursors.Hand,
                    ToolTip = $"{theme.Name} — {theme.Subtitle}",
                    Children = { frame, title }
                };

                string tid = theme.Id;
                stack.MouseLeftButtonUp += (_, _) => SelectTheme(tid);

                _themeCardBorders[theme.Id] = frame;
                _themeCardTitles[theme.Id] = title;
                ThemeCardsPanel.Children.Add(stack);
            }

            RefreshThemeCardHighlights();
        }

        private void RenderPillSample(Grid pillHost, AppearanceConfig ap, bool isCustomBadge)
        {
            pillHost.Children.Clear();
            double pw = pillHost.Width;
            double ph = pillHost.Height;
            double cropX = (124.0 - pw) / 2.0;
            double cropY = (86.0 - ph) / 2.0;

            if (ap.IsGlassEnabled)
            {
                Color tint = ThemeService.ParseColor(ap.BubbleColor, Colors.White);
                var glassBmp = GlassEffectService.CreateGlassSurface(_cardWaveBackdrop, cropX, cropY, (int)pw, (int)ph, ap, tint, ap.GlassTintOpacity);
                pillHost.Children.Add(new Rectangle
                {
                    Width = pw,
                    Height = ph,
                    RadiusX = ph / 2.0,
                    RadiusY = ph / 2.0,
                    Fill = glassBmp != null ? new ImageBrush(glassBmp) : Brushes.Transparent
                });
                pillHost.Children.Add(new Border
                {
                    Width = pw,
                    Height = ph,
                    CornerRadius = new CornerRadius(ph / 2.0),
                    Background = GlassEffectService.CreateGlassSheenBrush(ap, false),
                    BorderBrush = GlassEffectService.CreateGlassRimBrush(ap),
                    BorderThickness = new Thickness(1.3)
                });
            }
            else
            {
                pillHost.Children.Add(new Border
                {
                    Width = pw,
                    Height = ph,
                    CornerRadius = new CornerRadius(ph / 2.0),
                    Background = RadialOverlayWindow.ParseBrush(ap.BubbleColor, "#EAEAEA"),
                    BorderBrush = RadialOverlayWindow.ParseBrush(ap.BubbleBorderColor, "#D0D0D0"),
                    BorderThickness = new Thickness(ap.ShowBorder ? Math.Clamp(ap.BorderThickness, 0.5, 2.5) : 0),
                    Opacity = Math.Clamp(ap.Opacity, 0.4, 1.0)
                });
            }

            if (isCustomBadge)
            {
                var col = ThemeService.ParseColor(ap.BubbleTextColor, Colors.White);
                pillHost.Children.Add(new TextBlock
                {
                    Text = "✎",
                    FontSize = 15,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(col),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 5, ShadowDepth = 0, Opacity = 0.55 }
                });
            }
        }

        private void SelectTheme(string themeId)
        {
            ThemeService.ApplyPreset(Cfg.Appearance, themeId);
            LoadAppearanceUI();
            RefreshThemeCardHighlights();
            if (_customCardPillHost != null)
                RenderPillSample(_customCardPillHost, Cfg.Appearance, isCustomBadge: true);
            RenderAppearancePreview();
        }

        private void MarkAsCustom()
        {
            if (!string.Equals(Cfg.Appearance.ThemeId, "custom", StringComparison.OrdinalIgnoreCase))
            {
                Cfg.Appearance.ThemeId = "custom";
                RefreshThemeCardHighlights();
            }
            if (_customCardPillHost != null)
                RenderPillSample(_customCardPillHost, Cfg.Appearance, isCustomBadge: true);
        }

        private void RefreshThemeCardHighlights()
        {
            string activeId = string.IsNullOrWhiteSpace(Cfg.Appearance.ThemeId) ? "custom" : Cfg.Appearance.ThemeId;
            Brush activeBorder = RadialOverlayWindow.ParseBrush("#3B82F6", "#3B82F6");
            Brush idleBorder = RadialOverlayWindow.ParseBrush("#2C2C2C", "#2C2C2C");
            Brush activeText = RadialOverlayWindow.ParseBrush(IsLightUi ? "#0369A1" : "#60A5FA");
            Brush idleText = RadialOverlayWindow.ParseBrush(IsLightUi ? "#18202B" : "#E5E5E5");

            foreach (var kv in _themeCardBorders)
            {
                bool active = string.Equals(kv.Key, activeId, StringComparison.OrdinalIgnoreCase);
                kv.Value.BorderBrush = active ? activeBorder : idleBorder;
                if (_themeCardTitles.TryGetValue(kv.Key, out var tb))
                    tb.Foreground = active ? activeText : idleText;
            }

            var desc = ThemeService.AvailableThemes.FirstOrDefault(t => string.Equals(t.Id, activeId, StringComparison.OrdinalIgnoreCase));
            TxtActiveThemeLabel.Text = desc != null ? $"Actif : {desc.Name}" : "Actif : Personnalisé";
        }

        private void LoadAppearanceUI()
        {
            bool prev = _isReady;
            _isReady = false;
            var ap = Cfg.Appearance;

            string gMode = string.IsNullOrWhiteSpace(ap.GlassMode) ? "none" : ap.GlassMode.ToLowerInvariant();
            foreach (ComboBoxItem ci in CmbGlassMode.Items)
            {
                if ((string)ci.Tag == gMode)
                {
                    CmbGlassMode.SelectedItem = ci;
                    break;
                }
            }
            if (CmbGlassMode.SelectedItem == null) CmbGlassMode.SelectedIndex = 0;

            SldGlassBlur.Value = Math.Clamp(ap.GlassBlurRadius, 0, 30);
            SldGlassRefract.Value = Math.Clamp(ap.GlassRefractionStrength * 100.0, 0, 100);
            SldGlassTint.Value = Math.Clamp(ap.GlassTintOpacity * 100.0, 0, 85);
            SldGlassChroma.Value = Math.Clamp(ap.GlassChromaticAberration, 0, 4.0);
            UpdateGlassSlidersState(gMode);

            TxtColBubble.Text = ap.BubbleColor;
            TxtColHover.Text = ap.BubbleHoverColor;
            TxtColBorder.Text = ap.BubbleBorderColor;
            TxtColGlassHighlight.Text = ap.GlassHighlightColor;
            TxtColIcon.Text = ap.BubbleTextColor;
            TxtColCenter.Text = ap.CenterColor;
            TxtColLabelBg.Text = ap.LabelBgColor;

            SldOpacity.Value = Math.Clamp(ap.Opacity, 0.35, 1.0);
            SldIconSize.Value = Math.Clamp(ap.IconFontSize, 14, 40);
            ChkShowBorder.IsChecked = ap.ShowBorder;
            if (ChkUse3DStyle != null) ChkUse3DStyle.IsChecked = ap.Use3DStyle;
            SldBorderThick.Value = Math.Clamp(ap.BorderThickness, 0.5, 5.0);

            TxtOpacityVal.Text = $"{SldOpacity.Value * 100:0} %";
            TxtIconSizeVal.Text = $"{SldIconSize.Value:0} px";
            TxtBorderThickVal.Text = $"{SldBorderThick.Value:0.0} px";
            SldAppRadius.Value = Math.Clamp(Cfg.RingRadius, 70, 220);
            TxtAppRadiusVal.Text = $"{SldAppRadius.Value:0} px";

            _isReady = prev;
        }

        private void UpdateGlassSlidersState(string glassMode)
        {
            bool active = glassMode == "soft" || glassMode == "frosted";
            PanelGlassSliders.IsEnabled = active;
            PanelGlassSliders.Opacity = active ? 1.0 : 0.45;
            TxtGlassBlurVal.Text = $"{SldGlassBlur.Value:0} px";
            TxtGlassRefractVal.Text = $"{SldGlassRefract.Value:0} %";
            TxtGlassTintVal.Text = $"{SldGlassTint.Value:0} %";
            TxtGlassChromaVal.Text = $"{SldGlassChroma.Value:0.0}";
        }

        private void CmbGlassMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isReady) return;
            string mode = (CmbGlassMode.SelectedItem as ComboBoxItem)?.Tag as string ?? "none";
            Cfg.Appearance.GlassMode = mode;

            // Valeurs de depart utiles lors d'un changement de mode manuel
            if (mode == "soft" && Cfg.Appearance.GlassRefractionStrength < 0.05)
            {
                Cfg.Appearance.GlassRefractionStrength = 0.62;
                Cfg.Appearance.GlassBlurRadius = 1;
                Cfg.Appearance.GlassTintOpacity = 0.14;
                Cfg.Appearance.GlassChromaticAberration = 1.6;
                LoadAppearanceUI();
            }
            else if (mode == "frosted" && Cfg.Appearance.GlassBlurRadius < 4)
            {
                Cfg.Appearance.GlassBlurRadius = 18;
                Cfg.Appearance.GlassRefractionStrength = 0;
                Cfg.Appearance.GlassTintOpacity = 0.34;
                Cfg.Appearance.GlassChromaticAberration = 0;
                LoadAppearanceUI();
            }

            UpdateGlassSlidersState(mode);
            MarkAsCustom();
            RenderAppearancePreview();
        }

        private void GlassSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_isReady) return;
            var ap = Cfg.Appearance;
            ap.GlassBlurRadius = SldGlassBlur.Value;
            ap.GlassRefractionStrength = SldGlassRefract.Value / 100.0;
            ap.GlassTintOpacity = SldGlassTint.Value / 100.0;
            ap.GlassChromaticAberration = SldGlassChroma.Value;
            UpdateGlassSlidersState(ap.GlassMode);
            MarkAsCustom();
            RenderAppearancePreview();
        }

        private void AppearanceColor_Changed(object sender, TextChangedEventArgs e)
        {
            if (!_isReady) return;
            var ap = Cfg.Appearance;
            ap.BubbleColor = TxtColBubble.Text.Trim();
            ap.BubbleHoverColor = TxtColHover.Text.Trim();
            ap.BubbleBorderColor = TxtColBorder.Text.Trim();
            ap.GlassHighlightColor = TxtColGlassHighlight.Text.Trim();
            ap.BubbleTextColor = TxtColIcon.Text.Trim();
            ap.CenterColor = TxtColCenter.Text.Trim();
            ap.LabelBgColor = TxtColLabelBg.Text.Trim();
            MarkAsCustom();
            RenderAppearancePreview();
        }

        private void AppearanceSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_isReady) return;
            var ap = Cfg.Appearance;
            ap.Opacity = SldOpacity.Value;
            ap.IconFontSize = SldIconSize.Value;
            ap.BorderThickness = SldBorderThick.Value;
            TxtOpacityVal.Text = $"{ap.Opacity * 100:0} %";
            TxtIconSizeVal.Text = $"{ap.IconFontSize:0} px";
            TxtBorderThickVal.Text = $"{ap.BorderThickness:0.0} px";
            if (sender == SldAppRadius)
            {
                Cfg.RingRadius = SldAppRadius.Value;
                TxtAppRadiusVal.Text = $"{Cfg.RingRadius:0} px";
                SldRadius.Value = Cfg.RingRadius;
                TxtRadiusVal.Text = $"{Cfg.RingRadius:0} px";
            if (SldAppRadius != null) { SldAppRadius.Value = Cfg.RingRadius; TxtAppRadiusVal.Text = $"{Cfg.RingRadius:0} px"; }
                RenderEditorRing();
                RenderAppearancePreview();
                return;
            }
            MarkAsCustom();
            RenderAppearancePreview();
        }

        private void AppearanceCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isReady) return;
            Cfg.Appearance.ShowBorder = ChkShowBorder.IsChecked == true;
            MarkAsCustom();
            RenderAppearancePreview();
        }

        private void BtnPickColor_Click(object sender, RoutedEventArgs e)
        {
            string prop = (sender as Button)?.Tag as string ?? "";
            using var dlg = new WinForms.ColorDialog { FullOpen = true };
            if (dlg.ShowDialog() != WinForms.DialogResult.OK) return;
            string hex = $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";

            switch (prop)
            {
                case "BubbleColor": TxtColBubble.Text = hex; break;
                case "BubbleHoverColor": TxtColHover.Text = hex; break;
                case "BubbleBorderColor": TxtColBorder.Text = hex; break;
                case "GlassHighlightColor": TxtColGlassHighlight.Text = hex; break;
                case "BubbleTextColor": TxtColIcon.Text = hex; break;
                case "CenterColor": TxtColCenter.Text = hex; break;
                case "LabelBgColor": TxtColLabelBg.Text = hex; break;
            }
        }

        private void RenderAppearancePreview()
        {
            AppearancePreviewCanvas.Children.Clear();
            var ap = Cfg.Appearance;
            bool isGlass = ap.IsGlassEnabled && _previewBackdrop != null;
            int count = CurrentEditorCount;
            double cx = AppearancePreviewCanvas.Width / 2.0;
            double cy = AppearancePreviewCanvas.Height / 2.0;
            double radius = Math.Min(Cfg.RingRadius, 145);
            double bSize = Math.Min(Cfg.BubbleSize, 74);
            double cSize = Cfg.CenterButtonSize;

            Color bubbleTint = ThemeService.ParseColor(ap.BubbleColor, Color.FromRgb(234, 234, 234));
            Color centerTint = ThemeService.ParseColor(ap.CenterColor, Color.FromRgb(140, 29, 40));
            Color iconCol = ThemeService.ParseColor(ap.BubbleTextColor, Color.FromRgb(24, 24, 24));
            Color centerIconCol = ThemeService.ParseColor(ap.CenterIconColor, Colors.White);

            Brush bubbleBg = RadialOverlayWindow.ParseBrush(IsLightUi ? "#FFFFFF" : "#2E343E");
            Brush borderBrush = isGlass ? GlassEffectService.CreateGlassRimBrush(ap) : RadialOverlayWindow.ParseBrush(ap.BubbleBorderColor, "#D0D0D0");
            Brush textBrush = new SolidColorBrush(iconCol);
            Brush centerBrush = RadialOverlayWindow.ParseBrush(ap.CenterColor, "#8C1D28");
            Brush accentCyan = RadialOverlayWindow.ParseBrush("#2BE4D6", "#2BE4D6");

            var shadow = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = isGlass ? 16 : 12,
                ShadowDepth = isGlass ? 3 : 2,
                Opacity = isGlass ? 0.34 : 0.42
            };

            // Bouton central
            var centerHost = new Grid
            {
                Width = cSize,
                Height = cSize,
                Opacity = ap.Opacity,
                Effect = shadow
            };
            double cLeft = cx - cSize / 2.0;
            double cTop = cy - cSize / 2.0;

            var cTxt = new TextBlock
            {
                Text = IsEditingSubRing ? "←" : "×",
                Foreground = new SolidColorBrush(centerIconCol),
                FontSize = cSize * 0.45,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (isGlass)
            {
                double luma = 0.299 * centerIconCol.R + 0.587 * centerIconCol.G + 0.114 * centerIconCol.B;
                cTxt.Effect = new DropShadowEffect { Color = luma > 140 ? Colors.Black : Colors.White, BlurRadius = 6, ShadowDepth = 0, Opacity = 0.65 };

                var cBmp = GlassEffectService.CreateGlassSurface(_previewBackdrop, cLeft, cTop, (int)Math.Round(cSize), (int)Math.Round(cSize), ap, centerTint, Math.Max(0.45, ap.GlassTintOpacity + 0.32));
                centerHost.Children.Add(new Ellipse { Width = cSize, Height = cSize, Fill = cBmp != null ? new ImageBrush(cBmp) : centerBrush });
                centerHost.Children.Add(new Border
                {
                    Width = cSize,
                    Height = cSize,
                    CornerRadius = new CornerRadius(cSize / 2.0),
                    Background = GlassEffectService.CreateGlassSheenBrush(ap, false),
                    BorderBrush = GlassEffectService.CreateGlassRimBrush(ap),
                    BorderThickness = new Thickness(Math.Max(1.0, ap.BorderThickness)),
                    Child = cTxt
                });
            }
            else
            {
                centerHost.Children.Add(new Border
                {
                    Width = cSize,
                    Height = cSize,
                    CornerRadius = new CornerRadius(cSize / 2.0),
                    Background = centerBrush,
                    Child = cTxt
                });
            }
            Canvas.SetLeft(centerHost, cLeft);
            Canvas.SetTop(centerHost, cTop);
            AppearancePreviewCanvas.Children.Add(centerHost);

            var slots = CurrentEditorSlots;
            for (int i = 0; i < count; i++)
            {
                var slot = i < slots.Count ? slots[i] : ActionItem.CreateEmpty();
                double angle = LayoutHelper.GetAngleRadians(i, count, Cfg);
                double bLeft = cx + radius * Math.Cos(angle) - bSize / 2.0;
                double bTop = cy + radius * Math.Sin(angle) - bSize / 2.0;

                var host = new Grid
                {
                    Width = bSize,
                    Height = bSize,
                    Opacity = slot.IsEmpty ? ap.Opacity * 0.55 : ap.Opacity,
                    Effect = shadow
                };

                var iconEl = _iconService.CreateIconElement(slot, bSize, ap.IconFontSize, textBrush, emptyAsPlus: false);
                if (isGlass && iconEl is TextBlock iconTb)
                {
                    double luma = 0.299 * iconCol.R + 0.587 * iconCol.G + 0.114 * iconCol.B;
                    iconTb.Effect = new DropShadowEffect { Color = luma > 140 ? Colors.Black : Colors.White, BlurRadius = 6, ShadowDepth = 0, Opacity = 0.72 };
                }

                if (isGlass)
                {
                    var gBmp = GlassEffectService.CreateGlassSurface(_previewBackdrop, bLeft, bTop, (int)Math.Round(bSize), (int)Math.Round(bSize), ap, bubbleTint, ap.GlassTintOpacity);
                    host.Children.Add(new Ellipse
                    {
                        Width = bSize,
                        Height = bSize,
                        Fill = gBmp != null ? new ImageBrush(gBmp) : bubbleBg
                    });
                    host.Children.Add(new Border
                    {
                        Width = bSize,
                        Height = bSize,
                        CornerRadius = new CornerRadius(bSize / 2.0),
                        Background = GlassEffectService.CreateGlassSheenBrush(ap, false),
                        BorderBrush = borderBrush,
                        BorderThickness = new Thickness(ap.ShowBorder ? Math.Max(0.8, ap.BorderThickness) : 1.2),
                        Child = iconEl
                    });
                }
                else
                {
                    host.Children.Add(new Border
                    {
                        Width = bSize,
                        Height = bSize,
                        CornerRadius = new CornerRadius(bSize / 2.0),
                        Background = bubbleBg,
                        BorderBrush = borderBrush,
                        BorderThickness = ap.ShowBorder ? new Thickness(ap.BorderThickness) : new Thickness(0),
                        Child = iconEl
                    });
                }

                if (slot.IsSubRing)
                {
                    double badgeSz = Math.Max(18, bSize * 0.28);
                    host.Children.Add(new Border
                    {
                        Width = badgeSz,
                        Height = badgeSz,
                        CornerRadius = new CornerRadius(badgeSz / 2.0),
                        Background = RadialOverlayWindow.ParseBrush("#181818", "#181818"),
                        BorderBrush = accentCyan,
                        BorderThickness = new Thickness(1.5),
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(0, 0, -2, -2),
                        Child = new TextBlock
                        {
                            Text = "▸",
                            Foreground = accentCyan,
                            FontSize = badgeSz * 0.56,
                            FontWeight = FontWeights.Bold,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    });
                }

                Canvas.SetLeft(host, bLeft);
                Canvas.SetTop(host, bTop);
                AppearancePreviewCanvas.Children.Add(host);
            }
        }
        #endregion

        #region Plugins
        private void BuildPluginsList()
        {
            PluginsListPanel.Children.Clear();
            foreach (var plugin in _pluginService.Plugins)
            {
                var cb = new CheckBox
                {
                    IsChecked = plugin.Enabled,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 12, 0)
                };
                cb.Checked += (_, _) => TogglePlugin(plugin, true);
                cb.Unchecked += (_, _) => TogglePlugin(plugin, false);

                var btnEditActions = new Button
                {
                    Content = "\u00c9diter les actions",
                    Style = (Style)FindResource("DarkBtn"),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                btnEditActions.Click += (_, _) =>
                {
                    var dlg = new PluginEditorDialog(plugin, _iconService) { Owner = this };
                    if (dlg.ShowDialog() == true)
                    {
                        _pluginService.SavePlugin(plugin);
                        _pluginService.LoadAll();
                        BuildCatalogSidebar();
                        BuildPluginsList();
                    }
                };
                

                var btnOpen = new Button
                {
                    Content = "Ouvrir l'anneau dans l'éditeur",
                    Style = (Style)FindResource("DarkBtn"),
                    VerticalAlignment = VerticalAlignment.Center
                };
                btnOpen.Click += (_, _) =>
                {
                    var p = Cfg.Profiles.FirstOrDefault(x => x.Id == "plugin:" + plugin.Id);
                    if (p != null)
                    {
                        _selectedProfile = p;
                        _editorSubPath.Clear();
                        CmbProfile.SelectedItem = p;
                        SwitchTab("editor");
                    }
                };

                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel();
                info.Children.Add(new TextBlock
                {
                    Text = $"{plugin.Name}  (v{plugin.Version}) — {plugin.Actions.Count} actions",
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 14,
                    Foreground = RadialOverlayWindow.ParseBrush(IsLightUi ? "#18202B" : "#EEF1F6")
                });
                info.Children.Add(new TextBlock
                {
                    Text = $"{plugin.Description}   |   Processus : {string.Join(", ", plugin.ProcessNames)}",
                    FontSize = 11.5,
                    Foreground = RadialOverlayWindow.ParseBrush(IsLightUi ? "#475569" : "#BAC3D0"),
                    Margin = new Thickness(0, 3, 0, 0)
                });

                Grid.SetColumn(cb, 0);
                Grid.SetColumn(info, 1);
                                row.Children.Add(cb);
                row.Children.Add(info);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                                                var btnDupPlugin = new Button
                {
                    Content = "Dupliquer",
                    Style = (Style)FindResource("DarkBtn"),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                btnDupPlugin.Click += (_, _) =>
                {
                    try
                    {
                        string json = System.Text.Json.JsonSerializer.Serialize(plugin);
                        var clone = System.Text.Json.JsonSerializer.Deserialize<PluginDefinition>(json);
                        if (clone == null) return;
                        clone.Id = Guid.NewGuid().ToString("N");
                        clone.Name = plugin.Name + " (copie)";
                                                _pluginService.SavePlugin(clone);
                        _pluginService.LoadAll();
                        BuildCatalogSidebar();
                        BuildPluginsList();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Erreur lors de la duplication : " + ex.Message, "ActionRing", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                };

                var btnDelPlugin = new Button
                {
                    Content = "Supprimer",
                    Style = (Style)FindResource("DarkBtn"),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                btnDelPlugin.Click += (_, _) =>
                {
                    if (MessageBox.Show($"Supprimer le plugin \u00ab {plugin.Name} \u00bb et son fichier JSON ?", "Confirmation", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                        return;

                    try
                    {
                        string expectedPath = System.IO.Path.Combine(_pluginService.PluginsDirectory, plugin.Id + ".json");
                        if (System.IO.File.Exists(expectedPath))
                            System.IO.File.Delete(expectedPath);

                        var linkedProf = Cfg.Profiles.FirstOrDefault(p => string.Equals(p.Id, "plugin_" + plugin.Id, StringComparison.OrdinalIgnoreCase) || string.Equals(p.Name, plugin.Name, StringComparison.OrdinalIgnoreCase));
                        if (linkedProf != null && !string.Equals(linkedProf.Id, "global", StringComparison.OrdinalIgnoreCase))
                        {
                            Cfg.Profiles.Remove(linkedProf);
                            if (_selectedProfile == linkedProf)
                                _selectedProfile = Cfg.Profiles.FirstOrDefault();
                            _configService.Save();
                            LoadProfileCombo();
                        }

                        _pluginService.LoadAll();
                        BuildCatalogSidebar();
                        BuildPluginsList();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Erreur lors de la suppression : " + ex.Message, "ActionRing", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                };

                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(btnEditActions, 2);
                Grid.SetColumn(btnDupPlugin, 3);
                Grid.SetColumn(btnDelPlugin, 4);
                Grid.SetColumn(btnOpen, 5);
                row.Children.Add(btnEditActions);
                row.Children.Add(btnDupPlugin);
                row.Children.Add(btnDelPlugin);
                row.Children.Add(btnOpen);

                PluginsListPanel.Children.Add(new Border
                {
                    Background = RadialOverlayWindow.ParseBrush(IsLightUi ? "#FFFFFF" : "#2B3038"),
                    BorderBrush = RadialOverlayWindow.ParseBrush(IsLightUi ? "#CBD5E1" : "#3A414D"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(16, 12, 16, 12),
                    Margin = new Thickness(0, 0, 0, 10),
                    Child = row
                });
            }
        }

        private void TogglePlugin(PluginDefinition plugin, bool enabled)
        {
            plugin.Enabled = enabled;
            _pluginService.SavePlugin(plugin);
            var prof = Cfg.Profiles.FirstOrDefault(p => p.Id == "plugin:" + plugin.Id);
            if (prof != null) prof.Enabled = enabled;
            _configService.Save();
            BuildCatalogSidebar();
        }

        private void BtnOpenPluginsDir_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", _pluginService.PluginsDirectory) { UseShellExecute = true });
        }

        private void BtnReloadPlugins_Click(object sender, RoutedEventArgs e)
        {
            var plugins = _pluginService.LoadAll();
            _configService.SyncPluginProfiles(plugins);
            LoadProfileCombo();
            BuildCatalogSidebar();
            BuildPluginsList();
            MessageBox.Show($"{plugins.Count} plugin(s) rechargé(s).", "ActionRing", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnCreatePlugin_Click(object sender, RoutedEventArgs e)
        {
            string name = TxtNewPluginName.Text.Trim();
            string procsRaw = TxtNewPluginProcs.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Veuillez saisir un nom pour le plugin.", "ActionRing", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string id = new string(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            if (string.IsNullOrWhiteSpace(id)) id = "plugin_" + Guid.NewGuid().ToString("N").Substring(0, 6);

            var procs = procsRaw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToList();

            var plugin = new PluginDefinition
            {
                Id = id,
                Name = name,
                Version = "1.0",
                Description = $"Plugin personnalisé pour {name}",
                Author = Environment.UserName,
                ProcessNames = procs,
                Enabled = true,
                Actions = new List<ActionItem>
                {
                    new ActionItem { Label = "Enregistrer", Icon = "💾", ActionType = "hotkey", Value = "CTRL+S" },
                    new ActionItem { Label = "Annuler", Icon = "↶", ActionType = "hotkey", Value = "CTRL+Z" },
                    new ActionItem { Label = "Copier", Icon = "📋", ActionType = "hotkey", Value = "CTRL+C" },
                    new ActionItem { Label = "Couper", Icon = "\u2702", ActionType = "hotkey", Value = "CTRL+X" },
                    new ActionItem { Label = "Coller", Icon = "📄", ActionType = "hotkey", Value = "CTRL+V" }
                }
            };

            _pluginService.SavePlugin(plugin);
            TxtNewPluginName.Clear();
            TxtNewPluginProcs.Clear();

            var all = _pluginService.LoadAll();
            _configService.SyncPluginProfiles(all);
            LoadProfileCombo();
            BuildCatalogSidebar();
            BuildPluginsList();

            var createdProf = Cfg.Profiles.FirstOrDefault(p => p.Id == "plugin:" + id);
            if (createdProf != null)
            {
                _selectedProfile = createdProf;
                _editorSubPath.Clear();
                CmbProfile.SelectedItem = createdProf;
                SwitchTab("editor");
            }
        }
        #endregion

        private void BtnSaveAll_Click(object sender, RoutedEventArgs e)
        {
            _configService.Save();
            _hooks.UpdateConfig(Cfg);
            _onConfigSaved?.Invoke();
            MessageBox.Show("Configuration enregistrée.", "ActionRing", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnExportZip_Click(object sender, RoutedEventArgs e)
        {
            using var sfd = new WinForms.SaveFileDialog
            {
                Title = "Exporter la configuration ActionRing",
                Filter = "Archive ZIP (*.zip)|*.zip",
                FileName = "ActionRing_Backup.zip"
            };
            if (sfd.ShowDialog() != WinForms.DialogResult.OK) return;

            try
            {
                BackupService.ExportToZip(sfd.FileName, _configService, _pluginService, _iconService);
                MessageBox.Show("Sauvegarde export\u00e9e avec succ\u00e8s.", "ActionRing", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "ActionRing", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnImportZip_Click(object sender, RoutedEventArgs e)
        {
            using var ofd = new WinForms.OpenFileDialog
            {
                Title = "Importer une configuration ActionRing",
                Filter = "Archive ZIP (*.zip)|*.zip"
            };
            if (ofd.ShowDialog() != WinForms.DialogResult.OK) return;

            try
            {
                BackupService.ImportFromZip(ofd.FileName, _configService, _pluginService, _iconService);
                _hooks.UpdateConfig(Cfg);
                LoadProfileCombo();
                BuildCatalogSidebar();
                LoadSettingsUI();
                LoadAppearanceUI();
                BuildPluginsList();
                RenderEditorRing();
            RenderAppearancePreview();
                RenderAppearancePreview();
                MessageBox.Show("Configuration import\u00e9e et recharg\u00e9e.", "ActionRing", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "ActionRing", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        

                private void CmbRunningProcesses_DropDownOpened(object sender, EventArgs e)
        {
            if (CmbRunningProcesses == null) return;
            CmbRunningProcesses.Items.Clear();

            var procs = System.Diagnostics.Process.GetProcesses()
                .Where(p => p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrWhiteSpace(p.ProcessName))
                .Select(p => p.ProcessName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var name in procs)
            {
                CmbRunningProcesses.Items.Add(new ComboBoxItem { Content = name, Tag = name });
            }

            CmbRunningProcesses.Items.Add(new Separator());
            CmbRunningProcesses.Items.Add(new ComboBoxItem { Content = "Autre...", Tag = "__BROWSE__" });
        }

        private void CmbRunningProcesses_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbRunningProcesses?.SelectedItem is not ComboBoxItem item) return;
            string tag = item.Tag as string;
            if (string.IsNullOrEmpty(tag)) return;

            string chosenProc = null;
            if (tag == "__BROWSE__")
            {
                using var ofd = new WinForms.OpenFileDialog
                {
                    Title = "Choisir une application (.exe)",
                    Filter = "Applications (*.exe)|*.exe|Tous les fichiers (*.*)|*.*"
                };
                if (ofd.ShowDialog() == WinForms.DialogResult.OK)
                    chosenProc = System.IO.Path.GetFileNameWithoutExtension(ofd.FileName);
            }
            else
            {
                chosenProc = tag;
            }

            if (!string.IsNullOrWhiteSpace(chosenProc) && TxtNewPluginProcs != null)
            {
                string current = TxtNewPluginProcs.Text.Trim();
                if (string.IsNullOrEmpty(current))
                    TxtNewPluginProcs.Text = chosenProc;
                else if (!current.Split(',').Select(s => s.Trim()).Contains(chosenProc, StringComparer.OrdinalIgnoreCase))
                    TxtNewPluginProcs.Text = current + ", " + chosenProc;
            }

            CmbRunningProcesses.SelectedIndex = -1;
        }

                private int _selectedSlotIndex = -1;
        private ActionItem _copiedSlotItem = null;

        private void BtnDuplicateProfile_Click(object sender, RoutedEventArgs e)
        {
            var src = _selectedProfile ?? CmbProfile?.SelectedItem as RingProfile ?? Cfg.Profiles?.FirstOrDefault();
            if (src == null) return;

            string json = System.Text.Json.JsonSerializer.Serialize(src);
            var clone = System.Text.Json.JsonSerializer.Deserialize<RingProfile>(json);
            clone.Id = Guid.NewGuid().ToString("N");
            clone.Name = src.Name + " (copie)";

            Cfg.Profiles.Add(clone);
            _selectedProfile = clone;
            _configService.Save();
            LoadProfileCombo();
            CmbProfile.SelectedItem = clone;
            RenderEditorRing();
        }

        private void BtnDeleteProfile_Click(object sender, RoutedEventArgs e)
        {
            var src = _selectedProfile ?? CmbProfile?.SelectedItem as RingProfile;
            if (src == null) return;

            if (Cfg.Profiles.Count <= 1 || string.Equals(src.Id, "global", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Le profil Global (d\u00e9faut) ne peut pas \u00eatre supprim\u00e9.\nCr\u00e9ez ou s\u00e9lectionnez un autre profil pour le supprimer.", "ActionRing", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (MessageBox.Show($"Supprimer le profil \u00ab {src.Name} \u00bb ?", "Confirmation", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            Cfg.Profiles.Remove(src);
            _selectedProfile = Cfg.Profiles.FirstOrDefault();
            _configService.Save();
            LoadProfileCombo();
            CmbProfile.SelectedItem = _selectedProfile;
            RenderEditorRing();
        }

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (System.Windows.Input.Keyboard.FocusedElement is TextBox || System.Windows.Input.Keyboard.FocusedElement is PasswordBox) return;
            if (_selectedSlotIndex < 0) return;

            var slots = CurrentEditorSlots;
            if (slots == null || _selectedSlotIndex >= slots.Count) return;

            if (e.Key == System.Windows.Input.Key.C && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
            {
                string json = System.Text.Json.JsonSerializer.Serialize(slots[_selectedSlotIndex]);
                _copiedSlotItem = System.Text.Json.JsonSerializer.Deserialize<ActionItem>(json);
                e.Handled = true;
            }
            else if (e.Key == System.Windows.Input.Key.V && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0 && _copiedSlotItem != null)
            {
                string json = System.Text.Json.JsonSerializer.Serialize(_copiedSlotItem);
                slots[_selectedSlotIndex] = System.Text.Json.JsonSerializer.Deserialize<ActionItem>(json);
                _configService.Save();
                RenderEditorRing();
                e.Handled = true;
            }
            else if (e.Key == System.Windows.Input.Key.Delete)
            {
                slots[_selectedSlotIndex] = ActionItem.CreateEmpty();
                _configService.Save();
                RenderEditorRing();
                e.Handled = true;
            }
        }

        private void BtnTestRing_Click(object sender, RoutedEventArgs e)
        {
            _configService.Save();
            var activeProf = _selectedProfile ?? Cfg.Profiles?.FirstOrDefault() ?? new RingProfile { Name = "Global (d\u00e9faut)" };
            var testOverlay = new RadialOverlayWindow(
                _configService.Config,
                activeProf,
                IntPtr.Zero,
                activeProf.ProcessNames?.FirstOrDefault() ?? "",
                _executor,
                _iconService,
                null);
            testOverlay.Show();
        }
    
        private async void BtnCheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            if (BtnCheckUpdates != null)
            {
                BtnCheckUpdates.IsEnabled = false;
                BtnCheckUpdates.Content = "\u2026";
            }

            try
            {
                var updater = new ActionRing.Services.UpdateService();
                var result = await updater.CheckForUpdatesAsync();

                if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
                {
                    MessageBox.Show(
                        this,
                        $"Impossible de v\u00E9rifier les mises \u00E0 jour.\n\nD\u00E9tail : {result.ErrorMessage}",
                        "Mise \u00E0 jour ActionRing",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                if (result.IsUpdateAvailable)
                {
                    var answer = MessageBox.Show(
                        this,
                        $"Une nouvelle version d'ActionRing est disponible !\n\n" +
                        $"Version actuelle : v{result.CurrentVersion}\n" +
                        $"Derni\u00E8re version : v{result.LatestVersion}\n\n" +
                        $"Voulez-vous ouvrir la page de t\u00E9l\u00E9chargement ?",
                        "Mise \u00E0 jour disponible",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);

                    if (answer == MessageBoxResult.Yes)
                    {
                        string targetUrl = !string.IsNullOrWhiteSpace(result.AssetDownloadUrl)
                            ? result.AssetDownloadUrl
                            : result.ReleaseUrl;
                        ActionRing.Services.UpdateService.OpenUrl(targetUrl);
                    }
                }
                else
                {
                    MessageBox.Show(
                        this,
                        $"ActionRing est d\u00E9j\u00E0 \u00E0 jour (v{result.CurrentVersion}).",
                        "Mise \u00E0 jour ActionRing",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            finally
            {
                if (BtnCheckUpdates != null)
                {
                    BtnCheckUpdates.Content = "\u27F3 M\u00E0J";
                    BtnCheckUpdates.IsEnabled = true;
                }
            }
        }

        private void BtnClearActionSearch_Click(object sender, RoutedEventArgs e)
        {
            if (TxtActionSearch != null)
            {
                TxtActionSearch.Text = string.Empty;
                TxtActionSearch.Focus();
            }
        }

        private void TxtActionSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (TxtActionSearch == null) return;
            string query = (TxtActionSearch.Text ?? string.Empty).Trim();
            ApplyActionFilter(this, query);
        }

        private static void ApplyActionFilter(DependencyObject root, string query)
        {
            bool hasQuery = !string.IsNullOrEmpty(query);
            int childCount = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);

            for (int i = 0; i < childCount; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);

                if (child is Expander exp)
                {
                    string headerText = ExtractLogicalText(exp.Header);
                    bool headerMatches = hasQuery && headerText.Contains(query, StringComparison.OrdinalIgnoreCase);

                    if (exp.Content is DependencyObject expContent)
                    {
                        int visibleItems = FilterButtonsInContainer(expContent, query, headerMatches);
                        if (!hasQuery)
                        {
                            exp.Visibility = Visibility.Visible;
                        }
                        else if (visibleItems > 0 || headerMatches)
                        {
                            exp.Visibility = Visibility.Visible;
                            exp.IsExpanded = true;
                        }
                        else
                        {
                            exp.Visibility = Visibility.Collapsed;
                        }
                    }
                    continue;
                }

                ApplyActionFilter(child, query);
            }
        }

        private static int FilterButtonsInContainer(DependencyObject container, string query, bool forceShowAll)
        {
            bool hasQuery = !string.IsNullOrEmpty(query);
            int visibleCount = 0;

            if (container is Panel panel)
            {
                foreach (UIElement child in panel.Children)
                {
                    if (child is Panel || child is ScrollViewer || child is ItemsControl)
                    {
                        visibleCount += FilterButtonsInContainer(child, query, forceShowAll);
                        continue;
                    }

                    string text = ExtractLogicalText(child);
                    bool match = !hasQuery || forceShowAll || text.Contains(query, StringComparison.OrdinalIgnoreCase);
                    child.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                    if (match) visibleCount++;
                }
                return visibleCount;
            }

            if (container is ItemsControl ic)
            {
                foreach (var item in ic.Items)
                {
                    if (item is UIElement ui)
                    {
                        string text = ExtractLogicalText(ui);
                        bool match = !hasQuery || forceShowAll || text.Contains(query, StringComparison.OrdinalIgnoreCase);
                        ui.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                        if (match) visibleCount++;
                    }
                    else
                    {
                        string text = item?.ToString() ?? string.Empty;
                        if (!hasQuery || forceShowAll || text.Contains(query, StringComparison.OrdinalIgnoreCase))
                            visibleCount++;
                    }
                }
                return visibleCount;
            }

            int childCount = System.Windows.Media.VisualTreeHelper.GetChildrenCount(container);
            for (int i = 0; i < childCount; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(container, i);
                if (child is UIElement ui)
                {
                    string text = ExtractLogicalText(ui);
                    bool match = !hasQuery || forceShowAll || text.Contains(query, StringComparison.OrdinalIgnoreCase);
                    ui.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                    if (match) visibleCount++;
                }
            }
            return visibleCount;
        }

        private static string ExtractLogicalText(object obj)
        {
            if (obj == null) return string.Empty;
            if (obj is string s) return s;
            if (obj is TextBlock tb) return tb.Text ?? string.Empty;
            if (obj is ContentControl cc) return ExtractLogicalText(cc.Content);
            if (obj is Border b) return ExtractLogicalText(b.Child);
            if (obj is Decorator d) return ExtractLogicalText(d.Child);
            if (obj is Panel p)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var c in p.Children)
                    sb.Append(' ').Append(ExtractLogicalText(c));
                return sb.ToString();
            }
            return obj.ToString() ?? string.Empty;
        }
}
}

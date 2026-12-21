using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ActionRing.Models;
using ActionRing.Services;
using WinForms = System.Windows.Forms;

namespace ActionRing.Views
{
    public partial class ActionSlotEditDialog : Window
    {
        private readonly IconService _iconService;
        private readonly Brush _bubbleBgBrush;
        private readonly Brush _bubbleFgBrush;
        private bool _isReady;

        public ActionItem ResultItem { get; private set; }

        public ActionSlotEditDialog(
            ActionItem item,
            IconService iconService,
            int globalBubbleCount = 8,
            string bubbleBgHex = "#E3E3E3",
            string bubbleTextHex = "#1A1A1A")
        {
            InitializeComponent();
            _iconService = iconService;
            _bubbleBgBrush = RadialOverlayWindow.ParseBrush(bubbleBgHex, "#E3E3E3");
            _bubbleFgBrush = RadialOverlayWindow.ParseBrush(bubbleTextHex, "#1A1A1A");
            PreviewBubble.Background = _bubbleBgBrush;

            ResultItem = item.Clone();
            if (ResultItem.SubSlots == null)
                ResultItem.SubSlots = new System.Collections.Generic.List<ActionItem>();

            TxtLabel.Text = ResultItem.Label;
            TxtIcon.Text = ResultItem.Icon;
            TxtValue.Text = ResultItem.Value;
            TxtArgs.Text = ResultItem.Arguments;
            TxtIconImgPath.Text = ResultItem.IconImagePath ?? "";

            double scale = ResultItem.IconImageScale <= 0 ? 0.64 : Math.Clamp(ResultItem.IconImageScale, 0.35, 1.0);
            SldIconScale.Value = scale;
            TxtIconScaleVal.Text = $"{scale * 100:0}%";
            ChkClipCircle.IsChecked = ResultItem.IconClipCircle;

            ChkUseGlobalSubCount.Content = $"Utiliser le nombre de bulles global ({globalBubbleCount})";
            bool useGlobal = ResultItem.SubBubbleCount <= 0;
            ChkUseGlobalSubCount.IsChecked = useGlobal;
            int subCnt = useGlobal ? Math.Clamp(globalBubbleCount, 1, 12) : Math.Clamp(ResultItem.SubBubbleCount, 1, 12);
            SldSubCount.Value = subCnt;
            SldSubCount.IsEnabled = !useGlobal;
            TxtSubCountVal.Text = subCnt.ToString();

            foreach (ComboBoxItem ci in CmbType.Items)
            {
                if ((string)ci.Tag == ResultItem.ActionType)
                {
                    CmbType.SelectedItem = ci;
                    break;
                }
            }
            if (CmbType.SelectedItem == null) CmbType.SelectedIndex = 1;

            _isReady = true;
            UpdateTypePanels();
            RefreshIconLibraryStrip();
            RefreshPreview();
        }

        private string SelectedTypeTag => (CmbType.SelectedItem as ComboBoxItem)?.Tag as string ?? "none";

        private void UpdateTypePanels()
        {
            string tag = SelectedTypeTag;
            bool isSub = tag == "subring";
            bool isNone = tag == "none";
            PanelSubRingOptions.Visibility = isSub ? Visibility.Visible : Visibility.Collapsed;
            PanelActionValue.Visibility = (isSub || isNone) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void RefreshPreview()
        {
            if (!_isReady) return;
            PreviewBubbleHost.Children.Clear();

            var temp = new ActionItem
            {
                ActionType = SelectedTypeTag,
                Icon = TxtIcon.Text.Trim(),
                IconImagePath = ResultItem.IconImagePath,
                IconClipCircle = ChkClipCircle.IsChecked == true,
                IconImageScale = SldIconScale.Value
            };

            PreviewBubbleHost.Children.Add(_iconService.CreateIconElement(temp, 76, 28, _bubbleFgBrush, emptyAsPlus: true));

            if (temp.IsSubRing)
            {
                var badge = new Border
                {
                    Width = 20,
                    Height = 20,
                    CornerRadius = new CornerRadius(10),
                    Background = RadialOverlayWindow.ParseBrush("#181818", "#181818"),
                    BorderBrush = RadialOverlayWindow.ParseBrush("#2BE4D6", "#2BE4D6"),
                    BorderThickness = new Thickness(1.5),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, -2, -2),
                    Child = new TextBlock
                    {
                        Text = "▸",
                        Foreground = RadialOverlayWindow.ParseBrush("#2BE4D6", "#2BE4D6"),
                        FontSize = 11,
                        FontWeight = FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                PreviewBubbleHost.Children.Add(badge);
            }
        }

        private void RefreshIconLibraryStrip()
        {
            IconsStripPanel.Children.Clear();
            var icons = _iconService.ListLibraryIcons();
            if (icons.Count == 0)
            {
                IconsStripPanel.Children.Add(new TextBlock
                {
                    Text = "Aucune image importée pour le moment — cliquez sur « Importer... » ou glissez un PNG sur la bulle.",
                    Foreground = RadialOverlayWindow.ParseBrush("#6F6F6F", "#6F6F6F"),
                    FontSize = 11,
                    Margin = new Thickness(6, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
                return;
            }

            foreach (string relPath in icons)
            {
                var bmp = _iconService.LoadBitmap(relPath);
                if (bmp == null) continue;

                bool selected = string.Equals(ResultItem.IconImagePath, relPath, StringComparison.OrdinalIgnoreCase);
                var img = new Image
                {
                    Source = bmp,
                    Width = 30,
                    Height = 30,
                    Stretch = Stretch.Uniform
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

                var tile = new Border
                {
                    Width = 40,
                    Height = 40,
                    Margin = new Thickness(0, 0, 5, 0),
                    CornerRadius = new CornerRadius(6),
                    Background = RadialOverlayWindow.ParseBrush("#2A2A2A", "#2A2A2A"),
                    BorderBrush = RadialOverlayWindow.ParseBrush(selected ? "#2BE4D6" : "#3E3E3E", "#3E3E3E"),
                    BorderThickness = new Thickness(selected ? 2 : 1),
                    Cursor = Cursors.Hand,
                    ToolTip = System.IO.Path.GetFileName(relPath),
                    Child = img
                };

                string captured = relPath;
                tile.MouseLeftButtonUp += (_, _) =>
                {
                    ResultItem.IconImagePath = captured;
                    TxtIconImgPath.Text = captured;
                    RefreshIconLibraryStrip();
                    RefreshPreview();
                };

                IconsStripPanel.Children.Add(tile);
            }
        }

        private void ImportImageFile(string filePath)
        {
            try
            {
                string rel = _iconService.ImportIcon(filePath);
                ResultItem.IconImagePath = rel;
                TxtIconImgPath.Text = rel;
                RefreshIconLibraryStrip();
                RefreshPreview();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "ActionRing", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void PreviewBorder_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }

        private void PreviewBorder_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                    ImportImageFile(files[0]);
                e.Handled = true;
            }
        }

        private void BtnImportIcon_Click(object sender, RoutedEventArgs e)
        {
            using var ofd = new WinForms.OpenFileDialog
            {
                Title = "Choisir une image d'icône",
                Filter = "Images (*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif|Tous les fichiers (*.*)|*.*"
            };
            if (ofd.ShowDialog() == WinForms.DialogResult.OK)
                ImportImageFile(ofd.FileName);
        }

        private void BtnClearIcon_Click(object sender, RoutedEventArgs e)
        {
            ResultItem.IconImagePath = "";
            TxtIconImgPath.Text = "";
            RefreshIconLibraryStrip();
            RefreshPreview();
        }

        private void BtnOpenIconsDir_Click(object sender, RoutedEventArgs e)
        {
            _iconService.EnsureDirectory();
            Process.Start(new ProcessStartInfo("explorer.exe", _iconService.IconsDirectory) { UseShellExecute = true });
        }

        private void TxtIcon_TextChanged(object sender, TextChangedEventArgs e)
        {
            RefreshPreview();
        }

        private void SldIconScale_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_isReady) return;
            TxtIconScaleVal.Text = $"{SldIconScale.Value * 100:0}%";
            RefreshPreview();
        }

        private void ChkClipCircle_Changed(object sender, RoutedEventArgs e)
        {
            RefreshPreview();
        }

        private void CmbType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isReady) return;
            UpdateTypePanels();
            if (SelectedTypeTag == "subring" && (string.IsNullOrWhiteSpace(TxtLabel.Text) || TxtLabel.Text == "Vide"))
                TxtLabel.Text = "Sous-anneau";
            RefreshPreview();
        }

        private void ChkUseGlobalSubCount_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isReady) return;
            SldSubCount.IsEnabled = ChkUseGlobalSubCount.IsChecked != true;
        }

        private void SldSubCount_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_isReady) return;
            TxtSubCountVal.Text = ((int)SldSubCount.Value).ToString();
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            string typeTag = SelectedTypeTag;
            if (typeTag == "folder")
            {
                using var fbd = new WinForms.FolderBrowserDialog();
                if (fbd.ShowDialog() == WinForms.DialogResult.OK)
                    TxtValue.Text = fbd.SelectedPath;
            }
            else
            {
                using var ofd = new WinForms.OpenFileDialog();
                if (ofd.ShowDialog() == WinForms.DialogResult.OK)
                {
                    TxtValue.Text = ofd.FileName;
                    if (string.IsNullOrWhiteSpace(TxtLabel.Text) || TxtLabel.Text == "Vide")
                        TxtLabel.Text = System.IO.Path.GetFileNameWithoutExtension(ofd.FileName);
                }
            }
        }

                private static string TryExtractAppIconPng(string exePath, IconService iconService)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(exePath) || !System.IO.File.Exists(exePath))
                    return null;
                using var ico = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (ico == null) return null;
                iconService.EnsureDirectory();
                string fileName = "app_" + System.IO.Path.GetFileNameWithoutExtension(exePath) + ".png";
                string fullDest = System.IO.Path.Combine(iconService.IconsDirectory, fileName);
                using var bmp = ico.ToBitmap();
                bmp.Save(fullDest, System.Drawing.Imaging.ImageFormat.Png);
                return System.IO.Path.Combine("icons", fileName);
            }
            catch
            {
                return null;
            }
        }

        

                private static readonly string[] PresetIcons = new[]
        {
            "\u2699\ufe0f", "\ud83c\udfe0", "\ud83d\udcc1", "\ud83d\udcc2", "\ud83d\udd0d", "\u2709\ufe0f", "\ud83d\udcde", "\ud83d\udcf7",
            "\ud83c\udfa5", "\ud83c\udfb5", "\u25b6\ufe0f", "\u23f8\ufe0f", "\u23ed\ufe0f", "\u23ee\ufe0f", "\ud83d\udd0a", "\ud83d\udd07",
            "\ud83d\udcbb", "\ud83d\udda5\ufe0f", "\u2328\ufe0f", "\ud83d\uddb1\ufe0f", "\ud83d\udccb", "\u2702\ufe0f", "\ud83d\udcbe", "\ud83d\uddd1\ufe0f",
            "\ud83d\udd12", "\ud83d\udd13", "\u2b50", "\u26a1", "\ud83d\ude80", "\ud83c\udfae", "\ud83c\udf10", "\ud83d\udd17",
            "\ud83d\udcca", "\ud83d\udcc8", "\ud83d\udcdd", "\ud83d\udccc", "\ud83d\udee0\ufe0f", "\ud83c\udfa8", "\u2795", "\u2716\ufe0f",
            "\u2b05\ufe0f", "\u27a1\ufe0f", "\u2b06\ufe0f", "\u2b07\ufe0f", "\ud83d\udd04", "\u2705", "\u26a0\ufe0f", "\ud83d\udca1"
        };

        private void ChkIconAsText_Changed(object sender, RoutedEventArgs e)
        {
            if (TxtIcon == null) return;
            bool textMode = ChkIconAsText.IsChecked == true;
            TxtIcon.IsReadOnly = !textMode;
            TxtIcon.Cursor = textMode ? System.Windows.Input.Cursors.IBeam : System.Windows.Input.Cursors.Hand;
            if (textMode)
            {
                if (PopupIconLibrary != null) PopupIconLibrary.IsOpen = false;
                TxtIcon.Focus();
                TxtIcon.SelectAll();
            }
        }

        private void TxtIcon_PreviewMouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (ChkIconAsText?.IsChecked == true || PopupIconLibrary == null) return;

            if (PopupIconsWrap != null && PopupIconsWrap.Children.Count == 0)
            {
                foreach (string ic in PresetIcons)
                {
                    var btn = new Button
                    {
                        Content = ic,
                        Width = 30,
                        Height = 30,
                        Margin = new Thickness(0, 0, 4, 4),
                        FontSize = 15,
                        Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(45, 50, 58)),
                        Foreground = System.Windows.Media.Brushes.White,
                        BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(75, 85, 99)),
                        BorderThickness = new Thickness(1),
                        Cursor = System.Windows.Input.Cursors.Hand
                    };
                    string captured = ic;
                    btn.Click += (_, _) =>
                    {
                        TxtIcon.Text = captured;
                        if (ResultItem != null)
                            ResultItem.IconImagePath = "";
                        PopupIconLibrary.IsOpen = false;
                    };
                    PopupIconsWrap.Children.Add(btn);
                }
            }
            PopupIconLibrary.IsOpen = true;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            string typeTag = SelectedTypeTag;
            ResultItem.Label = string.IsNullOrWhiteSpace(TxtLabel.Text) ? (typeTag == "subring" ? "Sous-anneau" : "Action") : TxtLabel.Text.Trim();
            ResultItem.Icon = string.IsNullOrWhiteSpace(TxtIcon.Text) ? (typeTag == "subring" ? "◎" : "●") : TxtIcon.Text.Trim();
            ResultItem.ActionType = typeTag;
            ResultItem.Value = typeTag == "subring" ? "" : TxtValue.Text.Trim();
            ResultItem.Arguments = typeTag == "subring" ? "" : TxtArgs.Text.Trim();
            ResultItem.IconClipCircle = ChkClipCircle.IsChecked == true;
            ResultItem.IconImageScale = Math.Clamp(SldIconScale.Value, 0.35, 1.0);

            if (typeTag == "subring")
            {
                ResultItem.SubBubbleCount = ChkUseGlobalSubCount.IsChecked == true ? 0 : Math.Clamp((int)SldSubCount.Value, 1, 12);
                if (ResultItem.SubSlots == null)
                    ResultItem.SubSlots = new System.Collections.Generic.List<ActionItem>();
                ConfigService.NormalizeSlots(ResultItem.SubSlots, 4);
            }

            if (ChkUseAppIcon.IsChecked == true && !string.IsNullOrWhiteSpace(TxtValue.Text))
            {
                string extracted = TryExtractAppIconPng(TxtValue.Text.Trim(), _iconService);
                if (!string.IsNullOrEmpty(extracted))
                {
                    ResultItem.IconImagePath = extracted;
                    ResultItem.IconClipCircle = false;
                }
            }
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
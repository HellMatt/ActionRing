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
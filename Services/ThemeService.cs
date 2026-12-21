using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ActionRing.Models;

namespace ActionRing.Services
{
    public class ThemeDescriptor
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Subtitle { get; set; } = "";
    }

    public static class ThemeService
    {
        public static readonly List<ThemeDescriptor> AvailableThemes = new List<ThemeDescriptor>
        {
            new ThemeDescriptor { Id = "light", Name = "Clair", Subtitle = "Surface claire" },
            new ThemeDescriptor { Id = "dark", Name = "Sombre", Subtitle = "Mat foncé" },
            new ThemeDescriptor { Id = "soft_glass", Name = "Verre souple", Subtitle = "Réfraction" },
            new ThemeDescriptor { Id = "frosted_glass", Name = "Verre dépoli", Subtitle = "Flou satiné" },
            new ThemeDescriptor { Id = "custom", Name = "Personnalisé", Subtitle = "Sur mesure" }
        };

        public static AppearanceConfig CreatePreset(string themeId)
        {
            switch ((themeId ?? "light").ToLowerInvariant())
            {
                case "dark":
                    return new AppearanceConfig
                    {
                        ThemeId = "dark",
                        GlassMode = "none",
                        GlassBlurRadius = 0,
                        GlassRefractionStrength = 0,
                        GlassTintOpacity = 0,
                        GlassChromaticAberration = 0,
                        GlassHighlightColor = "#FFFFFF",
                        BubbleColor = "#22242A",
                        BubbleHoverColor = "#31353E",
                        BubbleBorderColor = "#3E4452",
                        BubbleTextColor = "#F2F4F8",
                        CenterColor = "#A62436",
                        CenterHoverColor = "#C82F44",
                        CenterIconColor = "#FFFFFF",
                        LabelBgColor = "#EB121418",
                        LabelTextColor = "#F2F4F8",
                        Opacity = 0.97,
                        ShowBorder = true,
                        BorderThickness = 1.2,
                        IconFontSize = 24
                    };

                case "soft_glass":
                    return new AppearanceConfig
                    {
                        ThemeId = "soft_glass",
                        GlassMode = "soft",
                        GlassBlurRadius = 1.0,
                        GlassRefractionStrength = 0.68,
                        GlassTintOpacity = 0.14,
                        GlassChromaticAberration = 1.8,
                        GlassHighlightColor = "#FFFFFF",
                        BubbleColor = "#E6F3FF",
                        BubbleHoverColor = "#FFFFFF",
                        BubbleBorderColor = "#C8E6FF",
                        BubbleTextColor = "#FFFFFF",
                        CenterColor = "#9E2032",
                        CenterHoverColor = "#C92A40",
                        CenterIconColor = "#FFFFFF",
                        LabelBgColor = "#D4E8FF",
                        LabelTextColor = "#FFFFFF",
                        Opacity = 1.0,
                        ShowBorder = true,
                        BorderThickness = 1.5,
                        IconFontSize = 24
                    };

                case "frosted_glass":
                    return new AppearanceConfig
                    {
                        ThemeId = "frosted_glass",
                        GlassMode = "frosted",
                        GlassBlurRadius = 18.0,
                        GlassRefractionStrength = 0.0,
                        GlassTintOpacity = 0.34,
                        GlassChromaticAberration = 0.0,
                        GlassHighlightColor = "#FFFFFF",
                        BubbleColor = "#ECF3FF",
                        BubbleHoverColor = "#FFFFFF",
                        BubbleBorderColor = "#B8D0EC",
                        BubbleTextColor = "#FFFFFF",
                        CenterColor = "#962435",
                        CenterHoverColor = "#BF2F44",
                        CenterIconColor = "#FFFFFF",
                        LabelBgColor = "#DCE8F7",
                        LabelTextColor = "#FFFFFF",
                        Opacity = 1.0,
                        ShowBorder = true,
                        BorderThickness = 1.2,
                        IconFontSize = 24
                    };

                case "light":
                default:
                    return new AppearanceConfig
                    {
                        ThemeId = "light",
                        GlassMode = "none",
                        GlassBlurRadius = 0,
                        GlassRefractionStrength = 0,
                        GlassTintOpacity = 0,
                        GlassChromaticAberration = 0,
                        GlassHighlightColor = "#FFFFFF",
                        BubbleColor = "#EAEAEA",
                        BubbleHoverColor = "#FFFFFF",
                        BubbleBorderColor = "#D0D0D0",
                        BubbleTextColor = "#181818",
                        CenterColor = "#8C1D28",
                        CenterHoverColor = "#B32635",
                        CenterIconColor = "#FFFFFF",
                        LabelBgColor = "#E6161616",
                        LabelTextColor = "#F5F5F5",
                        Opacity = 0.96,
                        ShowBorder = true,
                        BorderThickness = 1.0,
                        IconFontSize = 24
                    };
            }
        }

        public static void ApplyPreset(AppearanceConfig target, string themeId)
        {
            if (target == null) return;
            if (string.Equals(themeId, "custom", StringComparison.OrdinalIgnoreCase))
            {
                target.ThemeId = "custom";
                return;
            }

            var p = CreatePreset(themeId);
            target.ThemeId = p.ThemeId;
            target.GlassMode = p.GlassMode;
            target.GlassBlurRadius = p.GlassBlurRadius;
            target.GlassRefractionStrength = p.GlassRefractionStrength;
            target.GlassTintOpacity = p.GlassTintOpacity;
            target.GlassChromaticAberration = p.GlassChromaticAberration;
            target.GlassHighlightColor = p.GlassHighlightColor;
            target.BubbleColor = p.BubbleColor;
            target.BubbleHoverColor = p.BubbleHoverColor;
            target.BubbleBorderColor = p.BubbleBorderColor;
            target.BubbleTextColor = p.BubbleTextColor;
            target.CenterColor = p.CenterColor;
            target.CenterHoverColor = p.CenterHoverColor;
            target.CenterIconColor = p.CenterIconColor;
            target.LabelBgColor = p.LabelBgColor;
            target.LabelTextColor = p.LabelTextColor;
            target.Opacity = p.Opacity;
            target.ShowBorder = p.ShowBorder;
            target.BorderThickness = p.BorderThickness;
            target.IconFontSize = p.IconFontSize;
        }

        public static Color ParseColor(string hex, Color fallback)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(hex))
                {
                    var obj = ColorConverter.ConvertFromString(hex.Trim());
                    if (obj is Color c) return c;
                }
            }
            catch { }
            return fallback;
        }

        public static BitmapSource CreatePreviewBackdrop(int width, int height, string style = "waves")
        {
            width = Math.Max(32, width);
            height = Math.Max(32, height);

            var root = new Canvas
            {
                Width = width,
                Height = height,
                ClipToBounds = true
            };

            if (style == "dark")
            {
                root.Background = new LinearGradientBrush(
                    Color.FromRgb(18, 22, 30),
                    Color.FromRgb(32, 39, 54),
                    new Point(0, 0),
                    new Point(1, 1));
            }
            else if (style == "light")
            {
                root.Background = new LinearGradientBrush(
                    Color.FromRgb(236, 240, 247),
                    Color.FromRgb(210, 220, 235),
                    new Point(0, 0),
                    new Point(1, 1));
            }
            else
            {
                // Fond abstrait de vagues bleues / cyan / blanc proche de la capture
                root.Background = new LinearGradientBrush(
                    Color.FromRgb(10, 90, 195),
                    Color.FromRgb(135, 220, 255),
                    new Point(0.1, 0),
                    new Point(0.9, 1));

                double w = width;
                double h = height;

                var whiteBack = new Path
                {
                    Fill = new LinearGradientBrush(
                        Color.FromRgb(232, 246, 255),
                        Color.FromRgb(150, 214, 255),
                        new Point(0, 0),
                        new Point(1, 1)),
                    Data = Geometry.Parse(FormattableString.Invariant(
                        $"M {0},{h * 0.25} C {w * 0.3},{h * 0.05} {w * 0.5},{h * 0.72} {w},{h * 0.45} L {w},{h} L 0,{h} Z"))
                };
                root.Children.Add(whiteBack);

                var ribbonDark = new Path
                {
                    Fill = new LinearGradientBrush(
                        Color.FromRgb(0, 18, 120),
                        Color.FromRgb(0, 145, 250),
                        new Point(0, 0),
                        new Point(1, 1)),
                    Data = Geometry.Parse(FormattableString.Invariant(
                        $"M {w * 0.12},{-h * 0.05} C {w * 0.45},{h * 0.25} {w * 0.28},{h * 0.72} {w * 0.72},{h * 1.05} L {w * 0.90},{h * 1.05} C {w * 0.45},{h * 0.65} {w * 0.66},{h * 0.22} {w * 0.34},{-h * 0.05} Z"))
                };
                root.Children.Add(ribbonDark);

                var highlightWave = new Path
                {
                    Fill = new LinearGradientBrush(
                        Color.FromArgb(225, 245, 251, 255),
                        Color.FromArgb(145, 20, 155, 255),
                        new Point(0.2, 0),
                        new Point(0.8, 1)),
                    Data = Geometry.Parse(FormattableString.Invariant(
                        $"M {-w * 0.05},{h * 0.08} C {w * 0.22},{h * 0.28} {w * 0.12},{h * 0.62} {w * 0.52},{h * 0.98} L {w * 0.66},{h * 0.98} C {w * 0.26},{h * 0.56} {w * 0.38},{h * 0.24} {w * 0.12},{h * 0.02} Z"))
                };
                root.Children.Add(highlightWave);

                var rightCurve = new Path
                {
                    Stroke = new SolidColorBrush(Color.FromRgb(4, 24, 130)),
                    StrokeThickness = Math.Max(2.0, width * 0.018),
                    Fill = new LinearGradientBrush(
                        Color.FromArgb(215, 235, 248, 255),
                        Color.FromArgb(200, 15, 132, 245),
                        new Point(0, 0),
                        new Point(1, 1)),
                    Data = Geometry.Parse(FormattableString.Invariant(
                        $"M {w * 0.72},{-h * 0.08} C {w * 0.56},{h * 0.36} {w * 0.76},{h * 0.68} {w * 1.1},{h * 0.92} L {w * 1.15},{-h * 0.08} Z"))
                };
                root.Children.Add(rightCurve);

                var bottomLeftOrb = new Path
                {
                    Stroke = new SolidColorBrush(Color.FromArgb(190, 225, 245, 255)),
                    StrokeThickness = Math.Max(1.5, width * 0.010),
                    Fill = new LinearGradientBrush(
                        Color.FromRgb(12, 130, 242),
                        Color.FromRgb(110, 215, 255),
                        new Point(0, 0),
                        new Point(1, 1)),
                    Data = Geometry.Parse(FormattableString.Invariant(
                        $"M {-w * 0.08},{h * 0.72} C {w * 0.25},{h * 0.60} {w * 0.45},{h * 0.80} {w * 0.58},{h * 1.1} L {-w * 0.08},{h * 1.1} Z"))
                };
                root.Children.Add(bottomLeftOrb);
            }

            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            rtb.Freeze();
            return rtb;
        }
    }
}
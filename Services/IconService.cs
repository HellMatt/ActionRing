using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using ActionRing.Models;

namespace ActionRing.Services
{
    public class IconService
    {
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".ico", ".bmp", ".gif", ".svg"
        };

        private readonly object _cacheLock = new object();
        private readonly Dictionary<string, BitmapImage> _cache = new Dictionary<string, BitmapImage>(StringComparer.OrdinalIgnoreCase);

        public string IconsDirectory { get; }

        public IconService()
        {
            IconsDirectory = Path.Combine(AppContext.BaseDirectory, "icons");
        }

        public void EnsureDirectory()
        {
            Directory.CreateDirectory(IconsDirectory);
        }

        public static bool IsSupportedImageFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return false;
            string ext = Path.GetExtension(path);
            return !string.IsNullOrEmpty(ext) && SupportedExtensions.Contains(ext);
        }

        public string ImportIcon(string sourcePath)
        {
            if (!IsSupportedImageFile(sourcePath))
                throw new ArgumentException("Format non pris en charge (utilisez PNG, SVG, JPG, ICO, BMP ou GIF).");

            EnsureDirectory();

            string fullSrc = Path.GetFullPath(sourcePath);
            string fullDir = Path.GetFullPath(IconsDirectory);
            if (!fullDir.EndsWith(Path.DirectorySeparatorChar.ToString()))
                fullDir += Path.DirectorySeparatorChar;

            if (fullSrc.StartsWith(fullDir, StringComparison.OrdinalIgnoreCase))
                return Path.Combine("icons", Path.GetFileName(fullSrc));

            string ext = Path.GetExtension(fullSrc).ToLowerInvariant();
            string rawName = Path.GetFileNameWithoutExtension(fullSrc);
            string cleanName = new string(rawName.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
            if (string.IsNullOrWhiteSpace(cleanName)) cleanName = "icon";
            if (cleanName.Length > 28) cleanName = cleanName.Substring(0, 28);

            byte[] bytes = File.ReadAllBytes(fullSrc);
            string hashHex;
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                hashHex = BitConverter.ToString(hash).Replace("-", "").Substring(0, 10).ToLowerInvariant();
            }

            string existing = Directory.GetFiles(IconsDirectory, $"*_{hashHex}{ext}").FirstOrDefault();
            if (!string.IsNullOrEmpty(existing))
                return Path.Combine("icons", Path.GetFileName(existing));

            string fileName = $"{cleanName}_{hashHex}{ext}";
            string destPath = Path.Combine(IconsDirectory, fileName);
            File.WriteAllBytes(destPath, bytes);
            return Path.Combine("icons", fileName);
        }

        public string ResolveFullPath(string iconPath)
        {
            if (string.IsNullOrWhiteSpace(iconPath))
                return null;
            if (Path.IsPathRooted(iconPath))
                return iconPath;
            return Path.Combine(AppContext.BaseDirectory, iconPath);
        }

        public List<string> ListLibraryIcons()
        {
            if (!Directory.Exists(IconsDirectory))
                return new List<string>();

            return Directory.GetFiles(IconsDirectory)
                .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)))
                .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .Select(f => Path.Combine("icons", Path.GetFileName(f)))
                .ToList();
        }

        public BitmapImage LoadBitmap(string iconPath)
        {
            string fullPath = ResolveFullPath(iconPath);
            if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
                return null;

            if (string.Equals(Path.GetExtension(fullPath), ".svg", StringComparison.OrdinalIgnoreCase))
                return null;

            long ticks;
            try { ticks = File.GetLastWriteTimeUtc(fullPath).Ticks; }
            catch { return null; }

            string cacheKey = $"{fullPath}|{ticks}";
            lock (_cacheLock)
            {
                if (_cache.TryGetValue(cacheKey, out BitmapImage cached))
                    return cached;
            }

            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.UriSource = new Uri(fullPath, UriKind.Absolute);
                bi.EndInit();
                bi.Freeze();

                lock (_cacheLock)
                {
                    if (_cache.Count > 200) _cache.Clear();
                    _cache[cacheKey] = bi;
                }
                return bi;
            }
            catch
            {
                return null;
            }
        }

        // Coloration automatique si le PNG est monochrome sur fond transparent
        private static BitmapSource TryAutoTintMonochrome(BitmapSource src, Color targetColor)
        {
            try
            {
                var bgra = src.Format == PixelFormats.Bgra32
                    ? src
                    : new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);

                int w = bgra.PixelWidth;
                int h = bgra.PixelHeight;
                int stride = w * 4;
                byte[] pixels = new byte[stride * h];
                bgra.CopyPixels(pixels, stride, 0);

                int visible = 0;
                int chromatic = 0;
                int transparent = 0;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte a = pixels[i + 3];
                    if (a < 25) { transparent++; continue; }
                    visible++;
                    byte b = pixels[i];
                    byte g = pixels[i + 1];
                    byte r = pixels[i + 2];
                    int max = Math.Max(r, Math.Max(g, b));
                    int min = Math.Min(r, Math.Min(g, b));
                    if (max - min > 38) chromatic++;
                }

                // Ne teinte que les icones transparentes et quasi monochromes
                if (visible == 0 || transparent < (w * h * 0.12) || chromatic > (visible * 0.12))
                    return src;

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    if (pixels[i + 3] == 0) continue;
                    pixels[i] = targetColor.B;
                    pixels[i + 1] = targetColor.G;
                    pixels[i + 2] = targetColor.R;
                }

                var outBmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
                outBmp.Freeze();
                return outBmp;
            }
            catch
            {
                return src;
            }
        }

        // Rendu vectoriel SVG leger sans dependance externe
        private static UIElement CreateSvgElement(string fullPath, double size, Brush themeBrush)
        {
            try
            {
                var doc = XDocument.Load(fullPath);
                var root = doc.Root;
                if (root == null) return null;

                var group = new DrawingGroup();
                Brush fallbackFill = themeBrush ?? Brushes.White;

                foreach (var el in root.Descendants())
                {
                    string local = el.Name.LocalName.ToLowerInvariant();
                    string fillAttr = (string)el.Attribute("fill");
                    string strokeAttr = (string)el.Attribute("stroke");
                    double strokeW = ParseDouble((string)el.Attribute("stroke-width"), 1.8);

                    Brush fill = ParseSvgBrush(fillAttr, fallbackFill);
                    Brush stroke = ParseSvgBrush(strokeAttr, null);
                    Pen pen = stroke != null ? new Pen(stroke, strokeW) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round } : null;

                    Geometry geom = null;
                    if (local == "path")
                    {
                        string d = (string)el.Attribute("d");
                        if (!string.IsNullOrWhiteSpace(d)) geom = Geometry.Parse(d);
                    }
                    else if (local == "circle")
                    {
                        double cx = ParseDouble((string)el.Attribute("cx"), 0);
                        double cy = ParseDouble((string)el.Attribute("cy"), 0);
                        double r = ParseDouble((string)el.Attribute("r"), 0);
                        if (r > 0) geom = new EllipseGeometry(new Point(cx, cy), r, r);
                    }
                    else if (local == "rect")
                    {
                        double x = ParseDouble((string)el.Attribute("x"), 0);
                        double y = ParseDouble((string)el.Attribute("y"), 0);
                        double rw = ParseDouble((string)el.Attribute("width"), 0);
                        double rh = ParseDouble((string)el.Attribute("height"), 0);
                        double rx = ParseDouble((string)el.Attribute("rx"), 0);
                        if (rw > 0 && rh > 0) geom = new RectangleGeometry(new Rect(x, y, rw, rh), rx, rx);
                    }
                    else if (local == "line")
                    {
                        double x1 = ParseDouble((string)el.Attribute("x1"), 0);
                        double y1 = ParseDouble((string)el.Attribute("y1"), 0);
                        double x2 = ParseDouble((string)el.Attribute("x2"), 0);
                        double y2 = ParseDouble((string)el.Attribute("y2"), 0);
                        geom = new LineGeometry(new Point(x1, y1), new Point(x2, y2));
                        fill = null;
                        if (pen == null) pen = new Pen(fallbackFill, strokeW);
                    }

                    if (geom != null)
                        group.Children.Add(new GeometryDrawing(fill, pen, geom));
                }

                if (group.Children.Count == 0) return null;

                var di = new DrawingImage(group);
                di.Freeze();
                return new Image
                {
                    Source = di,
                    Width = size,
                    Height = size,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            catch
            {
                return null;
            }
        }

        private static double ParseDouble(string s, double fallback)
        {
            if (string.IsNullOrWhiteSpace(s)) return fallback;
            s = s.Trim().Replace("px", "");
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
        }

        private static Brush ParseSvgBrush(string val, Brush fallback)
        {
            if (string.IsNullOrWhiteSpace(val)) return fallback;
            string v = val.Trim().ToLowerInvariant();
            if (v == "none" || v == "transparent") return null;
            if (v == "currentcolor") return fallback;
            try
            {
                var c = ColorConverter.ConvertFromString(val);
                if (c is Color col) return new SolidColorBrush(col);
            }
            catch { }
            return fallback;
        }

        public UIElement CreateIconElement(
            ActionItem item,
            double boxSize,
            double fallbackFontSize,
            Brush fallbackForeground,
            bool emptyAsPlus = false,
            bool isCompactIcon = false)
        {
            if (item != null && item.HasImageIcon)
            {
                string fullPath = ResolveFullPath(item.IconImagePath);
                double imgSize = isCompactIcon
                    ? boxSize
                    : boxSize * Math.Clamp(item.IconImageScale <= 0 ? 0.64 : item.IconImageScale, 0.35, 1.0);

                if (!string.IsNullOrWhiteSpace(fullPath) && File.Exists(fullPath) &&
                    string.Equals(Path.GetExtension(fullPath), ".svg", StringComparison.OrdinalIgnoreCase))
                {
                    var svgEl = CreateSvgElement(fullPath, imgSize, fallbackForeground);
                    if (svgEl != null) return svgEl;
                }

                var bmp = LoadBitmap(item.IconImagePath);
                if (bmp != null)
                {
                    BitmapSource renderBmp = bmp;
                    if (fallbackForeground is SolidColorBrush sb)
                        renderBmp = TryAutoTintMonochrome(bmp, sb.Color);

                    if (item.IconClipCircle)
                    {
                        var ellipse = new System.Windows.Shapes.Ellipse
                        {
                            Width = imgSize,
                            Height = imgSize,
                            Fill = new ImageBrush
                            {
                                ImageSource = renderBmp,
                                Stretch = Stretch.UniformToFill
                            },
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        RenderOptions.SetBitmapScalingMode(ellipse, BitmapScalingMode.HighQuality);
                        return ellipse;
                    }
                    else
                    {
                        var img = new Image
                        {
                            Source = renderBmp,
                            Width = imgSize,
                            Height = imgSize,
                            Stretch = Stretch.Uniform,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        return img;
                    }
                }
            }

            string text;
            if (item == null || item.IsEmpty)
                text = emptyAsPlus ? "+" : "\u00b7";
            else if (string.IsNullOrWhiteSpace(item.Icon))
                text = item.IsSubRing ? "\u25ce" : "\u00b7";
            else
                text = item.Icon;

            return new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI Emoji, Segoe UI Symbol, Segoe UI"),
                FontSize = fallbackFontSize,
                Foreground = fallbackForeground,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }
}
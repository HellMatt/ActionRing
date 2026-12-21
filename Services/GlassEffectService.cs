using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ActionRing.Models;
using Drawing = System.Drawing;
using Imaging = System.Drawing.Imaging;

namespace ActionRing.Services
{
    public static class GlassEffectService
    {
        public static BitmapSource CaptureScreenRegion(int xPx, int yPx, int widthPx, int heightPx)
        {
            widthPx = Math.Max(1, widthPx);
            heightPx = Math.Max(1, heightPx);

            try
            {
                using var bmp = new Drawing.Bitmap(widthPx, heightPx, Imaging.PixelFormat.Format32bppArgb);
                using (var g = Drawing.Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(xPx, yPx, 0, 0, new Drawing.Size(widthPx, heightPx), Drawing.CopyPixelOperation.SourceCopy);
                }

                var rect = new Drawing.Rectangle(0, 0, widthPx, heightPx);
                var data = bmp.LockBits(rect, Imaging.ImageLockMode.ReadOnly, Imaging.PixelFormat.Format32bppArgb);
                try
                {
                    int stride = data.Stride;
                    int byteLen = stride * heightPx;
                    byte[] pixels = new byte[byteLen];
                    Marshal.Copy(data.Scan0, pixels, 0, byteLen);

                    // Force alpha opaque sur les pixels captures du bureau
                    for (int i = 3; i < pixels.Length; i += 4)
                        pixels[i] = 255;

                    var result = BitmapSource.Create(
                        widthPx, heightPx, 96, 96,
                        PixelFormats.Bgra32, null, pixels, stride);
                    result.Freeze();
                    return result;
                }
                finally
                {
                    bmp.UnlockBits(data);
                }
            }
            catch
            {
                return ThemeService.CreatePreviewBackdrop(widthPx, heightPx, "waves");
            }
        }

        public static BitmapSource CreateGlassSurface(
            BitmapSource backdrop,
            double cropX,
            double cropY,
            int outWidth,
            int outHeight,
            AppearanceConfig ap,
            Color tintOverride,
            double tintAlphaOverride)
        {
            if (backdrop == null || outWidth < 2 || outHeight < 2)
                return null;

            bool isSoft = string.Equals(ap.GlassMode, "soft", StringComparison.OrdinalIgnoreCase);
            bool isFrosted = string.Equals(ap.GlassMode, "frosted", StringComparison.OrdinalIgnoreCase);

            double blurRadius = isFrosted
                ? Math.Clamp(ap.GlassBlurRadius, 0, 32)
                : (isSoft ? Math.Clamp(ap.GlassBlurRadius, 0, 10) : 0);

            double refractStrength = isSoft
                ? Math.Clamp(ap.GlassRefractionStrength, 0, 1.0)
                : (isFrosted ? Math.Clamp(ap.GlassRefractionStrength, 0, 0.35) : 0);

            double chroma = isSoft ? Math.Clamp(ap.GlassChromaticAberration, 0, 4.0) : 0;

            int blurPad = blurRadius >= 0.8 ? Math.Min(36, (int)Math.Ceiling(blurRadius * 1.4)) : 0;
            int refPad = refractStrength > 0.01 ? 18 : 0;
            int pad = Math.Max(blurPad, refPad);

            int padW = outWidth + pad * 2;
            int padH = outHeight + pad * 2;

            // Extraction de la zone etendue depuis le fond (conversion en BGRA32 si besoin)
            BitmapSource bgra = backdrop.Format == PixelFormats.Bgra32
                ? backdrop
                : new FormatConvertedBitmap(backdrop, PixelFormats.Bgra32, null, 0);

            int srcW = bgra.PixelWidth;
            int srcH = bgra.PixelHeight;
            int srcStride = srcW * 4;
            byte[] srcAll = new byte[srcStride * srcH];
            bgra.CopyPixels(srcAll, srcStride, 0);

            byte[] work = ExtractPaddedRegion(srcAll, srcW, srcH, (int)Math.Round(cropX) - pad, (int)Math.Round(cropY) - pad, padW, padH);

            // Flou multi-passes separable (approximation gaussienne rapide)
            if (blurRadius >= 0.8)
            {
                int boxR = Math.Clamp((int)Math.Round(blurRadius * 0.62), 1, 22);
                byte[] temp = new byte[work.Length];
                for (int pass = 0; pass < 3; pass++)
                {
                    BoxBlurH(work, temp, padW, padH, boxR);
                    BoxBlurV(temp, work, padW, padH, boxR);
                }
            }

            // Refraction liquide / capsule (Verre souple) + teinte + reflets
            byte[] output = new byte[outWidth * outHeight * 4];
            double halfH = outHeight * 0.5;
            double cx = outWidth * 0.5;
            double cy = outHeight * 0.5;
            double halfSpan = Math.Max(0, (outWidth - outHeight) * 0.5);

            double tA = Math.Clamp(tintAlphaOverride, 0.0, 0.90);
            double invTA = 1.0 - tA;
            double tR = tintOverride.R;
            double tG = tintOverride.G;
            double tB = tintOverride.B;

            for (int y = 0; y < outHeight; y++)
            {
                double nyNorm = (y + 0.5) / outHeight;
                for (int x = 0; x < outWidth; x++)
                {
                    double nxNorm = (x + 0.5) / outWidth;
                    double fx = x + pad;
                    double fy = y + pad;

                    double b, g, r;

                    if (refractStrength > 0.01)
                    {
                        // Champ de distance capsule (marche pour cercle ET pilule)
                        double spineX = Math.Clamp(x + 0.5, cx - halfSpan, cx + halfSpan);
                        double dx = (x + 0.5 - spineX) / halfH;
                        double dy = (y + 0.5 - cy) / halfH;
                        double dist = Math.Sqrt(dx * dx + dy * dy);
                        double distClamped = Math.Min(dist, 1.0);

                        double dirX = dist > 1e-5 ? dx / dist : 0;
                        double dirY = dist > 1e-5 ? dy / dist : 0;

                        // Zone centrale legerement zoomee + courbure menisque forte pres du bord
                        double edgeT = Math.Clamp((distClamped - 0.50) / 0.50, 0.0, 1.0);
                        double bendFactor = edgeT * edgeT * edgeT * refractStrength;
                        double coreZoom = 1.0 - refractStrength * 0.14;
                        double sampleDist = distClamped * (coreZoom - bendFactor * 0.54);

                        // Ondulation optique subtile comme sur le style Verre souple
                        double swirl = edgeT * edgeT * refractStrength * 0.14;
                        double rx = dirX * sampleDist * halfH + (-dirY) * swirl * halfH;
                        double ry = dirY * sampleDist * halfH + dirX * swirl * halfH;

                        double baseSx = spineX + rx + pad;
                        double baseSy = cy + ry + pad;

                        if (chroma > 0.05 && edgeT > 0.05)
                        {
                            double disp = edgeT * edgeT * chroma;
                            SampleBilinear(work, padW, padH, baseSx + dirX * disp, baseSy + dirY * disp, out _, out _, out r);
                            SampleBilinear(work, padW, padH, baseSx, baseSy, out _, out g, out _);
                            SampleBilinear(work, padW, padH, baseSx - dirX * disp, baseSy - dirY * disp, out b, out _, out _);
                        }
                        else
                        {
                            SampleBilinear(work, padW, padH, baseSx, baseSy, out b, out g, out r);
                        }
                    }
                    else
                    {
                        int idx = ((y + pad) * padW + (x + pad)) * 4;
                        b = work[idx];
                        g = work[idx + 1];
                        r = work[idx + 2];
                    }

                    // Application de la teinte (voile translucide)
                    r = r * invTA + tR * tA;
                    g = g * invTA + tG * tA;
                    b = b * invTA + tB * tA;

                    // Reflet lumineux diagonal subtil (gloss verre souple / satine depoli)
                    double diag = 1.0 - (nxNorm * 0.55 + nyNorm * 0.45);
                    if (isSoft)
                    {
                        double sheen = Math.Pow(Math.Clamp(diag, 0, 1), 2.4) * 40.0;
                        // Leger eclairage du bord inferieur droit
                        double bounce = Math.Pow(Math.Clamp(nxNorm * 0.5 + nyNorm * 0.5 - 0.55, 0, 0.45) / 0.45, 2.0) * 24.0;
                        r += sheen + bounce * 0.85;
                        g += sheen + bounce * 0.92;
                        b += sheen + bounce;
                    }
                    else if (isFrosted)
                    {
                        double satin = Math.Clamp(diag * 0.5 + 0.15, 0, 1) * 18.0;
                        r += satin;
                        g += satin;
                        b += satin * 1.04;
                    }

                    int oi = (y * outWidth + x) * 4;
                    output[oi] = (byte)Math.Clamp((int)(b + 0.5), 0, 255);
                    output[oi + 1] = (byte)Math.Clamp((int)(g + 0.5), 0, 255);
                    output[oi + 2] = (byte)Math.Clamp((int)(r + 0.5), 0, 255);
                    output[oi + 3] = 255;
                }
            }

            var bmpOut = BitmapSource.Create(
                outWidth, outHeight, 96, 96,
                PixelFormats.Bgra32, null, output, outWidth * 4);
            bmpOut.Freeze();
            return bmpOut;
        }

        public static Brush CreateGlassRimBrush(AppearanceConfig ap)
        {
            Color hi = ThemeService.ParseColor(ap.GlassHighlightColor, Colors.White);
            bool isSoft = string.Equals(ap.GlassMode, "soft", StringComparison.OrdinalIgnoreCase);

            var grad = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };

            if (isSoft)
            {
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(235, hi.R, hi.G, hi.B), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(85, hi.R, hi.G, hi.B), 0.36));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(40, 120, 185, 255), 0.62));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(200, hi.R, hi.G, hi.B), 1.0));
            }
            else
            {
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(180, hi.R, hi.G, hi.B), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(75, hi.R, hi.G, hi.B), 0.5));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(135, hi.R, hi.G, hi.B), 1.0));
            }

            grad.Freeze();
            return grad;
        }

        public static Brush CreateGlassSheenBrush(AppearanceConfig ap, bool isHover = false)
        {
            bool isSoft = string.Equals(ap.GlassMode, "soft", StringComparison.OrdinalIgnoreCase);
            var grad = new LinearGradientBrush
            {
                StartPoint = new Point(0.1, 0),
                EndPoint = new Point(0.9, 1)
            };

            if (isHover)
            {
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(105, 255, 255, 255), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(35, 255, 255, 255), 0.5));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(72, 220, 240, 255), 1.0));
            }
            else if (isSoft)
            {
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(52, 255, 255, 255), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(4, 255, 255, 255), 0.45));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(22, 200, 232, 255), 1.0));
            }
            else
            {
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(30, 255, 255, 255), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(12, 255, 255, 255), 1.0));
            }

            grad.Freeze();
            return grad;
        }

        private static byte[] ExtractPaddedRegion(byte[] src, int srcW, int srcH, int startX, int startY, int w, int h)
        {
            byte[] dst = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            {
                int sy = Math.Clamp(startY + y, 0, srcH - 1);
                int dstRow = y * w * 4;
                int srcRow = sy * srcW * 4;
                for (int x = 0; x < w; x++)
                {
                    int sx = Math.Clamp(startX + x, 0, srcW - 1);
                    int di = dstRow + x * 4;
                    int si = srcRow + sx * 4;
                    dst[di] = src[si];
                    dst[di + 1] = src[si + 1];
                    dst[di + 2] = src[si + 2];
                    dst[di + 3] = 255;
                }
            }
            return dst;
        }

        private static void BoxBlurH(byte[] src, byte[] dst, int w, int h, int radius)
        {
            int diam = radius * 2 + 1;
            double inv = 1.0 / diam;

            for (int y = 0; y < h; y++)
            {
                int rowOff = y * w * 4;
                int sumB = 0, sumG = 0, sumR = 0;

                for (int k = -radius; k <= radius; k++)
                {
                    int sx = Math.Clamp(k, 0, w - 1);
                    int idx = rowOff + sx * 4;
                    sumB += src[idx];
                    sumG += src[idx + 1];
                    sumR += src[idx + 2];
                }

                for (int x = 0; x < w; x++)
                {
                    int di = rowOff + x * 4;
                    dst[di] = (byte)Math.Clamp((int)(sumB * inv + 0.5), 0, 255);
                    dst[di + 1] = (byte)Math.Clamp((int)(sumG * inv + 0.5), 0, 255);
                    dst[di + 2] = (byte)Math.Clamp((int)(sumR * inv + 0.5), 0, 255);
                    dst[di + 3] = 255;

                    int xOut = Math.Clamp(x - radius, 0, w - 1);
                    int xIn = Math.Clamp(x + radius + 1, 0, w - 1);
                    int oIdx = rowOff + xOut * 4;
                    int iIdx = rowOff + xIn * 4;
                    sumB += src[iIdx] - src[oIdx];
                    sumG += src[iIdx + 1] - src[oIdx + 1];
                    sumR += src[iIdx + 2] - src[oIdx + 2];
                }
            }
        }

        private static void BoxBlurV(byte[] src, byte[] dst, int w, int h, int radius)
        {
            int diam = radius * 2 + 1;
            double inv = 1.0 / diam;
            int stride = w * 4;

            for (int x = 0; x < w; x++)
            {
                int colOff = x * 4;
                int sumB = 0, sumG = 0, sumR = 0;

                for (int k = -radius; k <= radius; k++)
                {
                    int sy = Math.Clamp(k, 0, h - 1);
                    int idx = sy * stride + colOff;
                    sumB += src[idx];
                    sumG += src[idx + 1];
                    sumR += src[idx + 2];
                }

                for (int y = 0; y < h; y++)
                {
                    int di = y * stride + colOff;
                    dst[di] = (byte)Math.Clamp((int)(sumB * inv + 0.5), 0, 255);
                    dst[di + 1] = (byte)Math.Clamp((int)(sumG * inv + 0.5), 0, 255);
                    dst[di + 2] = (byte)Math.Clamp((int)(sumR * inv + 0.5), 0, 255);
                    dst[di + 3] = 255;

                    int yOut = Math.Clamp(y - radius, 0, h - 1);
                    int yIn = Math.Clamp(y + radius + 1, 0, h - 1);
                    int oIdx = yOut * stride + colOff;
                    int iIdx = yIn * stride + colOff;
                    sumB += src[iIdx] - src[oIdx];
                    sumG += src[iIdx + 1] - src[oIdx + 1];
                    sumR += src[iIdx + 2] - src[oIdx + 2];
                }
            }
        }

        private static void SampleBilinear(byte[] src, int w, int h, double fx, double fy, out double b, out double g, out double r)
        {
            double maxX = Math.Max(0, w - 1.0001);
            double maxY = Math.Max(0, h - 1.0001);
            fx = Math.Clamp(fx, 0, maxX);
            fy = Math.Clamp(fy, 0, maxY);

            int x0 = (int)fx;
            int y0 = (int)fy;
            int x1 = Math.Min(x0 + 1, w - 1);
            int y1 = Math.Min(y0 + 1, h - 1);
            double tx = fx - x0;
            double ty = fy - y0;

            int i00 = (y0 * w + x0) * 4;
            int i10 = (y0 * w + x1) * 4;
            int i01 = (y1 * w + x0) * 4;
            int i11 = (y1 * w + x1) * 4;

            double w00 = (1 - tx) * (1 - ty);
            double w10 = tx * (1 - ty);
            double w01 = (1 - tx) * ty;
            double w11 = tx * ty;

            b = src[i00] * w00 + src[i10] * w10 + src[i01] * w01 + src[i11] * w11;
            g = src[i00 + 1] * w00 + src[i10 + 1] * w10 + src[i01 + 1] * w01 + src[i11 + 1] * w11;
            r = src[i00 + 2] * w00 + src[i10 + 2] * w10 + src[i01 + 2] * w01 + src[i11 + 2] * w11;
        }
    }
}
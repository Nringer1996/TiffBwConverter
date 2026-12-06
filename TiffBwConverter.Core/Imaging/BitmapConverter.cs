using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TiffBwConverter.Core.Imaging
{
    /// <summary>
    /// Umwandlung zwischen System.Drawing.Bitmap und <see cref="GrayImage"/>.
    /// </summary>
    public static class BitmapConverter
    {
        /// <summary>
        /// Wandelt ein beliebiges Bitmap in Graustufen um (Luminanz nach ITU-R BT.601).
        /// Transparente Bereiche werden auf weißem Hintergrund verrechnet.
        /// </summary>
        public static GrayImage ToGray(Bitmap source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            int w = source.Width, h = source.Height;
            var gray = new GrayImage(w, h);
            var rect = new Rectangle(0, 0, w, h);
            BitmapData data = source.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                var row = new byte[Math.Abs(stride)];
                var dst = gray.Pixels;
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * stride), row, 0, row.Length);
                    int o = y * w;
                    for (int x = 0, i = 0; x < w; x++, i += 4)
                    {
                        // Speicherreihenfolge bei 32bppArgb: B, G, R, A
                        int b = row[i], g = row[i + 1], r = row[i + 2], a = row[i + 3];
                        // Ganzzahl-Luminanz: 0.299 R + 0.587 G + 0.114 B (Faktoren * 1024)
                        int lum = (306 * r + 601 * g + 117 * b + 512) >> 10;
                        if (a < 255) lum = (lum * a + 255 * (255 - a) + 127) / 255;
                        dst[o + x] = (byte)(lum > 255 ? 255 : lum);
                    }
                }
            }
            finally
            {
                source.UnlockBits(data);
            }
            return gray;
        }

        /// <summary>
        /// Erzeugt ein 1-Bit-Bitmap (Format1bppIndexed, Palette 0 = schwarz, 1 = weiß).
        /// Werte >= 128 werden weiß, alle anderen schwarz.
        /// </summary>
        public static Bitmap ToBitonal(GrayImage image, float dpiX, float dpiY)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));

            int w = image.Width, h = image.Height;
            var bmp = new Bitmap(w, h, PixelFormat.Format1bppIndexed);

            // Palette explizit setzen, damit Index 0 sicher schwarz und 1 weiß ist.
            ColorPalette pal = bmp.Palette;
            pal.Entries[0] = Color.Black;
            pal.Entries[1] = Color.White;
            bmp.Palette = pal;

            if (dpiX > 0 && dpiY > 0) bmp.SetResolution(dpiX, dpiY);

            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format1bppIndexed);
            try
            {
                int stride = data.Stride;
                var row = new byte[Math.Abs(stride)];
                var src = image.Pixels;
                for (int y = 0; y < h; y++)
                {
                    Array.Clear(row, 0, row.Length);
                    int o = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        if (src[o + x] >= 128) row[x >> 3] |= (byte)(0x80 >> (x & 7));
                    }
                    Marshal.Copy(row, 0, IntPtr.Add(data.Scan0, y * stride), row.Length);
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return bmp;
        }
    }
}

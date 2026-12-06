using System;

namespace TiffBwConverter.Core.Imaging
{
    /// <summary>
    /// Einfaches 8-Bit-Graustufenbild (0 = schwarz, 255 = weiß), zeilenweise ohne Padding.
    /// Wird von allen Binarisierungsverfahren als Ein- und Ausgabeformat genutzt.
    /// Ein binäres Ergebnis enthält nur die Werte 0 und 255.
    /// </summary>
    public sealed class GrayImage
    {
        public int Width { get; }
        public int Height { get; }

        /// <summary>Pixelwerte, Index = y * Width + x.</summary>
        public byte[] Pixels { get; }

        public GrayImage(int width, int height)
            : this(width, height, new byte[checked(width * height)])
        {
        }

        public GrayImage(int width, int height, byte[] pixels)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            if (pixels == null) throw new ArgumentNullException(nameof(pixels));
            if (pixels.Length != width * height) throw new ArgumentException("Pixelanzahl passt nicht zur Bildgröße.", nameof(pixels));
            Width = width;
            Height = height;
            Pixels = pixels;
        }

        public byte this[int x, int y]
        {
            get { return Pixels[y * Width + x]; }
            set { Pixels[y * Width + x] = value; }
        }

        /// <summary>Erzeugt ein leeres Bild gleicher Größe.</summary>
        public GrayImage CreateEmptyLike()
        {
            return new GrayImage(Width, Height);
        }

        /// <summary>Histogramm mit 256 Klassen.</summary>
        public int[] Histogram()
        {
            var hist = new int[256];
            var p = Pixels;
            for (int i = 0; i < p.Length; i++) hist[p[i]]++;
            return hist;
        }
    }
}

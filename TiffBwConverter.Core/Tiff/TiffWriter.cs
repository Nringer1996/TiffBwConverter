using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using TiffBwConverter.Core.Imaging;

namespace TiffBwConverter.Core.Tiff
{
    /// <summary>
    /// Schreibt Schwarz-Weiß-Seiten als mehrseitige TIFF-Datei (1 bpp, CCITT Group 4).
    /// Eigene, rein verwaltete Implementierung: unabhängig vom GDI+-TIFF-Encoder und dadurch
    /// mit identischem Ergebnis auf allen Plattformen. Auflösung (DPI) jeder Seite bleibt erhalten.
    /// </summary>
    public static class TiffWriter
    {
        private const ushort Short = 3, Long = 4, Rational = 5;

        /// <summary>
        /// Speichert die Seiten. 1-Bit-Bitmaps werden direkt übernommen; andere Formate werden
        /// mit Schwellwert 128 auf Schwarz-Weiß reduziert.
        /// </summary>
        public static void SaveMultiPage(string filePath, IList<Bitmap> pages)
        {
            if (string.IsNullOrEmpty(filePath)) throw new ArgumentNullException(nameof(filePath));
            if (pages == null || pages.Count == 0) throw new ArgumentException("Keine Seiten zum Speichern.", nameof(pages));

            string tmp = filePath + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            {
                Write(fs, pages);
            }
            if (File.Exists(filePath)) File.Delete(filePath);
            File.Move(tmp, filePath);
        }

        /// <summary>Schreibt die TIFF-Daten in einen beliebigen Stream.</summary>
        public static void Write(Stream output, IList<Bitmap> pages)
        {
            var bw = new BinaryWriter(output); // Little Endian
            bw.Write((byte)'I'); bw.Write((byte)'I'); bw.Write((ushort)42);
            long nextIfdPointer = output.Position;
            bw.Write(0u);

            for (int p = 0; p < pages.Count; p++)
            {
                Bitmap page = pages[p];
                int w = page.Width, h = page.Height;
                byte[] strip = CcittG4Encoder.Encode(ReadBlackMask(page), w, h);

                // Bilddaten
                uint stripOffset = (uint)output.Position;
                bw.Write(strip);
                if ((output.Position & 1) != 0) bw.Write((byte)0);

                // Auflösungswerte (RATIONAL) vor dem IFD
                uint xResOffset = (uint)output.Position;
                WriteRational(bw, page.HorizontalResolution);
                uint yResOffset = (uint)output.Position;
                WriteRational(bw, page.VerticalResolution);

                // IFD (Tags aufsteigend sortiert)
                uint ifdOffset = (uint)output.Position;
                Patch(bw, nextIfdPointer, ifdOffset);

                var entries = new List<uint[]>
                {
                    new uint[] { 254, Long, 1, 2 },                       // NewSubfileType: Seite eines Mehrseiters
                    new uint[] { 256, Long, 1, (uint)w },                 // ImageWidth
                    new uint[] { 257, Long, 1, (uint)h },                 // ImageLength
                    new uint[] { 258, Short, 1, 1 },                      // BitsPerSample
                    new uint[] { 259, Short, 1, 4 },                      // Compression: CCITT G4
                    new uint[] { 262, Short, 1, 0 },                      // Photometric: WhiteIsZero
                    new uint[] { 266, Short, 1, 1 },                      // FillOrder: MSB zuerst
                    new uint[] { 273, Long, 1, stripOffset },             // StripOffsets
                    new uint[] { 277, Short, 1, 1 },                      // SamplesPerPixel
                    new uint[] { 278, Long, 1, (uint)h },                 // RowsPerStrip
                    new uint[] { 279, Long, 1, (uint)strip.Length },      // StripByteCounts
                    new uint[] { 282, Rational, 1, xResOffset },          // XResolution
                    new uint[] { 283, Rational, 1, yResOffset },          // YResolution
                    new uint[] { 293, Long, 1, 0 },                       // T6Options
                    new uint[] { 296, Short, 1, 2 },                      // ResolutionUnit: Zoll
                    new uint[] { 297, Short, 2, (uint)p | ((uint)pages.Count << 16) }, // PageNumber
                };

                bw.Write((ushort)entries.Count);
                foreach (uint[] e in entries)
                {
                    bw.Write((ushort)e[0]);
                    bw.Write((ushort)e[1]);
                    bw.Write(e[2]);
                    if (e[1] == Short && e[2] == 1) { bw.Write((ushort)e[3]); bw.Write((ushort)0); }
                    else bw.Write(e[3]);
                }
                nextIfdPointer = output.Position;
                bw.Write(0u); // Zeiger auf nächstes IFD (wird ggf. überschrieben)
            }
            bw.Flush();
        }

        private static void WriteRational(BinaryWriter bw, float dpi)
        {
            if (dpi <= 0) dpi = 96;
            bw.Write((uint)Math.Round(dpi * 100));
            bw.Write(100u);
        }

        private static void Patch(BinaryWriter bw, long position, uint value)
        {
            long here = bw.BaseStream.Position;
            bw.BaseStream.Position = position;
            bw.Write(value);
            bw.BaseStream.Position = here;
        }

        /// <summary>Liest ein Bitmap als Maske (true = schwarz).</summary>
        private static bool[] ReadBlackMask(Bitmap page)
        {
            int w = page.Width, h = page.Height;
            var mask = new bool[w * h];

            if (page.PixelFormat == PixelFormat.Format1bppIndexed)
            {
                Color[] pal = page.Palette.Entries;
                bool index0Black = pal.Length < 2 || pal[0].GetBrightness() < pal[1].GetBrightness();
                BitmapData data = page.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format1bppIndexed);
                try
                {
                    var row = new byte[Math.Abs(data.Stride)];
                    for (int y = 0; y < h; y++)
                    {
                        Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                        int o = y * w;
                        for (int x = 0; x < w; x++)
                        {
                            bool bitSet = (row[x >> 3] & (0x80 >> (x & 7))) != 0;
                            mask[o + x] = bitSet != index0Black; // Index 0 schwarz → Bit 0 = schwarz
                        }
                    }
                }
                finally
                {
                    page.UnlockBits(data);
                }
            }
            else
            {
                GrayImage g = BitmapConverter.ToGray(page);
                for (int i = 0; i < mask.Length; i++) mask[i] = g.Pixels[i] < 128;
            }
            return mask;
        }
    }
}

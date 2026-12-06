using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using TiffBwConverter.Core.Binarizers;
using TiffBwConverter.Core.Imaging;
using TiffBwConverter.Core.Tiff;

namespace TiffBwConverter.Core
{
    /// <summary>Fortschrittsinformation während einer Konvertierung.</summary>
    public sealed class ConversionProgress
    {
        public ConversionProgress(int page, int pageCount, TimeSpan pageDuration)
        {
            Page = page; PageCount = pageCount; PageDuration = pageDuration;
        }
        /// <summary>Fertige Seite (1-basiert).</summary>
        public int Page { get; }
        public int PageCount { get; }
        public TimeSpan PageDuration { get; }
    }

    /// <summary>Ergebnis einer Konvertierung: 1-Bit-Seiten im Speicher plus Metadaten.</summary>
    public sealed class ConversionResult : IDisposable
    {
        public ConversionResult(string sourcePath, IBinarizer binarizer, IList<Bitmap> pages, TimeSpan duration)
        {
            SourcePath = sourcePath; Binarizer = binarizer; Pages = pages; Duration = duration;
            CreatedAt = DateTime.Now;
        }

        public string SourcePath { get; }
        /// <summary>Momentaufnahme des Verfahrens mit den verwendeten Parametern.</summary>
        public IBinarizer Binarizer { get; }
        public IList<Bitmap> Pages { get; }
        public TimeSpan Duration { get; }
        public DateTime CreatedAt { get; }

        public void SaveAsTiff(string filePath)
        {
            TiffWriter.SaveMultiPage(filePath, Pages);
        }

        public void Dispose()
        {
            foreach (var p in Pages) p.Dispose();
        }
    }

    /// <summary>
    /// Einstiegspunkt der Bibliothek: Konvertiert Seiten bzw. ganze TIFF-Dateien nach Schwarz-Weiß.
    /// Unabhängig von WinForms und daher in andere Anwendungen übernehmbar.
    /// </summary>
    public static class TiffBwConversion
    {
        /// <summary>Konvertiert eine einzelne Seite in ein 1-Bit-Bitmap (DPI bleibt erhalten).</summary>
        public static Bitmap ConvertPage(Bitmap source, IBinarizer binarizer)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (binarizer == null) throw new ArgumentNullException(nameof(binarizer));
            GrayImage gray = BitmapConverter.ToGray(source);
            GrayImage bw = binarizer.Binarize(gray);
            return BitmapConverter.ToBitonal(bw, source.HorizontalResolution, source.VerticalResolution);
        }

        /// <summary>
        /// Konvertiert alle Seiten einer TIFF-Datei. Das Verfahren wird vorab geklont, damit spätere
        /// Parameteränderungen das Ergebnis nicht beeinflussen.
        /// </summary>
        public static ConversionResult ConvertFile(string inputPath, IBinarizer binarizer,
            IProgress<ConversionProgress> progress = null, CancellationToken cancellationToken = default(CancellationToken))
        {
            IBinarizer snapshot = binarizer.Clone();
            var total = Stopwatch.StartNew();
            var pages = new List<Bitmap>();
            try
            {
                using (var doc = new TiffDocument(inputPath))
                {
                    for (int i = 0; i < doc.PageCount; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var sw = Stopwatch.StartNew();
                        using (Bitmap page = doc.GetPage(i))
                        {
                            pages.Add(ConvertPage(page, snapshot));
                        }
                        progress?.Report(new ConversionProgress(i + 1, doc.PageCount, sw.Elapsed));
                    }
                }
            }
            catch
            {
                foreach (var p in pages) p.Dispose();
                throw;
            }
            return new ConversionResult(inputPath, snapshot, pages, total.Elapsed);
        }

        /// <summary>Komplettfunktion: Datei lesen, konvertieren, als 1-Bit-TIFF (CCITT G4) speichern.</summary>
        public static void ConvertFile(string inputPath, string outputPath, IBinarizer binarizer)
        {
            using (ConversionResult result = ConvertFile(inputPath, binarizer))
            {
                result.SaveAsTiff(outputPath);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using TiffBwConverter.Core;
using TiffBwConverter.Core.Binarizers;
using TiffBwConverter.Core.Imaging;
using TiffBwConverter.Core.Tiff;

// Einfache Konsolen-Tests für die Kernbibliothek (ohne Test-Framework, damit überall lauffähig).
internal static class CoreTests
{
    private static int _failures;

    private static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "  OK   " : "  FAIL ") + what);
        if (!ok) _failures++;
    }

    private static int Main(string[] args)
    {
        Console.WriteLine("1) Graustufen-Umrechnung");
        using (var bmp = new Bitmap(4, 1, PixelFormat.Format32bppArgb))
        {
            bmp.SetPixel(0, 0, Color.White); bmp.SetPixel(1, 0, Color.Black);
            bmp.SetPixel(2, 0, Color.FromArgb(255, 0, 0)); bmp.SetPixel(3, 0, Color.FromArgb(0, 0, 0, 0));
            var g = BitmapConverter.ToGray(bmp);
            Check(g[0, 0] == 255 && g[1, 0] == 0, "Weiß=255, Schwarz=0");
            Check(Math.Abs(g[2, 0] - 76) <= 1, "Rot ≈ 76 (BT.601), ist " + g[2, 0]);
            Check(g[3, 0] == 255, "Transparent → weiß");
        }

        Console.WriteLine("2) Verfahren auf Testseite (Text auf Verlauf mit Schatten)");
        GrayImage page = MakeShadedTextPage(600, 400);
        foreach (IBinarizer b in BinarizerCatalog.CreateAll())
        {
            GrayImage r = b.Binarize(page);
            bool binary = true;
            foreach (byte v in r.Pixels) if (v != 0 && v != 255) { binary = false; break; }
            double textBlack = BlackRatio(r, 100, 100, 500, 130);    // Textbalken in hellem Bereich
            double textBlack2 = BlackRatio(r, 100, 300, 500, 330);   // Textbalken im Schatten
            double bgBlack = BlackRatio(r, 100, 160, 500, 200);      // Hintergrund hell
            double bgBlack2 = BlackRatio(r, 100, 340, 500, 380);     // Hintergrund im Schatten
            Console.WriteLine(string.Format("   {0,-32} Text hell {1:P0}, Text Schatten {2:P0}, Hgr hell {3:P0}, Hgr Schatten {4:P0}",
                b.Name, textBlack, textBlack2, bgBlack, bgBlack2));
            Check(binary, b.Name + ": nur 0/255");
            Check(b.DescribeParameters().Length > 0, b.Name + ": Parameter = " + b.DescribeParameters());
        }
        // Erwartung: adaptive Verfahren trennen auch im Schatten
        var sau = new SauvolaBinarizer().Binarize(page);
        Check(BlackRatio(sau, 100, 300, 500, 330) > 0.6 && BlackRatio(sau, 100, 340, 500, 380) < 0.05, "Sauvola: Text im Schatten schwarz, Hintergrund weiß");
        var brad = new BradleyBinarizer().Binarize(page);
        Check(BlackRatio(brad, 100, 300, 500, 330) > 0.6 && BlackRatio(brad, 100, 340, 500, 380) < 0.05, "Bradley: Text im Schatten schwarz, Hintergrund weiß");
        var fs = new FloydSteinbergBinarizer { AutoContrast = false }.Binarize(MakeFlat(200, 200, 128));
        double ratio = BlackRatio(fs, 0, 0, 200, 200);
        Check(Math.Abs(ratio - 0.5) < 0.03, "Floyd-Steinberg: 50 % Grau → ~50 % schwarz, ist " + ratio.ToString("P1"));

        Console.WriteLine("3) Otsu-Schwellwert bimodal");
        var hist = new int[256]; hist[40] = 1000; hist[200] = 1000;
        int t = OtsuBinarizer.ComputeOtsuThreshold(hist, 2000);
        Check(t >= 40 && t < 200, "Schwellwert zwischen den Modi: " + t);

        Console.WriteLine("4) Klonen = Momentaufnahme");
        var fixedB = new FixedThresholdBinarizer { Threshold = 90 };
        var clone = (FixedThresholdBinarizer)fixedB.Clone();
        fixedB.Threshold = 200;
        Check(clone.Threshold == 90, "Klon behält Parameter");

        Console.WriteLine("5) TIFF-Rundlauf (mehrseitig, 1 bpp, CCITT G4)");
        string colorTif = args.Length > 0 ? args[0]
            : Path.Combine("..", "..", "..", "Testdaten", "Testdaten_20_Seiten_Farbe.tif");
        if (!File.Exists(colorTif))
        {
            Console.WriteLine("  übersprungen – Testdatei nicht gefunden: " + colorTif);
        }
        else
        {
            string bwTif = Path.Combine(Path.GetTempPath(), "tiffbw_test_out.tif");
            TiffBwConversion.ConvertFile(colorTif, bwTif, new OtsuBinarizer());
            using (var src = new TiffDocument(colorTif))
            using (var dst = new TiffDocument(bwTif))
            {
                Check(src.PageCount == dst.PageCount, "Seitenzahl gleich: " + dst.PageCount);
                using (var a = src.GetPage(0))
                using (var c = dst.GetPage(0))
                {
                    Check(a.Size == c.Size, "Seitengröße gleich: " + c.Size);
                    Check(Math.Abs(a.HorizontalResolution - c.HorizontalResolution) < 1, "DPI erhalten: " + c.HorizontalResolution);
                    bool onlyBw = true;
                    for (int y = 0; y < c.Height; y += 37)
                        for (int x = 0; x < c.Width; x += 37)
                        {
                            Color px = c.GetPixel(x, y);
                            if (px.R != px.G || (px.R != 0 && px.R != 255)) onlyBw = false;
                        }
                    Check(onlyBw, "Ausgabe enthält nur Schwarz und Weiß");
                }
            }
            Console.WriteLine("   Dateigrößen: Farbe " + new FileInfo(colorTif).Length / 1024 + " KB, S/W " + new FileInfo(bwTif).Length / 1024 + " KB");
        }

        Console.WriteLine(_failures == 0 ? "ALLE TESTS BESTANDEN" : _failures + " FEHLER");
        return _failures == 0 ? 0 : 1;
    }

    private static GrayImage MakeFlat(int w, int h, byte v)
    {
        var g = new GrayImage(w, h);
        for (int i = 0; i < g.Pixels.Length; i++) g.Pixels[i] = v;
        return g;
    }

    // Heller Hintergrund oben (230), starker Schatten unten (90); Textbalken jeweils 60 dunkler.
    private static GrayImage MakeShadedTextPage(int w, int h)
    {
        var g = new GrayImage(w, h);
        for (int y = 0; y < h; y++)
        {
            int bg = 230 - (140 * y / h);
            for (int x = 0; x < w; x++)
            {
                bool text = ((y >= 100 && y < 130) || (y >= 300 && y < 330)) && x >= 100 && x < 500 && (x / 6) % 2 == 0;
                g[x, y] = (byte)(text ? bg - 60 : bg);
            }
        }
        return g;
    }

    // Anteil schwarzer Pixel; bei Textbalken zählen nur die Strichspalten.
    private static double BlackRatio(GrayImage g, int x0, int y0, int x1, int y1)
    {
        int black = 0, n = 0;
        bool textBand = (y0 == 100 || y0 == 300);
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                if (textBand && (x / 6) % 2 != 0) continue;
                n++; if (g[x, y] == 0) black++;
            }
        return (double)black / n;
    }
}

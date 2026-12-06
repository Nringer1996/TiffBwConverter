using System;
using System.Diagnostics;
using System.Linq;
using TiffBwConverter.Core;
using TiffBwConverter.Core.Binarizers;

// Kommandozeilen-Werkzeug zum Testen der Bibliothek ohne Oberfläche.
// Aufruf: ConvertCli.exe <eingabe.tif> <ausgabe.tif> <Verfahren-Index 0..5> [Schwellwert für Index 3]
internal static class ConvertCli
{
    private static int Main(string[] args)
    {
        var all = BinarizerCatalog.CreateAll();
        if (args.Length < 3)
        {
            Console.WriteLine("Aufruf: ConvertCli <ein.tif> <aus.tif> <index> [schwellwert]");
            for (int i = 0; i < all.Count; i++) Console.WriteLine("  " + i + " = " + all[i].Name);
            return 2;
        }
        IBinarizer b = all[int.Parse(args[2])];
        var fixedT = b as FixedThresholdBinarizer;
        if (fixedT != null && args.Length > 3) fixedT.Threshold = int.Parse(args[3]);

        var sw = Stopwatch.StartNew();
        var progress = new SyncProgress();
        using (var result = TiffBwConversion.ConvertFile(args[0], b, progress))
        {
            result.SaveAsTiff(args[1]);
        }
        Console.WriteLine(string.Format("{0}: {1} Seiten in {2:0.0} s ({3})", b.Name, progress.Pages, sw.Elapsed.TotalSeconds, b.DescribeParameters()));
        return 0;
    }

    private sealed class SyncProgress : IProgress<ConversionProgress>
    {
        public int Pages;
        public void Report(ConversionProgress value) { Pages = value.Page; }
    }
}

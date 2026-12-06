using System;
using System.ComponentModel;
using TiffBwConverter.Core.Imaging;

namespace TiffBwConverter.Core.Binarizers
{
    /// <summary>Fester, global einstellbarer Schwellwert.</summary>
    public sealed class FixedThresholdBinarizer : BinarizerBase
    {
        private int _threshold = 128;

        public override string Name => "Fester Schwellwert";
        public override string Description =>
            "Alle Pixel heller als der Schwellwert werden weiß, alle anderen schwarz. " +
            "Einfach und vorhersagbar; gut für saubere Vorlagen mit gleichmäßigem Hintergrund.";

        [Category("Parameter"), DisplayName("Schwellwert"), DefaultValue(128)]
        [Description("0–255. Höher = mehr Schwarz (dunklere, kräftigere Schrift).")]
        public int Threshold
        {
            get { return _threshold; }
            set { _threshold = Math.Max(0, Math.Min(255, value)); }
        }

        public override GrayImage Binarize(GrayImage gray)
        {
            return ApplyThreshold(gray, _threshold);
        }
    }

    /// <summary>
    /// Otsu-Verfahren: bestimmt den globalen Schwellwert automatisch so, dass die Varianz
    /// zwischen Vorder- und Hintergrundklasse maximal wird.
    /// </summary>
    public sealed class OtsuBinarizer : BinarizerBase
    {
        private int _offset;

        public override string Name => "Otsu (automatisch)";
        public override string Description =>
            "Berechnet pro Seite automatisch den optimalen globalen Schwellwert. " +
            "Gut für Dokumente mit gleichmäßiger Ausleuchtung; schwächer bei Schatten oder Verläufen.";

        [Category("Parameter"), DisplayName("Korrektur"), DefaultValue(0)]
        [Description("-64 bis +64. Wird zum berechneten Schwellwert addiert (positiv = mehr Schwarz).")]
        public int Offset
        {
            get { return _offset; }
            set { _offset = Math.Max(-64, Math.Min(64, value)); }
        }

        /// <summary>Zuletzt berechneter Schwellwert (nur Information).</summary>
        [Browsable(false)]
        public int LastThreshold { get; private set; }

        public override GrayImage Binarize(GrayImage gray)
        {
            int t = ComputeOtsuThreshold(gray.Histogram(), gray.Pixels.Length) + _offset;
            t = Math.Max(0, Math.Min(255, t));
            LastThreshold = t;
            return ApplyThreshold(gray, t);
        }

        /// <summary>Klassische Otsu-Berechnung auf einem 256er-Histogramm.</summary>
        public static int ComputeOtsuThreshold(int[] hist, long total)
        {
            double sumAll = 0;
            for (int i = 0; i < 256; i++) sumAll += (double)i * hist[i];

            double sumB = 0, bestVar = -1;
            long wB = 0;
            int best = 127;
            for (int t = 0; t < 256; t++)
            {
                wB += hist[t];
                if (wB == 0) continue;
                long wF = total - wB;
                if (wF == 0) break;
                sumB += (double)t * hist[t];
                double mB = sumB / wB;
                double mF = (sumAll - sumB) / wF;
                double between = (double)wB * wF * (mB - mF) * (mB - mF);
                if (between > bestVar) { bestVar = between; best = t; }
            }
            return best;
        }
    }

    /// <summary>
    /// Sauvola-Verfahren (adaptiv): Schwellwert je Pixel aus lokalem Mittelwert m und
    /// Standardabweichung s: T = m * (1 + k * (s / R - 1)).
    /// Sehr robust bei Schatten, Vergilbung und ungleichmäßig ausgeleuchteten Scans.
    /// </summary>
    public sealed class SauvolaBinarizer : BinarizerBase
    {
        private int _windowSize = 31;
        private double _k = 0.2;
        private double _r = 128;

        public override string Name => "Sauvola (adaptiv)";
        public override string Description =>
            "Lokaler Schwellwert aus Mittelwert und Streuung der Umgebung. " +
            "Erste Wahl für Textdokumente und schlechte Scans (Schatten, Vergilbung, Flecken). " +
            "Helle Schrift auf dunklem Grund erscheint nur als Umriss (dafür Otsu nutzen); Fotos besser mit Dithering.";

        [Category("Parameter"), DisplayName("Fenstergröße (Pixel)"), DefaultValue(31)]
        [Description("Kantenlänge des lokalen Fensters (5–301). Etwa 2–3 × Schrifthöhe; bei 300 dpi ca. 41–61.")]
        public int WindowSize
        {
            get { return _windowSize; }
            set { _windowSize = Math.Max(5, Math.Min(301, value)); }
        }

        [Category("Parameter"), DisplayName("k (Empfindlichkeit)"), DefaultValue(0.2)]
        [Description("0,05–0,8. Höher = mehr Weiß, Hintergrundrauschen verschwindet, dünne Schrift wird schwächer.")]
        public double K
        {
            get { return _k; }
            set { _k = Math.Max(0.05, Math.Min(0.8, value)); }
        }

        [Category("Parameter"), DisplayName("R (Dynamikbereich)"), DefaultValue(128.0)]
        [Description("Maximale Standardabweichung, üblicherweise 128.")]
        public double R
        {
            get { return _r; }
            set { _r = Math.Max(16, Math.Min(255, value)); }
        }

        private int _minContrast = 10;

        [Category("Parameter"), DisplayName("Mindestkontrast"), DefaultValue(10)]
        [Description("0–64 (0 = aus). Hat die Umgebung eine geringere Standardabweichung (strukturlose Fläche, z. B. Papier, " +
                     "Himmel, dunkler Hintergrund), wird die Fläche einheitlich weiß oder schwarz (siehe Dunkelgrenze). Verhindert Rauschen.")]
        public int MinContrast
        {
            get { return _minContrast; }
            set { _minContrast = Math.Max(0, Math.Min(64, value)); }
        }

        private int _darkLimit = 60;

        [Category("Parameter"), DisplayName("Flächen: Dunkelgrenze"), DefaultValue(60)]
        [Description("0–255. Strukturlose Flächen, deren Helligkeit darunter liegt, werden schwarz, alle anderen weiß. " +
                     "Papier im Schatten bleibt so weiß, Nachthimmel oder dunkle Folienhintergründe werden schwarz.")]
        public int DarkLimit
        {
            get { return _darkLimit; }
            set { _darkLimit = Math.Max(0, Math.Min(255, value)); }
        }

        public override GrayImage Binarize(GrayImage gray)
        {
            var integral = new IntegralImage(gray, true);
            int darkLimit = _darkLimit;
            double minVar = (double)_minContrast * _minContrast;
            var result = gray.CreateEmptyLike();
            int w = gray.Width, h = gray.Height, rad = RadiusFromWindow(_windowSize);
            var src = gray.Pixels; var dst = result.Pixels;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    long sum, sq; int n;
                    integral.Window(x, y, rad, out sum, out sq, out n);
                    double mean = (double)sum / n;
                    double var = (double)sq / n - mean * mean;
                    int i = y * w + x;
                    if (var < minVar) { dst[i] = mean >= darkLimit ? (byte)255 : (byte)0; continue; }
                    double sd = Math.Sqrt(var);
                    double t = mean * (1 + _k * (sd / _r - 1));
                    dst[i] = src[i] > t ? (byte)255 : (byte)0;
                }
            }
            return result;
        }
    }

    /// <summary>
    /// Bradley-Roth-Verfahren (adaptiv): Pixel wird schwarz, wenn es um einen Prozentsatz
    /// dunkler als der Mittelwert seiner Umgebung ist.
    /// </summary>
    public sealed class BradleyBinarizer : BinarizerBase
    {
        private int _windowSize = 41;
        private int _percent = 15;

        public override string Name => "Bradley (adaptiv, schnell)";
        public override string Description =>
            "Vergleicht jedes Pixel mit dem Mittelwert seiner Umgebung. " +
            "Schnell und robust gegen Beleuchtungsunterschiede; Alternative zu Sauvola.";

        [Category("Parameter"), DisplayName("Fenstergröße (Pixel)"), DefaultValue(41)]
        [Description("Kantenlänge des lokalen Fensters (5–301).")]
        public int WindowSize
        {
            get { return _windowSize; }
            set { _windowSize = Math.Max(5, Math.Min(301, value)); }
        }

        [Category("Parameter"), DisplayName("Abstand (%)"), DefaultValue(15)]
        [Description("0–50. Um wie viel Prozent ein Pixel dunkler als die Umgebung sein muss, um schwarz zu werden. Höher = mehr Weiß.")]
        public int Percent
        {
            get { return _percent; }
            set { _percent = Math.Max(0, Math.Min(50, value)); }
        }

        private int _minContrast = 10;

        [Category("Parameter"), DisplayName("Mindestkontrast"), DefaultValue(10)]
        [Description("0–64 (0 = aus). Hat die Umgebung eine geringere Standardabweichung (strukturlose Fläche, z. B. Papier, " +
                     "Himmel, dunkler Hintergrund), wird die Fläche einheitlich weiß oder schwarz (siehe Dunkelgrenze). Verhindert Rauschen.")]
        public int MinContrast
        {
            get { return _minContrast; }
            set { _minContrast = Math.Max(0, Math.Min(64, value)); }
        }

        private int _darkLimit = 60;

        [Category("Parameter"), DisplayName("Flächen: Dunkelgrenze"), DefaultValue(60)]
        [Description("0–255. Strukturlose Flächen, deren Helligkeit darunter liegt, werden schwarz, alle anderen weiß. " +
                     "Papier im Schatten bleibt so weiß, Nachthimmel oder dunkle Folienhintergründe werden schwarz.")]
        public int DarkLimit
        {
            get { return _darkLimit; }
            set { _darkLimit = Math.Max(0, Math.Min(255, value)); }
        }

        public override GrayImage Binarize(GrayImage gray)
        {
            var integral = new IntegralImage(gray, true);
            int darkLimit = _darkLimit;
            double minVar = (double)_minContrast * _minContrast;
            var result = gray.CreateEmptyLike();
            int w = gray.Width, h = gray.Height, rad = RadiusFromWindow(_windowSize);
            var src = gray.Pixels; var dst = result.Pixels;
            double factor = (100 - _percent) / 100.0;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    long sum, sq; int n;
                    integral.Window(x, y, rad, out sum, out sq, out n);
                    int i = y * w + x;
                    double mean = (double)sum / n;
                    if ((double)sq / n - mean * mean < minVar) { dst[i] = mean >= darkLimit ? (byte)255 : (byte)0; continue; }
                    dst[i] = src[i] <= mean * factor ? (byte)0 : (byte)255;
                }
            }
            return result;
        }
    }
}

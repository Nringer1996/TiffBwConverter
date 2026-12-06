using System;
using System.ComponentModel;
using TiffBwConverter.Core.Imaging;

namespace TiffBwConverter.Core.Binarizers
{
    /// <summary>
    /// Gemeinsame Basis für Fehlerdiffusionsverfahren. Grauwerte werden durch die Dichte
    /// schwarzer Punkte nachgebildet – ideal für Fotos und Verläufe.
    /// </summary>
    public abstract class ErrorDiffusionBinarizer : BinarizerBase
    {
        private double _clip = 0.5;
        private double _gamma = 1.0;

        [Category("Vorverarbeitung"), DisplayName("Kontrast automatisch"), DefaultValue(true)]
        [Description("Spreizt den Tonwertumfang vor dem Rastern. Hilft bei sehr hellen oder dunklen Fotos.")]
        public bool AutoContrast { get; set; } = true;

        [Category("Vorverarbeitung"), DisplayName("Kontrast: Abschneiden (%)"), DefaultValue(0.5)]
        [Description("0–5. Anteil der hellsten/dunkelsten Pixel, die bei der Kontrastspreizung abgeschnitten werden.")]
        public double ClipPercent
        {
            get { return _clip; }
            set { _clip = Math.Max(0, Math.Min(5, value)); }
        }

        [Category("Vorverarbeitung"), DisplayName("Gamma"), DefaultValue(1.0)]
        [Description("0,3–3. Werte > 1 hellen Mitteltöne auf, Werte < 1 dunkeln sie ab.")]
        public double Gamma
        {
            get { return _gamma; }
            set { _gamma = Math.Max(0.3, Math.Min(3, value)); }
        }

        [Category("Parameter"), DisplayName("Serpentinen-Abtastung"), DefaultValue(true)]
        [Description("Zeilen abwechselnd links→rechts und rechts→links abarbeiten. Vermeidet Richtungsartefakte.")]
        public bool Serpentine { get; set; } = true;

        /// <summary>Gewichte als (dx, dy, Gewicht) relativ zur Laufrichtung, plus Divisor.</summary>
        protected abstract int[,] Kernel { get; }
        protected abstract int Divisor { get; }

        public override GrayImage Binarize(GrayImage gray)
        {
            GrayImage input = AutoContrast ? StretchContrast(gray, _clip) : gray;
            int w = input.Width, h = input.Height;

            // Fehlerpuffer mit Gamma-Korrektur vorbelegen
            var lut = new float[256];
            for (int v = 0; v < 256; v++) lut[v] = (float)(255.0 * Math.Pow(v / 255.0, 1.0 / _gamma));
            var buf = new float[w * h];
            var src = input.Pixels;
            for (int i = 0; i < buf.Length; i++) buf[i] = lut[src[i]];

            var result = gray.CreateEmptyLike();
            var dst = result.Pixels;
            int[,] k = Kernel;
            int kn = k.GetLength(0);
            float div = Divisor;

            for (int y = 0; y < h; y++)
            {
                bool rtl = Serpentine && (y & 1) == 1;
                int dir = rtl ? -1 : 1;
                for (int step = 0; step < w; step++)
                {
                    int x = rtl ? w - 1 - step : step;
                    int i = y * w + x;
                    float old = buf[i];
                    float nv = old >= 128f ? 255f : 0f;
                    dst[i] = (byte)nv;
                    float err = old - nv;
                    for (int j = 0; j < kn; j++)
                    {
                        int nx = x + k[j, 0] * dir, ny = y + k[j, 1];
                        if (nx < 0 || nx >= w || ny >= h) continue;
                        buf[ny * w + nx] += err * k[j, 2] / div;
                    }
                }
            }
            return result;
        }
    }

    /// <summary>Floyd-Steinberg-Fehlerdiffusion (verteilt 100 % des Fehlers).</summary>
    public sealed class FloydSteinbergBinarizer : ErrorDiffusionBinarizer
    {
        private static readonly int[,] K = { { 1, 0, 7 }, { -1, 1, 3 }, { 0, 1, 5 }, { 1, 1, 1 } };

        public override string Name => "Floyd-Steinberg (Fotos)";
        public override string Description =>
            "Rastert Grautöne durch fein verteilte Punkte. Beste Wiedergabe von Fotos und Verläufen; " +
            "Text wirkt etwas ausgefranst, Dateien werden größer.";

        protected override int[,] Kernel => K;
        protected override int Divisor => 16;
    }

    /// <summary>Atkinson-Dithering (verteilt nur 75 % des Fehlers → kontrastreicher, offener).</summary>
    public sealed class AtkinsonBinarizer : ErrorDiffusionBinarizer
    {
        private static readonly int[,] K =
        {
            { 1, 0, 1 }, { 2, 0, 1 }, { -1, 1, 1 }, { 0, 1, 1 }, { 1, 1, 1 }, { 0, 2, 1 }
        };

        public override string Name => "Atkinson (Fotos, kontrastreich)";
        public override string Description =>
            "Rasterverfahren mit kräftigeren Kontrasten und saubereren hellen/dunklen Flächen. " +
            "Gut für Fotos mit Text oder Grafiken; feine Grauabstufungen gehen teilweise verloren.";

        protected override int[,] Kernel => K;
        protected override int Divisor => 8;
    }
}

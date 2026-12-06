using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using TiffBwConverter.Core.Imaging;

namespace TiffBwConverter.Core.Binarizers
{
    /// <summary>
    /// Basisklasse mit gemeinsamer Logik (Parameterbeschreibung, Klonen, Hilfsfunktionen).
    /// </summary>
    public abstract class BinarizerBase : IBinarizer
    {
        [Browsable(false)] public abstract string Name { get; }
        [Browsable(false)] public abstract string Description { get; }

        public abstract GrayImage Binarize(GrayImage gray);

        public IBinarizer Clone()
        {
            return (IBinarizer)MemberwiseClone();
        }

        public string DescribeParameters()
        {
            var parts = GetType()
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite && IsBrowsable(p))
                .Select(p => DisplayName(p) + "=" + string.Format(CultureInfo.InvariantCulture, "{0}", p.GetValue(this)));
            string s = string.Join(", ", parts);
            return s.Length == 0 ? "keine Parameter" : s;
        }

        public override string ToString()
        {
            return Name;
        }

        private static bool IsBrowsable(PropertyInfo p)
        {
            var attr = p.GetCustomAttribute<BrowsableAttribute>();
            return attr == null || attr.Browsable;
        }

        private static string DisplayName(PropertyInfo p)
        {
            var attr = p.GetCustomAttribute<DisplayNameAttribute>();
            return attr != null ? attr.DisplayName : p.Name;
        }

        // ---------- Hilfsfunktionen für abgeleitete Klassen ----------

        /// <summary>Wendet einen globalen Schwellwert an: Wert &gt; threshold → weiß.</summary>
        protected static GrayImage ApplyThreshold(GrayImage gray, int threshold)
        {
            var result = gray.CreateEmptyLike();
            var src = gray.Pixels;
            var dst = result.Pixels;
            for (int i = 0; i < src.Length; i++) dst[i] = src[i] > threshold ? (byte)255 : (byte)0;
            return result;
        }

        /// <summary>
        /// Kontrastspreizung: Die dunkelsten bzw. hellsten <paramref name="clipPercent"/> Prozent
        /// der Pixel werden auf 0 bzw. 255 gesetzt, der Rest linear dazwischen verteilt.
        /// Hilft vor allem bei zu dunklen oder zu hellen Fotos.
        /// </summary>
        protected static GrayImage StretchContrast(GrayImage gray, double clipPercent)
        {
            int[] hist = gray.Histogram();
            long total = gray.Pixels.Length;
            long clip = (long)(total * clipPercent / 100.0);

            int lo = 0; long acc = 0;
            while (lo < 255 && acc + hist[lo] <= clip) acc += hist[lo++];
            int hi = 255; acc = 0;
            while (hi > 0 && acc + hist[hi] <= clip) acc += hist[hi--];
            if (hi - lo < 10) return gray; // fast einfarbig: nicht verändern

            var lut = new byte[256];
            for (int v = 0; v < 256; v++)
            {
                int n = (v - lo) * 255 / (hi - lo);
                lut[v] = (byte)(n < 0 ? 0 : n > 255 ? 255 : n);
            }
            var result = gray.CreateEmptyLike();
            var s = gray.Pixels; var d = result.Pixels;
            for (int i = 0; i < s.Length; i++) d[i] = lut[s[i]];
            return result;
        }

        /// <summary>Rechnet eine Fenstergröße in einen Radius um (mindestens 1).</summary>
        protected static int RadiusFromWindow(int windowSize)
        {
            int r = windowSize / 2;
            return r < 1 ? 1 : r;
        }
    }
}

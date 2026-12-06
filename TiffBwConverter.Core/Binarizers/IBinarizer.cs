using TiffBwConverter.Core.Imaging;

namespace TiffBwConverter.Core.Binarizers
{
    /// <summary>
    /// Gemeinsame Schnittstelle aller Schwarz-Weiß-Verfahren.
    /// Eingabe ist ein Graustufenbild, Ausgabe ein Bild, das nur 0 (schwarz) und 255 (weiß) enthält.
    /// Parameter sind als öffentliche Properties umgesetzt und können z. B. in einem PropertyGrid bearbeitet werden.
    /// </summary>
    public interface IBinarizer
    {
        /// <summary>Kurzer Anzeigename des Verfahrens.</summary>
        string Name { get; }

        /// <summary>Beschreibung, wofür sich das Verfahren eignet.</summary>
        string Description { get; }

        /// <summary>Führt die Binarisierung aus. Das Eingabebild wird nicht verändert.</summary>
        GrayImage Binarize(GrayImage gray);

        /// <summary>Lesbare Zusammenfassung der aktuellen Parameter, z. B. für das Log.</summary>
        string DescribeParameters();

        /// <summary>Kopie mit denselben Parametern (Momentaufnahme für eine Konvertierung).</summary>
        IBinarizer Clone();
    }
}

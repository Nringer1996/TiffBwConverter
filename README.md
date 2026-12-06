# TiffBwConverter

WinForms-Anwendung (C#, .NET Framework 4.7.1), die mehrseitige Farb-TIFF-Dateien in mehrseitige
Schwarz-Weiß-TIFF-Dateien (1 bpp, CCITT Group 4) umwandelt. Mehrere Verfahren stehen zur Auswahl,
die Ergebnisse lassen sich direkt mit dem Original vergleichen.

## Projektmappe

| Projekt | Zweck |
|---|---|
| `TiffBwConverter.Core` | Klassenbibliothek mit der gesamten Konvertierungslogik, ohne WinForms-Bezug. In andere Anwendungen übernehmbar. |
| `TiffBwConverter.App` | WinForms-Oberfläche |
| `Tests/TiffBwConverter.Tests` | Konsolentests (ohne Test-Framework) |
| `Tests/TiffBwConverter.Cli` | Kommandozeilenwerkzeug für Stapeltests |

Öffnen mit Visual Studio 2017 oder neuer: `TiffBwConverter.sln`, Startprojekt `TiffBwConverter.App`.
Es werden keine NuGet-Pakete benötigt.

## Bedienung

**Tab 1 – Konvertierung**
1. Eingabedatei wählen (Schaltfläche, Drag & Drop oder als Kommandozeilenargument)
2. Verfahren wählen, Parameter im Eigenschaftenfeld anpassen (Beschreibung jedes Parameters unten im Feld)
3. **Konvertieren** (ein Verfahren) oder **Alle Verfahren** (alle sechs nacheinander, zum Vergleichen). Mit **Abbrechen** stoppen.
4. **Speichern unter …** speichert das im Vergleich gewählte Ergebnis.
5. Das Protokoll unten zeichnet alle Vorgänge mit Zeitstempel auf.

**Tab 2 – Vergleich** (wird nach der Konvertierung automatisch geöffnet)
- links das Original, rechts das Schwarz-Weiß-Ergebnis
- Blättern mit **← / →** (auch Bild↑/Bild↓, Pos1, Ende)
- „Ergebnis“: zwischen mehreren Konvertierungen wechseln
- „100 % (Pixel 1:1)“: Detailansicht, beide Seiten scrollen synchron

## Verfahren

| Verfahren | Typ | Stärken | Schwächen |
|---|---|---|---|
| Sauvola | adaptiv | Text, schlechte Scans, Schatten, Vergilbung, geringer Kontrast | helle Schrift auf dunklem Grund nur als Umriss |
| Bradley | adaptiv | wie Sauvola, etwas kräftiger | wie Sauvola |
| Otsu | global, automatisch | saubere Dokumente, helle Schrift auf dunklem Grund | Schatten, ungleichmäßige Beleuchtung |
| Fester Schwellwert | global | vorhersagbar, manuell steuerbar | wie Otsu, Wert muss passen |
| Floyd-Steinberg | Dithering | Fotos, Verläufe | Text etwas ausgefranst, größere Dateien |
| Atkinson | Dithering | Fotos, kontrastreicher | feine Grautöne gehen verloren |

Sauvola und Bradley haben zusätzlich **Mindestkontrast** und **Dunkelgrenze**: Strukturlose Flächen
werden einheitlich weiß oder schwarz gesetzt, statt Rauschen zu erzeugen. Papier im Schatten bleibt so weiß,
ein Nachthimmel wird schwarz.

## Bibliothek in anderen Anwendungen nutzen

```csharp
using TiffBwConverter.Core;
using TiffBwConverter.Core.Binarizers;

// Ganze Datei
TiffBwConversion.ConvertFile(@"C:\in\farbe.tif", @"C:\out\sw.tif", new SauvolaBinarizer { WindowSize = 41, K = 0.25 });

// Einzelne Seite (System.Drawing.Bitmap → 1-bpp-Bitmap)
using (Bitmap bw = TiffBwConversion.ConvertPage(colorBitmap, new OtsuBinarizer())) { … }
```

Eigene Verfahren: Klasse von `BinarizerBase` ableiten (oder `IBinarizer` umsetzen) und in
`BinarizerCatalog.CreateAll()` eintragen. Öffentliche Properties erscheinen automatisch im Eigenschaftenfeld.

Wichtige Klassen:
- `Imaging/BitmapConverter` – Bitmap ↔ Graustufen (BT.601) ↔ 1 bpp
- `Tiff/TiffDocument` – mehrseitiges TIFF lesen (Datei wird nicht gesperrt)
- `Tiff/TiffWriter` + `CcittG4Encoder` – eigener, rein verwalteter TIFF-Writer mit CCITT-G4-Kompression
  (unabhängig vom GDI+-Encoder, Auflösung bleibt erhalten)

## Testdaten

`Testdaten/Testdaten_20_Seiten_Farbe.tif`: 20 Seiten, A4 bei 150 dpi, RGB, LZW. Sie enthält Flyer mit
viel Farbe, einen Geschäftsbrief, Tabellen, eine Rechnung mit Stempel, schlechte Scans (vergilbt, schief,
verrauscht), einen Buchscan mit Schatten, eine Kopie mit geringem Kontrast, helle, dunkle und farbenreiche
Fotos, Diagramme, ein Formular mit Kugelschreiber, Textmarker, ein Testchart, eine Zeitungsseite, eine
technische Zeichnung, eine dunkle Präsentationsfolie, einen abfotografierten Kassenbon und eine Seite mit
JPEG-Artefakten. Neu erzeugen: `python generate_testtiff.py` (benötigt Pillow und numpy).

## Tests

`TiffBwConverter.Tests.exe [pfad-zur-farb.tif]` prüft Graustufenumrechnung, alle Verfahren, Otsu,
Parameter-Momentaufnahmen und den TIFF-Rundlauf. Die G4-Ausgabe wurde außerdem pixelgenau mit libtiff
gegengeprüft.

## Arbeiten mit Claude

Projektwissen, Konventionen und Build-/Testbefehle für Claude stehen in `CLAUDE.md`.

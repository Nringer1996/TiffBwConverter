# CLAUDE.md – TiffBwConverter

Anleitung für Claude (und andere Entwickler) zur Arbeit an diesem Projekt.

## Zweck
WinForms-Anwendung, die mehrseitige **Farb-TIFFs** in mehrseitige **Schwarz-Weiß-TIFFs** (1 bpp, CCITT Group 4)
umwandelt. Oberstes Ziel ist die **Bildqualität** der S/W-Seiten. Mehrere Verfahren sind wählbar, das Ergebnis wird
neben dem Original angezeigt (Blättern mit ← / →). Die ursprüngliche Anforderung steht in `Prompt_verbessert.md`,
die Bedienung in `README.md`.

## Technische Rahmenbedingungen (nicht ändern ohne Rückfrage)
- C# mit **LangVersion 7.3**, **.NET Framework 4.7.1**, klassische (nicht SDK-style) `.csproj`-Dateien
- **Keine NuGet-Pakete**, nur `System`, `System.Core`, `System.Drawing`, `System.Windows.Forms`
- Oberfläche, Kommentare, Logtexte und Doku auf **Deutsch**
- `TiffBwConverter.Core` darf **nicht** von WinForms abhängen. Die Bibliothek soll in andere Anwendungen übernehmbar bleiben.

## Struktur
```
TiffBwConverter.sln
TiffBwConverter.Core/            Klassenbibliothek (gesamte Konvertierungslogik)
  TiffBwConversion.cs            Einstieg: ConvertPage, ConvertFile, ConversionResult
  Binarizers/                    IBinarizer, BinarizerBase, 6 Verfahren, BinarizerCatalog
  Imaging/                       GrayImage, IntegralImage, BitmapConverter (Bitmap ↔ Grau ↔ 1 bpp)
  Tiff/                          TiffDocument (lesen), TiffWriter + CcittG4Encoder (schreiben)
TiffBwConverter.App/             WinForms: MainForm (Tab 1 Konvertierung, Tab 2 Vergleich), ImageViewer
Tests/TiffBwConverter.Tests/     Konsolentests ohne Test-Framework (Exitcode 0 = bestanden)
Tests/TiffBwConverter.Cli/       Kommandozeile: <ein.tif> <aus.tif> <verfahren-index 0..5> [schwellwert]
Testdaten/                       Testdaten_20_Seiten_Farbe.tif + generate_testtiff.py (Pillow, numpy)
```

## Bauen und testen
```bat
msbuild TiffBwConverter.sln /p:Configuration=Release
Tests\TiffBwConverter.Tests\bin\Release\TiffBwConverter.Tests.exe Testdaten\Testdaten_20_Seiten_Farbe.tif
```
Ohne Argument sucht der Test die Testdatei relativ unter `..\..\..\Testdaten\`.
Stapeltest aller Verfahren: `TiffBwConverter.Cli.exe <ein.tif> <aus.tif> 0` … `5`.

Unter Linux mit Mono: `xbuild /p:Configuration=Release /p:LangVersion=7.2 TiffBwConverter.sln`. Das alte Mono kennt
C# 7.3 nicht, daher keine Sprachfeatures über 7.2 verwenden. Warnungen „TargetFrameworkVersion v4.7.1 not supported“
von xbuild sind harmlos.

## Arbeitsweise
- Nach jeder Änderung: bauen, Tests mit der Testdatei laufen lassen, bei Algorithmus-Änderungen die Ergebnisse
  **ansehen** (z. B. Seiten 5, 6, 7, 9, 18, 19 mit allen Verfahren vergleichen). Die Zahlen allein reichen nicht.
- Qualitätsänderungen an Verfahren immer gegen den Regressionstest „Text im Schatten schwarz, Hintergrund weiß“ prüfen.
- Kleine, nachvollziehbare Commits mit deutscher Beschreibung.

## Neues Verfahren hinzufügen
1. Klasse in `Binarizers/` von `BinarizerBase` (oder `ErrorDiffusionBinarizer`) ableiten
2. `Name`, `Description`, `Binarize(GrayImage)` umsetzen. Ergebnis enthält nur 0 und 255.
3. Parameter als öffentliche Properties mit `[Category]`, `[DisplayName]`, `[Description]`, `[DefaultValue]` und
   Wertebereichsprüfung im Setter. Sie erscheinen automatisch im PropertyGrid und im Log.
4. In `BinarizerCatalog.CreateAll()` eintragen, `Tests/…/CoreTests.cs` ergänzen

## Wichtige Details und Stolperstellen
- **TIFF schreiben** läuft bewusst über den eigenen `TiffWriter`/`CcittG4Encoder`, nicht über GDI+ `SaveAdd`
  (unter Mono nicht umgesetzt, Ergebnis plattformunabhängig). Die G4-Ausgabe wurde pixelgenau gegen libtiff geprüft.
  Änderungen am Encoder erneut so prüfen (z. B. Python/Pillow: Datei öffnen und Pixel vergleichen).
- Photometric = WhiteIsZero, FillOrder = 1, eine Strip pro Seite, DPI aus der Quelle.
- `TiffDocument` liest die Datei in den Speicher (keine Dateisperre) und ist **nicht threadsicher**: pro Thread
  eine eigene Instanz verwenden.
- `ConvertFile` klont das Verfahren (`IBinarizer.Clone()`). Parameteränderungen während/nach der Konvertierung
  beeinflussen das Ergebnis nicht.
- `ImageViewer.Image` übernimmt keine Verantwortung für `Dispose`. Die Seiten eines `ConversionResult` gehören dem
  Ergebnis, die angezeigte Originalseite gibt `MainForm` frei.
- Sauvola/Bradley: Parameter **Mindestkontrast** und **Dunkelgrenze** verhindern Rauschen in strukturlosen
  Flächen. Bekannte Grenze: helle Schrift auf dunklem Grund erscheint nur als Umriss (dafür Otsu).
- Layout in `MainForm` mit `TableLayoutPanel` statt `SplitContainer` (`SplitterDistance` vor dem ersten Layout
  wird abgeschnitten).
- Die Testdatei ist ca. 49 MB groß (knapp unter der GitHub-Warnschwelle von 50 MB). Bei Änderungen am
  Generator die Größe im Blick behalten oder Git LFS einführen.

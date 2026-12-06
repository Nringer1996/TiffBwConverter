# Prompt: WinForms-Tool „Farb-TIFF → Schwarz-Weiß-TIFF“

## 1. Rolle und Ziel
Du bist ein erfahrener C#-/.NET-Entwickler mit Erfahrung in Bildverarbeitung.
Erstelle eine Desktop-Anwendung, die eine **mehrseitige TIFF-Datei mit Farbbildern** in eine **mehrseitige TIFF-Datei mit Schwarz-Weiß-Bildern (1 Bit pro Pixel)** umwandelt.
Oberstes Qualitätsziel ist die **Bildqualität der Schwarz-Weiß-Seiten** (Lesbarkeit von Text, Erhalt von Linien und Tabellen, brauchbare Darstellung von Fotos).

## 2. Technische Rahmenbedingungen
- WinForms-Anwendung in **C#**, Zielframework **.NET Framework 4.7.1**
- Keine externen Bibliotheken nötig; Bildzugriff über `System.Drawing` (GDI+)
- Ausgabe: mehrseitiges TIFF, 1 bpp, verlustfreie Kompression (CCITT Group 4), Auflösung (DPI) der Quelle bleibt erhalten
- Die Konvertierung läuft im Hintergrund, die Oberfläche bleibt bedienbar (Fortschrittsanzeige)

## 3. Konvertierungsverfahren
Biete **mehrere Verfahren zur Auswahl** an, damit die Ergebnisse verglichen werden können, mindestens:

| Verfahren | Typ | Geeignet für |
|---|---|---|
| Fester Schwellwert (einstellbar) | global | saubere Dokumente |
| Otsu | global, automatisch | Dokumente mit gleichmäßigem Hintergrund |
| Sauvola | adaptiv (lokal) | Scans mit Schatten, Vergilbung, ungleichmäßiger Beleuchtung |
| Bradley-Roth | adaptiv (lokal), schnell | wie Sauvola, gröbere Abstufung |
| Floyd-Steinberg-Dithering | Fehlerdiffusion | Fotos, Verläufe |
| Atkinson-Dithering | Fehlerdiffusion, kontrastreich | Fotos, Grafiken |

Parameter der Verfahren (z. B. Schwellwert, Fenstergröße) sollen in der Oberfläche einstellbar sein und sinnvolle Standardwerte haben.

## 4. Benutzeroberfläche
Die Anwendung besteht aus einem Tab-Control mit zwei Registerkarten.

**Tab 1 – Konvertierung**
1. Eingabedatei wählen (Dateidialog)
2. Konvertierungsverfahren wählen und Parameter einstellen
3. Konvertierung starten (mit Fortschrittsanzeige, abbrechbar)
4. Konvertierte Datei speichern (Dateidialog)
5. Im unteren Bereich ein **Log-Feld**, das alle Vorgänge mit Zeitstempel protokolliert (Datei geladen, Seitenzahl, Verfahren und Parameter, Dauer, Fehler, Speichern)

**Tab 2 – Vergleich**
- Nach Abschluss der Konvertierung wechselt die Anwendung **automatisch** zu Tab 2
- Original (links) und Schwarz-Weiß-Ergebnis (rechts) werden **nebeneinander** angezeigt
- Mit den Tasten **Pfeil links / Pfeil rechts** blättert man durch die Seiten; beide Seiten zeigen immer dieselbe Seitennummer
- Anzeige „Seite x von n“
- Wurden mehrere Verfahren nacheinander ausgeführt, kann man zwischen deren Ergebnissen umschalten

## 5. Code-Struktur
- Die Konvertierungslogik liegt in einer **eigenen Klassenbibliothek**, unabhängig von WinForms, damit sie später in andere Anwendungen übernommen werden kann
- Jedes Verfahren ist eine eigene Klasse hinter einer gemeinsamen Schnittstelle
- Lesen und Schreiben von TIFF-Dateien in eigenen Hilfsklassen
- Kommentare und Bezeichner verständlich; kurze README mit Aufbau und Build-Anleitung

## 6. Testdaten (Zusatzaufgabe)
Erstelle eine mehrseitige Farb-TIFF-Datei mit **20 unterschiedlichen Seiten** für einen ersten Test, unter anderem:
viel Farbe, wenig Farbe, schlechte Scanqualität (Rauschen, Unschärfe, Schatten, Vergilbung), helle Fotos, dunkle Fotos, Tabellen, farbige Formulare, Text auf farbigem Hintergrund, Diagramme, Stempel und Markierungen.

## 7. Lieferumfang
1. Visual-Studio-Projektmappe (Anwendung + Klassenbibliothek), kompilierbar
2. README
3. Test-TIFF mit 20 Seiten

## 8. Vorgehen
Erstelle zuerst einen Umsetzungsplan. Führe ihn in Schritten aus und prüfe nach jedem Schritt das Zwischenergebnis (Kompilieren, Testlauf mit den Testdaten, Sichtprüfung der Ergebnisse).

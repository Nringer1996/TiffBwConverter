"""
Erzeugt eine mehrseitige Farb-TIFF-Datei mit 20 unterschiedlichen Testseiten
(A4 bei 150 dpi, RGB, LZW-komprimiert) für den Test der S/W-Konvertierung.

Aufruf:  python generate_testtiff.py [ausgabe.tif]
Benötigt: Pillow, numpy (pip install pillow numpy)
"""
import io
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

W, H, DPI = 1240, 1754, 150
RNG = np.random.default_rng(42)

FONT_DIRS = ["/usr/share/fonts/truetype/dejavu", "C:/Windows/Fonts"]


def font(name="DejaVuSans", size=24):
    candidates = {
        "DejaVuSans": ["DejaVuSans.ttf", "arial.ttf"],
        "DejaVuSans-Bold": ["DejaVuSans-Bold.ttf", "arialbd.ttf"],
        "DejaVuSerif": ["DejaVuSerif.ttf", "times.ttf"],
        "DejaVuSerif-Bold": ["DejaVuSerif-Bold.ttf", "timesbd.ttf"],
        "DejaVuSansMono": ["DejaVuSansMono.ttf", "consola.ttf"],
    }[name]
    for d in FONT_DIRS:
        for c in candidates:
            p = os.path.join(d, c)
            if os.path.exists(p):
                return ImageFont.truetype(p, size)
    return ImageFont.load_default()


TEXT = (
    "Die Umstellung auf das neue Archivsystem erfolgt schrittweise. Alle eingehenden "
    "Dokumente werden zunächst gescannt, anschließend geprüft und danach in die "
    "elektronische Akte übernommen. Bitte achten Sie darauf, dass Belege vollständig "
    "und gut lesbar sind. Rückfragen richten Sie bitte an die zuständige Sachbearbeitung. "
    "Für Unterlagen mit farbigen Markierungen, Stempeln oder handschriftlichen Vermerken "
    "gilt, dass diese Hinweise auch in der Schwarz-Weiß-Fassung erkennbar bleiben müssen. "
    "Größere Pläne und Fotos werden gesondert behandelt."
)


def wrap(draw, text, fnt, width):
    lines, line = [], ""
    for word in text.split():
        test = (line + " " + word).strip()
        if draw.textlength(test, font=fnt) <= width:
            line = test
        else:
            lines.append(line)
            line = word
    if line:
        lines.append(line)
    return lines


def paragraph(draw, xy, text, fnt, width, fill=(20, 20, 20), spacing=1.35, repeat=1):
    x, y = xy
    for _ in range(repeat):
        for ln in wrap(draw, text, fnt, width):
            draw.text((x, y), ln, font=fnt, fill=fill)
            y += int(fnt.size * spacing)
        y += int(fnt.size * 0.6)
    return y


def header(img, nr, title, dark=False):
    d = ImageDraw.Draw(img)
    col = (230, 230, 230) if dark else (90, 90, 90)
    d.text((40, 20), f"Testseite {nr:02d}: {title}", font=font("DejaVuSans", 18), fill=col)


def smooth_noise(h, w, scale, seed_shift=0):
    small = RNG.random((max(2, h // scale), max(2, w // scale)))
    im = Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return np.asarray(im.filter(ImageFilter.GaussianBlur(scale / 3))).astype(np.float32) / 255.0


def add_noise(img, sigma):
    a = np.asarray(img).astype(np.float32)
    a += RNG.normal(0, sigma, a.shape)
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def handwriting(draw, x, y, length, color, width=3, amp=10):
    pts = []
    t = 0.0
    while t < length:
        pts.append((x + t, y + amp * math.sin(t / 7.0) * math.sin(t / 23.0) + RNG.normal(0, 1.2)))
        t += 2.5
    draw.line(pts, fill=color, width=width, joint="curve")


def table(draw, x, y, cols, rows, colw, rowh, head_bg, head_fg, zebra, fnt, data=None):
    for r in range(rows):
        bg = head_bg if r == 0 else (zebra[r % 2] if zebra else (255, 255, 255))
        draw.rectangle([x, y + r * rowh, x + cols * colw, y + (r + 1) * rowh], fill=bg)
        for c in range(cols):
            txt = data(r, c) if data else ("Spalte %d" % (c + 1) if r == 0 else "%d,%02d" % (r * 17 + c * 3, (r * c) % 100))
            draw.text((x + c * colw + 10, y + r * rowh + (rowh - fnt.size) // 2), txt, font=fnt,
                      fill=head_fg if r == 0 else (20, 20, 20))
    for r in range(rows + 1):
        draw.line([x, y + r * rowh, x + cols * colw, y + r * rowh], fill=(120, 120, 120), width=1)
    for c in range(cols + 1):
        draw.line([x + c * colw, y, x + c * colw, y + rows * rowh], fill=(120, 120, 120), width=1)


def landscape(w, h, bright=1.0, night=False):
    """Synthetisches 'Foto': Himmel, Hügel, Wiese, Bäume."""
    yy = np.linspace(0, 1, h)[:, None]
    img = np.zeros((h, w, 3), np.float32)
    if night:
        sky = np.array([10, 15, 40]) * (1 - yy) + np.array([30, 30, 60]) * yy
    else:
        sky = np.array([90, 150, 230]) * (1 - yy) + np.array([200, 225, 250]) * yy
    img[:] = sky[:, None, :] if sky.ndim == 2 else sky
    img = np.broadcast_to(sky[:, None, :], (h, w, 3)).copy()
    clouds = smooth_noise(h, w, 60)
    if not night:
        img += (np.clip(clouds - 0.55, 0, 1) * 400)[..., None]
    xs = np.arange(w)
    for i, (base, amp, col) in enumerate([(0.55, 0.08, (70, 120, 60)), (0.68, 0.06, (50, 100, 40)), (0.8, 0.04, (90, 140, 50))]):
        ridge = (base + amp * np.sin(xs / w * 6.3 * (i + 1) + i) + 0.02 * np.sin(xs / 13.0)) * h
        mask = np.arange(h)[:, None] > ridge[None, :]
        tex = smooth_noise(h, w, 8)[..., None] * 60 - 30
        c = np.array(col, np.float32) * (0.25 if night else 1.0)
        img = np.where(mask[..., None], c + tex, img)
    img *= bright
    if bright > 1:
        img = 255 - (255 - np.clip(img, 0, 255)) * (1 / bright)
    return np.clip(img, 0, 255).astype(np.uint8)


# ---------------------------------------------------------------------------
# Seiten
# ---------------------------------------------------------------------------
def p01():
    img = Image.new("RGB", (W, H), (255, 255, 255)); d = ImageDraw.Draw(img)
    colors = [(230, 40, 50), (250, 180, 0), (40, 160, 70), (30, 110, 200), (150, 60, 170), (240, 110, 30)]
    for i, c in enumerate(colors):
        d.rectangle([0, 80 + i * 270, W, 80 + (i + 1) * 270], fill=c)
        txtcol = (255, 255, 255) if sum(c) < 400 else (30, 30, 30)
        d.text((80, 130 + i * 270), ["SOMMERFEST", "Eintritt frei", "Musik & Tanz", "Kinderprogramm", "Tombola", "Ab 14 Uhr"][i],
               font=font("DejaVuSans-Bold", 78), fill=txtcol)
        d.ellipse([W - 330, 100 + i * 270, W - 110, 320 + i * 270], fill=colors[(i + 3) % 6])
    header(img, 1, "Viel Farbe – Flyer, Text auf farbigem Grund", dark=False)
    return img


def p02():
    img = Image.new("RGB", (W, H), (255, 255, 255)); d = ImageDraw.Draw(img)
    d.ellipse([90, 90, 190, 190], fill=(0, 90, 170)); d.text((210, 110), "Muster GmbH", font=font("DejaVuSans-Bold", 44), fill=(0, 90, 170))
    f = font("DejaVuSerif", 24)
    y = 320
    for ln in ["Muster GmbH · Hauptstraße 1 · 12345 Beispielstadt", "", "Firma", "Beispiel AG", "Am Markt 7", "54321 Musterort"]:
        d.text((110, y), ln, font=font("DejaVuSans", 16) if "·" in ln else f, fill=(30, 30, 30)); y += 34
    d.text((110, 620), "Betreff: Umstellung des Dokumentenarchivs", font=font("DejaVuSerif-Bold", 26), fill=(0, 0, 0))
    y = paragraph(d, (110, 700), "Sehr geehrte Damen und Herren,", f, 1000)
    y = paragraph(d, (110, y + 10), TEXT, f, 1020, repeat=2)
    d.text((110, y + 30), "Mit freundlichen Grüßen", font=f, fill=(20, 20, 20))
    handwriting(d, 110, y + 130, 300, (20, 40, 160), width=3, amp=14)
    d.text((110, y + 180), "Erika Beispiel, Leitung Verwaltung", font=f, fill=(20, 20, 20))
    header(img, 2, "Wenig Farbe – Geschäftsbrief mit blauem Logo und Unterschrift")
    return img


def p03():
    img = Image.new("RGB", (W, H), (255, 255, 255)); d = ImageDraw.Draw(img)
    d.text((80, 90), "Quartalsübersicht 2026", font=font("DejaVuSans-Bold", 40), fill=(20, 40, 90))
    table(d, 80, 180, 6, 30, 180, 44, (20, 50, 110), (255, 255, 255), [(235, 242, 252), (255, 255, 255)], font("DejaVuSans", 20))
    table(d, 80, 1560, 4, 3, 270, 44, (200, 30, 30), (255, 255, 255), [(255, 235, 235), (255, 250, 250)], font("DejaVuSans", 20))
    header(img, 3, "Tabelle – dunkle Kopfzeile, farbige Zebrastreifen")
    return img


def p04():
    img = Image.new("RGB", (W, H), (255, 255, 255)); d = ImageDraw.Draw(img)
    d.text((80, 90), "RECHNUNG Nr. 2026-1147", font=font("DejaVuSans-Bold", 42), fill=(0, 0, 0))
    paragraph(d, (80, 180), "Leistungszeitraum November 2026. Zahlbar innerhalb von 14 Tagen ohne Abzug.", font("DejaVuSans", 22), 1000)
    names = ["Position", "Beschreibung", "Menge", "Betrag"]
    items = ["Beratung", "Installation", "Schulung", "Wartung", "Material", "Fahrtkosten", "Lizenz", "Support"]
    table(d, 80, 300, 4, 10, 270, 48, (230, 230, 230), (0, 0, 0), None, font("DejaVuSans", 21),
          data=lambda r, c: names[c] if r == 0 else [str(r), items[(r - 1) % 8], str(r * 2), "%d,00 €" % (r * 135)][c])
    d.text((800, 840), "Summe: 6.075,00 €", font=font("DejaVuSans-Bold", 30), fill=(0, 0, 0))
    stamp = Image.new("RGBA", (620, 230), (0, 0, 0, 0)); sd = ImageDraw.Draw(stamp)
    sd.rounded_rectangle([5, 5, 615, 225], 20, outline=(200, 20, 30, 220), width=10)
    sd.text((60, 50), "BEZAHLT", font=font("DejaVuSans-Bold", 110), fill=(200, 20, 30, 200))
    stamp = stamp.rotate(18, expand=True)
    img.paste(stamp, (380, 1000), stamp)
    d.text((80, 1500), "Geprüft:", font=font("DejaVuSans", 24), fill=(0, 0, 0))
    handwriting(d, 200, 1515, 260, (0, 120, 40), 3)
    header(img, 4, "Rechnung mit Tabelle und rotem Stempel (überlagert)")
    return img


def scanned(img, yellow=True, noise=10, blur=1.2, angle=1.3, stains=True):
    if yellow:
        a = np.asarray(img).astype(np.float32)
        tint = np.array([0.97, 0.92, 0.78])
        a = a * tint
        a *= (0.88 + 0.12 * smooth_noise(H, W, 200))[..., None]
        img = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    if stains:
        d = ImageDraw.Draw(img, "RGBA")
        for _ in range(3):
            x, y, r = RNG.integers(100, W - 200), RNG.integers(200, H - 200), RNG.integers(40, 110)
            d.ellipse([x, y, x + r * 2, y + r * 1.6], fill=(150, 110, 40, 45))
    img = img.rotate(angle, resample=Image.BICUBIC, fillcolor=(60, 60, 60))
    img = img.filter(ImageFilter.GaussianBlur(blur))
    return add_noise(img, noise)


def p05():
    img = Image.new("RGB", (W, H), (255, 255, 255)); d = ImageDraw.Draw(img)
    d.text((100, 100), "Aktenvermerk vom 12. März 1987", font=font("DejaVuSerif-Bold", 34), fill=(30, 30, 30))
    paragraph(d, (100, 200), TEXT, font("DejaVuSerif", 22), 1040, fill=(40, 40, 40), repeat=5)
    img = scanned(img, noise=14, blur=1.4, angle=1.6)
    header(img, 5, "Schlechter Scan – vergilbt, verrauscht, unscharf, schief, Flecken")
    return img


def p06():
    img = Image.new("RGB", (W, H), (250, 248, 240)); d = ImageDraw.Draw(img)
    d.text((140, 100), "Kapitel 4 – Ergebnisse", font=font("DejaVuSerif-Bold", 36), fill=(20, 20, 20))
    paragraph(d, (140, 200), TEXT, font("DejaVuSerif", 23), 980, repeat=6)
    a = np.asarray(img).astype(np.float32)
    xs = np.linspace(0, 1, W)
    shade = 0.25 + 0.75 * np.clip(xs / 0.35, 0, 1) ** 0.7       # Buchrücken links dunkel
    ys = np.linspace(0, 1, H)
    shade = shade[None, :] * (0.85 + 0.15 * np.sin(ys * 3.1)[:, None])
    a *= shade[..., None]
    img = add_noise(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)), 6)
    header(img, 6, "Buchscan mit starkem Schatten am Rand (ungleichmäßige Beleuchtung)", dark=True)
    return img


def p07():
    img = Image.new("RGB", (W, H), (175, 172, 168)); d = ImageDraw.Draw(img)
    d.text((100, 100), "KOPIE – Protokoll der Sitzung", font=font("DejaVuSans-Bold", 34), fill=(110, 108, 105))
    paragraph(d, (100, 200), TEXT, font("DejaVuSans", 21), 1040, fill=(115, 112, 110), repeat=6)
    img = add_noise(img.filter(ImageFilter.GaussianBlur(0.9)), 9)
    header(img, 7, "Sehr geringer Kontrast – graue Schrift auf grauem Papier (Kopie)")
    return img


def p08():
    a = landscape(W, H - 80, bright=1.8)
    img = Image.new("RGB", (W, H), (255, 255, 255)); img.paste(Image.fromarray(a), (0, 80))
    d = ImageDraw.Draw(img); d.ellipse([900, 200, 1100, 400], fill=(255, 255, 240))
    header(img, 8, "Helles, überbelichtetes Foto (Landschaft)")
    return img


def p09():
    a = landscape(W, H - 80, bright=0.55, night=True)
    img = Image.new("RGB", (W, H), (0, 0, 0)); img.paste(Image.fromarray(a), (0, 80))
    d = ImageDraw.Draw(img)
    d.ellipse([950, 180, 1080, 310], fill=(230, 230, 200))
    for _ in range(60):                       # beleuchtete Fenster
        x, y = RNG.integers(50, W - 50), RNG.integers(1100, 1600)
        d.rectangle([x, y, x + 10, y + 14], fill=(255, 200, 90))
    for _ in range(150):
        x, y = RNG.integers(0, W), RNG.integers(90, 700)
        d.point((x, y), fill=(200, 200, 220))
    img = add_noise(img, 7)
    header(img, 9, "Dunkles Foto (Nachtaufnahme, Rauschen)", dark=True)
    return img


def p10():
    h = H - 80
    base = smooth_noise(h, W, 25)
    hue = smooth_noise(h, W, 12)
    yy = np.linspace(0, 1, h)[:, None]
    green = np.stack([60 + 40 * base, 130 + 60 * base, 40 + 20 * base], -1)
    img_a = np.broadcast_to(green, (h, W, 3)).copy()
    sky = (yy < 0.25)
    img_a[sky[:, 0]] = [120, 180, 240]
    pil = Image.fromarray(np.clip(img_a, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(pil)
    palette = [(230, 30, 60), (250, 210, 0), (250, 250, 250), (160, 60, 200), (255, 120, 0), (40, 90, 230)]
    for _ in range(900):
        y = int(h * 0.25 + (RNG.random() ** 0.7) * h * 0.75)
        x = RNG.integers(0, W)
        r = int(4 + 18 * (y / h))
        d.ellipse([x - r, y - r, x + r, y + r], fill=palette[RNG.integers(len(palette))])
        d.ellipse([x - r // 3, y - r // 3, x + r // 3, y + r // 3], fill=(250, 200, 30))
    img = Image.new("RGB", (W, H), (255, 255, 255)); img.paste(pil.filter(ImageFilter.GaussianBlur(1)), (0, 80))
    header(img, 10, "Farbenreiches Foto (Blumenwiese)")
    return img


def p11():
    img = Image.new("RGB", (W, H), (240, 235, 225))
    a = np.asarray(img).astype(np.float32)
    yy, xx = np.mgrid[0:H, 0:W]
    for cx, cy, r, col in [(420, 800, 230, (220, 40, 30)), (760, 760, 210, (250, 170, 20)), (600, 1050, 240, (110, 180, 40)),
                           (880, 1080, 190, (130, 30, 110)), (330, 1120, 170, (250, 220, 60))]:
        dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / r
        m = dist < 1
        light = np.clip(1.15 - 0.9 * np.sqrt(((xx - cx + r * 0.35) ** 2 + (yy - cy + r * 0.35) ** 2)) / r / 1.4, 0.25, 1.15)
        for k in range(3):
            a[..., k] = np.where(m, col[k] * light, a[..., k])
    shadow = np.exp(-(((yy - 1330) / 60.0) ** 2)) * (np.abs(xx - 600) < 450)
    a *= (1 - 0.4 * shadow)[..., None]
    img = add_noise(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), 4)
    header(img, 11, "Stillleben – Farbflächen mit Schattierung (Obst)")
    return img


def p12():
    img = Image.new("RGB", (W, H), (255, 255, 255)); d = ImageDraw.Draw(img)
    d.text((80, 90), "Umsatz nach Region", font=font("DejaVuSans-Bold", 38), fill=(0, 0, 0))
    cols = [(200, 60, 60), (60, 150, 60), (60, 90, 200), (200, 160, 40), (150, 70, 160)]  # teils gleich hell
    vals = [420, 380, 510, 290, 450]
    for i, v in enumerate(vals):
        d.rectangle([140 + i * 200, 800 - v, 280 + i * 200, 800], fill=cols[i])
        d.text((160 + i * 200, 815), "R%d" % (i + 1), font=font("DejaVuSans", 22), fill=(0, 0, 0))
    d.line([120, 800, 1140, 800], fill=(0, 0, 0), width=2); d.line([120, 250, 120, 800], fill=(0, 0, 0), width=2)
    start = 0
    for i, v in enumerate(vals):
        ext = 360 * v / sum(vals)
        d.pieslice([300, 950, 900, 1550], start, start + ext, fill=cols[i], outline=(255, 255, 255), width=3)
        start += ext
    for i in range(5):
        d.rectangle([960, 1050 + i * 60, 1000, 1090 + i * 60], fill=cols[i])
        d.text((1015, 1055 + i * 60), "Region %d" % (i + 1), font=font("DejaVuSans", 22), fill=(0, 0, 0))
    header(img, 12, "Diagramme – Farben mit ähnlicher Helligkeit (Rot/Grün)")
    return img


def p13():
    img = Image.new("RGB", (W, H), (255, 255, 255)); d = ImageDraw.Draw(img)
    d.rectangle([0, 80, W, 200], fill=(0, 100, 80))
    d.text((60, 110), "Antrag auf Urlaub", font=font("DejaVuSans-Bold", 46), fill=(255, 255, 255))
    f = font("DejaVuSans", 22)
    for i, lab in enumerate(["Name", "Vorname", "Abteilung", "Personalnummer", "Von", "Bis", "Vertretung"]):
        y = 260 + i * 110
        d.text((80, y), lab, font=f, fill=(0, 80, 60))
        d.rectangle([380, y - 10, 1150, y + 50], fill=(220, 238, 250), outline=(120, 160, 200))
        handwriting(d, 400, y + 22, 200 + 60 * (i % 4), (20, 30, 150), 3, 9)
    for i, lab in enumerate(["Erholungsurlaub", "Sonderurlaub", "Gleitzeit"]):
        y = 1080 + i * 60
        d.rectangle([80, y, 112, y + 32], outline=(0, 0, 0), width=2)
        d.text((130, y), lab, font=f, fill=(0, 0, 0))
    d.line([86, 1086, 106, 1106], fill=(20, 30, 150), width=4); d.line([106, 1086, 86, 1106], fill=(20, 30, 150), width=4)
    d.rectangle([80, 1350, 1150, 1600], fill=(255, 248, 200), outline=(220, 180, 0))
    d.text((100, 1370), "Nur für interne Vermerke", font=f, fill=(160, 120, 0))
    handwriting(d, 120, 1470, 500, (200, 0, 0), 3, 12)
    header(img, 13, "Formular – farbige Felder, blauer Kugelschreiber, Ankreuzfelder")
    return img


def p14():
    img = Image.new("RGB", (W, H), (255, 255, 255)); d = ImageDraw.Draw(img, "RGBA")
    f = font("DejaVuSerif", 24)
    d.text((100, 100), "Entwurf – bitte prüfen", font=font("DejaVuSerif-Bold", 34), fill=(0, 0, 0))
    y = 200
    lines = wrap(d, TEXT + " " + TEXT + " " + TEXT, f, 1030)
    marks = [(255, 240, 0, 110), (80, 240, 80, 110), (255, 80, 200, 100), (80, 200, 255, 110)]
    for i, ln in enumerate(lines):
        if i % 3 == 1:
            wln = d.textlength(ln, font=f)
            d.rectangle([96, y - 2, 104 + wln * 0.7, y + 30], fill=marks[i % 4])
        d.text((100, y), ln, font=f, fill=(25, 25, 25))
        if i % 5 == 3:
            d.line([100, y + 15, 450, y + 15], fill=(220, 0, 0, 255), width=3)
            handwriting(d, 600, y - 10, 200, (220, 0, 0), 3, 6)
        y += 36
    d.text((100, y + 40), "Anmerkung:", font=font("DejaVuSans-Bold", 24), fill=(220, 0, 0))
    handwriting(d, 280, y + 55, 600, (220, 0, 0), 3, 10)
    header(img, 14, "Text mit Textmarker (gelb, grün, pink, blau) und roten Korrekturen")
    return img


def p15():
    img = Image.new("RGB", (W, H), (255, 255, 255)); d = ImageDraw.Draw(img)
    d.text((60, 90), "Testchart", font=font("DejaVuSans-Bold", 38), fill=(0, 0, 0))
    for i in range(21):                                    # Graukeil
        v = int(255 * i / 20)
        d.rectangle([60 + i * 53, 170, 60 + (i + 1) * 53, 300], fill=(v, v, v))
    gx = np.linspace(0, 1, 1120)
    for row, (c1, c2) in enumerate([((255, 0, 0), (0, 0, 255)), ((255, 255, 0), (0, 128, 0)), ((0, 255, 255), (255, 0, 255))]):
        grad = (np.outer(1 - gx, c1) + np.outer(gx, c2)).astype(np.uint8)
        strip = np.repeat(grad[None, :, :], 90, axis=0)
        img.paste(Image.fromarray(strip), (60, 340 + row * 110))
    for i in range(30):                                    # feine Linien
        w = 1 + i % 3
        d.line([60 + i * 18, 720, 60 + i * 18, 900], fill=(0, 0, 0), width=w)
    for i in range(1, 40):
        d.line([640, 720, 640 + int(500 * math.cos(i / 25)), 720 + int(180 * math.sin(i / 25))], fill=(0, 0, 160), width=1)
    y = 960
    for size in [8, 9, 10, 11, 12, 14, 18, 24]:
        f = font("DejaVuSans", int(size * DPI / 72))
        d.text((60, y), "%d pt: Schriftprobe ÄÖÜ äöüß 0123456789 – Lesbarkeit kleiner Schrift" % size, font=f, fill=(0, 0, 0))
        y += int(size * DPI / 72 * 1.5)
    for i, col in enumerate([(120, 120, 120), (0, 0, 200), (200, 0, 0), (0, 140, 0), (230, 200, 0)]):
        d.text((60, y + 20 + i * 45), "Farbige 10-pt-Schrift Nr. %d" % (i + 1), font=font("DejaVuSans", 21), fill=col)
    header(img, 15, "Testchart – Graukeil, Farbverläufe, feine Linien, kleine Schrift")
    return img


def p16():
    img = Image.new("RGB", (W, H), (244, 238, 220)); d = ImageDraw.Draw(img)
    d.text((60, 70), "DER BEISPIEL-KURIER", font=font("DejaVuSerif-Bold", 70), fill=(20, 20, 20))
    d.line([60, 170, W - 60, 170], fill=(20, 20, 20), width=3)
    photo = Image.fromarray(landscape(700, 420)).convert("L")
    # Zeitungsraster simulieren
    a = np.asarray(photo).astype(np.float32)
    yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]
    screen = (np.sin(xx * 0.9) * np.sin(yy * 0.9) + 1) * 127
    halftone = np.where(a > screen, 244, 30).astype(np.uint8)
    img.paste(Image.fromarray(halftone).convert("RGB"), (60, 200))
    f = font("DejaVuSerif", 18)
    paragraph(d, (790, 200), TEXT, f, 390, repeat=1)
    for col in range(3):
        paragraph(d, (60 + col * 380, 760), TEXT, f, 350, repeat=3)
    img = add_noise(img.filter(ImageFilter.GaussianBlur(0.6)), 5)
    header(img, 16, "Zeitungsseite – Spalten, gerastertes Foto, gelbliches Papier")
    return img


def p17():
    img = Image.new("RGB", (W, H), (250, 252, 255)); d = ImageDraw.Draw(img)
    for x in range(0, W, 12):
        d.line([x, 80, x, H], fill=(190, 215, 240) if x % 60 else (140, 180, 225), width=1)
    for y in range(80, H, 12):
        d.line([0, y, W, y], fill=(190, 215, 240) if y % 60 else (140, 180, 225), width=1)
    d.rectangle([200, 300, 1000, 1200], outline=(0, 0, 0), width=4)
    d.line([200, 700, 1000, 700], fill=(0, 0, 0), width=2)
    d.line([600, 300, 600, 1200], fill=(0, 0, 0), width=2)
    d.arc([500, 600, 700, 800], 0, 90, fill=(200, 0, 0), width=2)
    for i in range(10):
        d.line([200 + i * 80, 1260, 200 + i * 80, 1290], fill=(0, 0, 200), width=1)
    d.line([200, 1275, 1000, 1275], fill=(0, 0, 200), width=1)
    d.text((520, 1300), "8,00 m", font=font("DejaVuSans", 22), fill=(0, 0, 200))
    d.text((300, 480), "Wohnen 24 m²", font=font("DejaVuSans", 22), fill=(0, 120, 0))
    d.text((700, 480), "Küche 12 m²", font=font("DejaVuSans", 22), fill=(0, 120, 0))
    d.text((300, 920), "Bad 8 m²", font=font("DejaVuSans", 22), fill=(0, 120, 0))
    d.text((680, 920), "Schlafen 16 m²", font=font("DejaVuSans", 22), fill=(0, 120, 0))
    header(img, 17, "Technische Zeichnung – feine Linien auf blauem Millimeterraster")
    return img


def p18():
    img = Image.new("RGB", (W, H), (18, 32, 70)); d = ImageDraw.Draw(img)
    d.text((80, 160), "Projektstatus", font=font("DejaVuSans-Bold", 80), fill=(255, 255, 255))
    d.text((80, 280), "Stand Dezember 2026", font=font("DejaVuSans", 36), fill=(150, 190, 255))
    items = [("Analyse", (60, 200, 120)), ("Konzept", (60, 200, 120)), ("Umsetzung", (250, 190, 40)), ("Test", (230, 80, 80)), ("Einführung", (140, 140, 160))]
    for i, (t, c) in enumerate(items):
        y = 460 + i * 170
        d.ellipse([90, y, 190, y + 100], fill=c)
        d.text((230, y + 20), t, font=font("DejaVuSans", 50), fill=(230, 235, 245))
        d.rectangle([700, y + 30, 700 + 80 * (5 - i), y + 70], fill=c)
    header(img, 18, "Präsentationsfolie – dunkler Hintergrund, helle Schrift", dark=True)
    return img


def p19():
    img = Image.new("RGB", (W, H), (120, 110, 100)); d = ImageDraw.Draw(img)
    rx0, rx1 = 330, 910
    d.rectangle([rx0, 120, rx1, 1700], fill=(248, 246, 238))
    f = font("DejaVuSansMono", 24)
    y = 180
    lines = ["  SUPERMARKT BEISPIEL", "  Filiale 0815", "", "Milch 1,5%          1,19", "Brot                2,49",
             "Äpfel 1kg           2,99", "Käse                3,79", "Kaffee              7,99", "Wasser 6x           2,94",
             "Butter              2,29", "", "SUMME EUR          23,68", "Bar                30,00", "Rückgeld            6,32",
             "", "  Vielen Dank!", "  06.12.2026 14:22"]
    for ln in lines:
        d.text((rx0 + 30, y), ln, font=f, fill=(150, 150, 165))          # verblasster Thermodruck
        y += 44
    a = np.asarray(img).astype(np.float32)
    xx = np.linspace(-1, 1, W)[None, :]; yy = np.linspace(-1, 1, H)[:, None]
    light = 1.15 - 0.55 * np.clip(np.sqrt((xx - 0.4) ** 2 + (yy + 0.3) ** 2), 0, 1.5)
    a *= light[..., None]
    img = add_noise(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.0)), 8)
    header(img, 19, "Abfotografierter Kassenbon – verblasst, ungleichmäßig beleuchtet", dark=True)
    return img


def p20():
    img = Image.new("RGB", (W, H), (255, 255, 255)); d = ImageDraw.Draw(img)
    d.text((80, 90), "Objektbericht Nr. 17", font=font("DejaVuSans-Bold", 40), fill=(150, 30, 30))
    img.paste(Image.fromarray(landscape(540, 400)), (80, 180))
    paragraph(d, (660, 180), TEXT, font("DejaVuSans", 20), 500)
    table(d, 80, 640, 4, 8, 270, 44, (150, 30, 30), (255, 255, 255), [(250, 235, 235), (255, 255, 255)], font("DejaVuSans", 20))
    paragraph(d, (80, 1040), TEXT, font("DejaVuSans", 20), 1080, repeat=3)
    buf = io.BytesIO(); img.save(buf, "JPEG", quality=12); buf.seek(0)   # starke JPEG-Artefakte
    img = Image.open(buf).convert("RGB")
    header(img, 20, "Gemischte Seite (Foto, Text, Tabelle) mit starken JPEG-Artefakten")
    return img


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "Testdaten_20_Seiten_Farbe.tif"
    pages = []
    for i, fn in enumerate([p01, p02, p03, p04, p05, p06, p07, p08, p09, p10,
                            p11, p12, p13, p14, p15, p16, p17, p18, p19, p20], 1):
        img = fn().convert("RGB")
        assert img.size == (W, H), (i, img.size)
        pages.append(img)
        print("Seite %2d erzeugt" % i)
    pages[0].save(out, save_all=True, append_images=pages[1:], compression="tiff_lzw", dpi=(DPI, DPI))
    print("Gespeichert:", out, "%.1f MB" % (os.path.getsize(out) / 1048576))


if __name__ == "__main__":
    main()

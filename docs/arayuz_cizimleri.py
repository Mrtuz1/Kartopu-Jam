# Kar temalı arayüz resimlerini üretir (Pillow). Proje kökünden: python docs/arayuz_cizimleri.py
# Çıktı: Assets/_Project/Resources/UI/*.png (arayüzde 2x, yani yarı boyda gösterilir)
import math, os, random
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "_Project", "Resources", "UI")
S = 3                              # kenarlar yumuşak olsun: büyük çizip küçült
NAVY = (17, 32, 66, 255)
SNOW = (255, 255, 255, 255)
SHADE = (196, 219, 244, 255)
random.seed(7)


def save(image, name):
    os.makedirs(OUT, exist_ok=True)
    image.resize((image.width // S, image.height // S), Image.LANCZOS).save(os.path.join(OUT, name))


def canvas(w, h):
    return Image.new("RGBA", (w * S, h * S), (0, 0, 0, 0))


def grow(mask, px):
    """Maskeyi px kadar şişir (kontur için)."""
    return mask.filter(ImageFilter.GaussianBlur(px / 2.0)).point(lambda v: 255 if v > 6 else 0)


def outlined(shape, fill, line):
    """shape maskesini dolgu + koyu kontur olarak boyar (maske kenardan en az line içeride olmalı)."""
    out = Image.new("RGBA", shape.size, (0, 0, 0, 0))
    out.paste(Image.new("RGBA", shape.size, NAVY), (0, 0), grow(shape, line * S))
    out.paste(fill, (0, 0), shape)
    return out


def vertical(size, stops):
    """Dikey renk geçişi: stops = [(oran, renk), ...]"""
    strip = Image.new("RGBA", (1, size[1]))
    for y in range(size[1]):
        t = y / max(size[1] - 1, 1)
        for (a, ca), (b, cb) in zip(stops, stops[1:]):
            if a <= t <= b:
                u = (t - a) / max(b - a, 1e-6)
                strip.putpixel((0, y), tuple(int(ca[i] + (cb[i] - ca[i]) * u) for i in range(4)))
    return strip.resize(size)


def button():
    # 9 parçalı: kenar 60 px. Renk Button'dan gelir, o yüzden dolgu beyaz-gri
    w, h = 240, 172
    im = canvas(w, h)
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((10 * S, 10 * S, (w - 10) * S, (h - 10) * S), 48 * S, fill=255)
    fill = vertical(im.size, [(0, (255, 255, 255, 255)), (0.62, (236, 240, 247, 255)), (1, (176, 190, 214, 255))])
    im = outlined(mask, fill, 10)
    save(im, "ui_button.png")


def cap():
    # düğmenin üstüne binen kar: üstü topak topak, altı damlalı
    w, h = 1240, 92
    mask = Image.new("L", (w * S, h * S), 0)
    d = ImageDraw.Draw(mask)
    d.rounded_rectangle((26 * S, 24 * S, (w - 26) * S, 50 * S), 13 * S, fill=255)
    x = 34
    while x < w - 70:                       # üst topaklar
        r = random.randint(16, 30)
        d.ellipse((x * S, (36 - r * 0.8) * S, (x + r * 3.2) * S, (36 + r * 0.55) * S), fill=255)
        x += int(r * 2.4)
    for x in (110, 330, 455, 760, 905, 1130):   # sarkan damlalar
        r, drop = random.randint(15, 22), random.randint(16, 26)
        d.rounded_rectangle(((x - r) * S, 34 * S, (x + r) * S, (48 + drop) * S), r * S, fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(4 * S)).point(lambda v: 255 if v > 128 else 0)
    fill = vertical(mask.size, [(0, SNOW), (0.45, SNOW), (1, SHADE)])
    save(outlined(mask, fill, 7), "ui_cap.png")


def ball():
    n = 176
    im = canvas(n, n)
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).ellipse((12 * S, 12 * S, (n - 12) * S, (n - 12) * S), fill=255)
    # ışık sol üstten
    fill = Image.new("RGBA", im.size, SHADE)
    light = Image.new("L", im.size, 0)
    ImageDraw.Draw(light).ellipse((-8 * S, -16 * S, (n - 34) * S, (n - 36) * S), fill=255)
    fill.paste(Image.new("RGBA", im.size, SNOW), (0, 0), light.filter(ImageFilter.GaussianBlur(16 * S)))
    d = ImageDraw.Draw(fill)
    for x, y, r in ((112, 62, 9), (62, 112, 7), (108, 116, 11), (70, 66, 5)):  # yoğrulma çukurları
        d.ellipse(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), fill=(214, 231, 249, 255))
    save(outlined(mask, fill, 11), "ui_ball.png")


def flake():
    n = 96
    im = canvas(n, n)
    d = ImageDraw.Draw(im)
    c = n * S / 2

    def line(a, r0, b, r1):
        p = (c + math.cos(a) * r0 * S, c + math.sin(a) * r0 * S)
        q = (c + math.cos(b) * r1 * S, c + math.sin(b) * r1 * S)
        d.line((p, q), fill=SNOW, width=8 * S)
        for e in (p, q):
            d.ellipse((e[0] - 4 * S, e[1] - 4 * S, e[0] + 4 * S, e[1] + 4 * S), fill=SNOW)

    for i in range(6):
        a = i * math.pi / 3
        line(a, 0, a, 40)
        for side in (-1, 1):
            line(a, 24, a + side * 0.34, 37)
    save(im, "ui_flake.png")


def bank():
    w, h = 1920, 230
    mask = Image.new("L", (w * S, h * S), 0)
    d = ImageDraw.Draw(mask)
    points = [(x * S, (96 + 30 * math.sin(x / 260.0) + 16 * math.sin(x / 97.0 + 2)) * S) for x in range(0, w + 8, 8)]
    d.polygon(points + [(w * S, h * S), (0, h * S)], fill=255)
    for x in range(-30, w, 150):
        r = random.randint(40, 76)
        y = 100 + 30 * math.sin((x + r) / 260.0) + 16 * math.sin((x + r) / 97.0 + 2)
        d.ellipse((x * S, (y - r * 0.55) * S, (x + 2 * r) * S, (y + r * 0.8) * S), fill=255)
    fill = vertical(mask.size, [(0, SNOW), (0.55, (236, 245, 255, 255)), (1, SHADE)])
    im = Image.new("RGBA", mask.size, (0, 0, 0, 0))
    im.paste(Image.new("RGBA", mask.size, NAVY), (0, 0), grow(mask, 7 * S))
    im.paste(fill, (0, 0), mask)
    save(im, "ui_bank.png")


def sky():
    save(vertical((16 * S, 512 * S), [(0, (22, 42, 84, 255)), (0.5, (66, 112, 171, 255)), (1, (190, 222, 250, 255))]), "ui_sky.png")


button(); cap(); ball(); flake(); bank(); sky()
print("tamam:", sorted(os.listdir(OUT)))

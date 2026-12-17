"""Web build'in sayfasını itch.io'ya uydurur ve yüklenecek zip'i yeniden yapar.

Unity'nin hazır sayfasında oyun 960x540'ta sabit kalır: itch.io'nun tam ekran düğmesi yalnız çerçeveyi büyütür,
Unity'nin kendi düğmesi de çerçeve küçükse görünmez. Burada oyun çerçeveyi 16:9 oranıyla doldurur ve alttaki
Unity şeridi kalkar. Her web build'den sonra proje kökünde çalıştır:  python docs/web_sayfa.py
"""
import os
import zipfile

SAYFA = "Builds/Web/index.html"
ZIP = "Builds/FlurryFurry-web.zip"
EK = """    <style id="tam-pencere">
      html, body { height: 100%; overflow: hidden; background: #112042 }
      .unity-desktop #unity-canvas { display: block; width: min(100vw, 177.78vh) !important; height: min(100vh, 56.25vw) !important }
      #unity-footer { display: none }
    </style>
"""


def yamala():
    with open(SAYFA, encoding="utf-8", newline="") as f:
        sayfa = f.read()
    if 'id="tam-pencere"' in sayfa:
        print("sayfa zaten yamalı")
        return
    assert sayfa.count("</head>") == 1, "beklenen sayfa değil"
    sayfa = sayfa.replace("  </head>", EK + "  </head>")
    with open(SAYFA, "w", encoding="utf-8", newline="") as f:
        f.write(sayfa)
    print("sayfa yamalandı")


def zipple():
    klasor = os.path.dirname(SAYFA)
    with zipfile.ZipFile(ZIP, "w", zipfile.ZIP_DEFLATED) as z:
        for kok, _, dosyalar in os.walk(klasor):
            for ad in sorted(dosyalar):
                tam = os.path.join(kok, ad)
                z.write(tam, os.path.relpath(tam, klasor).replace(os.sep, "/"))  # index.html zip'in kökünde olmalı
    with zipfile.ZipFile(ZIP) as z:
        assert z.testzip() is None and "index.html" in z.namelist()
        print("zip:", len(z.namelist()), "dosya,", round(os.path.getsize(ZIP) / 1e6, 1), "MB")


if __name__ == "__main__":
    yamala()
    zipple()

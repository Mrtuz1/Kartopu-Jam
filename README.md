# Kartopu Kaos ❄️ (Kartopu Jam)

Kartopları seni kovalıyor — kaç, ama onları **birbirine çarptır**! Aynı boydaki kartopları çarpışınca ya da ezilince birleşip büyür. Hedef: en büyük kartopu ("Çığ") yapmak ve hayatta kalmak.

- Tasarım + 2 günlük takvim: **[docs/PLAN.md](docs/PLAN.md)** ← önce bunu oku
- Motor: **Unity 6000.3.10f1** (3D, Built-in RP) — *sürümü yükseltmeyin*
- Girdi: eski Input Manager (`Input.GetAxis`, `Input.GetKeyDown`)

## Kurulum

1. Unity Hub'dan **6000.3.10f1** sürümünü kur (yoksa).
2. Repoyu klonla — **OneDrive/Dropbox gibi senkronize klasörlere değil**, kısa yola (ör. `C:\dev\Kartopu-Jam`):
   ```powershell
   git clone <REPO_URL> C:\dev\Kartopu-Jam
   ```
3. Unity Hub → **Add → Add project from disk** → klasörü seç → aç. İlk açılış (Library oluşturma) birkaç dakika sürer.
4. `Assets/_Project/Scenes/` içine ilk sahne Gün 1 kickoff'unda eklenecek (şimdilik proje boş).

## Klasör yapısı

```
Assets/_Project/
  Scripts/{Core,Player,Snowball,Obstacles,UI}
  Prefabs/  Scenes/  Settings/
  Art/{Models,Materials,Textures,UI}
  Audio/{SFX,Music}
docs/PLAN.md
```

## Git kuralları (kısa)

- `git pull --rebase` → çalış → küçük commit → `git push`.
- Dal adı: `feature/<isim>-<konu>`. `main` her zaman açılıp oynanabilir kalsın.
- **`Game.unity` sahnesini sadece sahne sahibi düzenler.** Diğerleri prefab ya da kendi `Sandbox_<isim>.unity` sahnesinde çalışır.
- **`.meta` dosyalarını mutlaka commitle.** Dosya taşıma/yeniden adlandırmayı sadece Unity içinden yap.
- Ham/büyük kaynak dosya (PSD, stüdyo ses projesi) repoya girmesin; export edilmiş png/ogg/wav girsin.
- Unity 6'da `Rigidbody.linearVelocity` / `linearDamping` kullan (eski `velocity` yok).

Detaylar: [docs/PLAN.md § 9](docs/PLAN.md).

## Lisanslar / krediler

Kullandığınız harici asset, font ve müzikleri buraya ekleyin:

- _(henüz yok)_

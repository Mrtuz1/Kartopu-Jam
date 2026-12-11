# Kartopu Jam — Tasarım & 2 Günlük Plan

> Çalışma adı: **KARTOPU KAOS** (isim sonra değişebilir).
> Motor: Unity **6000.3.10f1** (**3D**, Built-in RP) · Fizik: 3D Rigidbody · Hedef: WebGL (itch.io) + Windows build
> Oynanış düzlemi: **XZ** (Y sabit). Kamera: sabit, yukarıdan ~60° açılı — oyun 3D görünür ama 2D okunur.

---

## 1. Tek cümle

**Kartopları seni kovalıyor; kaçma, onları birbirine çarptır — aynı boydaki iki kartopu birleşip büyür, en büyüğü "Çığ" olur.**

Suika (meyve birleştirme) mantığı + "ataletli düşman" kaçışı. Oyuncu top atmaz/vurmaz; **tek silahı hareketi ve zamanlaması**.

## 2. Çekirdek döngü (10 saniyelik his)

1. Kartopları sana doğru hızlanır ama **ağırdırlar**: ani yön değişince savrulur, overshoot yaparlar.
2. Sen bir engelin/başka bir topun etrafından dönüp **dash** atarsın → kovalayanlar hizaya girer.
3. Toplar birbirine çarpar ya da sıkışır → **birleşir** → skor + şok dalgası (komşu toplar itilir → zincirleme).
4. Birleşen top büyür: daha yavaş, daha çok puan, daha ölümcül. Ekrandaki "tehdit" azalır → nefes alırsın, ama yeni dalga gelir.
5. Hedef: **Çığ'ı** yapmak ve ölmeden en yüksek skoru almak.

**Gerilim kaynağı:** Birleşmek hem ödül hem risk. Küçük toplar hızlı ama zararsız-ish; dev top yavaş ama bir dokunuşta çok can götürür. "Birleştireyim mi, bekleyeyim mi?" sorusu oyuncuyu sürekli düşündürür.

---

## 3. Kurallar (başlangıç değerleri — hepsi `GameTuning` ScriptableObject'inde ayarlanabilir olacak)

### Oyuncu
| Şey | Değer |
|---|---|
| Hareket | WASD / ok tuşları, XZ düzleminde, hız ~6, hafif ivmelenme (kameraya göre yön) |
| **Dash** | Space / Shift — 0.2 sn, hız ~14, bekleme ~1.2 sn. Dash sırasında hasar almaz **ama** sonrasında 0.3 sn yavaşlar (spam yok) |
| Can | 3 kalp. Topa değince -1, itilme (büyük top = daha sert), 1.5 sn dokunulmazlık |
| Can kazanma | **Büyük (T4)** ve üstü bir birleşme oyuncunun yakınında olursa +1 kalp (en fazla 3) — "tehlikeye yaklaş" ödülü |

### Kartopu kademeleri (Suika'daki meyveler)
| T | Ad | Yarıçap | Maks. hız | Kütle | Skor | Tehdit maliyeti |
|---|---|---|---|---|---|---|
| 1 | Minik | 0.25 | 5.5 | 1 | 10 | 1.0 |
| 2 | Küçük | 0.35 | 5.0 | 2 | 25 | 1.8 |
| 3 | Orta | 0.50 | 4.4 | 4 | 60 | 3.2 |
| 4 | Büyük | 0.70 | 3.8 | 8 | 140 | 5.5 |
| 5 | Koca | 0.95 | 3.2 | 16 | 320 | 9 |
| 6 | Dev | 1.30 | 2.6 | 32 | 700 | 15 |
| 7 | Dev Çığ Topu | 1.80 | 2.0 | 64 | 1500 | 25 |

Yarıçap = dünya birimi (SphereCollider). Veri `SnowballTier` ScriptableObject dizisinde; görsel olarak **tek küre mesh'in scale'i + materyal tonu** (en ucuz yol). Toplar gerçekten **yuvarlanır** (küre görseli hıza göre döner) — 3D'nin bedava hissi.

### Kovalama davranışı (oyunun ruhu burası)
```
istenen = normalize(oyuncu - konum) * maksHız          // Y bileşeni 0'lanır (XZ düzlemi)
ivme    = clamp(istenen - hız, dönüşİvmesi)   // ağır top = düşük dönüşİvmesi
hız    += ivme * dt
```
- Küçük top çevik, büyük top "tanker". Ani manevra → büyük top savrulur, yanındakine çarpar.
- Çeşit (Day 2, opsiyonel): **Kör kovalayan** (oyuncunun şimdiki yerine), **Tahminci** (oyuncunun gideceği yere), **Sürüklenen** (yavaş yavaş hızlanan).

### Birleşme kuralları
1. **Aynı kademe + çarpma hızı eşiği:** iki aynı kademe top, normal doğrultusundaki bağıl hız ≥ `mergeSpeed` (~3) ile çarparsa birleşir → T+1.
2. **Ezilme (sıkışma):** aynı kademe iki top, **aynı anda başka bir cisme de (duvar / engel / üçüncü top) değiyor** ve bu durum ≥ 0.4 sn sürerse birleşir. ("Ezilen kartopları birleşir.")
3. **Farklı kademe:** birleşmez. Ağır olan hafifi iter (kütle farkı). *Stretch:* yeterince hızlı çarpan büyük top küçüğü parçalar → skor yok ama alan açılır.
4. **Sonuç:** orta noktada yeni top, momentum korunur (kütle ağırlıklı), 0.3 sn "pop" animasyonu.
5. **Şok dalgası:** birleşme anında yakındaki toplara (ve oyuncuya hafifçe) itme → **zincirleme birleşmeler**.
6. **Kombo:** önceki birleşmenin 1.5 sn içinde yeni birleşme → kombo +1, skor çarpanı `1 + 0.25 × kombo`.
7. **ÇIĞ:** T7 + T7 → "ÇIĞ!" — ekran flaşı, T1–T4 toplar silinir (skor olarak sayılır), +1 kalp, büyük bonus. Oyun devam eder (sonsuz mod), Çığ sayısı hedef/ rozet.

### Tehdit bütçesi (spawn mantığı)
- Hedef tehdit: `T(t) = 6 + 0.12 × saniye` (üst sınır ~40).
- Mevcut tehdit = ekrandaki topların maliyet toplamı. **Mevcut < Hedef** ise yeni T1 (zamanla T2/T3) kenarlardan doğar.
- Birleşme maliyeti **düşürür** (2×T1 = 2.0 → T2 = 1.8) → oyuncu başarılı olunca nefes alır, ama bütçe boşalınca yeni top gelir; hiç duraklama olmaz.
- **Adalet kuralları:** oyuncuya <5 birim yakında doğmaz; doğmadan 1 sn önce kenarda ok/uyarı gösterilir.

---

## 4. Engeller (oyunu eğlenceli yapan kısım)

Engeller "yan dekor" değil; **birleştirme makineleri**. Oyuncu onların etrafından dönerek topları içine/arkasına çekiyor.

| Engel | Davranış | Neden eğlenceli |
|---|---|---|
| **Ağaç / Kaya** (statik) | Toplar sekiyor; arkasında/yanında toplar sıkışıyor | Oyuncu ağacın etrafında dönünce kovalayanlar kuyruk olur ve **ezilme** ile birleşir. Aynı zamanda oyuncunun siperi. |
| **Buz Zemin** (alan) | İçindeki toplar sürtünmesiz + %30 hızlı; **oyuncu da kayar** | Toplar hızlanınca **çarpma eşiği** aşılır → buz = birleştirme bölgesi. Risk/ödül: oyuncu da kayıyor. |
| **Kardan Adam Bumper** | Çarpan topu hızlandırarak geri fırlatır (pinball) | Hızlı çarpma = anlık birleşme; oyuncu bumper'ı topları "ateşlemek" için kullanır. |
| *Stretch:* Çit + dar geçit | Toplar boğaza yığılır | Doğal ezilme noktası |
| *Stretch:* Rüzgâr alanı | Toplara yan ivme | Yönlendirme |
| *Stretch:* Hendek | Düşen top yok olur (skor yok) | Alan temizleme, "kayıp" riski |

Arena: düz 3D zemin (~20×12 birim), kenarlarda alçak kar tümseği/çit (görünmez collider), sabit kamera tüm arenayı gösterir; toplar kenarın dışından doğar. Engeller basit low-poly modeller (çam, kaya, kardan adam, buz plakası).
Başlangıç düzeni: 3–4 ağaç, 1 buz alanı, 1–2 bumper. (Day 2: ikinci bir düzen.)

---

## 5. Tasarım riskleri ve çözümler

| Risk | Çözüm |
|---|---|
| Toplar kendiliğinden hep birleşir → oyuncu bir şey yapmaz | Birleşme **hız eşiğine** bağlı; yan yana akan toplar sadece sürtünür. Sıkışma kuralı sadece "bir şey tarafından ezilirken" çalışır. |
| Aşırı zor / adilsiz | Spawn uyarısı, dokunulmazlık, tehdit bütçesi ile yumuşak zorluk eğrisi |
| Hiçbir şey birleşmiyor | Şok dalgası + bumper + buz; ayrıca eşiği (`mergeSpeed`) düşürebiliriz |
| Ekran toplarla dolar, FPS düşer | Tehdit bütçesi üst sınırı + object pool |
| Kaçmak sıkıcı | Dash + can kazanma ödülü (yakın birleşme) + kombo skorları |
| 3D'de derinlik/okunabilirlik (büyük top küçüğü örter) | Yukarıdan ~60° kamera, güçlü silüet/renk kontrastı, toplara yer gölgesi, oyuncuya parlak renk/kontur |
| Yüksek hızlı küre çarpışması "içinden geçer" | `Continuous Dynamic` collision, Y ekseni kilidi, solver iterasyonu ↑ |

**Tüm sayılar tek yerde:** `Assets/_Project/Settings/GameTuning.asset`. Playtest sırasında oyun açıkken oynayarak ayarla.

---

## 6. Kapsam (MoSCoW)

**MUST (Gün 1 sonu çalışır olmalı)**
- [ ] Oyuncu hareketi + dash
- [ ] Ataletli kovalayan top (tek tür)
- [ ] Kademe verisi + çarpışmayla birleşme
- [ ] Spawner (tehdit bütçesi)
- [ ] Can / skor / game over / yeniden başla
- [ ] Ağaç engeli

**SHOULD (Gün 2 öğlene kadar)**
- [ ] Ezilme birleşmesi
- [ ] Buz zemin + Kardan Adam bumper
- [ ] Şok dalgası + kombo
- [ ] Çığ (T7+T7)
- [ ] Ana menü, skor kaydı (PlayerPrefs), kısa "nasıl oynanır"
- [ ] Spawn uyarı oku

**COULD (zaman kalırsa)**
- [ ] Juice: ekran sarsıntısı, hit-stop, squash&stretch, kar parçacığı, ses/müzik
- [ ] 2. arena düzeni
- [ ] Top çeşitleri (tahminci vs.)
- [ ] Sıcak kakao (can) / buz parçası güçlendiricileri

**WON'T:** çok oyunculu, seviye sistemi, hikâye, ayar menüleri.

**Kesme sırası (geride kalırsak):** 2. arena → top çeşitleri → güçlendiriciler → bumper → buz → ezilme (en son — kimliğimiz).

---

## 7. İki günlük takvim

> Saatler örnek (09:00 başlangıç varsayımıyla). Jam bitiş saatine göre **geri sayarak** kaydırın. Kural: **bitişten 3 saat önce feature freeze**, son 1 saat sadece build + gönderim.

### GÜN 1 — "Eğlenceli mi?" (hedef: akşama oynanabilir, tuhaf ama eğlenceli prototip)

| Saat | Ne | Kim |
|---|---|---|
| 09:00–10:00 | Kickoff: repoyu klonla, Unity 6000.3.10f1 ile aç, roller, bu planı oku, bir **Sandbox sahnesi** aç | herkes |
| 10:00–13:00 | **A (Oynanış 1):** `PlayerController` (hareket+dash), `Snowball` (kovalama + atalet). **B (Oynanış 2):** `SnowballTier` SO, birleşme (çarpma eşiği), `Spawner` iskeleti. **Sanat:** palet + **primitive placeholder'lar** (küre = kartopu, kapsül = karakter, silindir = ağaç, kardan adam, buz plakası, zemin) → sonra low-poly paketler (Kenney/Quaternius vb., lisansı README'ye yaz). **Ses/Tasarım:** referans toplama, SFX listesi | |
| 13:00–14:00 | Öğle + **ilk entegrasyon:** herkes pull → `Game.unity` sahnesinde birleştir (tek kişi sahne sahibi) | |
| 14:00–17:00 | `GameManager` (can/skor/game over), tehdit bütçesi, ağaç engeli, çarpma→hasar/itilme. Sanat: gerçek modelleri/materyalleri sokmaya başla (kamera + ışık + gölge ayarı) | |
| 17:00–18:30 | **PLAYTEST #1 — "Eğlence kapısı".** Herkes oynar. Sorular: kaçmak heyecanlı mı? Toplar birbirine çarpıyor mu? Eşikleri/ivmeleri ayarla. Çalışmıyorsa kuralı değiştir, kodu süsleme | herkes |
| 18:30–21:00 | Buz zemin + bumper + **ezilme** kuralı; UI (kalpler, skor); arka plan/arena. Gün sonunda `main` her zaman açılabilir olmalı | |
| 21:00 | **Git etiketi `day1-playable`**, kısa not: "neyi kestik, neyi tuttuk" | |

**Gün 1 çıkış kriteri:** Oyuncu oynayıp en az bir "ah evet çarptılar, birleştiler!" anı yaşıyor.

### GÜN 2 — "Hisset ve cilala"

| Saat | Ne | Kim |
|---|---|---|
| 09:00–10:00 | **Taze göz playtest** (arkadaş/aile) → hata + his listesi (en önemli 5) | |
| 10:00–13:00 | Şok dalgası, kombo, **Çığ**, ana menü, skor kaydı, spawn uyarı oku, nasıl oynanır. Sanat: son modeller/materyaller, UI. Ses: SFX'ler (pop, çarpma, hasar, dash, çığ) | |
| 13:00–14:00 | Öğle + entegrasyon | |
| 14:00–16:00 | **Juice:** ekran sarsıntısı, hit-stop, squash&stretch, kar parçacığı, müzik. İkinci arena (kalırsa) | |
| **16:00** | **FEATURE FREEZE** — artık sadece hata düzeltme & denge | |
| 16:00–18:00 | Denge ayarı, hata temizliği, performans (pool), farklı çözünürlük testi | |
| 18:00–19:30 | **Build** (WebGL + Windows), itch.io sayfası: başlık, açıklama, ekran görüntüleri/GIF, kontroller | |
| 19:30–20:00 | Yedek tampon / son kontrol / gönderim | |

---

## 8. Teknik mimari (hafif tutuyoruz)

```
Assets/_Project/
  Scripts/
    Core/        GameManager, GameTuning (SO), ScoreSystem
    Player/      PlayerController, PlayerHealth
    Snowball/    Snowball, SnowballTier (SO), SnowballSpawner, MergeSystem
    Obstacles/   IceZone, Bumper, (Tree = sadece collider)
    UI/          HUD, MainMenu, GameOver
  Prefabs/  Scenes/  Art/{Models,Materials,Textures,UI}  Audio/  Settings/
```

- Hepsi **3D Rigidbody + SphereCollider/CapsuleCollider**; toplarda `Freeze Position Y` (oynanış XZ düzleminde), `Continuous Dynamic`. Yer çekimi kapalı ya da zemin üstünde sabit Y. Unity 6'da `linearVelocity` / `linearDamping` / `angularDamping` kullanın (eski `velocity`/`drag` değil); fizik materyali sınıfı `PhysicsMaterial`.
- Görsel küre child objede döner (hıza göre `transform.Rotate`) ya da Rigidbody'nin kendi açısal hızı kullanılır.
- Birleşme kararını çarpışmadaki iki toptan **sadece biri** verir (düşük `GetInstanceID()`), çift birleşme olmasın.
- Buz alanı: Trigger; giriş/çıkışta top `linearDamping` ve maks hızı değiştirir.
- Top nesneleri **pool**'dan gelir (`Instantiate/Destroy` spam yok).
- Ayar sayıları koda gömülmez → `GameTuning`.

---

## 9. Takım & Git kuralları (merge kâbusu olmasın)

**Klasör sahipliği** (aynı dosyaya iki kişi dokunmasın):
| Alan | Sahip |
|---|---|
| `Scripts/Player`, `Scripts/Core` | Oynanış-1 |
| `Scripts/Snowball`, `Scripts/Obstacles` | Oynanış-2 |
| `Art/` | Sanatçı |
| `Audio/` | Ses |
| `Scripts/UI`, `Scenes/Game.unity` | UI/entegrasyon kişisi (sahne sahibi) |

> Takım küçükse roller birleşir; sahiplik mantığı yine geçerli.

**Kurallar**
1. **Sahne tek kişide:** `Game.unity` sadece sahne sahibi düzenler. Diğerleri **prefab** üzerinde çalışır ya da kendi `Sandbox_<isim>.unity` sahnesini kullanır.
2. Küçük, sık commit. Push öncesi: `git pull --rebase`.
3. Dallar: `feature/<isim>-<konu>`; gün içinde `main`'e sık birleştirin. `main` her zaman açılabilir + Play'e basınca çalışmalı.
4. **`.meta` dosyalarını mutlaka commitleyin**; dosyaları Unity **dışında** taşımayın/yeniden adlandırmayın.
5. Aynı Unity sürümü: **6000.3.10f1**. Sürüm yükseltmek yok.
6. `Library/`, `Temp/` commitlenmez (zaten `.gitignore`'da).
7. Büyük/ham dosyalar (PSD, kaynak ses) repoya girmesin; export edilmiş png/ogg/wav girsin.
8. Çakışma olursa sahneyi/prefabı **ezmeyin**; sahne sahibine haber verin.

---

## 10. Teslim kontrol listesi
- [ ] WebGL build çalışıyor (tarayıcıda test)
- [ ] Windows build çalışıyor
- [ ] Kontroller ekranda yazıyor
- [ ] Başlık, açıklama, 3+ ekran görüntüsü/GIF
- [ ] Jam teması (**Kartopu**) açıkça görünüyor
- [ ] Kullanılan harici asset/müzik lisansları README'de

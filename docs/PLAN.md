# Kartopu Jam — Tasarım & 2 Günlük Plan

> Çalışma adı: **KARTOPU KAOS** (isim sonra değişebilir).
> Motor: Unity **6000.3.10f1** (**3D**, Built-in RP) · Fizik: 3D Rigidbody · Hedef: WebGL (itch.io) + Windows build
> Oynanış düzlemi: **XZ** (Y sabit). Kamera: sabit, yukarıdan ~60° açılı — oyun 3D görünür ama 2D okunur.
> **Plan sürümü v7** — sürü + ortak hız (sürü cap 22 > **oyuncu cap 14**, oyuncu ×1.10) + hızla azalan manevra kabiliyeti + **sürü akış alanıyla takılmadan akar (herkes oyuncuyu hedefler, merkez yok; yan çekim + yol-bazlı rubber-band + öncelikli itme + takılma bekçisi)** + çarpınca durup yeniden ivmelenme + sert yüzeyde ezilme + rastgele duvar blokları + büyük harita/takip kamerası/mini harita + **küçültülmüş toplar (T7 çapı 1.7)**.

---

## 1. Tek cümle

**Kartopu sürüsü seni kovalıyor; ani manevrayla sürüyü duvara/engele tam hızda çarptır — aynı boydaki toplar ezilip birleşir, en büyüğü "Çığ" olur.**

Oyuncu top atmaz/vurmaz; **tek silahı hareketi ve zamanlaması**.

## 2. Çekirdek döngü (10 saniyelik his)

1. **Sürü** hep birlikte, **ortak hızla** sana doğru ilerler. Sürü birbirine hizalanır, hiçbir top kopmaz/geri kalmaz.
2. Sürüyü bir duvara/engele doğru çekersin (duvara yakın koşarsın).
3. **Ani manevra** (keskin dönüş / dash): toplar ataletle dönemez, **tam hızla sert yüzeye çarpar**.
4. Çarpma hızı eşiği aşılırsa, çarpan topun yanındaki **aynı kademe** top ezilir → **birleşir** (+skor).
5. Çarpan top **durur** (hız sıfırlanır) ve sana doğru yeniden **ivmelenerek** sürüye yetişir → kısa bir nefes aralığı.
6. Skor arttıkça **sürünün ve senin hızın aynı oranda artar**; ama hızlandıkça toplar **daha zor döner** (manevra kabiliyeti düşer) → yüksek hızda sürü dönemez, duvara **toplu** çarpar.

**Gerilim kaynağı:** Birleşmek için sürüyü *tam hızda* duvara götürmen lazım — yani toplara yakın kalmak zorundasın. Sürüyü kaçırırsan ezilmezler, sana yetişirler.

---

## 3. Kurallar (hepsi `GameTuning` ScriptableObject'inde ayarlanabilir olacak)

### 3.1 Ortak hız (global tempo)
```
sürüHızı  = min(Hbaşlangıç + k × skor, Hmax)       // ör. 4.0 + 0.0013×skor, cap 22
oyuncuHızı = min(sürüHızı × 1.10, oyuncuCap=14)       // sürüyle aynı oranda artar ama KENDİ cap'inde durur
sürüCap (22) > oyuncuCap (14) — her zaman; sürü hızı ~12.7'yi geçince düz kaçarak kurtulamazsın, manevra/dash ZORUNLU
birleşmeEşiği = 0.85 × sürüHızı                     // eşik, sürüyle birlikte ölçeklenir
// --- KUVVET TABANLI HAREKET (oyuncu + toplar; Unity'de Rigidbody.AddForce / ivme entegrasyonu) ---
ivmeİleri  = tier.ivme × (sürüHızı / 4)      // hız yönündeki kuvvet: toparlanma süresi sabit kalır
ivmeFren   = 1.5 × ivmeİleri                 // ters yöne itme: önce fren, durunca geri ivmelenme
ivmeYanal  = tier.ivme × 3 × dönüşKatsayısı  // hıza DİK kuvvet SABİT → dönüş hızı = ivmeYanal / hız (hız ↑ → dönüş ↓, doğal atalet)
```
**Tüm entity'ler hız vektörüyle hareket eder; yön "direksiyonla" değil kuvvetle değişir.** İstenen yön `d` için: `F = ileri·(d·ĥ) ĥ + yanal·(d − (d·ĥ)ĥ)` (ĥ = hız yönü; `d·ĥ < 0` ise fren ivmesi). Sonra hız `cap`'e kırpılır. Ters yöne basınca: hız azalır → 0 → ters yönde artar; yana basınca yay çizerek döner; yan sapma yoktur. (Eski "açıyı döndür + skaler hız" modeli kaldırıldı.)
- **Tüm toplar aynı maksimum hızda** gider (kademeye göre hız farkı yok).
- Normalde tüm toplar aynı hızda gider; **çarpınca hız sıfırlanır** ve top yeniden ivmelenir. Kademe farkı: **dönüş çevikliği** ve **toparlanma ivmesi** — büyük top = yönünü zor değiştiren, geç toparlanan tanker.
- Eşik sürüHızı'na oranlı olduğu için "erken oyunda hiç birleşmez" sorunu yok.
- **Hız arttıkça dönüş kabiliyeti düşer**: yüksek hızda toplar dönemez, sürü **toplu** duvara/engele çarpar ve **dağılmaz**. Oyuncu aynı oranda hızlanır ama çok daha çevik döner — geç oyunun ana gerilimi.

### 3.2 Top davranışı (durum makinesi + sürü bağlılığı)
```
CHASING   : istenenYön = oyuncuya DOĞRUDAN yön (bkz. §3.9); bu yöne kuvvet uygulanır (ileri/fren/yanal); hız cap'e kırpılır
STUNNED   : sert yüzeye çarptı → hız = 0; kısa bekleme (~0.15 sn); yön yüzey boyunca kaydırılır (duvara itmesin)
RECOVERING: sıfırdan ivmeİleri ile ivmelenir → hız sürüHızı'na ulaşınca CHASING
```
- Yön değiştirme **sınırlı** → oyuncu keskin dönünce toplar yayılan bir kavisle dışa savrulur → duvara/engele gider. **Bu, oyunun ana alet çantasıdır.**
- **Sürü bağlılığı (boids):** komşuların ortalama yönüne hizalanma + komşu merkezine yaklaşma (~4 birim yarıçap) + topların birbirine girmemesi için hafif ayrılma. Duran toplar hızla toparlandığı ve bağlılık kuvveti sürüye geri çektiği için sürü kısa sürede yeniden toplanır.

### 3.3 Birleşme kuralı (çekirdek)
> **Koddaki güncel kural (jam kararı):** duvara/engele yüzeye dik en az 3 b/sn ile çarpan top 0,6 sn durur; bu sırada ona en az 4 b/sn hız farkıyla çarpan top onunla birleşir (toplam en fazla 8 top). Birleşen top 1 sn yeniden birleşemez. Yolda giden iki topun çarpışması birleştirmez (`Momentum`: `wallStopSpeed`, `wallStopTime`, `minMergeSpeed`, `mergeCooldown`, `maxMergeSize`). Freeze ile donan toplar da "duran" sayılır. **Kreşendo:** 60 sn’de bir, 15 sn boyunca top hedefi birden yükselir (+20, +40, +60…, en fazla 150; `Spawner`). Aşağısı ilk tasarım.
Bir top **sert yüzeye** (arena duvarı / ağaç / kaya vb.) çarptığında:
1. Çarpma hızı (yüzey normali yönündeki hız) **≥ birleşmeEşiği** olmalı.
2. Çarpan topla **temasta olan** (birbirine değen) **aynı kademeli** ve **cooldown'da olmayan** toplar aranır.
3. Varsa **en yakın tek bir** top seçilir → ikisi **ezilip birleşir** (tek olay = en fazla bir birleşme).
4. Sonuç: orta noktada T+1 top; hız = 0 → toparlanır (STUNNED → RECOVERING).
5. Partner bulunamazsa ya da eşik altındaysa birleşme olmaz; top yine de durur ve toparlanır. Aynı top 0.5 sn içinde tekrar denenmez.

> Top–top çarpışması **tek başına birleşme yaratmaz**. Birleşme her zaman "sert yüzey + sıkışma" ile olur. Böylece duvara yakın manevra yapmak kaçınılmaz ve oyunun kimliği olur.

### 3.4 Zincirleme birleşmeyi önleyen cooldown
- Her birleşen top **`mergeCooldown` ≈ 1.0 sn** alır.
- Cooldown'dayken: **ne ezen ne ezilen (partner) olabilir**; yani yeni oluşan topu hemen aynı çarpmayla bir daha birleştiremezsin.
- Görsel geri bildirim: kısa parlama / yanıp sönen kontur / hafif şeffaf halka (oyuncu "şu an birleşemez" bilsin).
- Cooldown sadece birleşmeyi kapatır; top hareket etmeye, hasar vermeye, yüzeye çarpıp durmaya/toparlanmaya devam eder.
- Çığ (T7+T7) sonucu top yoktur; cooldown gerekmez.

### 3.5 Kademeler
| T | Ad | Yarıçap | Dönüş çevikliği (°/sn, 4 b/sn hızda) | Toparlanma ivmesi (b/sn², 4 b/sn hızda) | Skor | Tehdit maliyeti |
|---|---|---|---|---|---|---|
| 1 | Minik | 0.22 | 240 | 8.0 | 10 | 1.0 |
| 2 | Küçük | 0.28 | 200 | 7.0 | 25 | 1.8 |
| 3 | Orta | 0.35 | 170 | 6.0 | 60 | 3.2 |
| 4 | Büyük | 0.44 | 140 | 5.0 | 140 | 5.5 |
| 5 | Koca | 0.55 | 110 | 4.0 | 320 | 9 |
| 6 | Dev | 0.68 | 85 | 3.2 | 700 | 15 |
| 7 | Dev Çığ Topu | 0.85 | 60 | 2.5 | 1500 | 25 |

Yarıçap = dünya birimi (SphereCollider). **Toplar küçük tutuldu:** en büyük top (T7) çapı 1.7 birim; iri toplar engel aralarında takılıyordu. Engeller arası **boşluk her zaman ≥ 1.9–2.4 birim** (ağaçlar arası, blok–blok, blok–ağaç) ve harita kenarından ≥ 2.2–3 birim içeride yerleştirilir. Veri `SnowballTier` ScriptableObject dizisinde; görsel olarak **tek küre mesh'in scale'i + materyal tonu**. Toplar gerçekten **yuvarlanır** (görsel küre hıza göre döner). Dönüş çevikliği sürü hızı arttıkça düşer, toparlanma ivmesi hızla orantılı artar (3.1).

### 3.6 Oyuncu
| Şey | Değer |
|---|---|
| Hareket (**kuvvet tabanlı**) | WASD / ok tuşları, XZ düzleminde. **Tuş = kuvvet:** hız yönünde `ileri = 14 b/sn²`, ters yönde `fren = 30 b/sn²`, hıza dik `yanal = 45 b/sn²`; tuş yokken sürtünme `20 b/sn²`. İleri giderken geri basınca önce frenler, durur, sonra geriye ivmelenir (cap'e ~1 sn); sağa/sola basınca yay çizerek döner. Tam hızda (13 b/sn) dönüş ≈ `45/13` rad/sn ≈ **200°/sn** (yavaşken çok daha keskin). Engele sürtünce hız düşer. Buz: tüm kuvvetler ×0.35. |
| Toplarla fark | Tam hızda (skor 6000) dönüş hızı: T1 ≈ 58°/sn, T4 ≈ 36°/sn, T7 ≈ 18°/sn; oyuncu ≈ 200°/sn → **oyuncu 3.5–11× daha çevik**; yani sürü cap'i yüksek olsa da ani manevrayla kurtulabilirsin ama yön değiştirmeyi önceden planlamak gerekir. |
| **Dash** | Space / Shift — 0.22 sn, hız ×2.2, hasar yok, bekleme ~1.2 sn. **Kuvvetten bağımsız anlık itki:** hız vektörünü anında basılan yöne çevirir (180° dahil); bitince hız korunur, ardından 0.3 sn yavaşlama (spam yok). Dash ani manevranın ana aracı — yüksek hızda düz kaçış yetmez, dönmek için dash gerekir. |
| **Can = hız** | Kalp yok. Kartopu çarpınca oyuncu geri itilir ve **geçici olarak** yavaşlar; yavaşlık topun seviyesine göredir (tablo 3.6.1). **Toparlanamadan hız %0 olursa oyun biter.** |
| Hız geri kazanma | Son vuruştan 2 sn sonra başlar, saniyede %10 dolar (tam hıza kadar). |

#### 3.6.1 Çarpma: yavaşlatma + knockback
| Seviye | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| Yavaşlatma çarpanına eklenen | %8 | %12 | %17 | %24 | %32 | %42 | %55 |
| Geri itme (b/sn) | 7 | 8.5 | 10 | 11.5 | 13 | 14.5 | 16 |

- Seviye topun hacminden gelir: 1 top = 1, 2 top = 2, 4 top = 3, 8 top = 4 …
- **Max hız = normal × (1 − çarpan).** Vuruşlar çarpana eklenir; anlık hız ayrıca yüzdeyle kesilmez.
- Geri itme 0.25 sn sürer, bu sırada tuşlar etkisizdir.
- Vuruştan sonra 1 sn tekrar yavaşlanmaz; çarpan top kaybolur (havuza döner).
- **Duran (sersemlemiş) top zarar vermez.** Duvara çaktırmak böylece kaçış penceresi de açar.
- Dash sırasında çarpma sayılmaz.
- Risk: yavaşlayan oyuncu daha kolay yakalanır (ölüm sarmalı). Playtestte bakılacak; ayar: `slowDuration`, `recoveryPerSecond`.

Kod: `Assets/_Project/Scripts/Player/SnowballDamage.cs` (değerler Inspector'da).

#### 3.6.2 Power-up ve anti’ler (kodda)
Haritanın rastgele yerlerinde 2 sn’de bir çıkar, alınmazsa 25 sn’de kaybolur. Power-up’ı yalnızca oyuncu alır; anti’yi kartopu da tetikler.

| Kutu | Tür | Sen alırsan | Kartopu alırsa |
|---|---|---|---|
| TURBO (yeşil) | power-up | 4 sn hız ×1.5 | içinden geçer |
| DONDUR (mavi) | power-up | tüm toplar 2.5 sn donar | içinden geçer |
| IŞINLAN (mor) | power-up | uzak köşeye ışınlanırsın, 3 sn hız ×0.35 | içinden geçer |
| ÇAMUR (kahverengi) | anti | 3 sn hız ×0.5 | o top ×2.5 hızla sana fırlar |
| ÖFKE (kırmızı) | anti | tüm toplar 4 sn ×1.4 hızlanır | aynısı |

**Oyun sonu:** 60. sn’den sonra sürü ile oyuncunun arasına ek ÇAMUR çıkar; 4 sn’de bir ile başlar, 180. sn’de 0,8 sn’de bire iner (`PickupSpawner`, “Oyun sonu” alanları).

Kod: `Scripts/PowerUps/`; değerler `Prefabs/Pickups/` içindeki prefab’larda.

### 3.7 Skor, kombo, Çığ
- Skor: kademe skoru × kombo çarpanı. **Kombo:** önceki birleşmenin 3 sn içinde yeni birleşme → kombo +1, çarpan `1 + 0.25 × kombo`. Hiç birleşme olmadan 3 sn → kombo sıfırlanır.
- Hayatta kalma da küçük skor verir (ör. +1/sn) → oyun hızlanır.
- **ÇIĞ:** T7 + T7 ezilirse → "ÇIĞ!" — ekran flaşı, T1–T4 toplar silinir (skora sayılır), hız tamamen dolar (öneri), büyük bonus. Oyun devam eder (sonsuz mod).

### 3.8 Spawn — sürü dalgaları
- Toplar **tek tek değil, paket (sürü) halinde** kenardan doğar: 3–6 top, sıkı bir kümede, aynı yöne.
- Yeni sürü, **mevcut tehdit < hedef tehdit** olduğunda gelir. `Hedef(t) = 6 + 0.12 × saniye` (üst sınır ~40).
- Tehdit = ekrandaki topların maliyet toplamı (tablo). Birleşme tehdidi düşürür (2×T1=2.0 → T2=1.8) → oyuncu başarılı olunca nefes alır.
- Paket kompozisyonu: başta çoğunlukla T1, zamanla T2/T3 karışır → birleştirilecek aynı kademe sayısı yüksek tutulur.
- **Adalet:** oyuncuya <5 birim yakında doğmaz; doğmadan 1 sn önce kenarda ok/uyarı gösterilir.
- **Yoğunluk:** hedef tehdit ve üst sınırlar `yoğunluk` çarpanıyla ölçeklenir (küçük demo arenada ×1, büyük haritada ×3: ~120 topa kadar). Yoğunlukta paketler de büyür (≈ ×1.6).
- **Büyük haritada** paketler oyuncunun **ekran dışı çevresinde** (14–18 birim) doğar; ekran kenarında kırmızı ok gösterilir. Böylece oyuncu her yönden sıkıştırılabilir ve hız cap'i yüksekken yakalanma mümkün olur.

### 3.9 Sürü takibi: engellerde takılmadan, birlikte (revize — v7)
**Eski yöntemin (v6) sorunu:** toplar sürü *merkezine* yöneliyordu. (a) Merkez engelin arkasına/içine düşünce toplar engele doğru çekiliyordu, (b) merkez bazen oyuncuyu hedeflemiyordu (toplar birbirini hedefliyordu), (c) sürüden kopan/duran top öndekileri tıkıyordu, (d) ölçümde küçük arenada topların ~%4'ü sürekli takılı kalıyordu.

**Araştırma özeti** (Treuille ve ark. *continuum crowds*, Patil ve ark. *navigation fields*, Game AI Pro *flow field tiles*, Supreme Commander 2 / Planetary Annihilation uygulamaları):
- **Akış alanı (flow field):** hedeften başlayan *tek* bir maliyet alanı (Dijkstra); her hücre hedefe giden yönü saklar. Hedef dışında yerel minimum yok → engel arkasında takılmaz. Maliyet top sayısından bağımsız (tüm sürü için tek alan).
- Eksik yanı: toplar-arası çarpışmayı çözmez → yerel yönlendirme gerekir (itme/ayrılma), kalabalıkta yoğunluk maliyeti eklenebilir.
- Rubber-band (yarış oyunları): geride kalana hız bonusu, öndekine yavaşlama. Çok belirgin olursa hile gibi hissedilir → sınırlı tutuyoruz.
- Klasik boids/merkeze-çekim: komşu/merkez tabanlı olduğu için engel bilmez; ölçümde sürüyü *daha çok* dağıttı (3.09 b vs 2.80 b).

**Karar — "herkes doğrudan oyuncuyu hedefler, merkez hedef değildir":**
1. **Hedef = oyuncu (her zaman), engeli DOLANMAZLAR.** Toplar doğrudan sana yönelir, ivmelenir; dönüş hızları sınırlı olduğu için ani manevrada duramaz/dönemez → duvara/ağaca **tam hızda çarpar**, durur, yeniden ivmelenir (birleşme mekaniği buradan çıkar). *(İlk v7 denemesinde akış alanı her zaman açıktı; toplar duvarı dolanıp hiç çarpmıyordu — hata, kaldırıldı.)*
   **Akış alanı yalnızca kurtarma aracı:** hedefe dik saplanıp ilerleyemeyen top (bkz. madde 6) 1.8 sn akış alanını izleyip duvarı dolanır. Alan 0.2 sn'de bir yeniden hesaplanır (1 birimlik hücre, 60×36 ≈ 2160 hücre). Demoda "Engelleri dolanma" düğmesiyle her zaman açılıp karşılaştırılabilir.
2. **Yan çekim (merkez yalnız yanlarda toplar):** gruba çekimin sadece akışa **dik** bileşeni uygulanır (üst sınır: akış yönüne 58°). Merkez topu oyuncudan uzağa ya da engele çekemez; merkez engelin arkasındaysa (görüş hattı yok) yok sayılır.
3. **Her topun manevrası farklı:** dönüş hızı tier'e göre (büyük = tanker) ve sürü hızı arttıkça azalır (`dönüşHızı = taban × clamp((4/sürüHızı)^0.8, 0.25, 1)`).
4. **Yol-bazlı rubber-band:** top, kendi sürüsünün *yol uzaklığı* ortalamasıyla kıyaslanır. Geride kalan hız sınırını **%100**'e kadar aşar (5 birim geride = tam bonus; yani sürü cap'inin 2 katına kadar — hız cap'inin üstünde toparlanma), öndeki **%50**'ye kadar yavaşlar (5/4 birim fark = tam etki). Düz mesafe değil yol uzaklığı → engel arkasındaki top "yakın" sayılıp ihmal edilmez.
5. **Öncelikli itme (tıkaç yok):** iki top çakışınca hızlı/ağır olan yavaş/hafifi iter. Çarpıp duran top geçiş yolunu kapatmaz.
6. **Takılma bekçisi:** 0.5 sn'de komutlanan hızın %30'undan az ilerleyen top (oyuncuya 2.5 birimden uzak, sersemlemiş değil) **0.6 sn "hayalet"** olur (toplarla çarpışmaz), **1.8 sn akış alanını izler** ve ±0.5 rad yana kayar. Hata ayıklamada mor kesikli halka ve "Takılan top" göstergesi var.
7. **Yeni paketler** mevcut en büyük sürüye bağlanır (grup kimliği artık yalnız rubber-band ve yan çekim için).

**Demo ölçümleri** (skor 1500, rastgele duvarlar, 20–40 sn koşular; büyük haritada oyuncu çemberde dolaşıp ölümsüz — sabit duran oyuncu 5 sn'de ölüyordu, ölçümü geçersiz kılıyordu):

| Düzen | Dağınıklık | Uzak top (>4 b) | Ana küme dışı | Takılı top (küçük arena) |
|---|---|---|---|---|
| Yok (sadece kovala) | 4.60 b | %44 | %32 | ~%0 |
| Eski: merkez + tasma (v6) | 2.29–2.76 b | %11–15 | %8–9 | **%4** |
| Akış alanı HEP açık (dolanıyorlar — istenmeyen) | 2.8–3.1 b | %15–19 | %10 | %0 |
| Doğrudan hedef, hafif rubber-band (%50/%35) | 1.8 b (küçük) / 3.0 b (büyük) | %11 / %19 | %13 | %0.02–0.1 |
| **Karar: doğrudan hedef + güçlü rubber-band (%100/%50) + takılınca akış alanı** | **1.55 b / 2.9 b** | **%7 / %18** | **%10 / %13** | **~%0** |

Yorum: her top **kendisi doğrudan oyuncuyu hedefliyor** (merkez hedef değil), buna rağmen sürü bütünlüğü eski merkez yöntemiyle aynı seviyede (büyük harita dağınıklığı 2.9 b vs 2.85 b; küçük arena 1.55 b vs 1.5 b) ve takılma yok (eski yöntemde küçük arenada %3–15). Yan çekimi artırmak işe yaramadı (hedefle çakışıyor); asıl etkili olan yol-bazlı rubber-band. Birleşme sayısı korunuyor (büyük harita 40 sn: 18).
**Unity notu:** `FlowField` (hücre maliyeti + yön dizisi, `FixedUpdate`'te 5 Hz yeniden hesap), toplar `Rigidbody` ile yönü okur; `GameTuning`: `sürüCap`, `oyuncuCap`, `yetismeBonusu`, `ondekiYavaslama`, `yanCekim`, `takilmaEsigi`. Eski merkez yöntemi demoda "Merkez (eski)" modunda karşılaştırma için duruyor.

---

## 4. Engeller (oyunu eğlenceli yapan kısım)

> **Koddaki güncel engeller (jam):** `Art/Models/beykent1.blend` modellerinin sadeleştirilmiş kopyaları (kardan adam, yılbaşı ağacı, kütük, iglo, 3 çalı), `Art/Models/Optimized/` altında; prefab'lar `Prefabs/Obstacles/`, zemin `Prefabs/Floor`. Oyun `.blend` dosyalarına bağlı değil (Blender gerekmez; model değişirse kopyalar yeniden çıkarılmalı). Clay görünümü `Art/Shaders/Clay.shader` (Linear renk uzayı). Aşağısı ilk tasarım.
> **Güncel kamera:** eğik (~52°) takip, oyuncuyu geriden izler, dash'te görüş açısı açılır, toplar uzaklaşınca geri çekilir, ekran dışındaki birleşmiş toplar kenarda nokta olarak görünür (`Scripts/Camera/CamFollow.cs`).

**Sert yüzey = arena duvarı + engeller.** Hepsi aynı kuralı paylaşır: çarpan top durur ve yeniden ivmelenir; hız eşiğini geçerse ezme/birleşme denenir. Oyuncu engellerle **toplara sürü hizası ve çarpma hızı** kazandırır.

| Engel | Davranış | Neden eğlenceli |
|---|---|---|
| **Arena duvarı** | Sert yüzey; temel birleştirme noktası | Oyuncu duvar boyunca koşup sonra keskin döner → sürü duvara çarpar. |
| **Ağaç / Kaya** (statik) | Sert yüzey. Çarpan top durur ve yeniden ivmelenir | Arena ortasında birleştirme noktası; oyuncunun siperi; sürüyü bölüp toparlanma farklarıyla hizaya sokar. |
| **Rastgele duvar blokları** | Her oyun başında arenaya yatay/dikey (2.4–4.6 × 0.5 birim) bloklar **rastgele** serpilir (birbirinden ≥2.4, ağaçlardan ≥2.0 uzak; oyuncu ve başlangıç sürüsünden ≥2.3 uzak). Sert yüzey. | Her oyun farklı bir düzen; oyuncu "bu düzende sürüyü hangi duvara çekeyim?" diye düşünür. |
| **Uzun kaya duvarı / çit** | Sert yüzey (uzun) | Koridor oluşturur; sürüyü dar alanda sıkıştırır → ezilme şansı artar. |
| **Buz plakası** (alan) | Üstündeki toplar ve oyuncu **yön değiştiremez** (dönüş çevikliği çok düşer) | Buza giren sürü düz gider → arkasından keskin dönerseniz sürü kayıp duvara tam hızda gider. Oyuncu için risk: o da kayar. |
| *Stretch:* Yaylı engel (bumper) | Çarpan topu durdurmaz, geri fırlatır | Yeni his; kural istisnası, sonra düşünülür |
| *Stretch:* Hendek | Düşen top yok olur (skor yok) | Alan temizleme, kayıp riski |

**Harita:** oyun haritası **60×36 birim** (3×3 büyük), kamera oyuncuyu **yumuşakça takip eder** (hareket yönüne doğru hafif önden bakar; görüş alanı ≈ 20×12 birim, 3D'de yukarıdan ~60° açılı). Sağ üstte **mini harita** (ağaçlar, buz, duvar blokları, toplar, oyuncu, kamera kutusu). Kenarlarda alçak kar tümseği/çit (görünmez collider). Her oyun başında **rastgele** ~34 ağaç, ~6 buz plakası ve 18 duvar bloğu serpilir (oyuncunun başlangıcından uzak). Küçük demo arena (20×12) sabit kamerayla anlatım içindir.

---

## 5. Tasarım riskleri, çözümler ve açık sorular

| Risk | Çözüm |
|---|---|
| Birleşme çok nadir → oyuncu bir şey yapamıyor | `birleşmeEşiği` oranını düşür (0.85 → 0.7), partner arama mesafesini artır, paketleri daha sıkı spawn et |
| Birleşme çok kolay / zincirleme | `mergeCooldown` süresini artır; eşiği yükselt; tek olayda tek birleşme kuralı |
| Hız artışı çok sert / oyun haksızlaşıyor | `Hmax` sınırı, `k` ayarı, oyuncu hızı her zaman sürüden yüksek (Δ) |
| Yüksek hızda toplar hiç dönemeyip sürekli duvara çarpar → birleşme aşırı kolay | Dönüş çarpanı alt sınırı (0.25), üs (0.8) ve `Hmax` ayarı |
| Yüksek hızda küre "içinden geçer" | `Continuous Dynamic`, Y kilidi, solver iterasyonu ↑; sert yüzey çarpmasını kod tarafında da işle |
| 3D'de derinlik/okunabilirlik | Yukarıdan ~60° kamera, güçlü silüet/renk kontrastı, toplara yer gölgesi, oyuncuya parlak renk |
| Çok top → FPS düşer | Tehdit bütçesi üst sınırı + object pool |
| Kaçmak sıkıcı | Dash, kombo, hız artışı |

**Açık sorular (Gün 1 kickoff'ta netleştirelim):**
1. Top–top çarpışması hiç birleşme yaratmasın mı? *(Plan: yaratmasın; sadece sert yüzey + sıkışma.)*
2. Sürü cap'i (22), oyuncu cap'i (14), artış katsayısı (0.0013/skor) ve oyuncu oranı (×1.10) doğru mu? Oyuncu cap'ine hangi skorda ulaşılıyor (≈ skor 6700'de sürü hızı 12.7)? Toplar yeterince yakalıyor mu, yoksa çok mu? *(Playtest'te ayarlanacak.)*
3. Ağaç/kaya da duvar gibi birleştirsin mi? *(Plan: evet, aynı kural.)*
4. Önceki planda olan "şok dalgası"yı kaldırdık (zincirleme önlemi). Küçük bir itme görseli (halka efekti) yeter mi?

**Tüm sayılar tek yerde:** `Assets/_Project/Settings/GameTuning.asset`. Playtest sırasında oyun açıkken ayarla.

---

## 6. Kapsam (MoSCoW)

**MUST (Gün 1 sonu çalışır olmalı)**
- [ ] Oyuncu hareketi + dash
- [ ] Sürü: ortak hız, `CHASING / STUNNED / RECOVERING` durumları, hızla azalan dönüş çevikliği, sürü bağlılığı (hizalanma)
- [ ] Sert yüzeye çarpma → hız sıfırlama + toparlanma ivmesi
- [ ] Rastgele duvar bloğu üretimi
- [ ] Büyük harita (60×36) + takip kamerası + mini harita + yüksek top yoğunluğu
- [ ] Grup bağı: kalıcı grup, tasma, yetişme bonusu (§3.9)
- [ ] Kademe verisi + sert yüzey ezilmesiyle birleşme + **mergeCooldown**
- [ ] Skor → ortak hız artışı
- [ ] Sürü spawner (tehdit bütçesi)
- [ ] Hız (can) / skor / game over / yeniden başla
- [ ] Ağaç/kaya + arena duvarı

**SHOULD (Gün 2 öğlene kadar)**
- [ ] Buz plakası, uzun çit
- [ ] Kombo, Çığ (T7+T7)
- [ ] Cooldown görsel geri bildirimi
- [ ] Ana menü, skor kaydı (PlayerPrefs), kısa "nasıl oynanır"
- [ ] Spawn uyarı oku

**COULD (zaman kalırsa)**
- [ ] Juice: ekran sarsıntısı, hit-stop, squash&stretch, kar parçacığı, ses/müzik
- [ ] 2. arena düzeni
- [ ] Yaylı engel (bumper), hendek
- [ ] Sıcak kakao (can) vb. güçlendiriciler

**WON'T:** çok oyunculu, seviye sistemi, hikâye, ayar menüleri.

> **Menü (jam kararı, ayar menüsü eklendi):** ana menü, duraklat, ayarlar (ses, kamera uzaklığı, tam ekran), yapımcılar ve oyun sonu ekranı `Prefabs/UI/GameMenu` prefab'ında; mantığı `Scripts/UI/GameMenu.cs`. Gamepad: analog / D-pad gezinir, A seçer, B geri, Start duraklatır (klavye: oklar, Enter, Esc).

**Kesme sırası (geride kalırsak):** 2. arena → güçlendiriciler → bumper/hendek → buz plakası → kombo. **Asla kesilmeyecek:** sürü + sert yüzeyde ezilme + cooldown (oyunun kimliği).

---

## 7. İki günlük takvim

> Saatler örnek (09:00 başlangıç). Jam bitiş saatine göre **geri sayarak** kaydırın. Kural: **bitişten 3 saat önce feature freeze**, son 1 saat sadece build + gönderim.

### GÜN 1 — "Eğlenceli mi?"

| Saat | Ne | Kim |
|---|---|---|
| 09:00–10:00 | Kickoff: repoyu klonla, Unity 6000.3.10f1 ile aç, **açık soruları (§5) karara bağla**, roller, bir **Sandbox sahnesi** aç | herkes |
| 10:00–13:00 | **A (Oynanış 1):** `PlayerController` (hareket+dash), ortak hız sistemi (`HerdSpeed`). **B (Oynanış 2):** `Snowball` durum makinesi (CHASING/STUNNED/RECOVERING) + sürü bağlılığı, sert yüzey çarpma algısı, `SnowballTier` SO. **Sanat:** palet + primitive placeholder'lar (küre=kartopu, kapsül=karakter, silindir=ağaç, zemin, duvar) → sonra low-poly paketler (lisansı README'ye). **Ses/Tasarım:** referans toplama, SFX listesi | |
| 13:00–14:00 | Öğle + **ilk entegrasyon:** `Game.unity` sahnesinde birleştir (tek kişi sahne sahibi) | |
| 14:00–17:00 | **Birleşme + cooldown** (en kritik parça), sürü spawner, `GameManager` (skor/game over), skor→hız bağı, ağaç/kaya + duvar. Sanat: gerçek modelleri sokmaya başla (kamera + ışık + gölge) | |
| 17:00–18:30 | **PLAYTEST #1 — "Eğlence kapısı".** Sorular: sürüyü duvara çarptırmak keyifli mi? Birleşme çok nadir/çok sık mı? Hız artışı hissediliyor mu? Eşikleri (`birleşmeEşiği`, `mergeCooldown`, dönüş çevikliği) ayarla. Çalışmıyorsa kuralı değiştir, kodu süsleme | herkes |
| 18:30–21:00 | UI (skor, hız çubuğu), buz plakası + çit, cooldown görseli, arena/arka plan. `main` her zaman açılabilir olsun | |
| 21:00 | **Git etiketi `day1-playable`**, kısa not: "neyi kestik, neyi tuttuk" | |

**Gün 1 çıkış kriteri:** Oyuncu keskin manevrayla sürüyü duvara çarptırıp "ezildiler, birleştiler!" anı yaşıyor; hız artışı hissediliyor.

### GÜN 2 — "Hisset ve cilala"

| Saat | Ne | Kim |
|---|---|---|
| 09:00–10:00 | **Taze göz playtest** (arkadaş/aile) → hata + his listesi (en önemli 5) | |
| 10:00–13:00 | Kombo, **Çığ**, ana menü, skor kaydı, spawn uyarı oku, nasıl oynanır. Sanat: son modeller/materyaller, UI. Ses: SFX (pop/ezilme, çarpma, hasar, dash, çığ) | |
| 13:00–14:00 | Öğle + entegrasyon | |
| 14:00–16:00 | **Juice:** ekran sarsıntısı, hit-stop, squash&stretch (ezilme!), kar parçacığı, müzik. İkinci arena (kalırsa) | |
| **16:00** | **FEATURE FREEZE** — artık sadece hata düzeltme & denge | |
| 16:00–18:00 | Denge (hız eğrisi, eşik, cooldown), hata temizliği, performans (pool), çözünürlük testi | |
| 18:00–19:30 | **Build** (WebGL + Windows), itch.io sayfası: başlık, açıklama, ekran görüntüleri/GIF, kontroller | |
| 19:30–20:00 | Tampon / son kontrol / gönderim | |

---

## 8. Teknik mimari (hafif tutuyoruz)

```
Assets/_Project/
  Scripts/
    Core/        GameManager, GameTuning (SO), HerdSpeed (skor→ortak hız), ScoreSystem
    Player/      PlayerController, PlayerHealth
    Snowball/    Snowball (durum makinesi + sürü bağlılığı), SnowballTier (SO), SnowballSpawner, MergeSystem
    Obstacles/   HardSurface (işaretleyici), IceZone
    UI/          HUD, MainMenu, GameOver
  Prefabs/  Scenes/  Art/{Models,Materials,Textures,UI}  Audio/  Settings/
```

- **3D Rigidbody + SphereCollider/CapsuleCollider**; toplarda `Freeze Position Y`, `Continuous Dynamic`. Unity 6'da `linearVelocity` / `linearDamping` / `angularDamping` kullanın (eski `velocity`/`drag` değil); fizik materyali sınıfı `PhysicsMaterial`.
- **Hareket kodla yönetilir:** toplar fizik motoruna itilmez; `linearVelocity` her `FixedUpdate`'te durum makinesinden hesaplanır (ortak hız, hızla azalan dönüş sınırı, ivmelenme, sürü bağlılığı). Çarpma tespiti `OnCollisionEnter` (normal yönündeki hız = `Vector3.Dot(relativeVelocity, normal)`).
- **`HardSurface` bileşeni** duvar/ağaç/kayaya takılır; çarpma kuralı tek yerde (`MergeSystem`).
- `MergeSystem`: çarpmada partner arama (`Physics.OverlapSphere`, aynı kademe, cooldown'da değil, en yakın tek top) → birleşme. Olay başına tek birleşme. Birleşen top `mergeCooldown` timer'ı taşır.
- Görsel küre child objede hıza göre döner (rolling hissi).
- Buz plakası: Trigger; giriş/çıkışta hem top hem oyuncu için dönüş çevikliği çarpanı değişir.
- Top nesneleri **pool**'dan gelir. Ayar sayıları koda gömülmez → `GameTuning`.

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

# Plan: Çığ, tier hedefi ve final boss

Durum: **öneri, onay bekliyor** (12.12.2026). Eski tasarım: [PLAN.md](PLAN.md).

## 1. Fikirlerin değerlendirmesi

| Fikir | Karar | Neden |
|---|---|---|
| Harita zamanla büyüsün | **Yapma** | Kamera haritanın küçük bir parçasını görüyor, büyüme fark edilmez. Toplar dağılır, birleşme seyrekleşir. |
| Harita çığla küçülsün | **Yap, ana fikir bu** | Baskı ve yoğunluk artar, birleşme kolaylaşır, büyük bir görsel an olur, temaya oturur. |
| Engeller kırılsın, yerine yenisi çıksın | **Yap, dayanıklılıkla** | Engel birleştirme aletimiz. Her çarpışta kırılırsa alet elimizden gider. |
| Zamanla top ve engel artsın | Top **evet**, engel sayısı **hayır** | Arena küçülürken engel de artarsa sıkışır. Engel sayısı azalır, yoğunluk hafif artar. |
| Hız artsın (Subway Surfers hissi) | **Yap** | His yalnız sayıdan gelmez: görüş açısı ve müzik de hızlanmalı. |
| Duvar yerine yükselen dağ | **Yap** | Çığın kaynağı da açıklanır. Kameraya yakın kenar alçak olmalı, yoksa oyuncuyu kapatır. |
| Kazanma: T7 + sinematik + final boss | **Yap, en iyisi bu** | Aynı beceriyle (çek, kaç, çarptır) biten bir doruk. En pahalı parça. |

## 2. Akış (tek tur yaklaşık 5 dakika)

Yeni bir tier ilk kez oluşunca çığ düşer. Sayılar başlangıç değeridir, oynayarak ayarlanacak.

| Tier | Toptaki küçük top | Arena kenarı | Sahnedeki top hedefi | Engel | Sürü hızı |
|---|---|---|---|---|---|
| 1 | 1 | 72 | 20 | 40 | 7 |
| 2 | 2 | 64 | 26 | 34 | 8 |
| 3 | 4 | 56 | 26 | 28 | 9 |
| 4 | 7 | 48 | 22 | 22 | 10 |
| 5 | 11 | 42 | 20 | 17 | 11 |
| 6 | 16 | 36 | 18 | 13 | 12 |
| 7 | 24 | 36 | final | faza göre | boss |

Oyuncu hızı = sürü × 0,95 (bugünkü oran). Bugünkü 10'luk oyuncu tavanı kalkar. İvme, dönüş ve dash de hızla birlikte ölçeklenir.

## 3. Kurallar

**Tier.** Birleşme kuralı aynı kalır: duran topa hızlı çarpan birleşir, boylar toplanır. Ekranda "En büyük: T3 / T7" ve sonraki tier'a ilerleme görünür.

**Çığ.** 2,5 sn uyarı (kamera sarsılır, kenarlarda kar tozu), sonra dağ 3 sn'de içeri gelir. Altında kalan engel yok olur, küçük top havuza döner, büyük top ve oyuncu içeri itilir. Oyuncu ayrıca yavaşlar, ama ölmez. 45 sn yeni tier açılmazsa arena yine bir adım daralır (en fazla bir adım önden gider), böylece oyun tıkanmaz.

**Kırılan engel.** Dayanıklılık: çalı 1, ağaç ve kardan adam 3, iglo 5. T4 ve üstü top tek vuruşta yıkar. Çarpan top her durumda durur, yani birleşme fırsatı kalır. Yıkılanın yerine 4 sn sonra ekran dışında yenisi kardan yükselir.

**Final.** T7 oluşunca siyah şeritler iner, tüm toplar merkezde tek dev topa birleşir (dash ile geçilebilir), oyuncu tam hızla başlar. Üç faz, her fazın başında hız yenilenir:

1. **Hücum.** Arenada tek bina çıkar. Boss 1,3 sn nişan alır, düz hücum eder; hücumu binaya çarptır. 3 isabet. Dağa çarparsa yalnız sersemler.
2. **Sıçrama.** Boss küçülür, havaya sıçrar; kendi gölgesi kaybolur. Sonra hedef gölgesi oyuncuyu izleyerek büyür, kızarınca yerinde kalır ve boss iner. Üstüne inerse hız %40 düşer. Ağacın üstüne inerse canı azalır; 3 kez.
3. **Kaçış.** Üç küçük topa bölünür ve kaçarlar: oyuncudan yavaş ama çok daha çevik, engellere takılmaz. Haritada engeller çıkar; çarpan oyuncu yavaşlar (engeller tek başına dondurmaz). Üçünü de patlat: **kazandın**, süre ve en iyi süre yazılır. Uzarsa toplar yorulup yavaşlar.

Editörde test için F8: kovalamacada finale atlar, finalde sıradaki faza geçer. Ayarların hepsi sahnede `Game` üzerindeki `BossFight` bileşeninde.

**Kaybetme.** Bugünkü gibi: hız %0 olursa oyun biter.

## 4. Bugünkü kodda düzeltilmesi gerekenler

- `maxMergeSize = 8`: en fazla 4. seviye oluşabiliyor. 24 olmalı, seviye hesabı yukarıdaki tabloyu kullanmalı.
- Oyuncuya çarpan top siliniyor (`SnowballDamage`): büyük topu kaybetmek ilerlemeyi bozar. T3 ve üstü silinmesin, sersemlesin.
- Geride kalan toplar havuza dönüyor (`Spawner.RecycleStragglers`): büyük toplar hariç tutulmalı.
- Toplar ekran dışında doğuyor: küçük arenada yer kalmaz. Dağın yamacından yuvarlanarak gelsinler.
- `Spawner`, `PickupSpawner` ve ışınlanma zemin boyutunu (100×100) okuyor: güncel arena sınırını okumalı.
- 60 sn'lik kreşendo dalgası kalkar, yerini çığla gelen dalga alır.

## 5. Aşamalar (her biri oynanabilir biter)

| # | İş | Boyut | Bitti sayılması için |
|---|---|---|---|
| 1 | Tier sistemi, hedef göstergesi, hız artışı | Küçük | T7'ye ulaşılabiliyor, ulaşınca geçici "kazandın" çıkıyor |
| 2 | Dağ arenası ve çığla daralma | Orta | Duvar yok, her yeni tier'da arena daralıyor, toplar yamaçtan geliyor |
| 3 | Kırılan ve yeniden doğan engeller | Küçük-orta | Büyük top yıkıp geçiyor, engel yenisiyle yer değiştiriyor |
| 4 | Sinematik ve final boss | Büyük | Baştan sona oynanıp kazanılabiliyor |
| 5 | Ses, denge, "nasıl oynanır", WebGL ve Windows build | Orta | Build açılıp bir tur oynanıyor |

Projede hiç ses dosyası yok. Hız hissi ve final için en az çarpma, birleşme, çığ sesi ve bir müzik gerekiyor.

**Zaman azsa kesme sırası:** sinematiğin süsü (yalnız şerit ve 2 sn geçiş kalır), engelin yeniden doğması, dağ görselinin ayrıntısı. **Kesilmeyecek:** tier hedefi, çığla daralma, final.

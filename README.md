https://meet.google.com/qjx-kgkq-pbi

# E-CVRP için Simulated Annealing (SA)

**Elektrikli Kapasiteli Araç Rotalama Problemi (E-CVRP)** için C# ile yazılmış bir **Simulated Annealing (SA)** uygulaması.

> **Bütün kararları SA veriyor:** müşteri sırası, hangi müşterinin hangi araçta olduğu ve hangi istasyona ne zaman uğranacağı. Bunların hepsi çözümün parçası ve hepsi rastgele komşu hamleler + Metropolis kuralıyla değişiyor.
>
> **SA motoru problemden bağımsız** Değerlendirme fonksiyonu, TSP'deki `EvaluateATour` gibi sadece mesafeyi topluyor ve kısıt ihlallerine ceza ekliyor; hiçbir karar vermiyor.

| E-n22-k4 sonucu (20 koşu, seed 1–20) | |
|---|---|
| En iyi mesafe | **384.68** (bilinen en iyi değer: 384.68, fark %0.00) |
| Ortalama | **390.80** (gap %1.59) |
| Uygun çözüm bulan koşu | **20 / 20** |
| UB'ye ulaşan koşu | **9 / 20** |
| Koşu süresi | ~0.1 sn, ~827 bin değerlendirme |

<p align="center"><img src="docs/img/en_iyi_rota.svg" alt="E-n22-k4 için bulunan en iyi çözüm" width="260"></p>

*E-n22-k4 en iyi çözümü (384.68): 4 araç. ■ depo, ○ müşteri, ▲ dolu = kullanılan şarj istasyonu, ▲ boş = kullanılmayan.*

---

## İçindekiler
1. [Problem: E-CVRP](#1-problem-e-cvrp)
2. [Benchmark seti](#2-benchmark-seti)
3. [Çözüm temsili](#3-çözüm-temsili)
4. [Maliyet fonksiyonu](#4-maliyet-fonksiyonu)
5. [Komşuluk: her adımda tek küçük değişiklik](#5-komşuluk-her-adımda-tek-küçük-değişiklik)
6. [Simulated Annealing implementasyonu](#6-simulated-annealing-implementasyonu)
7. [Sonuçlar](#7-sonuçlar)
8. [Kurulum ve çalıştırma](#8-kurulum-ve-çalıştırma)
9. [Proje yapısı](#9-proje-yapısı)
10. [Sınırlar ve yol haritası](#10-sınırlar-ve-yol-haritası)
11. [Kaynaklar](#11-kaynaklar)

---

## 1. Problem: E-CVRP

Bir depodan çıkan **elektrikli araç** filosu, talepleri bilinen müşterilere hizmet verir. Araçların hem **yük kapasitesi** hem de **batarya kapasitesi** sınırlı. Batarya bitmeden **şarj istasyonlarına** uğramak gerekir. Amaç **toplam yol mesafesini** en aza indirmek (single-objective).

### Kısıtlar
| Kısıt | Açıklama |
|---|---|
| Ziyaret | Her müşteri **tam bir kez** ziyaret edilir. |
| Kapasite | Bir rotadaki toplam talep ≤ **C**. Araç depodan tam yükle çıkar. |
| Enerji | Yay (i, j), **h · d<sub>ij</sub>** enerji harcar. Batarya her an **0 … Q** aralığında kalmalı. |
| Şarj | Depodan ve şarj istasyonundan **tam şarjla** çıkılır. Depo da şarj noktası sayılır. |
| İstasyonlar | Bir istasyon hiç, bir kez ya da **birçok kez** kullanılabilir. |
| Filo | Homojen. Bu projede araç sayısı dosyadaki `VEHICLES` değeri (E-n22-k4 için 4). |

### Amaç fonksiyonu

$$
\min \; f = \sum_{r \in \text{rotalar}} \; \sum_{(i,j) \in r} d_{ij},
\qquad d_{ij} = \sqrt{(x_i - x_j)^2 + (y_i - y_j)^2}
$$

Mesafeler Öklid ve **yuvarlanmıyor** (`double`). İstasyonlara gidiş-dönüş sapmaları da toplamın içinde.

### TSP'den farkı

| | TSP | E-CVRP |
|---|---|---|
| Araç | 1 | Birden çok (E-n22-k4: 4) |
| Kısıt | Yok | Kapasite + batarya |
| Ziyaret edilen düğümler | Her şehir 1 kez | Müşteri 1 kez; istasyon 0..çok kez; depo her rotada |
| Çözüm | Şehirlerin sırası | Müşteri sırası + araç ayırıcıları + istasyon kararları |
| Uygunsuz çözüm | Olamaz | Olabilir (batarya biter, yük aşılır) |
| Maliyet | Tur uzunluğu | Mesafe + kısıt ihlali cezası |

C = ∞ ve Q = ∞ alınırsa tek araç yeter, istasyon gerekmez ve problem TSP'ye dönüşür. Yani **TSP ⊂ CVRP ⊂ E-CVRP**: problem en az TSP kadar zor (NP-zor).

Somut bir örnek: E-n22-k4'te depodan müşteri 1'e mesafe 49.4. Git-dön 98.7 eder, oysa tam şarjla menzil Q/h = 94/1.2 = **78.3**. Yani bu müşteriye istasyonsuz ulaşılamıyor bile.

---

## 2. Benchmark seti

**Kaynak:** M. Mavrovouniotis, C. Menelaou, S. Timotheou, G. Ellinas, C. Panayiotou, M. Polycarpou, *"A Benchmark Test Suite for the Electric Capacitated Vehicle Routing Problem"*, IEEE CEC 2020 (WCCI-2020 EVRP yarışması).
- Yarışma sitesi: <https://mavrovouniotis.github.io/EVRPcompetition2020>
- Teknik rapor: <https://mavrovouniotis.github.io/Papers/TR-EVRP-Competition.pdf>

Örnek dosyalar [`evrp-benchmark-set/`](evrp-benchmark-set) klasöründe; yarışma sitesinde yayımlandığı haliyle duruyor.

### Örnekler

| Örnek | Müşteri | İstasyon | VEHICLES (alt sınır) | C | Q | h | Bilinen en iyi (UB) |
|---|---:|---:|---:|---:|---:|---:|---:|
| **E-n22-k4** | 21 | 8 | 4 | 6000 | 94 | 1.2 | 384.68 |
| E-n23-k3 | 22 | 9 | 3 | 4500 | 190 | 1.2 | 573.13 |
| E-n30-k3 | 29 | 6 | 4 | 4500 | 178 | 1.2 | 511.25 |
| E-n33-k4 | 32 | 6 | 4 | 8000 | 209 | 1.2 | 869.89 |
| E-n51-k5 | 50 | 9 | 5 | 160 | 105 | 1.2 | 570.17 |
| E-n76-k7 | 75 | 9 | 7 | 220 | 98 | 1.2 | 723.37 |
| E-n101-k8 | 100 | 9 | 8 | 200 | 103 | 1.2 | 899.89 |
| X-n143-k7 … X-n1001-k43 | 142 – 1000 | 4 – 35 | 7 – 207 | | | 1.0 | bilinmiyor (dosyada 0) |

E-serisi (Group 1) küçük ve orta boyutlu, bilinen en iyi değerleri var. X-serisi büyük ölçekli ve dosyalarda `OPTIMAL_VALUE: 0` yazıyor, yani UB bilinmiyor.

### Dosya formatı (E-n22-k4, kısaltılmış)

```text
OPTIMAL_VALUE: 384.678035     ← bilinen en iyi değer (kanıtlanmış optimum değil)
VEHICLES: 4                   ← en az araç sayısı
DIMENSION: 22                 ← müşteri + depo (istasyonlar HARİÇ)
STATIONS: 8
CAPACITY: 6000                ← C
ENERGY_CAPACITY: 94           ← Q
ENERGY_CONSUMPTION: 1.20      ← h
EDGE_WEIGHT_FORMAT: EUC_2D
NODE_COORD_SECTION            ← DIMENSION + STATIONS = 30 satır: "id x y"
1 145 215                     ← depo
2 151 264                     ← müşteriler 2..22
...
23 137 193                    ← istasyonlar 23..30 (koordinatları BURADA)
...
DEMAND_SECTION                ← DIMENSION = 22 satır: "id talep"
1 0
2 1100
...
STATIONS_COORD_SECTION        ← sadece istasyon ID'leri (koordinat YOK)
23
...
DEPOT_SECTION
1
-1
EOF
```

**Okurken dikkat edilmesi gerekenler** ([`EvrpReader.cs`](EvrpSolver/Problem/EvrpReader.cs)):
- Anahtarlar **alt çizgili** yazılmış (`ENERGY_CAPACITY`), boşluklu değil.
- `NODE_COORD_SECTION` istasyonları **da** içeriyor; `STATIONS_COORD_SECTION` adına rağmen koordinat içermiyor.
- ID'ler 1 tabanlı. Kodda hepsi 0 tabanlıya çevriliyor: **0 = depo, 1..21 = müşteri, 22..29 = istasyon**.
- Okuyucu bu varsayımları doğruluyor; dosya beklenmedik biçimdeyse sessizce yanlış çalışmak yerine hata veriyor.


### Yarışma protokolü
Yarışmada her örnek **20 bağımsız koşu** (seed 1–20) ile çalıştırılıyor ve koşu başına bütçe **25 000 · n** değerlendirme (n = müşteri + depo + istasyon; E-n22-k4 için 750 000). Bu projede de 20 koşu yapıldı. Koşu başına ~827 bin değerlendirme kullanıldı; bu, bütçenin %10 kadar üstünde (L = 10 × çözüm uzunluğu kuralından geliyor, bkz. [Parametreler](#parametreler-ve-nasıl-belirlendikleri)).

---

## 3. Çözüm temsili

TSP'de çözüm bir şehir sırasıydı. Burada çözüm tek bir `int[]` dizisi ve iki parçası var:

```
sıra    : 13 11 4 3 6 8 | 17 20 18 15 12 | 14 21 19 16 | 10 1 2 5 7 9      ← 21 müşteri + 3 ayırıcı
kutular : 3 → S25,  15 → S27,  10 → S29,  diğer müşteriler → boş            ← her müşteriye bir istasyon kutusu
```

| Parça | Anlamı | Kim değiştiriyor? |
|---|---|---|
| **Müşteri sırası** | Araçların müşterileri hangi sırayla ziyaret ettiği | SA (sıra hamlesi) |
| **Araç ayırıcıları** `\|` | "Depoya dön, sıradaki araç tam yük ve tam şarjla çıksın." 3 ayırıcı = 4 araç. | SA (sıra hamlesi, ayırıcılar da yer değiştirir) |
| **İstasyon kutuları** | Kutu doluysa araç o müşteriden sonra o istasyona uğrar ve tam şarj olur. | SA (istasyon kutusu hamlesi) |

- Dizinin uzunluğu E-n22-k4 için 24 (sıra) + 21 (kutu) = **45**.
- **Araç sayısı sabit:** dosyadaki `VEHICLES` (4). SA ayırıcıların yerini değiştirebilir, sayısını değiştiremez. Toplam talep 22 500, 3 araç en fazla 18 000 taşıyabildiği için 4 araç zaten en az değer.
- Kutu müşteriye bağlı: müşteri sırada yer değiştirince kutusu da onunla gider.
- **Başlangıç çözümü** (TSP'deki `CreateARandomInitialTour`): müşteriler ve ayırıcılar rastgele karıştırılır, bütün kutular boş başlar.

Kod: [`EvrpProblem.cs`](EvrpSolver/Problem/EvrpProblem.cs)

### Bilgisayardaki hâli: tek bir liste

Rotalar ekranda ayrı ayrı çiziliyor, ama SA'nın elindeki çözüm **tek bir `int[]` dizisi**. Rotaları birbirinden ayıran şey dizinin içindeki **ayırıcılar**. Ayırıcılar da sıradaki diğer elemanlar gibi birer sayı (21, 22, 23); müşterilerden ayırt edilmeleri için müşteri numaralarından büyükler.

En iyi çözümün (SA'nın seed 1 koşusunda bulduğu) bilgisayardaki hâli (`dotnet run -c Release -- ornek E-n22-k4` çıktısı):

```
SIRA (konum 0–23): değer 0–20 = müşteri (değer+1), değer 21–23 = araç ayırıcısı |
  konum :   0   1   2   3   4   5   6   7   8   9  10  11  12  13  14  15  16  17  18  19  20  21  22  23
  değer :  12  10   3   2   5   7  21  16  19  17  14  11  22  13  20  18  15  23   9   0   1   4   6   8
  anlamı:  13  11   4   3   6   8   |  17  20  18  15  12   |  14  21  19  16   |  10   1   2   5   7   9
İSTASYON KUTULARI (konum 24–44): konum 24+c = müşteri c+1'in kutusu; 0 = yok, 1–8 = S22–S29
  konum :  24  25  26  27  28  29  30  31  32  33  34  35  36  37  38  39  40  41  42  43  44
  değer :   0   0   4   0   0   0   0   0   0   8   0   0   0   0   6   0   0   0   0   0   0
  anlamı:   -   - S25   -   -   -   -   -   - S29   -   -   -   - S27   -   -   -   -   -   -
```

Değerlendirme bu diziyi soldan sağa bir kez okur: depodan çık, müşterileri sırayla ziyaret et, kutusu dolu bir müşteriden sonra o istasyona uğra, ayırıcıya gelince depoya dön ve sıradaki araçla devam et.

### Örnek: farklı araçlardaki 13 ve 15'in yerini değiştirmek

Müşteri 13 birinci araçta (konum 0), müşteri 15 ikinci araçta (konum 10). **Swap** hamlesi dizide sadece bu iki elemanı yer değiştirir. Ayırıcılar yerinde kaldığı için iki müşteri araç değiştirmiş olur; ayrı bir "araç değiştirme" işlemine gerek yok.

```
önce : [13] 11 4 3 6 8 | 17 20 18 [15] 12 | 14 21 19 16 | 10 1 2 5 7 9
sonra: [15] 11 4 3 6 8 | 17 20 18 [13] 12 | 14 21 19 16 | 10 1 2 5 7 9
```

| | Araç 1 | Araç 2 | Mesafe | Batarya açığı | Kapasite aşımı | **f** |
|---|---|---|---:|---:|---:|---:|
| Önce | 0 → **13** → 11 → 4 → 3 → S25 → 6 → 8 → 0 (yük 5200) | 0 → 17 → 20 → 18 → **15** → S27 → 12 → 0 (5900) | 384.68 | 0 | 0 | **384.68** |
| Sonra | 0 → **15** → S27 → 11 → 4 → 3 → S25 → 6 → 8 → 0 (4800) | 0 → 17 → 20 → 18 → **13** → 12 → 0 (**6300**) | 453.18 | 55.53 | 300 | **1093.93** |

S27, müşteri 15'in kutusunda olduğu için 15 ile birlikte birinci araca taşındı. İkinci araç hem 6000'i aşıyor hem de istasyonsuz kaldığı için bataryası yetmiyor. f = 453.18 + 1000 · (55.53 / 94 + 300 / 6000) = 1093.93, yani **Δ = +709.25**. SA bu hamleyi Metropolis kuralıyla değerlendirir:

| Sıcaklık T | 1000 | 100 | 20 | 5 |
|---|---:|---:|---:|---:|
| Kabul olasılığı e<sup>−Δ/T</sup> | %49.2 | %0.08 | ~0 | ~0 |

Yani sıcakken bu kötü hamle yaklaşık yarı yarıya kabul edilebilir (araştırma), soğukken reddedilir.

Başka iki müşteriyle denemek için: `dotnet run -c Release -- ornek E-n22-k4 --swap 13,15`

---

## 4. Maliyet fonksiyonu

`Evaluate`, TSP'deki `EvaluateATour`'un karşılığı: dizi baştan sona **bir kez** yürünür, mesafeler toplanır, batarya ve yük sayılır. Hiçbir karar verilmez.

$$
f = \text{toplam mesafe} \;+\; \lambda \cdot \left( \frac{\text{batarya açığı}}{Q} + \frac{\text{kapasite aşımı}}{C} \right)
$$

- **Batarya açığı:** bataryanın 0'ın altına düştüğü toplam enerji. İstasyonda ve depoda batarya Q'ya döner.
- **Kapasite aşımı:** araç yüklerinin C'yi aştığı toplam miktar.
- Uygun bir çözümde ikisi de 0, yani **f = gerçek toplam mesafe**.
- λ'nın anlamı: "bir tam batarya ya da bir tam araç kadar ihlal, λ birim mesafe kadar kötü".

**Örnek:** SA'nın başladığı rastgele çözüm (seed 1):

| | Değer |
|---|---:|
| Toplam mesafe | 766.65 |
| Batarya açığı (hiç istasyon yok) | 662.21 |
| Kapasite aşımı (iki araç 10 800 yük taşıyor) | 9600 |
| **f** = 766.65 + 1000 · (662.21 / 94 + 9600 / 6000) | **9411.49** |

Aynı mantıkla, en iyi çözümden S29'u kaldırırsak mesafe 384.68 → 382.96'ya düşer ama batarya açığı 40.25 olur: f = 382.96 + 1000 · 40.25 / 94 = **811.16**. Yani istasyonsuz rota "kısa ama yasak" ve maliyeti çok yüksek.

**Bağımsız kontrol:** [`FeasibilityChecker.cs`](EvrpSolver/Problem/FeasibilityChecker.cs) (yarışma kodundaki `check_solution`'ın karşılığı) rotayı ayrıca yürüyüp her müşterinin tam bir kez ziyaret edildiğini, kapasiteyi ve bataryayı denetler. SA döngüsünde çağrılmaz; testlerde ve her koşunun sonunda bulunan çözümü doğrulamak için kullanılır.

| Test ([`EvaluationTests.cs`](EvrpSolver/Tests/EvaluationTests.cs)) | Sonuç |
|---|---|
| Bilinen en iyi çözüm elle kodlanınca | mesafe 384.68, uygun |
| 10 000 rastgele çözümde `Evaluate` ↔ kontrolcü | 0 uyuşmazlık (mesafe ve uygunluk) |
| 60 000 hamleden sonra çözümün yapısı | sıra hâlâ permütasyon, kutular geçerli |

---

## 5. Komşuluk: her adımda tek küçük değişiklik

SA her adımda mevcut çözümün kopyasında **tek** bir hamle yapar ([`EvrpMoves.cs`](EvrpSolver/Problem/EvrpMoves.cs)):

| Olasılık | Hamle | Ne değişir? |
|---|---|---|
| %50 | **Sıra hamlesi:** swap, insertion ya da inversion, derstekilerin aynısı ([`Operators/`](EvrpSolver/Metaheuristics/Operators)) | Müşteri sırası. Ayırıcılar da yer değiştirdiği için müşteriler araçlar arasında geçer. |
| %50 | **İstasyon kutusu hamlesi:** rastgele bir müşterinin kutusu | boş → rastgele istasyon (**ekle**) · dolu → boş (**kaldır**) · dolu → başka istasyon (**değiştir**) |

| Sıra operatörü | Örnek (i = 1, j = 4) |
|---|---|
| `swap` | `[1 2 3 4 5 6] → [1 5 3 4 2 6]` |
| `insertion` | `[1 2 3 4 5 6] → [1 3 4 5 2 6]` |
| `inversion` | `[1 2 3 4 5 6] → [1 5 4 3 2 6]` |

**İstasyon seçimi için hiçbir kural yok** ("en yakın istasyon" gibi). İstasyon rastgele seçilir; iyi mi kötü mü olduğuna Metropolis kuralı karar verir. Bu, sırt çantası probleminde SA'nın "bir biti çevir" hamlesinin karşılığıdır. TSP'de çözüm sadece bir sıra olduğu için sadece sıra operatörleri vardı; burada çözümde istasyon kutuları da olduğu için onlar için de tek küçük değişiklik yapan bir hamle var.

**Koşudan gerçek örnekler** (inversion, seed 1):

| Sıcaklık T | Hamle | f: önce → sonra | Δ | Karar |
|---:|---|---|---:|---|
| 1867.12 | Müşteri 17'nin kutusu: boş → **S23** (S23, 17 ile 11 arasındaki doğrunun tam üstünde) | 9411.49 → 8411.49 | −1000.00 | Δ < 0, kabul |
| 1867.12 | Müşteri 21'in kutusu: S28 → **S24** | 7740.27 → 7953.14 | +212.87 | e<sup>−Δ/T</sup> = 0.89 > r = 0.43, **kötü ama kabul** |
| 7.99 | Müşteri 11'in kutusu: S27 → **S24** (ikisi de uygun) | 528.04 → 522.30 | −5.75 | Δ < 0, kabul |
| 2.99 | Müşteri 3'ün kutusu: S24 → **boş** (mesafe kısalır ama batarya açığı 29.09) | 414.39 → 719.94 | +305.55 | e<sup>−Δ/T</sup> ≈ 0 < r = 0.94, **ret** |

---

## 6. Simulated Annealing implementasyonu

Dosya: [`EvrpSolver/Metaheuristics/SimulatedAnnealing.cs`](EvrpSolver/Metaheuristics/SimulatedAnnealing.cs)

Bu sınıf yalnızca [`IProblem`](EvrpSolver/Metaheuristics/IProblem.cs) arayüzünü ve bir komşuluk operatörünü görür:

```csharp
public interface IProblem
{
    int Size { get; }                                              // çözüm dizisinin uzunluğu
    void CreateARandomInitialSolution(int[] solution, Random rng); // TSP: CreateARandomInitialTour
    double Evaluate(int[] solution);                               // TSP: EvaluateATour
}
```

İçinde "EVRP", "istasyon" ya da "batarya" kelimesi geçmez; aynı kod TSP'yi de çözer.

### Ana döngü

```csharp
// 1) Rastgele bir başlangıç çözümü üret ve maliyetini hesapla. Başta en iyi = mevcut.
problem.CreateARandomInitialSolution(currentSolution, rng);
currentCost = bestCost = problem.Evaluate(currentSolution);
Array.Copy(currentSolution, bestSolution, n);

// 2) DIŞ DÖNGÜ: sıcaklık donma noktasına (ε) inene kadar devam et.
while (temperature > parameters.Epsilon)
{
    // 3) İÇ DÖNGÜ: her sıcaklıkta sabit sayıda (L) komşu dene → o sıcaklıkta "ısıl denge".
    for (int i = 1; i <= parameters.IterationsPerTemperature; i++)
    {
        // 4) Komşu = mevcut çözümün kopyası + TEK küçük değişiklik (sıfırdan yeni çözüm DEĞİL).
        Array.Copy(currentSolution, nextSolution, n);
        perturb.Apply(nextSolution, rng);

        // 5) Komşunun maliyeti ve farkı: Δ = f(komşu) − f(mevcut).
        nextCost = problem.Evaluate(nextSolution);
        deltaC = nextCost - currentCost;

        // 6a) Daha iyiyse (Δ < 0) her zaman kabul et; en iyiden de iyiyse en iyiyi güncelle.
        if (deltaC < 0)
        {
            Array.Copy(nextSolution, currentSolution, n);
            currentCost = nextCost;
            if (currentCost < bestCost)
            {
                bestCost = currentCost;
                Array.Copy(currentSolution, bestSolution, n);
            }
        }
        // 6b) Daha kötüyse METROPOLİS KRİTERİ: exp(−Δ/T) olasılıkla yine de kabul et.
        //     T büyükken olasılık yüksek (yerel tuzaklardan çıkılır), T küçüldükçe sıfıra yaklaşır.
        else
        {
            random = rng.NextDouble();                                // r ∈ [0, 1)
            metropolisCriterion = Math.Exp(-(deltaC / temperature));
            if (random < metropolisCriterion)
            {
                Array.Copy(nextSolution, currentSolution, n);         // en iyi çözüm burada DEĞİŞMEZ
                currentCost = nextCost;
            }
        }
    }
    // 7) GEOMETRİK SOĞUTMA: sıcaklığı α oranında düşür.
    temperature *= parameters.Alpha;
}
```

*(Kaynak dosyada bunlara ek olarak sadece istatistik için sayaç satırları var; her sıcaklıkta kötü hamle ve kabul edilen kötü hamle sayısını tutuyorlar ve hiçbir kararı etkilemiyorlar.)*

### Derste yazılan TSP koduyla karşılaştırma

Ders örneği `TSP_SA1/TSP.cpp` içindeki `FindTheBestTourUsingSAWithInversionOperatorV1` fonksiyonu.

| Adım | Ders kodu (C++, TSP) | Bu proje (C#, E-CVRP) |
|---|---|---|
| Başlangıç | `CreateARandomInitialTour` | `problem.CreateARandomInitialSolution` |
| Komşu | `nextTour = currentTour` + `PerturbATour…` | `Array.Copy` + `perturb.Apply` |
| Değerlendirme | `EvaluateATour(nextTour)` | `problem.Evaluate(nextSolution)` (mesafe + ceza) |
| Δ | `nextTourCost - currentTourCost` | `nextCost - currentCost` |
| Kabul | `deltaC < 0` ya da `rand < exp(-(deltaC/temperature))` | aynı |
| En iyi | `bestTour` ayrı | `bestSolution` ayrı |
| Soğutma | `temperature *= alpha`, `while (temperature > epsilon)` | aynı |
| Erken durma | `bestTourCost == optimumTourLength` ise dur | **yok**: UB kanıtlanmış optimum değil |

**Bilinçli farklar:**
1. **Çözüm ve hamleler.** Çözümde sıranın yanında araç ayırıcıları ve istasyon kutuları var; bu yüzden sıra hamlelerine bir de istasyon kutusu hamlesi eklendi.
2. **Maliyet.** Mesafe + kısıt ihlali cezası; `double` (bu benchmark'ta mesafeler yuvarlanmıyor).
3. **Erken durma yok.** 384.68 bilinen en iyi değer, kanıtlanmış optimum değil.

### Parametreler ve nasıl belirlendikleri

| Parametre | E-n22-k4 | Nasıl belirlendi? |
|---|---|---|
| **T0** | ≈ 1867 | Veriden ölçüldü: 500 rastgele çözüme birer hamle uygulanıp kötüleşmelerin ortalaması Δ<sub>ort</sub> alındı. Başta kötü hamlelerin %80'i kabul edilsin: e<sup>−Δ<sub>ort</sub>/T0</sup> = 0.8 → T0 = −Δ<sub>ort</sub> / ln 0.8. Rastgele çözümler uygunsuz olduğundan cezalar Δ'ya giriyor ve T0 büyük çıkıyor. |
| **α** | 0.995 | Geometrik soğutma (T ← α·T); yavaş soğuma için 1'e yakın. |
| **ε** | T0 · 10⁻⁴ ≈ 0.19 | Bu sıcaklıkta kötü hamle kabulü zaten 0. |
| **L** | 450 | Derste olduğu gibi 10 × çözüm uzunluğu (10 × 45). |
| **λ** | 1000 | Bütün koşularda uygun çözüm bulan **en küçük** değer (aşağıdaki tablo). |
| **p** (istasyon hamlesi olasılığı) | 0.5 | Ortalaması en iyi olan değer. |
| Sıcaklık seviyesi | 1838 | ln(ε/T0) / ln α |

**Ayar deneyleri** (`tune` komutu; inversion, her satır 20 koşu):

| λ | 1 · 10 · 30 | 100 | 300 | **1000** | 3000 | 100 000 |
|---|---:|---:|---:|---:|---:|---:|
| Uygun çözüm bulan | 0/20 | 16/20 | 19/20 | **20/20** | 20/20 | 20/20 |
| Ortalama (uygunlar) | — | 385.44 | 388.46 | **390.80** | 395.29 | 501.09 |

#### Neden λ = 1000?

λ bir formülden hesaplanmıyor; **deneyerek seçildi**. Ders kodundaki TSP'de λ yok, çünkü TSP'de ihlal edilecek kısıt yok ve maliyet sadece mesafe. Burada batarya ve kapasite kısıtları olduğu için ihlalin kaç birim mesafeye denk sayılacağını belirlemek gerekiyor.

**Örnek:** en iyi çözümden S29 istasyonu çıkarılınca mesafe 384.68'den 382.96'ya iniyor, ama batarya açığı 40.25 oluyor (ihlal oranı 40.25 / 94 = 0.428):

| λ | Ceza = λ · 0.428 | İstasyonsuz çözümün f değeri | İstasyonlu (uygun) çözümle karşılaştırma (f = 384.68) |
|---:|---:|---:|---|
| 1 | 0.43 | 383.39 | Kural dışı çözüm **daha ucuz** görünüyor |
| 10 | 4.28 | 387.24 | Uygun çözüm az farkla ucuz |
| 100 | 42.82 | 425.78 | Uygun çözüm ucuz |
| **1000** | **428.20** | **811.16** | Uygun çözüm açık farkla ucuz |

Bu tek bir ihlal; başka rotalarda kuralı çiğnemek daha çok yol kazandırabiliyor. Bu yüzden karar tek örneğe göre değil, yukarıdaki 20'şer koşuluk tabloya göre verildi:

- **λ küçükse** ceza ucuz kalıyor ve SA kısa ama uygunsuz çözümlerde bitiriyor (λ ≤ 30: 0/20, λ = 100: 16/20, λ = 300: 19/20 uygun).
- **λ çok büyükse** uygunsuz çözümlerin üzerinden geçmek zorlaşıyor ve sonuç kötüleşiyor (λ = 100 000: ortalama 501.09).
- **λ = 1000**, denenen değerler içinde 20 koşunun hepsinde uygun çözüm veren **en küçük** değer.

Bu ayar E-n22-k4 üzerinde yapıldı; başka bir örnekte `tune` komutuyla yeniden denenmeli.

| L | 1 × 45 | 5 × 45 | **10 × 45** | 20 × 45 | 50 × 45 |
|---|---:|---:|---:|---:|---:|
| Değerlendirme | 82 711 | 413 551 | **827 101** | 1 654 201 | 4 135 501 |
| Ortalama | 457.35 | 397.45 | **390.80** | 387.48 | 387.03 |

| p (istasyon hamlesi) | 0.1 | 0.3 | **0.5** | 0.7 | 0.9 |
|---|---:|---:|---:|---:|---:|
| Ortalama | 392.94 | 391.75 | **390.80** | 396.74 | 403.70 |

### T bu problemde neyi ifade ediyor?

Kabul kuralı exp(−Δ/T) ve Δ, f'nin (mesafe + ceza) farkı. Yani **T, SA'nın o anda göze aldığı kötüleşme miktarı.** Koşudaki bütün hamleler sıcaklığa göre gruplanınca:

| Sıcaklık | Kötü hamle kabulü | Kabul edilen sıra hamlelerinden müşteriyi başka araca taşıyan | İstasyon hamlesi kabulü |
|---|---:|---:|---:|
| T > 200 (çok sıcak) | %54.3 | %67.1 | %82.0 |
| 20 < T ≤ 200 (sıcak) | %18.9 | %42.8 | %52.1 |
| 2 < T ≤ 20 (ılık) | %4.5 | %6.7 | %17.5 |
| T ≤ 2 (soğuk) | %0.2 | %0.0 | %4.6 |

- **Çok sıcak:** ceza binen, araçları bozan hamleler bile kabul ediliyor; müşteriler araçlar arasında serbestçe geçiyor, istasyonlar sık değişiyor.
- **Sıcak/ılık:** cezalı hamleler reddedilmeye başlıyor; çözüm uygun hâle geliyor ve müşterilerin araçlara dağılımı oturuyor.
- **Soğuk:** sadece birkaç birimlik mesafe iyileştirmeleri kalıyor (araç içi sıra, daha iyi istasyon). T < 1'de davranış hill climbing'e dönüşüyor.

### "Gerçekten SA mı?" kontrol listesi

| Gereken | Durum |
|---|---|
| Mevcut ve en iyi çözüm ayrı tutuluyor | ✔ `currentSolution` / `bestSolution` |
| Komşu, mevcut çözümden **tek küçük hamle** ile üretiliyor | ✔ sıra hamlesi ya da istasyon kutusu hamlesi |
| Δ = f(yeni) − f(mevcut); Δ < 0 kabul; değilse r < exp(−Δ/T) | ✔ |
| Her sıcaklıkta sabit deneme sayısı (L) | ✔ 450 |
| Geometrik soğutma, T < ε olunca dur | ✔ |
| Kötü hamle kabul oranı yüksek T'de yüksek, soğudukça ~0 | ✔ %80 → 0 ([grafik](#7-sonuçlar)) |
| Bütün kararlar (sıra, araç ataması, istasyonlar) SA'nın hamleleriyle değişiyor | ✔ değerlendirme hiçbir karar vermiyor |

| SA'yı bozan hata | Bu kodda |
|---|---|
| Sadece iyileşmeyi kabul etmek (= hill climbing) | Yok. Kötü hamleler kabul ediliyor; hill climbing kontrolüyle ölçüldü. |
| Her adımda sıfırdan rastgele çözüm (= rastgele arama) | Yok. Komşu her zaman mevcut çözümden türetiliyor. |
| Her adımda en iyiye geri dönmek | Yok. Mevcut çözüm serbestçe dolaşıyor (maliyet grafiği). |
| T'nin kabulü etkilememesi | Yok. Kabul oranı T ile birlikte düşüyor. |
| Minimizasyonda Δ işaretini ters almak | Yok. Δ = yeni − mevcut; Δ < 0 iyileşme. |

---

## 7. Sonuçlar

E-n22-k4, her satır 20 bağımsız koşu (seed 1–20), aynı değerlendirme sayısı (~827 bin). İstatistikler yalnızca uygun (bağımsız kontrolcüden geçen) çözümlerden.

| Yöntem | Uygun çözüm | En iyi | Ortalama | Std | En kötü | Gap ort. % | UB'ye ulaşan |
|---|---:|---:|---:|---:|---:|---:|---:|
| SA (swap + istasyon) | 20/20 | 384.68 | 398.38 | 14.29 | 448.48 | 3.56 | 3/20 |
| SA (insertion + istasyon) | 19/20 | 392.36 | 417.00 | 19.80 | 473.18 | 8.40 | 0/20 |
| **SA (inversion + istasyon)** | **20/20** | **384.68** | **390.80** | **8.01** | 410.44 | **1.59** | **9/20** |
| Hill climbing *(aynı SA kodu, T0 ≈ 0)* | 4/20 | 534.58 | 611.92 | 66.56 | 692.12 | 59.07 | 0/20 |

**Hill climbing kontrolü:** aynı SA kodu, aynı hamleler, aynı değerlendirme sayısı; tek fark T0 ≈ 0, yani kötü hamle hiç kabul edilmiyor. 20 koşunun sadece 4'ünde uygun çözüm bulabildi ve ortalaması %59 kötü. İyi sonucu SA'nın kötü hamleleri kabul etmesi getiriyor.

### Kötü hamle kabul oranı (inversion, en iyi koşu)
Yatay eksende sıcaklık (log ölçek, soldan sağa soğuyor), dikey eksende Δ > 0 olan komşulardan kabul edilenlerin yüzdesi. T0'da tasarlandığı gibi ~%80, soğudukça 0.

![Kötü hamle kabul oranı](docs/img/kabul_orani.svg)

### Maliyetin seyri (inversion, en iyi koşu)
Gri: mevcut çözüm (f = mesafe + ceza). Mavi: en iyi çözüm. Yeşil: UB = 384.68. Yüksek sıcaklıkta mevcut çözüm uygunsuz ve kötüleşebiliyor; soğudukça ceza sıfırlanıyor ve f gerçek mesafeye iniyor. En iyi çözüm ayrı tutulduğu için hiç kötüleşmiyor.

![Maliyetin seyri](docs/img/maliyet_seyri.svg)

### En iyi çözüm (384.68, bağımsız kontrolcüyle doğrulandı)

| Araç | Rota (S = şarj istasyonu) | Yük / 6000 | Mesafe |
|---|---|---:|---:|
| 1 | 0 → 13 → 11 → 4 → 3 → **S25** → 6 → 8 → 0 | 5200 | 108.18 |
| 2 | 0 → 12 → **S27** → 15 → 18 → 20 → 17 → 0 | 5900 | 86.05 |
| 3 | 0 → 10 → **S29** → 1 → 2 → 5 → 7 → 9 → 0 | 5800 | 113.59 |
| 4 | 0 → 14 → 21 → 19 → 16 → 0 | 5600 | 76.86 |

Bu çözümdeki her şey SA'nın kararı: müşterilerin sırası, araçlara dağılımı (ayırıcıların yeri) ve üç istasyon (12'den sonra S27, 3'ten sonra S25, 10'dan sonra S29).

### Sunum ve rapor dosyaları

| Dosya | İçerik |
|---|---|
| [`sunum/EVRP_SA_sunum.html`](sunum/EVRP_SA_sunum.html) | Ders sunumu: problem, temsil, maliyet, hamleler, SA kodu, parametreler, koşudan gerçek hamleler (önce/sonra haritaları ve Metropolis kararı), bütün koşunun animasyonu, sonuçlar, olası sorular |
| [`results/E-n22-k4_SA_deney_raporu.html`](results/E-n22-k4_SA_deney_raporu.html) | Operatör karşılaştırması ve hill climbing kontrolü |
| [`results/E-n22-k4_SA_tek_kosu_inversion_seed1.html`](results/E-n22-k4_SA_tek_kosu_inversion_seed1.html) | Tek koşunun ayrıntısı (+ `_log.csv`: her sıcaklığın kaydı) |

---

## 8. Kurulum ve çalıştırma

**Gereksinim:** [.NET SDK](https://dotnet.microsoft.com/download). Proje `net11.0` hedefliyor; başka bir sürüm kullanılacaksa [`EvrpSolver.csproj`](EvrpSolver/EvrpSolver.csproj) içindeki `TargetFramework` değiştirilebilir (ör. `net8.0`).

```bash
git clone https://github.com/hsefakcay/EVRP-Simulated-Annealing.git
cd EVRP-Simulated-Annealing/EvrpSolver
```

Tek SA koşusu. Her yeni en iyide, ders kodundaki `cout` gibi bir satır yazar ve sonunda HTML raporu üretir:
```bash
dotnet run -c Release -- run E-n22-k4 --op inversion --seed 1 --verbose
```

Çözüm dizisini göster ve iki müşterinin yerini değiştirip değerlendir (derste canlı gösterim için):
```bash
dotnet run -c Release -- ornek E-n22-k4 --swap 13,15
```

Testler (değerlendirme fonksiyonu ↔ bağımsız kontrolcü):
```bash
dotnet run -c Release -- test E-n22-k4
```

Operatör karşılaştırması ve hill climbing kontrolü (3 operatör × 20 seed + hill climbing):
```bash
dotnet run -c Release -- experiment E-n22-k4 --runs 20
```

Parametre ayarı (ör. λ):
```bash
dotnet run -c Release -- tune E-n22-k4 --runs 20 --lambdas 100,300,1000,3000
```

| Seçenek | Varsayılan | Anlamı |
|---|---|---|
| `--op` | `inversion` | Sıra hamlesi: `swap` \| `insertion` \| `inversion` |
| `--seed` | `1` | Rastgele sayı tohumu (aynı seed → aynı sonuç) |
| `--lambda` | `1000` | Ceza katsayısı λ |
| `--pstation` | `0.5` | Bir adımın istasyon kutusu hamlesi olma olasılığı |
| `--alpha` | `0.995` | Soğutma oranı |
| `--lmul` | `10` | L = lmul · çözüm uzunluğu |
| `--t0` | `auto` | Başlangıç sıcaklığı (`auto` = veriden ölç) |
| `--epsratio` | `1e-4` | ε = T0 · oran |
| `--runs` | `10` | `experiment` / `tune`: koşu sayısı |
| `--ops` | `swap,insertion,inversion` | `experiment`: denenecek sıra operatörleri |
| `--nocontrols` | — | `experiment`: hill climbing kontrolünü atla |
| `--lambdas`, `--lmuls`, `--pstations` | — | `tune`: virgülle ayrılmış denenecek değerler |

Örnek adı olarak `evrp-benchmark-set/` içindeki herhangi bir dosya verilebilir (ör. `E-n51-k5`). Çıktılar `results/` klasörüne yazılır.

---

## 9. Proje yapısı

```
├── evrp-benchmark-set/            WCCI-2020 EVRP benchmark örnekleri (.evrp)
├── EvrpSolver/                    C# konsol uygulaması
│   ├── Program.cs                 komut satırı: run | experiment | tune | test | ornek
│   ├── Metaheuristics/            ← PROBLEMDEN BAĞIMSIZ
│   │   ├── IProblem.cs                SA'nın problemden gördüğü tek arayüz
│   │   ├── SimulatedAnnealing.cs      SA motoru + T0 ölçümü
│   │   └── Operators/                 swap, insertion, inversion (derstekilerle aynı)
│   ├── Problem/                   ← E-CVRP'YE ÖZGÜ
│   │   ├── EvrpInstance.cs            örnek verisi, mesafe matrisi
│   │   ├── EvrpReader.cs              .evrp okuyucu
│   │   ├── EvrpProblem.cs             çözüm temsili, rastgele başlangıç, maliyet (mesafe + ceza)
│   │   ├── EvrpMoves.cs               istasyon kutusu hamlesi + komşuluk (sıra ya da kutu)
│   │   └── FeasibilityChecker.cs      bağımsız uygunluk kontrolü
│   ├── Visualization/HtmlReport.cs  HTML/SVG rapor
│   └── Tests/EvaluationTests.cs
├── results/                       üretilmiş raporlar (HTML, CSV)
├── sunum/                         ders sunumu (HTML)
└── docs/img/                      README görselleri
```

---

## 10. Sınırlar ve yol haritası

**Sınırlar:**
- 384.68 kanıtlanmış optimum değil, bilinen en iyi değer (UB).

---

## 11. Kaynaklar

- M. Mavrovouniotis, C. Menelaou, S. Timotheou, G. Ellinas, C. Panayiotou, M. Polycarpou, *"A Benchmark Test Suite for the Electric Capacitated Vehicle Routing Problem"*, IEEE Congress on Evolutionary Computation (CEC), 2020.
- WCCI-2020 EVRP yarışması: <https://mavrovouniotis.github.io/EVRPcompetition2020>
- S. Kirkpatrick, C. D. Gelatt, M. P. Vecchi, *"Optimization by Simulated Annealing"*, Science 220 (4598), 1983.

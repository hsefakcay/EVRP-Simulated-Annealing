# E-CVRP için Simulated Annealing (SA)

**Elektrikli Kapasiteli Araç Rotalama Problemi (E-CVRP)** için C# ile yazılmış bir **Simulated Annealing (SA)** uygulaması.

Proje, *FBBM 520 Applied Metaheuristics* dersi (Atatürk Üniversitesi) kapsamında hazırlandı. Temel tasarım ilkesi şu:

> SA motoru problemden **tamamen bağımsız** ve derste TSP için yazılan SA koduyla **satır satır aynı**. E-CVRP'ye özgü her şey (rota bölme, şarj istasyonları, batarya) değerlendirme fonksiyonunun içinde saklı.

| E-n22-k4 sonucu | |
|---|---|
| En iyi mesafe | **384.68** (bilinen en iyi değer: 384.68, fark %0.00) |
| UB'ye ulaşan koşu | **9 / 10** (inversion operatörü) |
| Koşu süresi | ~4 sn, ~386 bin değerlendirme |

![E-n22-k4 için bulunan en iyi çözüm](docs/img/en_iyi_rota.svg)

*E-n22-k4 en iyi çözümü (384.68): 4 araç. ■ depo, ○ müşteri, ▲ dolu = kullanılan şarj istasyonu, ▲ boş = kullanılmayan.*

---

## İçindekiler
1. [Problem: E-CVRP](#1-problem-e-cvrp)
2. [Benchmark seti](#2-benchmark-seti)
3. [Çözüm yaklaşımı](#3-çözüm-yaklaşımı)
4. [Simulated Annealing implementasyonu](#4-simulated-annealing-implementasyonu)
5. [Sonuçlar](#5-sonuçlar)
6. [Kurulum ve çalıştırma](#6-kurulum-ve-çalıştırma)
7. [Proje yapısı](#7-proje-yapısı)
8. [Sınırlar ve yol haritası](#8-sınırlar-ve-yol-haritası)
9. [Kaynaklar](#9-kaynaklar)

---

## 1. Problem: E-CVRP

Bir depodan çıkan **elektrikli araç** filosu, talepleri bilinen müşterilere hizmet verir. Araçların hem **yük kapasitesi** hem de **batarya kapasitesi** sınırlı. Batarya bitmeden **şarj istasyonlarına** uğramak gerekir. Amaç **toplam yol mesafesini** en aza indirmek (tek amaçlı optimizasyon).

### Kısıtlar
| Kısıt | Açıklama |
|---|---|
| Ziyaret | Her müşteri **tam bir kez** ziyaret edilir. |
| Kapasite | Bir rotadaki toplam talep ≤ **C**. Araç depodan tam yükle çıkar. |
| Enerji | Yay (i, j), **h · d<sub>ij</sub>** enerji harcar. Batarya her an **0 … Q** aralığında kalmalı. |
| Şarj | Depodan ve şarj istasyonundan **tam şarjla** çıkılır. Depo da şarj noktası sayılır. |
| İstasyonlar | Bir istasyon hiç, bir kez ya da **birçok kez** kullanılabilir. |
| Filo | Homojen. Araç sayısı çözümün sonucu; dosyadaki `VEHICLES` bir alt sınır. |

### Amaç fonksiyonu

$$
\min \; f = \sum_{r \in \text{rotalar}} \; \sum_{(i,j) \in r} d_{ij},
\qquad d_{ij} = \sqrt{(x_i - x_j)^2 + (y_i - y_j)^2}
$$

Mesafeler Öklid ve **yuvarlanmıyor** (`double`). İstasyonlara gidiş-dönüş sapmaları da toplamın içinde.

### TSP'den farkı

| | TSP | E-CVRP |
|---|---|---|
| Araç | 1 | Birden çok (kapasiteye göre ortaya çıkar) |
| Kısıt | Yok | Kapasite + batarya |
| Ziyaret edilen düğümler | Her şehir 1 kez | Müşteri 1 kez; istasyon 0..çok kez; depo her rotada |
| Permütasyon ↔ çözüm | Permütasyon **zaten** bir tur | Permütasyon **tek başına çözüm değil** |
| Uygunsuz çözüm | Olamaz | Olabilir (batarya biter, yük aşılır) |
| Δ hesabı | Yerel (inversion 2 kenarı değiştirir) | Yerel değil (rota bölmesi kayar) |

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
Yarışmada her örnek **20 bağımsız koşu** (seed 1–20) ile çalıştırılıyor ve koşu başına bütçe **25 000 · n** değerlendirme (n = müşteri + depo + istasyon; E-n22-k4 için 750 000). Bu projede E-n22-k4 deneyleri 10 koşu ve ~386 bin değerlendirme ile yapıldı, yani bütçenin içinde.

---

## 3. Çözüm yaklaşımı

### Üç katman

```
┌──────────────────────────────────────────────────────────────────────┐
│ SA (genel)          Sadece müşteri SIRASINI arar.                     │  Metaheuristics/
│                     Gördüğü tek şey: Evaluate(permütasyon) → sayı     │  problemi BİLMEZ
├──────────────────────────────────────────────────────────────────────┤
│ Decoder (EVRP)      Sırayı gerçek rotalara çevirir:                   │  Problem/
│                     yüke göre böl + istasyonları en iyi yerleştir     │  deterministik
├──────────────────────────────────────────────────────────────────────┤
│ Örnek verisi        Koordinat, talep, istasyon yerleri, C, Q, h       │  dosyadan, sabit
└──────────────────────────────────────────────────────────────────────┘
```

| Karar | Kim verir? | Nasıl? |
|---|---|---|
| Müşterilerin sırası | **SA** | Rastgele başlar; komşu hamleler + Metropolis ile iyileştirir |
| Hangi müşteri hangi araçta | Decoder | Sırayı izler; yük sığmazsa yeni araç başlatır |
| Ne zaman, hangi istasyon | Decoder | Dinamik programlama ile **kesin** en kısa yerleşim |
| Şarj miktarı | — | Benchmark kuralı: her zaman tam şarj |

### Temsil: sadece müşteri permütasyonu
Bir çözüm, derste TSP'de olduğu gibi 21 müşterinin bir permütasyonu. Depo ve istasyonlar permütasyonda **yok**. Bu seçimin üç gerekçesi var:

1. **İstasyonlar yine de maliyetin içinde.** SA'nın küçülttüğü sayı, istasyon sapmaları dahil tam rota mesafesi. Böylece SA istasyonları dolaylı olarak da optimize ediyor.
2. **Matematiksel olarak bir şey kaybedilmiyor.** Her sıra için en iyi istasyon yerleşimi kesin bulunduğu için:
   $$\min_{\text{sıra}} \Big[ \min_{\text{istasyonlar}} f \Big] = \min_{(\text{sıra},\, \text{istasyonlar})} f$$
3. **İstasyonları permütasyona koymak aramayı zorlaştırırdı.** Uzunluk değişken olurdu (bir istasyon 0..çok kez kullanılabilir), rastgele hamlelerin çoğu bataryası biten uygunsuz çözümler üretirdi ve kesin çözülebilen bir alt problem rastgele aramaya bırakılmış olurdu.

Ek bir yararı: swap, insertion, inversion operatörleri (ve ileride GA'nın OX/PMX/CX çaprazlamaları) permütasyon üzerinde **doğrudan** çalışıyor.

### Decoder ([`Decoder.cs`](EvrpSolver/Problem/Decoder.cs))

**Aşama 1: yüke göre bölme (açgözlü).** Sıra soldan sağa gezilir. Müşteri araca sığıyorsa eklenir; sığmıyorsa rota kapanır ve yeni bir araç başlar.

**Aşama 2: her rotaya şarj istasyonlarını en iyi şekilde yerleştirme (dinamik programlama).**
Bu aşamada rotanın müşteri sırası artık sabit: `0 → c1 → … → ck → 0`. Her yay için iki seçenek var:
- **doğrudan git:** a → b
- **şarj noktaları üzerinden git:** a → s ⇝ t → b. s ile t arası, şarj noktaları arasındaki en kısa yol (Floyd–Warshall ile önceden hesaplanıyor). Çoğu zaman s = t, yani tek istasyon.

DP her müşteride *(maliyet, kalan batarya)* etiketlerini tutar ve hem daha pahalı hem daha az bataryalı olanları eler (Pareto baskınlığı). Sonuç, o sıra için **bataryası hiç bitmeyen en kısa istasyon yerleşimi**. Çözülemeyen bir permütasyon 10⁹ ceza alır (benchmark örneklerinde hiç gerçekleşmedi).

> **Neden açgözlü "batarya bitince en yakın istasyona git" kuralı değil?** Bu kural, yol üstündeki bir istasyona **erken** uğramayı göremez. SA da bunu düzeltemez, çünkü istasyonlar permütasyonda yok. Örnek: `[11, 15, 13]` sırası için DP `0 → 11 → S27 → 15 → 13 → 0 = 117.63` buluyor; istasyonu 15'ten **önce**, batarya daha bitmeden koyuyor. Açgözlü kural burada 118.42 verirdi.

**SA'nın tek bir hamlesi, decoder'ın gözünden:**

| Sıra | Decoder'ın kurduğu rota | Mesafe |
|---|---|---:|
| `[11, 15, 13]` | 0 → 11 → **S27** → 15 → 13 → 0 | 117.63 |
| `[11, 13, 15]` | 0 → 11 → 13 → **S23** → 15 → 0 | **96.14** |

SA sadece 15 ile 13'ün yerini değiştirdi (Δ = −21.49 → kabul). İstasyonu decoder yeniden seçti.

### Bağımsız uygunluk kontrolcüsü ([`FeasibilityChecker.cs`](EvrpSolver/Problem/FeasibilityChecker.cs))
Resmi yarışma kodundaki `check_solution`'ın karşılığı. Hiçbir karar vermez; rotayı yürüyüp kalan yükü, bataryayı ve ziyaret sayılarını sayar. SA döngüsünde **çağrılmaz**; decoder'ı test etmek ve bulunan her en iyi çözümü doğrulamak için kullanılır.

### Testler ([`DecoderTests.cs`](EvrpSolver/Tests/DecoderTests.cs))
| Test | Sonuç |
|---|---|
| 10 000 rastgele permütasyon → decoder → kontrolcü (E-n22, E-n51, E-n101) | 0 hata, 0 maliyet uyuşmazlığı |
| DP vs. kaba kuvvet (tüm istasyon kombinasyonları), 2000 küçük rota | DP hiçbir zaman daha kötü değil |
| Elle kurulan 4 rotalık çözüm | uygun, 432.00 |

---

## 4. Simulated Annealing implementasyonu

Dosya: [`EvrpSolver/Metaheuristics/SimulatedAnnealing.cs`](EvrpSolver/Metaheuristics/SimulatedAnnealing.cs)

Bu sınıf yalnızca [`IPermutationProblem`](EvrpSolver/Metaheuristics/IPermutationProblem.cs) arayüzünü görür:

```csharp
public interface IPermutationProblem
{
    int Size { get; }
    double Evaluate(int[] permutation);   // TSP'deki EvaluateATour'un karşılığı
}
```

İçinde "EVRP", "istasyon" ya da "batarya" kelimesi geçmez; aynı kod TSP'yi de çözer.

### Ana döngü

```csharp
CreateARandomInitialSolution(currentSolution, rng);
currentCost = bestCost = problem.Evaluate(currentSolution);
Array.Copy(currentSolution, bestSolution, n);                // en iyi AYRI tutulur

while (temperature > p.Epsilon)                               // dış döngü
{
    for (int i = 1; i <= p.IterationsPerTemperature; i++)     // iç döngü: sabit L deneme
    {
        Array.Copy(currentSolution, nextSolution, n);         // komşu = mevcut çözümün kopyası
        perturb.Apply(nextSolution, rng);                     // + tek küçük hamle
        nextCost = problem.Evaluate(nextSolution);            // decoder + mesafe
        deltaC = nextCost - currentCost;

        if (deltaC < 0)                                       // daha iyi → her zaman kabul
        {
            Array.Copy(nextSolution, currentSolution, n);
            currentCost = nextCost;
            if (currentCost < bestCost)
            {
                bestCost = currentCost;
                Array.Copy(currentSolution, bestSolution, n);
            }
        }
        else                                                  // Metropolis kriteri
        {
            random = rng.NextDouble();                        // r ∈ [0, 1)
            metropolisCriterion = Math.Exp(-(deltaC / temperature));
            if (random < metropolisCriterion)                 // kötü hamleyi olasılıkla kabul et
            {
                Array.Copy(nextSolution, currentSolution, n);
                currentCost = nextCost;
            }
        }
    }
    temperature *= p.Alpha;                                   // geometrik soğutma
}
```

*(Kaynak dosyada bunlara ek olarak sadece istatistik için sayaç satırları var; her sıcaklıkta kötü hamle ve kabul edilen kötü hamle sayısını tutuyorlar ve hiçbir kararı etkilemiyorlar.)*

### Derste yazılan TSP koduyla karşılaştırma

Ders örneği `TSP_SA1/TSP.cpp` içindeki `FindTheBestTourUsingSAWithInversionOperatorV1` fonksiyonu. Kaynak dosyada her satırın yanında C++ karşılığı yorum olarak yazılı.

| Adım | Ders kodu (C++, TSP) | Bu proje (C#, E-CVRP) |
|---|---|---|
| Başlangıç | `CreateARandomInitialTour` | `CreateARandomInitialSolution` |
| Komşu | `nextTour = currentTour` + `PerturbATour…` | `Array.Copy` + `perturb.Apply` |
| **Değerlendirme** | `EvaluateATour(nextTour)` | **`problem.Evaluate(nextSolution)`** |
| Δ | `nextTourCost - currentTourCost` | `nextCost - currentCost` |
| Kabul | `deltaC < 0` ya da `rand < exp(-(deltaC/temperature))` | aynı |
| En iyi | `bestTour` ayrı | `bestSolution` ayrı |
| Soğutma | `temperature *= alpha`, `while (temperature > epsilon)` | aynı |
| **Erken durma** | `bestTourCost == optimumTourLength` ise dur | **yok**: UB kanıtlanmış optimum değil |

**Bilinçli farklar:**
1. **Değerlendirme.** Derste `EvaluateATour` kenarları topluyordu. Burada `Evaluate` önce decoder ile rotaları kuruyor, sonra topluyor. SA açısından ikisi de "permütasyon → sayı".
2. **Maliyet tipi `double`.** TSPLIB'de mesafeler tamsayıya yuvarlanıyordu, bu benchmark'ta yuvarlama yok.
3. **Erken durma yok.** 384.68 bilinen en iyi değer, kanıtlanmış optimum değil. Ayrıca erken durma kabul oranı kaydını yarıda keserdi.

**Neden V2 (Δ-değerlendirme) değil?** TSP'de inversion sadece 2 kenarı değiştirir; Δ dört mesafeyle O(1)'de hesaplanır. E-CVRP'de ise sıranın başındaki küçük bir değişiklik decoder'ın rota bölme noktasını kaydırır ve sonraki **bütün** rotalarla istasyonları değişir. Δ yerel olmadığı için her komşu tam değerlendiriliyor (V1 yapısı). Değerlendirme başına ~11 µs sürüyor.

### Komşuluk operatörleri ([`Operators/`](EvrpSolver/Metaheuristics/Operators))
| Operatör | Örnek (i=1, j=4) | Not |
|---|---|---|
| `swap` | `[1 2 3 4 5 6] → [1 5 3 4 2 6]` | Ders kodundaki swap ile aynı |
| `insertion` | `[1 2 3 4 5 6] → [1 3 4 5 2 6]` | Bir müşteriyi başka bir yere (çoğu zaman başka araca) taşır |
| `inversion` | `[1 2 3 4 5 6] → [1 5 4 3 2 6]` | Ders kodundaki inversion ile aynı; ardışık grupları korur |

### Parametreler

| Parametre | E-n22-k4 değeri | Nasıl belirlendi? |
|---|---|---|
| T0 | 154.78 | Veriden ölçüldü (aşağıda) |
| α | 0.995 | Geometrik soğutma, T ← α·T |
| L | 210 | Derste olduğu gibi 10 · n (n = 21 müşteri) |
| ε | 0.0155 | T0 · 10⁻⁴ |
| Sıcaklık seviyesi | 1838 | ln(ε/T0) / ln α |
| Toplam değerlendirme | 385 981 | 1838 × 210 (+1); yarışma bütçesi 750 000 |

**T0 nasıl ölçülüyor?** 500 rastgele çözüme birer rastgele hamle uygulanıyor ve kötüleştiren hamlelerin ortalaması alınıyor: Δ<sub>ort</sub> ≈ 34.5. Başlangıçta kötü hamlelerin %80'inin kabul edilmesi isteniyor:

$$e^{-\Delta_{ort}/T_0} = 0.8 \;\Rightarrow\; T_0 = \frac{-\Delta_{ort}}{\ln 0.8} \approx 4.48 \cdot \Delta_{ort}$$

Derste berlin52 için T0 = 5000 seçilmişti; orada tur uzunluğu ~7500. Burada toplam mesafe ~385 olduğu için T0'ı sabit yazmak yerine örnekten ölçüyoruz. Böylece aynı kod her örnekte kendi ölçeğinde başlıyor.

### T bu problemde neyi ifade ediyor?

Kabul kuralı exp(−Δ/T). Δ iki çözümün **toplam rota uzunluğu** farkı olduğu için **T de mesafe biriminde**.

> **T ≈ SA'nın o anda göze aldığı rota uzaması.** Toplam rotayı T kadar uzatan bir hamle %37, 3T kadar uzatan %5 olasılıkla kabul edilir.

Aşağıdaki tablo, en iyi çözümün 20 000 inversion komşusundan kötüleştirenlerin (18 375 tane) analizi:

| Δ (rota uzaması) | Pay | Ort. Δ | Müşteri başka araca geçiyor | İstasyon sayısı değişiyor | P(kabul) T=155 | T=26 | T=5 | T=1 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 – 5 | 2.1 % | 3.4 | **0.0 %** | 51.6 % | 97.9 % | 87.8 % | 52.2 % | 3.9 % |
| 5 – 20 | 8.7 % | 11.3 | 10.8 % | 30.2 % | 92.9 % | 64.4 % | 11.1 % | 0.0 % |
| 20 – 50 | 19.1 % | 35.7 | 47.7 % | 76.4 % | 79.4 % | 25.0 % | 0.1 % | 0.0 % |
| 50 + | 70.1 % | 146.8 | **98.7 %** | 99.3 % | 38.7 % | 0.3 % | 0.0 % | 0.0 % |

Buna göre soğuma üç evreden geçiyor:
- **Sıcak (T ≈ 155):** Müşterileri araçlar arasında taşıyan, rota yapısını bozan büyük değişiklikler bile kabul ediliyor. Kötü hamle kabulü ~%80.
- **Ilık (T ≈ 26):** Büyük bozulmalar reddediliyor, müşterilerin araçlara dağılımı oturuyor. Kabul ~%27.
- **Soğuk (T ≲ 5):** Sadece aracın içindeki sıra ve istasyon seçimi değişiyor, yani ince ayar. T < 1'de davranış hill climbing'e dönüşüyor.

### "Gerçekten SA mı?" kontrol listesi

| Gereken | Durum |
|---|---|
| Mevcut ve en iyi çözüm ayrı tutuluyor | ✔ `currentSolution` / `bestSolution` |
| Komşu, mevcut çözümden **tek küçük hamle** ile üretiliyor | ✔ swap / insertion / inversion |
| Δ = f(yeni) − f(mevcut); Δ < 0 kabul; değilse r < exp(−Δ/T) | ✔ |
| Her sıcaklıkta sabit deneme sayısı (L) | ✔ 210 |
| Geometrik soğutma, T < ε olunca dur | ✔ |
| Kötü hamle kabul oranı yüksek T'de yüksek, soğudukça ~0 | ✔ %80 → 0 ([grafik](#5-sonuçlar)) |

| SA'yı bozan hata | Bu kodda |
|---|---|
| Sadece iyileşmeyi kabul etmek (= hill climbing) | Yok. Kötü hamleler kabul ediliyor; kontrol deneyiyle ölçüldü. |
| Her adımda sıfırdan rastgele çözüm (= rastgele arama) | Yok. Komşu her zaman mevcut çözümden türetiliyor; kontrol deneyiyle ölçüldü. |
| Her adımda en iyiye geri dönmek | Yok. Mevcut çözüm serbestçe dolaşıyor (maliyet grafiği). |
| T'nin kabulü etkilememesi | Yok. Kabul oranı T ile birlikte düşüyor. |
| Minimizasyonda Δ işaretini ters almak | Yok. Δ = yeni − mevcut; Δ < 0 iyileşme. |

---

## 5. Sonuçlar

E-n22-k4, her satır 10 bağımsız koşu (seed 1–10). Tüm yöntemler aynı değerlendirme sayısını (~386 bin) kullanıyor.

### Kontrol deneyleri: iyileşme SA'nın kendisinden geliyor

| Yöntem | En iyi | Ortalama | Std | Gap ort. % | UB'ye ulaşan |
|---|---:|---:|---:|---:|---:|
| Rastgele arama *(aynı decoder; komşuluk ve Metropolis yok)* | 545.83 | 557.90 | 6.05 | 45.03 | 0/10 |
| Hill climbing *(aynı SA kodu, T0 ≈ 0)* | 385.39 | 395.51 | 7.66 | 2.82 | 0/10 |
| **SA (inversion)** | **384.68** | **384.83** | **0.48** | **0.04** | **9/10** |

- **Rastgele arama** aynı decoder'ı kullanıyor ve %45 geride kalıyor. Yani iyi sonucu decoder değil, arama getiriyor.
- **Hill climbing** aynı SA kodu; tek fark T ≈ 0, yani kötü hamle hiç kabul edilmiyor. Kötü hamleleri kabul etmek yerel tuzaklardan kurtarıyor.

### Komşuluk operatörleri

| Operatör | En iyi | Ortalama | Std | En kötü | Gap ort. % | UB'ye ulaşan |
|---|---:|---:|---:|---:|---:|---:|
| swap | 384.68 | 389.17 | 3.84 | 394.95 | 1.17 | 3/10 |
| insertion | 384.68 | 390.09 | 5.46 | 401.25 | 1.41 | 3/10 |
| **inversion** | **384.68** | **384.83** | **0.48** | 386.19 | **0.04** | **9/10** |

### Kötü hamle kabul oranı (inversion, seed 1)
Yatay eksende sıcaklık (log ölçek, soldan sağa soğuyor), dikey eksende Δ > 0 olan komşulardan kabul edilenlerin yüzdesi. T0'da tasarlandığı gibi %80; T ≈ 25'te %27, T ≈ 4'te %0.5, T < 0.6'da 0.

![Kötü hamle kabul oranı](docs/img/kabul_orani.svg)

### Maliyetin seyri (inversion, seed 1)
Gri: mevcut çözüm. Mavi: en iyi çözüm. Yeşil: UB = 384.68. Yüksek sıcaklıkta mevcut çözüm kötüleşebiliyor (yukarı tırmanma); en iyi çözüm ayrı tutulduğu için hiç kötüleşmiyor. Başlangıç 873.38 → sonuç 384.68.

![Maliyetin seyri](docs/img/maliyet_seyri.svg)

### En iyi çözüm (384.68, bağımsız kontrolcüyle doğrulandı)

| Araç | Rota (S = şarj istasyonu) | Yük / 6000 | Mesafe |
|---|---|---:|---:|
| 1 | 0 → 16 → 19 → 21 → 14 → 0 | 5600 | 76.86 |
| 2 | 0 → 9 → 7 → 5 → 2 → 1 → **S29** → 10 → 0 | 5800 | 113.59 |
| 3 | 0 → 12 → **S27** → 15 → 18 → 20 → 17 → 0 | 5900 | 86.05 |
| 4 | 0 → 13 → 11 → 4 → 3 → **S25** → 6 → 8 → 0 | 5200 | 108.18 |

Araç 3'te S27, 12'den hemen sonra ve batarya daha bitmeden kullanılıyor: bu, DP'nin bulduğu "yol üstü erken şarj".

### Rapor dosyaları
GitHub HTML dosyalarını görüntülemez; aşağıdakileri indirip tarayıcıda açın:

| Dosya | İçerik |
|---|---|
| [`sunum/EVRP_SA_sunum.html`](sunum/EVRP_SA_sunum.html) | Ders sunumu: problem, yaklaşım, SA kodu karşılaştırması, kanıtlar, sorular |
| [`results/E-n22-k4_SA_deney_raporu.html`](results/E-n22-k4_SA_deney_raporu.html) | Operatör karşılaştırması, kontrol deneyleri, T analizi |
| [`results/E-n22-k4_SA_tek_kosu_inversion_seed1.html`](results/E-n22-k4_SA_tek_kosu_inversion_seed1.html) | Tek koşunun ayrıntısı (+ `_log.csv`: her sıcaklığın kaydı) |

---

## 6. Kurulum ve çalıştırma

**Gereksinim:** [.NET SDK](https://dotnet.microsoft.com/download). Proje `net11.0` hedefliyor; başka bir sürüm kullanılacaksa [`EvrpSolver.csproj`](EvrpSolver/EvrpSolver.csproj) içindeki `TargetFramework` değiştirilebilir (ör. `net8.0`).

```bash
git clone https://github.com/SefaConnectinno/EVRP-Simulated-Annealing.git
cd EVRP-Simulated-Annealing/EvrpSolver
```

Tek SA koşusu. Her yeni en iyide, ders kodundaki `cout` gibi bir satır yazar ve sonunda HTML raporu üretir:
```bash
dotnet run -c Release -- run E-n22-k4 --op inversion --seed 1 --verbose
```

Decoder ve kontrolcü testleri (~4 sn):
```bash
dotnet run -c Release -- test E-n22-k4
```

Operatör karşılaştırması ve kontrol deneyleri (3 operatör × 10 seed + hill climbing + rastgele arama, ~4 dk):
```bash
dotnet run -c Release -- experiment E-n22-k4 --runs 10
```

| Seçenek | Varsayılan | Anlamı |
|---|---|---|
| `--op` | `inversion` | `swap` \| `insertion` \| `inversion` |
| `--seed` | `1` | Rastgele sayı tohumu (aynı seed → aynı sonuç) |
| `--alpha` | `0.995` | Soğutma oranı |
| `--lmul` | `10` | L = lmul · müşteri sayısı |
| `--t0` | `auto` | Başlangıç sıcaklığı (`auto` = veriden ölç) |
| `--epsratio` | `1e-4` | ε = T0 · oran |
| `--runs` | `10` | `experiment`: operatör başına koşu sayısı |
| `--ops` | `swap,insertion,inversion` | `experiment`: denenecek operatörler |
| `--nocontrols` | — | `experiment`: kontrol deneylerini atla |

Örnek adı olarak `evrp-benchmark-set/` içindeki herhangi bir dosya verilebilir (ör. `E-n51-k5`). Çıktılar `results/` klasörüne yazılır.

---

## 7. Proje yapısı

```
├── evrp-benchmark-set/            WCCI-2020 EVRP benchmark örnekleri (.evrp)
├── EvrpSolver/                    C# konsol uygulaması
│   ├── Program.cs                 komut satırı: run | experiment | test
│   ├── Metaheuristics/            ← PROBLEMDEN BAĞIMSIZ
│   │   ├── IPermutationProblem.cs     SA'nın problemden gördüğü tek arayüz
│   │   ├── SimulatedAnnealing.cs      SA motoru + T0 ölçümü
│   │   ├── RandomSearch.cs            kontrol deneyi (SA değil)
│   │   └── Operators/                 swap, insertion, inversion
│   ├── Problem/                   ← E-CVRP'YE ÖZGÜ
│   │   ├── EvrpInstance.cs            örnek verisi, mesafe matrisi
│   │   ├── EvrpReader.cs              .evrp okuyucu
│   │   ├── Decoder.cs                 permütasyon → rotalar (yük bölme + DP istasyon)
│   │   ├── FeasibilityChecker.cs      bağımsız uygunluk kontrolü
│   │   └── EvrpProblem.cs             köprü: Evaluate = decoder + mesafe
│   ├── Analysis/DeltaAnalysis.cs  "T ne demek?" analizi
│   ├── Visualization/HtmlReport.cs  HTML/SVG rapor
│   └── Tests/DecoderTests.cs
├── results/                       üretilmiş raporlar (HTML, CSV)
├── sunum/                         ders sunumu (HTML)
└── docs/img/                      README görselleri
```

---

## 8. Sınırlar ve yol haritası

**Sınırlar:**
- 384.68 kanıtlanmış optimum değil, bilinen en iyi değer (UB).
- Decoder'ın yük bölmesi (Aşama 1) açgözlü, yani bazı bölmeleri hiç üretemiyor. Prins'in *split* dinamik programlamasıyla kesinleştirilebilir; bu değişiklik SA koduna dokunmaz.
- Sıcaklık seviyelerinin yaklaşık son %60'ında hiç kötü hamle kabul edilmiyor. ε büyütülerek (`--epsratio 1e-3`) süre kısaltılabilir.
- Şimdilik yalnızca E-n22-k4 ayrıntılı deneylendi.

**Yol haritası:**
- [x] Okuyucu, mesafe matrisi, elle kurulmuş çözüm
- [x] Decoder (DP istasyon yerleşimi), uygunluk kontrolcüsü, SVG
- [x] SA motoru, operatörler, kabul oranı kaydı, kontrol deneyleri
- [ ] Genetic Algorithm (GA): aynı `IPermutationProblem` altyapısı, OX / PMX / CX çaprazlama
- [ ] Group 1 deneyleri: en iyi, ortalama, std, UB'ye göre gap %
- [ ] (opsiyonel) Tabu Search, Ant Colony Optimization

---

## 9. Kaynaklar

- M. Mavrovouniotis, C. Menelaou, S. Timotheou, G. Ellinas, C. Panayiotou, M. Polycarpou, *"A Benchmark Test Suite for the Electric Capacitated Vehicle Routing Problem"*, IEEE Congress on Evolutionary Computation (CEC), 2020.
- WCCI-2020 EVRP yarışması: <https://mavrovouniotis.github.io/EVRPcompetition2020>
- S. Kirkpatrick, C. D. Gelatt, M. P. Vecchi, *"Optimization by Simulated Annealing"*, Science 220 (4598), 1983.
- C. Prins, *"A simple and effective evolutionary algorithm for the vehicle routing problem"*, Computers & Operations Research 31 (12), 2004 (split yöntemi).

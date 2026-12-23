using EvrpSolver.Metaheuristics;

namespace EvrpSolver.Problem;

/// <summary>
/// E-CVRP'nin SA'ya görünen yüzü: çözümün nasıl kodlandığı, rastgele başlangıç çözümü ve maliyet.
///
/// ÇÖZÜM (tek int[] dizi, uzunluk = Size):
///   [0 .. SeqLength-1]                 SIRA: müşteriler (0..n-1) ve araç ayırıcıları (n..n+V-2)
///   [SeqLength .. SeqLength+n-1]       İSTASYON KUTULARI: kutu[c] = 0 → istasyon yok,
///                                      kutu[c] = k → c. müşteriden sonra Stations[k-1] istasyonuna uğra
/// Örnek (n = 21, V = 4 araç → 3 ayırıcı):
///   sıra  : 16 19 21 14 | 9 7 5 2 1 10 | 12 15 18 20 17 | 13 11 4 3 6 8
///   kutu  : 1 → S29, 12 → S27, 3 → S25, diğerleri boş
/// Ayırıcı "depoya dön, sıradaki araç depodan tam yük ve tam şarjla çıkar" demektir.
/// Araç sayısı sabit (V = dosyadaki VEHICLES); SA ayırıcıların sadece YERİNİ değiştirebilir.
///
/// MALİYET (Evaluate): dizi baştan sona BİR KEZ yürünür, hiçbir karar verilmez.
///   f = toplam mesafe + λ · ( batarya açığı / Q  +  kapasite aşımı / C )
///   • batarya açığı : bataryanın 0'ın altına düştüğü toplam enerji miktarı
///   • kapasite aşımı: araç yüklerinin C'yi aştığı toplam miktar
/// Uygun bir çözümde ceza 0'dır, f = gerçek toplam mesafe.
/// λ'nın anlamı: "bir tam batarya ya da bir tam araç kadar ihlal, λ birim mesafe kadar kötüdür".
/// </summary>
public sealed class EvrpProblem : IProblem
{
    public EvrpInstance Instance { get; }
    public int NumVehicles { get; }
    public double Lambda { get; }

    /// <summary>Sıra kısmının uzunluğu: müşteri sayısı + (araç sayısı − 1) ayırıcı.</summary>
    public int SeqLength { get; }
    public int Size => SeqLength + Instance.NumCustomers;

    /// <summary>Kaç kez Evaluate çağrıldı (bütçe takibi).</summary>
    public long Evaluations { get; private set; }

    public EvrpProblem(EvrpInstance instance, double lambda, int? vehicles = null)
    {
        Instance = instance;
        Lambda = lambda;
        NumVehicles = vehicles ?? instance.MinVehicles;
        SeqLength = instance.NumCustomers + NumVehicles - 1;
    }

    /// <summary>Sıra kısmındaki bir değer araç ayırıcısı mı?</summary>
    public bool IsSeparator(int value) => value >= Instance.NumCustomers;

    /// <summary>
    /// Hocadaki CreateARandomInitialTour'un karşılığı:
    /// müşteriler ve ayırıcılar karıştırılır (Fisher–Yates), istasyon kutularının hepsi boş başlar.
    /// </summary>
    public void CreateARandomInitialSolution(int[] solution, Random rng)
    {
        for (int i = 0; i < SeqLength; i++)
            solution[i] = i;
        for (int i = SeqLength - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (solution[i], solution[j]) = (solution[j], solution[i]);
        }
        for (int i = SeqLength; i < Size; i++)
            solution[i] = 0;
    }

    // ---------------------------------------------------------------------------------------------
    // CEZA MEKANİZMASI iki adımdır:
    //   1) Measure : diziyi yürür ve ÖLÇER  → mesafe, batarya açığı, kapasite aşımı (ceza eklemez)
    //   2) Evaluate: bu üç sayıyı BİRLEŞTİRİR → f = mesafe + ceza   (cezanın eklendiği TEK yer)
    // SA sadece Evaluate'in döndürdüğü f sayısını görür.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Hocadaki EvaluateATour'un karşılığı: maliyet f = mesafe + ceza.</summary>
    public double Evaluate(int[] solution)
    {
        Evaluations++;
        Breakdown m = Measure(solution);

        // İhlalleri orana çevir: enerji ve yük farklı birimler, ancak oran olarak toplanabilirler.
        double batteryRatio = m.BatteryDeficit / Instance.EnergyCapacity;    // 1.0 = bir tam batarya kadar açık
        double capacityRatio = m.CapacityExcess / Instance.Capacity;         // 1.0 = bir tam araç kadar fazla yük

        // λ, oranı mesafe birimine çevirir. İhlal yoksa penalty = 0 ve f = gerçek mesafe.
        double penalty = Lambda * (batteryRatio + capacityRatio);
        return m.Distance + penalty;
    }

    /// <summary>
    /// Breakdown = "döküm": Measure'ın bulduğu üç sayıyı bir arada taşıyan küçük paket (C++'taki struct gibi).
    /// Hesap yapmaz. Örnek: Distance = 382.96, BatteryDeficit = 40.25, CapacityExcess = 0.
    /// </summary>
    public readonly record struct Breakdown(double Distance, double BatteryDeficit, double CapacityExcess)
    {
        /// <summary>İki ihlal de 0 ise çözüm uygundur (1e-9: ondalık yuvarlama payı).</summary>
        public bool IsFeasible => BatteryDeficit <= 1e-9 && CapacityExcess <= 1e-9;
    }

    /// <summary>
    /// Diziyi soldan sağa bir kez yürür; mesafeyi ve kural ihlallerini toplar.
    /// Hiçbir şeyi düzeltmez: batarya bitse de yük aşılsa da yola devam eder, sadece ihlalin miktarını yazar.
    /// </summary>
    public Breakdown Measure(int[] solution)
    {
        var inst = Instance;
        double[,] dist = inst.Distance;
        double q = inst.EnergyCapacity, h = inst.EnergyConsumption;

        // Bütün araçlar için biriken toplamlar (sonuçta dönecek üç sayı).
        double distance = 0, deficit = 0, excess = 0;

        // Yoldaki aracın o anki durumu: depoda, bataryası dolu, henüz müşteriye uğramadı.
        int prev = inst.Depot;
        double battery = q;
        int load = 0;

        // Bulunulan noktadan (prev) "to" noktasına git.
        void Arc(int to)
        {
            double d = dist[prev, to];
            distance += d;
            battery -= h * d;                             // d birim yol, h·d enerji harcar
            if (battery < 0)                              // BATARYA İHLALİ: enerji bu yola yetmedi
            {
                deficit += -battery;                      // eksik kalan enerjiyi açığa ekle
                battery = 0;                              // sıfırla ki aynı eksik sonraki yolda tekrar sayılmasın
            }
            prev = to;
        }

        // Aracın turunu bitir: depoya dön, yükünü denetle.
        void ReturnToDepot()
        {
            Arc(inst.Depot);
            if (load > inst.Capacity)                     // KAPASİTE İHLALİ: araca sığandan fazla talep
                excess += load - inst.Capacity;           // sadece aşan kısmı say
        }

        for (int k = 0; k < SeqLength; k++)
        {
            int v = solution[k];

            // Ayırıcı: bu araç biter; sıradaki araç boş sayaç ve tam şarjla başlar.
            if (IsSeparator(v))
            {
                ReturnToDepot();
                load = 0;
                battery = q;
                continue;
            }

            // Müşteri: git ve talebini aracın yüküne ekle.
            int customer = inst.Customers[v];
            Arc(customer);
            load += inst.Demand[customer];

            // Müşterinin kutusu doluysa o istasyona uğra ve tam şarj ol.
            int box = solution[SeqLength + v];
            if (box > 0)
            {
                Arc(inst.Stations[box - 1]);
                battery = q;
            }
        }
        ReturnToDepot();                                  // son araçtan sonra ayırıcı yok, burada bitirilir

        return new Breakdown(distance, deficit, excess);
    }

    /// <summary>
    /// Çözümü okunabilir rotalara çevirir (rapor ve kontrol için; karar vermez, diziyi olduğu gibi okur).
    /// Her rota: [0, müşteri, (istasyon), müşteri, ..., 0]. Boş araçlar atlanır.
    /// </summary>
    public List<int[]> ToRoutes(int[] solution)
    {
        var inst = Instance;
        var routes = new List<int[]>();
        var cur = new List<int> { inst.Depot };
        void Close()
        {
            if (cur.Count > 1) { cur.Add(inst.Depot); routes.Add(cur.ToArray()); }
            cur = new List<int> { inst.Depot };
        }
        for (int k = 0; k < SeqLength; k++)
        {
            int v = solution[k];
            if (IsSeparator(v)) { Close(); continue; }
            cur.Add(inst.Customers[v]);
            int box = solution[SeqLength + v];
            if (box > 0) cur.Add(inst.Stations[box - 1]);
        }
        Close();
        return routes;
    }

    /// <summary>Rotaları tek düz tura birleştirir: [0, ..., 0, ..., 0] (FeasibilityChecker'ın girdisi).</summary>
    public int[] ToFlatTour(int[] solution)
    {
        var tour = new List<int> { Instance.Depot };
        foreach (var r in ToRoutes(solution))
            tour.AddRange(r.Skip(1));
        if (tour.Count == 1) tour.Add(Instance.Depot);
        return tour.ToArray();
    }
}

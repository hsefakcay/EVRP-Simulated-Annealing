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

    /// <summary>Hocadaki EvaluateATour'un karşılığı: mesafe + ihlal cezası.</summary>
    public double Evaluate(int[] solution)
    {
        Evaluations++;
        var m = Measure(solution);
        return m.Distance + Lambda * (m.BatteryDeficit / Instance.EnergyCapacity + m.CapacityExcess / Instance.Capacity);
    }

    /// <summary>Bir çözümün mesafesi ve ihlalleri, ayrı ayrı.</summary>
    public readonly record struct Breakdown(double Distance, double BatteryDeficit, double CapacityExcess)
    {
        public bool IsFeasible => BatteryDeficit <= 1e-9 && CapacityExcess <= 1e-9;
    }

    /// <summary>Diziyi baştan sona yürür; mesafeyi, batarya açığını ve kapasite aşımını toplar.</summary>
    public Breakdown Measure(int[] solution)
    {
        var inst = Instance;
        double[,] dist = inst.Distance;
        double q = inst.EnergyCapacity, h = inst.EnergyConsumption;
        int n = inst.NumCustomers;

        double distance = 0, deficit = 0, excess = 0;
        int prev = inst.Depot;
        double battery = q;
        int load = 0;

        // prev → to yayını yürü: mesafeyi ekle, bataryadan düş; 0'ın altına inen kısmı açık olarak say.
        void Arc(int to)
        {
            double d = dist[prev, to];
            distance += d;
            battery -= h * d;
            if (battery < 0)
            {
                deficit += Math.Min(-battery, h * d);
                battery = 0;
            }
            prev = to;
        }

        for (int k = 0; k < SeqLength; k++)
        {
            int v = solution[k];
            if (v >= n)                                   // ayırıcı: araç depoya döner, sıradaki araç başlar
            {
                Arc(inst.Depot);
                excess += Math.Max(0, load - inst.Capacity);
                load = 0;
                battery = q;
                continue;
            }
            int customer = inst.Customers[v];
            Arc(customer);
            load += inst.Demand[customer];
            int box = solution[SeqLength + v];
            if (box > 0)                                  // kutuda istasyon var: oraya uğra, tam şarj ol
            {
                Arc(inst.Stations[box - 1]);
                battery = q;
            }
        }
        Arc(inst.Depot);                                  // son araç depoya döner
        excess += Math.Max(0, load - inst.Capacity);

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

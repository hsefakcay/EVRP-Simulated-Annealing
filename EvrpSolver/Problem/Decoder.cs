namespace EvrpSolver.Problem;

/// <summary>
/// Decoder'ın çıktısı: gerçek rotalar (depo ve istasyonlar eklenmiş) ve toplam mesafe.
/// </summary>
public sealed class DecodedSolution
{
    public required List<int[]> Routes { get; init; }   // her rota: [0, ..., 0]
    public required double Cost { get; init; }
    public required bool IsFeasible { get; init; }

    /// <summary>Resmi yarışma biçimi: rotalar ortak depo ile birleşir → [0, 5, 6, 0, 1, 22, 2, 0]</summary>
    public int[] ToFlatTour()
    {
        var flat = new List<int>();
        foreach (int[] r in Routes)
        {
            int start = flat.Count == 0 ? 0 : 1; // ardışık iki 0 olmasın
            for (int i = start; i < r.Length; i++) flat.Add(r[i]);
        }
        return flat.ToArray();
    }
}

/// <summary>
/// Permütasyon → E-CVRP çözümü. EVRP'ye özgü tüm bilgi burada; SA bunu hiç görmez.
///
/// AŞAMA 1 — Yüke göre bölme (açgözlü):
///   Müşteri sırası soldan sağa gezilir; müşteri araca sığıyorsa eklenir,
///   sığmıyorsa rota kapanır ve yeni bir araç başlar.
///
/// AŞAMA 2 — Her rota için şarj istasyonlarını EN İYİ şekilde yerleştirme (dinamik programlama):
///   Müşteri sırası artık sabit: 0 → c1 → c2 → ... → ck → 0.
///   Her yay (a, b) için seçenekler:
///     (i)  doğrudan git: a → b
///     (ii) şarj noktaları üzerinden git: a → s → ... → t → b
///          (s ile t arası, şarj noktaları arasındaki en kısa yol; çoğu zaman s = t, tek istasyon)
///   DP her müşteride "buraya (maliyet, kalan batarya) ile varmanın yolları" listesini tutar
///   ve hem daha pahalı hem daha az bataryalı olanları eler (Pareto baskınlığı).
///   Sonuç: bu müşteri sırası için en kısa, bataryası hiç bitmeyen istasyon yerleşimi.
///   Şarj zorunlu olmadan önce yapılan "yol üstü" uğramalar da denenir.
/// </summary>
public sealed class Decoder
{
    public const double InfeasibleCost = 1e9; // çözülemeyen permütasyon için büyük ceza
    private const double Eps = 1e-9;          // kayan nokta toleransı

    private readonly EvrpInstance inst;
    private readonly double Q;

    // Şarj noktaları: depo + istasyonlar
    private readonly int[] charging;
    // Şarj noktaları arası en kısa yol (her adım tam bataryayla gidilebilir olmalı)
    private readonly double[,] spDist;
    private readonly int[,] spNext;

    public Decoder(EvrpInstance instance)
    {
        inst = instance;
        Q = instance.EnergyCapacity;
        charging = new[] { instance.Depot }.Concat(instance.Stations).ToArray();

        // Floyd–Warshall: şarj noktası i'den j'ye, ara şarj noktalarından geçerek en kısa yol.
        int m = charging.Length;
        spDist = new double[m, m];
        spNext = new int[m, m];
        for (int i = 0; i < m; i++)
            for (int j = 0; j < m; j++)
            {
                bool reachable = i == j || inst.Energy(charging[i], charging[j]) <= Q + Eps;
                spDist[i, j] = i == j ? 0 : reachable ? inst.Distance[charging[i], charging[j]] : double.PositiveInfinity;
                spNext[i, j] = reachable ? j : -1;
            }
        for (int k = 0; k < m; k++)
            for (int i = 0; i < m; i++)
                for (int j = 0; j < m; j++)
                    if (spDist[i, k] + spDist[k, j] < spDist[i, j])
                    {
                        spDist[i, j] = spDist[i, k] + spDist[k, j];
                        spNext[i, j] = spNext[i, k];
                    }
    }

    /// <summary>Sadece maliyet (SA döngüsünde kullanılır; rota listesi kurulmaz).</summary>
    public double Cost(IReadOnlyList<int> customerOrder) => Decode(customerOrder, buildRoutes: false).Cost;

    /// <summary>Permütasyonu tam çözüme çevirir.</summary>
    public DecodedSolution Decode(IReadOnlyList<int> customerOrder, bool buildRoutes = true)
    {
        // ---------- AŞAMA 1: yüke göre bölme ----------
        var groups = new List<List<int>>();
        var current = new List<int>();
        int load = 0;
        foreach (int c in customerOrder)
        {
            if (load + inst.Demand[c] > inst.Capacity && current.Count > 0)
            {
                groups.Add(current);
                current = new List<int>();
                load = 0;
            }
            current.Add(c);
            load += inst.Demand[c];
        }
        if (current.Count > 0) groups.Add(current);

        // ---------- AŞAMA 2: her rotaya istasyon yerleştirme ----------
        double total = 0;
        bool feasible = true;
        var routes = new List<int[]>(groups.Count);
        foreach (List<int> g in groups)
        {
            var (cost, route) = PlaceChargingStations(g, buildRoutes);
            if (double.IsPositiveInfinity(cost)) { feasible = false; break; }
            total += cost;
            if (buildRoutes) routes.Add(route!);
        }

        return new DecodedSolution
        {
            Routes = routes,
            Cost = feasible ? total : InfeasibleCost,
            IsFeasible = feasible,
        };
    }

    /// <summary>DP etiketi: bir düğüme "şu maliyet ve şu bataryayla" varış.</summary>
    private sealed class Label
    {
        public double Cost;
        public double Battery;
        public Label? Parent;
        public int ViaFirst = -1, ViaLast = -1; // şarj noktası indeksleri (-1 = doğrudan gelindi)
    }

    /// <summary>
    /// Sabit müşteri sırası için en kısa uygun istasyon yerleşimi.
    /// Dönen maliyet sonsuzsa bu rota hiçbir şekilde bataryayla tamamlanamıyor demektir.
    /// </summary>
    public (double cost, int[]? route) PlaceChargingStations(IReadOnlyList<int> customers, bool buildRoute = true)
    {
        int k = customers.Count;
        int m = charging.Length;
        // nodes: 0, c1, ..., ck, 0
        int NodeAt(int idx) => idx == 0 || idx == k + 1 ? inst.Depot : customers[idx - 1];

        var labels = new List<Label> { new Label { Cost = 0, Battery = Q } };
        var bestToS = new double[m];
        var bestToSLabel = new Label?[m];

        for (int j = 0; j <= k; j++)
        {
            int a = NodeAt(j), b = NodeAt(j + 1);
            double eab = inst.Energy(a, b), dab = inst.Distance[a, b];
            var next = new List<Label>();

            // (i) doğrudan git
            foreach (Label L in labels)
                if (L.Battery >= eab - Eps)
                    next.Add(new Label { Cost = L.Cost + dab, Battery = L.Battery - eab, Parent = L });

            // (ii) şarj noktası üzerinden git: a → s ⇝ t → b
            // Önce her ilk istasyon s için: oraya ulaşabilen en ucuz etiket.
            for (int si = 0; si < m; si++)
            {
                bestToS[si] = double.PositiveInfinity;
                bestToSLabel[si] = null;
                int s = charging[si];
                if (s == a) continue;
                double eas = inst.Energy(a, s), das = inst.Distance[a, s];
                foreach (Label L in labels)
                    if (L.Battery >= eas - Eps && L.Cost + das < bestToS[si])
                    {
                        bestToS[si] = L.Cost + das;
                        bestToSLabel[si] = L;
                    }
            }
            // Sonra her son istasyon t için (t'den tam bataryayla b'ye gidilir).
            for (int ti = 0; ti < m; ti++)
            {
                int t = charging[ti];
                if (t == b) continue;
                double etb = inst.Energy(t, b);
                if (etb > Q + Eps) continue;
                double best = double.PositiveInfinity;
                int bestSi = -1;
                for (int si = 0; si < m; si++)
                {
                    double c = bestToS[si] + spDist[si, ti];
                    if (c < best) { best = c; bestSi = si; }
                }
                if (bestSi < 0) continue;
                next.Add(new Label
                {
                    Cost = best + inst.Distance[t, b],
                    Battery = Q - etb,
                    Parent = bestToSLabel[bestSi],
                    ViaFirst = bestSi,
                    ViaLast = ti,
                });
            }

            labels = ParetoFilter(next);
            if (labels.Count == 0) return (double.PositiveInfinity, null);
        }

        Label final = labels[0]; // Pareto listesi maliyete göre sıralı → ilki en ucuz
        return (final.Cost, buildRoute ? Reconstruct(final, NodeAt, k) : null);
    }

    /// <summary>Maliyete göre sırala; daha ucuz bir etiketten daha fazla bataryası olmayanı at.</summary>
    private static List<Label> ParetoFilter(List<Label> labels)
    {
        labels.Sort((x, y) => x.Cost.CompareTo(y.Cost));
        var kept = new List<Label>();
        double maxBattery = double.NegativeInfinity;
        foreach (Label L in labels)
            if (L.Battery > maxBattery + Eps)
            {
                kept.Add(L);
                maxBattery = L.Battery;
            }
        return kept;
    }

    private int[] Reconstruct(Label final, Func<int, int> nodeAt, int k)
    {
        // Etiket zinciri geriye doğru: her etiket j+1. düğüme varışı temsil eder.
        var chain = new List<Label>();
        for (Label? L = final; L != null; L = L.Parent) chain.Add(L);
        chain.Reverse(); // chain[0] = başlangıç (depo), chain[j+1] = (j+1). düğüme varış

        var route = new List<int> { nodeAt(0) };
        for (int j = 1; j < chain.Count; j++)
        {
            Label L = chain[j];
            if (L.ViaFirst >= 0)
                route.AddRange(ChargingPath(L.ViaFirst, L.ViaLast));
            route.Add(nodeAt(j));
        }
        return route.ToArray();
    }

    /// <summary>Şarj noktası si'den ti'ye en kısa yol (düğüm numaralarıyla, iki uç dahil).</summary>
    private IEnumerable<int> ChargingPath(int si, int ti)
    {
        int cur = si;
        yield return charging[cur];
        while (cur != ti)
        {
            cur = spNext[cur, ti];
            yield return charging[cur];
        }
    }
}

using EvrpSolver.Problem;

namespace EvrpSolver.Tests;

/// <summary>
/// Değerlendirme fonksiyonunun doğruluğu, ondan bağımsız yazılmış FeasibilityChecker ile sınanır.
///   [1] Bilinen en iyi çözüm elle kodlanınca mesafe UB'ye eşit ve uygun mu?
///   [2] 10 000 rastgele çözümde Evaluate'in mesafesi ve "uygun/uygunsuz" kararı kontrolcüyle aynı mı?
///   [3] Hamleler çözümü bozmuyor mu? (sıra kısmı hâlâ bir permütasyon, kutular geçerli aralıkta)
/// </summary>
public static class EvaluationTests
{
    public static void RunAll(EvrpInstance inst)
    {
        var problem = new EvrpProblem(inst, lambda: 1000);
        int failures = 0;

        // [1] E-n22-k4'ün bilinen en iyi çözümü (384.68), rotalar düğüm numaralarıyla
        if (inst.Name == "E-n22-k4")
        {
            int[][] routes =
            {
                new[] { 16, 19, 21, 14 },
                new[] { 9, 7, 5, 2, 1, 10 },
                new[] { 12, 15, 18, 20, 17 },
                new[] { 13, 11, 4, 3, 6, 8 },
            };
            var stationAfter = new Dictionary<int, int> { [1] = 29, [12] = 27, [3] = 25 };
            int[] s = Encode(problem, routes, stationAfter);
            var m = problem.Measure(s);
            var rep = FeasibilityChecker.Check(inst, problem.ToFlatTour(s));
            bool ok = m.IsFeasible && rep.IsFeasible && Math.Abs(m.Distance - inst.UpperBound) < 1e-3
                      && Math.Abs(problem.Evaluate(s) - m.Distance) < 1e-9;
            Console.WriteLine($"[1] Elle kodlanan en iyi çözüm: mesafe {m.Distance:F4} (UB {inst.UpperBound:F4}), uygun = {m.IsFeasible} → {(ok ? "GEÇTİ" : "KALDI")}");
            if (!ok) failures++;

            // Aynı çözümden S29'u kaldırınca batarya açığı oluşmalı ve ceza binmeli
            int[] t = (int[])s.Clone();
            t[problem.SeqLength + Array.IndexOf(inst.Customers, 1)] = 0;
            var mt = problem.Measure(t);
            Console.WriteLine($"    S29 kaldırılınca: mesafe {mt.Distance:F2}, batarya açığı {mt.BatteryDeficit:F2}, f = {problem.Evaluate(t):F2} (λ = {problem.Lambda})");
            if (mt.IsFeasible) failures++;
        }

        // [2] Rastgele çözümler: Evaluate ↔ FeasibilityChecker
        var rng = new Random(42);
        int[] x = new int[problem.Size];
        int mismatch = 0, feasibleCount = 0;
        const int samples = 10_000;
        for (int k = 0; k < samples; k++)
        {
            problem.CreateARandomInitialSolution(x, rng);
            for (int c = 0; c < inst.NumCustomers; c++)
                if (rng.NextDouble() < 0.3) x[problem.SeqLength + c] = rng.Next(1, inst.NumStations + 1);
            var m = problem.Measure(x);
            var rep = FeasibilityChecker.Check(inst, problem.ToFlatTour(x));
            if (m.IsFeasible) feasibleCount++;
            if (m.IsFeasible != rep.IsFeasible || Math.Abs(m.Distance - rep.Distance) > 1e-6) mismatch++;
        }
        Console.WriteLine($"[2] {samples:N0} rastgele çözüm: uyuşmazlık = {mismatch} (uygun olan {feasibleCount}) → {(mismatch == 0 ? "GEÇTİ" : "KALDI")}");
        if (mismatch > 0) failures++;

        // [3] Hamleler çözümün yapısını bozmuyor mu?
        var moves = new[] { "swap", "insertion", "inversion" }
            .Select(o => new EvrpNeighborhood(problem, Metaheuristics.Operators.NeighborhoodOperators.ByName(o), 0.5));
        int broken = 0;
        foreach (var mv in moves)
        {
            problem.CreateARandomInitialSolution(x, rng);
            for (int k = 0; k < 20_000; k++)
            {
                mv.Apply(x, rng);
                bool perm = x.Take(problem.SeqLength).OrderBy(v => v).SequenceEqual(Enumerable.Range(0, problem.SeqLength));
                bool boxes = x.Skip(problem.SeqLength).All(b => b >= 0 && b <= inst.NumStations);
                if (!perm || !boxes) broken++;
            }
        }
        Console.WriteLine($"[3] 60 000 hamle sonrası bozuk çözüm = {broken} → {(broken == 0 ? "GEÇTİ" : "KALDI")}");
        if (broken > 0) failures++;

        Console.WriteLine(failures == 0 ? "TÜM TESTLER GEÇTİ" : $"{failures} TEST KALDI");
    }

    /// <summary>Rotaları (müşteri düğümleri) ve "şu müşteriden sonra şu istasyon" bilgisini çözüm dizisine çevirir.</summary>
    public static int[] Encode(EvrpProblem problem, int[][] routes, IReadOnlyDictionary<int, int> stationAfter)
    {
        var inst = problem.Instance;
        int n = inst.NumCustomers;
        int[] s = new int[problem.Size];
        int pos = 0, separator = n;
        for (int r = 0; r < routes.Length; r++)
        {
            if (r > 0) s[pos++] = separator++;
            foreach (int node in routes[r])
                s[pos++] = Array.IndexOf(inst.Customers, node);
        }
        while (separator < n + problem.NumVehicles - 1) s[pos++] = separator++; // kullanılmayan araçlar
        foreach (var (customer, station) in stationAfter)
            s[problem.SeqLength + Array.IndexOf(inst.Customers, customer)] = Array.IndexOf(inst.Stations, station) + 1;
        return s;
    }
}

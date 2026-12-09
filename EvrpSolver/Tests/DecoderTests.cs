using EvrpSolver.Problem;

namespace EvrpSolver.Tests;

/// <summary>
/// Decoder'ın doğruluğunu bağımsız yollarla sınar:
///   1) Elle kurulan çözüm kontrolcüden geçiyor mu?
///   2) Binlerce rastgele permütasyonun decoder çıktısı kontrolcüden geçiyor mu, maliyetler tutuyor mu?
///   3) DP istasyon yerleşimi, küçük rotalarda kaba kuvvetle (tüm kombinasyonlar) bulunanla aynı mı?
/// </summary>
public static class DecoderTests
{
    public static bool RunAll(EvrpInstance inst, int randomPermutations = 10000, int seed = 1)
    {
        var decoder = new Decoder(inst);
        var rng = new Random(seed);
        bool ok = true;

        // ---------- 1) Elle kurulan çözüm (Adım 1'deki) ----------
        int[] handTour =
        {
            0, 8, 11, 4, 3, 25, 1, 6, 0, 12, 9, 7, 5, 2, 29, 10, 0,
            13, 16, 19, 22, 0, 14, 17, 21, 20, 26, 18, 15, 0,
        };
        if (inst.Name == "E-n22-k4")
        {
            var r = FeasibilityChecker.Check(inst, handTour);
            Console.WriteLine($"[1] Elle kurulan çözüm: uygun={r.IsFeasible}, mesafe={r.Distance:F2}, rota={r.NumRoutes}");
            ok &= r.IsFeasible;

            // Sohbetteki örnek: [11, 15, 13] ve [11, 13, 15] sıralarına DP'nin yerleştirdiği istasyonlar
            foreach (int[] order in new[] { new[] { 11, 15, 13 }, new[] { 11, 13, 15 } })
            {
                var (cost, route) = decoder.PlaceChargingStations(order);
                Console.WriteLine($"    sıra [{string.Join(", ", order)}] → {string.Join(" → ", route!)}  = {cost:F2}");
            }
        }

        // ---------- 2) Rastgele permütasyonlar: decoder ↔ kontrolcü ----------
        int infeasible = 0, mismatches = 0, checkerErrors = 0;
        double minCost = double.MaxValue, maxCost = 0;
        int[] perm = inst.Customers.ToArray();
        for (int t = 0; t < randomPermutations; t++)
        {
            Shuffle(perm, rng);
            DecodedSolution sol = decoder.Decode(perm);
            if (!sol.IsFeasible) { infeasible++; continue; }

            var rep = FeasibilityChecker.Check(inst, sol.ToFlatTour());
            if (!rep.IsFeasible)
            {
                if (checkerErrors++ < 3) Console.WriteLine("    HATA: " + string.Join("; ", rep.Errors));
            }
            if (Math.Abs(rep.Distance - sol.Cost) > 1e-6) mismatches++;
            if (Math.Abs(decoder.Cost(perm) - sol.Cost) > 1e-9) mismatches++; // hızlı yol = tam yol
            minCost = Math.Min(minCost, sol.Cost);
            maxCost = Math.Max(maxCost, sol.Cost);
        }
        Console.WriteLine($"[2] {randomPermutations} rastgele permütasyon: çözülemeyen={infeasible}, " +
                          $"kontrolcü hatası={checkerErrors}, maliyet uyuşmazlığı={mismatches}");
        Console.WriteLine($"    rastgele çözüm maliyetleri: en iyi {minCost:F2}, en kötü {maxCost:F2}");
        ok &= infeasible == 0 && checkerErrors == 0 && mismatches == 0;

        // ---------- 3) DP en iyi mi? Kaba kuvvetle karşılaştır ----------
        // Kaba kuvvet: her yaya ya hiçbir şey ya da TEK bir şarj noktası koy; tüm kombinasyonları dene.
        // DP daha genel (yay başına birden çok istasyona da izin verir), bu yüzden DP ≤ kaba kuvvet olmalı.
        int[] chargers = new[] { inst.Depot }.Concat(inst.Stations).ToArray();
        int trials = 2000, worse = 0, equal = 0, better = 0;
        for (int t = 0; t < trials; t++)
        {
            int k = rng.Next(1, 5); // 1..4 müşteri
            Shuffle(perm, rng);
            int[] customers = perm.Take(k).ToArray();
            double dp = decoder.PlaceChargingStations(customers, buildRoute: false).cost;
            double bf = BruteForce(inst, customers, chargers);
            if (dp > bf + 1e-6) worse++;
            else if (dp < bf - 1e-6) better++;
            else equal++;
        }
        Console.WriteLine($"[3] {trials} küçük rota, DP vs kaba kuvvet: eşit={equal}, DP daha iyi={better}, DP daha kötü={worse}");
        ok &= worse == 0;

        Console.WriteLine(ok ? "TÜM TESTLER GEÇTİ" : "TESTLERDE HATA VAR");
        return ok;
    }

    private static double BruteForce(EvrpInstance inst, int[] customers, int[] chargers)
    {
        var nodes = new List<int> { inst.Depot };
        nodes.AddRange(customers);
        nodes.Add(inst.Depot);
        int edges = nodes.Count - 1, options = chargers.Length + 1;
        int combos = (int)Math.Pow(options, edges);
        double best = double.PositiveInfinity;
        var choice = new int[edges];
        for (int code = 0; code < combos; code++)
        {
            int c = code;
            for (int e = 0; e < edges; e++) { choice[e] = c % options; c /= options; }

            var route = new List<int> { nodes[0] };
            bool valid = true;
            for (int e = 0; e < edges && valid; e++)
            {
                if (choice[e] > 0)
                {
                    int s = chargers[choice[e] - 1];
                    if (s == nodes[e] || s == nodes[e + 1]) valid = false;
                    route.Add(s);
                }
                route.Add(nodes[e + 1]);
            }
            if (!valid) continue;

            double battery = inst.EnergyCapacity, dist = 0;
            for (int i = 0; i < route.Count - 1 && valid; i++)
            {
                battery -= inst.Energy(route[i], route[i + 1]);
                dist += inst.Distance[route[i], route[i + 1]];
                if (battery < -1e-9) valid = false;
                if (inst.IsChargingPoint(route[i + 1])) battery = inst.EnergyCapacity;
            }
            if (valid && dist < best) best = dist;
        }
        return best;
    }

    private static void Shuffle(int[] a, Random rng)
    {
        for (int i = a.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (a[i], a[j]) = (a[j], a[i]);
        }
    }
}

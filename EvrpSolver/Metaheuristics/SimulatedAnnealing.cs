using EvrpSolver.Metaheuristics.Operators;

namespace EvrpSolver.Metaheuristics;

/// <summary>SA parametreleri (hocanın Executive.cpp'deki dört parametre).</summary>
public sealed record SAParameters(
    double InitialTemperature,          // temperature  (T0)
    double Alpha,                       // alpha        (soğutma oranı, T ← α·T)
    double Epsilon,                     // epsilon      (donma noktası, T > ε olduğu sürece devam)
    int IterationsPerTemperature);      // numberOfIterationsPerTemperature (L)

/// <summary>Bir sıcaklık seviyesinde olan biten (SA olduğunun kanıtı için kaydediliyor).</summary>
public sealed record TemperatureRecord(
    int Step,
    double Temperature,
    int Improving,        // Δ < 0  : daha iyi komşu (her zaman kabul)
    int Equal,            // Δ = 0  : aynı maliyet (exp(0) = 1 → her zaman kabul)
    int Worse,            // Δ > 0  : daha kötü komşu
    int WorseAccepted,    // Δ > 0 ve r < exp(−Δ/T) : Metropolis ile kabul edilen kötü komşu
    double CurrentCost,   // seviye sonunda mevcut çözümün maliyeti
    double BestCost)      // seviye sonunda en iyi çözümün maliyeti
{
    public double WorseAcceptanceRate => Worse == 0 ? 0 : (double)WorseAccepted / Worse;
}

public sealed class SAResult
{
    public required int[] BestSolution { get; init; }
    public required double BestCost { get; init; }
    public required double InitialCost { get; init; }
    public required SAParameters Parameters { get; init; }
    public required string OperatorName { get; init; }
    public required int Seed { get; init; }
    public required List<TemperatureRecord> Log { get; init; }
    public required long Evaluations { get; init; }
    public required double Seconds { get; init; }
}

/// <summary>
/// SIMULATED ANNEALING (SA).
///
/// Bu sınıf PROBLEMDEN BAĞIMSIZDIR: sadece IPermutationProblem (Size + Evaluate) görür.
/// EVRP, decoder, istasyon, batarya gibi kavramlar burada YOKTUR.
///
/// Yapı, hocanın TSP_SA1/TSP.cpp içindeki FindTheBestTourUsingSAWithInversionOperatorV1 fonksiyonunun
/// satır satır karşılığıdır (yorumlarda C++ karşılıkları verildi). Bilinçli farklar:
///   • Maliyet double (EVRP mesafeleri yuvarlanmıyor); hocada unsigned int.
///   • Operatör parametre olarak geliyor (swap / insertion / inversion); hocada üç ayrı fonksiyon.
///   • "Optimuma ulaşınca dur" yok: EVRP'deki değer kanıtlanmış optimum değil, bilinen üst sınır (UB).
///   • Her sıcaklıkta kötü hamle kabul oranı kaydediliyor (algoritmanın SA gibi davrandığının kanıtı).
/// V2 (Δ-değerlendirme) kullanılamaz: EVRP'de küçük bir sıra değişikliği decoder'ın rota bölmesini ve
/// istasyon yerleşimini değiştirir, maliyet farkı yerel değildir → her komşu tam değerlendirilir.
/// </summary>
public static class SimulatedAnnealing
{
    public static SAResult Run(IPermutationProblem problem, INeighborhoodOperator perturb,
                               SAParameters p, int seed, bool verbose = false)
    {
        var rng = new Random(seed);                                   // srand(seed)
        var watch = System.Diagnostics.Stopwatch.StartNew();
        int n = problem.Size;
        long evaluations = 0;

        int[] currentSolution = new int[n];                           // vector<unsigned int> currentTour
        int[] nextSolution = new int[n];                              // vector<unsigned int> nextTour
        int[] bestSolution = new int[n];                              // bestTour

        double currentCost, nextCost, bestCost;
        double deltaC;
        double random, metropolisCriterion;

        CreateARandomInitialSolution(currentSolution, rng);           // CreateARandomInitialTour(currentTour)

        currentCost = bestCost = problem.Evaluate(currentSolution);  // currentTourCost = bestTourCost = EvaluateATour(currentTour)
        evaluations++;
        Array.Copy(currentSolution, bestSolution, n);                 // bestTour = currentTour
        double initialCost = currentCost;

        var log = new List<TemperatureRecord>();
        double temperature = p.InitialTemperature;
        int step = 0;

        while (temperature > p.Epsilon)                               // while (temperature > epsilon)
        {
            int improving = 0, equal = 0, worse = 0, worseAccepted = 0;

            for (int i = 1; i <= p.IterationsPerTemperature; i++)     // for (i = 1; i <= numberOfIterationsPerTemperature; i++)
            {
                Array.Copy(currentSolution, nextSolution, n);         // nextTour = currentTour

                perturb.Apply(nextSolution, rng);                     // PerturbATourUsing...Operator(nextTour)

                nextCost = problem.Evaluate(nextSolution);            // nextTourCost = EvaluateATour(nextTour)
                evaluations++;

                deltaC = nextCost - currentCost;                      // deltaC = nextTourCost - currentTourCost

                if (deltaC < 0)                                       // if (deltaC < 0)  → daha iyi: her zaman kabul
                {
                    improving++;
                    Array.Copy(nextSolution, currentSolution, n);     // currentTour = nextTour
                    currentCost = nextCost;

                    if (currentCost < bestCost)                       // if (currentTourCost < bestTourCost)
                    {
                        bestCost = currentCost;
                        Array.Copy(currentSolution, bestSolution, n); // bestTour = currentTour
                        if (verbose)
                            Console.WriteLine($"The best solution so far is: {bestCost:F2} at temperature: {temperature:F4}");
                    }
                }
                else                                                  // else → Δ ≥ 0: Metropolis kriteri
                {
                    if (deltaC > 0) worse++; else equal++;

                    random = rng.NextDouble();                        // GenerateARandomNumberBetweenZeroAndOne()  ∈ [0,1)
                    metropolisCriterion = Math.Exp(-(deltaC / temperature)); // exp(-(deltaC / temperature))
                    if (random < metropolisCriterion)                 // Up-hill Climbing (Beauty of the Simulated Annealing)
                    {
                        if (deltaC > 0) worseAccepted++;
                        Array.Copy(nextSolution, currentSolution, n); // currentTour = nextTour
                        currentCost = nextCost;
                    }
                }
            }

            log.Add(new TemperatureRecord(step++, temperature, improving, equal, worse, worseAccepted,
                                          currentCost, bestCost));

            temperature *= p.Alpha;                                   // temperature *= alpha
        }

        return new SAResult
        {
            BestSolution = bestSolution,
            BestCost = bestCost,
            InitialCost = initialCost,
            Parameters = p,
            OperatorName = perturb.Name,
            Seed = seed,
            Log = log,
            Evaluations = evaluations,
            Seconds = watch.Elapsed.TotalSeconds,
        };
    }

    /// <summary>
    /// Başlangıç sıcaklığını problemden ölçer (hocada elle 5000 verilmiş; o değer berlin52'nin ölçeğine özel).
    /// Rastgele çözümlere rastgele hamle uygulanır, kötüleştiren hamlelerin ortalaması Δ̄ alınır.
    /// Başta kötü hamlelerin %80'i kabul edilsin: exp(−Δ̄/T0) = 0.8  →  T0 = −Δ̄ / ln(0.8)
    /// </summary>
    public static double EstimateInitialTemperature(IPermutationProblem problem, INeighborhoodOperator perturb,
                                                    int seed, int samples = 500, double initialAcceptance = 0.8)
    {
        var rng = new Random(seed + 1_000_000); // SA koşusunun rastgele dizisini etkilemesin
        int n = problem.Size;
        int[] x = new int[n], y = new int[n];
        double sum = 0;
        int count = 0;
        for (int s = 0; s < samples; s++)
        {
            CreateARandomInitialSolution(x, rng);
            Array.Copy(x, y, n);
            perturb.Apply(y, rng);
            double delta = problem.Evaluate(y) - problem.Evaluate(x);
            if (delta > 0) { sum += delta; count++; }
        }
        double meanWorsening = count > 0 ? sum / count : 1.0;
        return -meanWorsening / Math.Log(initialAcceptance);
    }

    /// <summary>Hocadaki CreateARandomInitialTour: 0..n-1, sonra karıştır (Fisher–Yates).</summary>
    private static void CreateARandomInitialSolution(int[] solution, Random rng)
    {
        for (int i = 0; i < solution.Length; i++)
            solution[i] = i;

        for (int i = solution.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (solution[i], solution[j]) = (solution[j], solution[i]);
        }
    }
}

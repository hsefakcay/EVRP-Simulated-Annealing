namespace EvrpSolver.Metaheuristics;

/// <summary>
/// KONTROL DENEYİ (SA değil!): saf rastgele arama.
/// Her adımda SIFIRDAN rastgele bir permütasyon üretir, öncekilerle hiçbir bağı yoktur.
/// SA ile aynı sayıda değerlendirme yapılarak karşılaştırılır: SA'nın başarısı
/// "çok sayıda çözüm denemekten" mi yoksa "komşuluk + Metropolis ile yönlendirilmiş aramadan" mı geliyor?
/// </summary>
public static class RandomSearch
{
    public static (double BestCost, double Seconds) Run(IPermutationProblem problem, long evaluations, int seed)
    {
        var rng = new Random(seed);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        int n = problem.Size;
        int[] solution = new int[n];
        double best = double.PositiveInfinity;
        for (long e = 0; e < evaluations; e++)
        {
            for (int i = 0; i < n; i++) solution[i] = i;
            for (int i = n - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (solution[i], solution[j]) = (solution[j], solution[i]);
            }
            best = Math.Min(best, problem.Evaluate(solution));
        }
        return (best, watch.Elapsed.TotalSeconds);
    }
}

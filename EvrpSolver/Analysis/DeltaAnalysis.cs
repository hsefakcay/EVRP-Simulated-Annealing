using EvrpSolver.Metaheuristics.Operators;
using EvrpSolver.Problem;

namespace EvrpSolver.Analysis;

/// <summary>
/// "T bu problemde neyi ifade ediyor?" sorusuna veriyle cevap verir.
///
/// SA'da T, Δ ile aynı birimdedir: MESAFE. exp(−Δ/T) kuralı nedeniyle
///   Δ = T  büyüklüğündeki bir kötüleşme  %37 olasılıkla,
///   Δ = 3T büyüklüğündeki bir kötüleşme  %5  olasılıkla kabul edilir.
/// Yani T ≈ "SA'nın o anda göze aldığı kötüleşme miktarı (mesafe birimi)".
///
/// Bu sınıf en iyi çözümün komşularını örnekler ve kötüleştiren hamleleri Δ büyüklüğüne göre gruplar;
/// her grupta müşterilerin araçlara dağılımının (hangi müşteri hangi rotada) ya da istasyon ziyaret sayısının
/// ne sıklıkla değiştiğini sayar.
/// Böylece "büyük Δ = rota yapısını bozan hamle, küçük Δ = rota içi ince ayar" ilişkisi görülür.
/// </summary>
public static class DeltaAnalysis
{
    public sealed record Bucket(string Label, double Lo, double Hi, int Count, double MeanDelta, int AssignmentChanged, int StationsChanged);

    public sealed record Result(List<Bucket> Buckets, int Samples, int Improving, int Unchanged, string OperatorName);

    private static readonly (string, double, double)[] Ranges =
    {
        ("0 – 1", 0, 1), ("1 – 5", 1, 5), ("5 – 20", 5, 20), ("20 – 50", 20, 50), ("50 +", 50, double.PositiveInfinity),
    };

    public static Result Analyze(EvrpProblem problem, int[] solution, INeighborhoodOperator op, int samples = 20000, int seed = 7)
    {
        var rng = new Random(seed);
        DecodedSolution baseSol = problem.DecodeFull(solution);
        string baseAssign = Assignment(problem.Instance, baseSol);
        int baseStations = CountStations(problem.Instance, baseSol);

        var counts = new int[Ranges.Length];
        var sums = new double[Ranges.Length];
        var assign = new int[Ranges.Length];
        var stations = new int[Ranges.Length];
        int improving = 0, unchanged = 0;
        int[] neighbor = new int[solution.Length];

        for (int s = 0; s < samples; s++)
        {
            Array.Copy(solution, neighbor, solution.Length);
            op.Apply(neighbor, rng);
            DecodedSolution sol = problem.DecodeFull(neighbor);
            double delta = sol.Cost - baseSol.Cost;
            if (delta < -1e-9) { improving++; continue; }
            if (delta <= 1e-9) { unchanged++; continue; }

            int b = Array.FindIndex(Ranges, r => delta > r.Item2 && delta <= r.Item3);
            counts[b]++;
            sums[b] += delta;
            if (Assignment(problem.Instance, sol) != baseAssign) assign[b]++;
            if (CountStations(problem.Instance, sol) != baseStations) stations[b]++;
        }

        var buckets = Ranges.Select((r, i) => new Bucket(r.Item1, r.Item2, r.Item3, counts[i], counts[i] > 0 ? sums[i] / counts[i] : 0, assign[i], stations[i])).ToList();
        return new Result(buckets, samples, improving, unchanged, op.Name);
    }

    /// <summary>Hangi müşteriler birlikte aynı araçta? (rota içi sıra ve istasyonlar önemsiz)</summary>
    private static string Assignment(EvrpInstance inst, DecodedSolution sol) =>
        string.Join("|", sol.Routes
            .Select(r => string.Join(",", r.Where(inst.IsCustomer).OrderBy(c => c)))
            .OrderBy(x => x, StringComparer.Ordinal));

    /// <summary>Rota içinde uğranan şarj noktası sayısı (rotanın başı ve sonundaki depo hariç).</summary>
    private static int CountStations(EvrpInstance inst, DecodedSolution sol) =>
        sol.Routes.Sum(r => r.Skip(1).SkipLast(1).Count(inst.IsChargingPoint));
}

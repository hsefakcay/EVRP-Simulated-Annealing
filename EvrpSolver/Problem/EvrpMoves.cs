using EvrpSolver.Metaheuristics.Operators;

namespace EvrpSolver.Problem;

/// <summary>
/// İstasyon kutusu hamlesi: rastgele bir müşterinin istasyon kutusunu değiştirir.
///   kutu boşsa      → rastgele bir istasyon koy          (istasyon EKLE)
///   kutu doluysa    → %50 boşalt                          (istasyon KALDIR)
///                     %50 rastgele başka bir istasyon koy (istasyon DEĞİŞTİR)
/// Örnek: müşteri 1'in kutusu boş → S29 ; S29 → boş ; S29 → S25
/// Hiçbir kural yok ("en yakın istasyon" gibi); hangisinin iyi olduğuna Metropolis karar verir.
/// Sırt çantası probleminde SA'nın "bir biti çevir" hamlesinin karşılığıdır: çözümde TEK küçük değişiklik.
/// </summary>
public sealed class StationChangeOperator : INeighborhoodOperator
{
    private readonly EvrpProblem problem;

    public StationChangeOperator(EvrpProblem problem) => this.problem = problem;

    public string Name => "istasyon";

    public void Apply(int[] solution, Random rng)
    {
        int numStations = problem.Instance.NumStations;
        int customer = NeighborhoodOperators.RandomInteger(rng, 0, problem.Instance.NumCustomers - 1);
        int index = problem.SeqLength + customer;

        if (solution[index] == 0)
        {
            solution[index] = NeighborhoodOperators.RandomInteger(rng, 1, numStations);        // ekle
        }
        else if (rng.NextDouble() < 0.5)
        {
            solution[index] = 0;                                                               // kaldır
        }
        else
        {
            int other = NeighborhoodOperators.RandomInteger(rng, 1, numStations - 1);          // değiştir
            if (other >= solution[index]) other++;                                             // aynısı gelmesin
            solution[index] = other;
        }
    }
}

/// <summary>
/// SA'ya verilen komşuluk: her adımda TEK küçük değişiklik.
///   olasılık p      → istasyon kutusu hamlesi (StationChangeOperator)
///   olasılık 1 − p  → SIRA kısmına derstekiyle aynı operatör (swap / insertion / inversion).
///                     Sırada ayırıcılar da yer değiştirdiği için müşteriler araçlar arasında da geçer.
/// Sıra operatörü dersteki haliyle (değişmeden) kullanılır: sıra kısmı ayrı bir diziye kopyalanır,
/// operatör uygulanır, geri yazılır. İstasyon kutuları müşteriye bağlı olduğu için müşteriyle birlikte taşınır.
/// </summary>
public sealed class EvrpNeighborhood : INeighborhoodOperator
{
    private readonly EvrpProblem problem;
    private readonly INeighborhoodOperator sequenceOperator;
    private readonly StationChangeOperator stationOperator;
    private readonly double stationMoveProbability;
    private readonly int[] sequence;

    public EvrpNeighborhood(EvrpProblem problem, INeighborhoodOperator sequenceOperator, double stationMoveProbability)
    {
        this.problem = problem;
        this.sequenceOperator = sequenceOperator;
        this.stationMoveProbability = stationMoveProbability;
        stationOperator = new StationChangeOperator(problem);
        sequence = new int[problem.SeqLength];
    }

    public string Name => sequenceOperator.Name;

    public void Apply(int[] solution, Random rng)
    {
        if (rng.NextDouble() < stationMoveProbability)
        {
            stationOperator.Apply(solution, rng);
        }
        else
        {
            Array.Copy(solution, 0, sequence, 0, sequence.Length);
            sequenceOperator.Apply(sequence, rng);
            Array.Copy(sequence, 0, solution, 0, sequence.Length);
        }
    }
}

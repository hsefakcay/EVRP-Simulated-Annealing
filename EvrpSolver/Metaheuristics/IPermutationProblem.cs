namespace EvrpSolver.Metaheuristics;

/// <summary>
/// Metasezgisellerin (SA, ileride GA/TS/ACO) problemden gördüğü TEK şey.
/// Çözüm: 0..Size-1 sayılarının bir permütasyonu (hocanın TSP kodundaki tour vektörü gibi).
/// Evaluate: o permütasyonun maliyeti (hocadaki EvaluateATour gibi). Küçük olan daha iyi.
/// </summary>
public interface IPermutationProblem
{
    int Size { get; }
    double Evaluate(int[] permutation);
}

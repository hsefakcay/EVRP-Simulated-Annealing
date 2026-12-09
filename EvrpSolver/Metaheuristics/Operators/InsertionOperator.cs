namespace EvrpSolver.Metaheuristics.Operators;

/// <summary>
/// Insertion: rastgele bir elemanı çıkar, başka rastgele bir pozisyona yerleştir.
///   [1 2 3 4 5 6]  2'yi al, 4. pozisyona koy  →  [1 3 4 5 2 6]
/// EVRP için anlamı: bir müşteriyi sıranın başka yerine (çoğu zaman başka bir rotaya) taşımak.
/// </summary>
public sealed class InsertionOperator : INeighborhoodOperator
{
    public string Name => "insertion";

    public void Apply(int[] solution, Random rng)
    {
        int n = solution.Length;
        int from = NeighborhoodOperators.RandomInteger(rng, 0, n - 1);
        int to = NeighborhoodOperators.RandomInteger(rng, 0, n - 1);

        int element = solution[from];
        if (from < to)
            Array.Copy(solution, from + 1, solution, from, to - from); // aradakileri sola kaydır
        else if (from > to)
            Array.Copy(solution, to, solution, to + 1, from - to);     // aradakileri sağa kaydır
        solution[to] = element;
    }
}

namespace EvrpSolver.Metaheuristics.Operators;

/// <summary>
/// Swap: rastgele iki pozisyondaki elemanı yer değiştir.
///   [1 2 3 4 5 6]  i=1, j=4  →  [1 5 3 4 2 6]
/// Hocadaki PerturbATourUsingSwapMutationOperator ile birebir aynı.
/// </summary>
public sealed class SwapOperator : INeighborhoodOperator
{
    public string Name => "swap";

    public void Apply(int[] solution, Random rng)
    {
        int n = solution.Length;
        int random1 = NeighborhoodOperators.RandomInteger(rng, 0, n - 1);
        int random2 = NeighborhoodOperators.RandomInteger(rng, 0, n - 1);

        (solution[random1], solution[random2]) = (solution[random2], solution[random1]);
    }
}

namespace EvrpSolver.Metaheuristics.Operators;

/// <summary>
/// Inversion: rastgele iki pozisyon arasındaki parçayı ters çevir.
///   [1 2 3 4 5 6]  i=1, j=4  →  [1 5 4 3 2 6]
/// Hocadaki PerturbATourUsingInversionMutationOperator ile birebir aynı.
/// </summary>
public sealed class InversionOperator : INeighborhoodOperator
{
    public string Name => "inversion";

    public void Apply(int[] solution, Random rng)
    {
        int n = solution.Length;
        int randomIndex1 = NeighborhoodOperators.RandomInteger(rng, 0, n - 1);
        int randomIndex2 = NeighborhoodOperators.RandomInteger(rng, 0, n - 1);

        if (randomIndex2 < randomIndex1)
            (randomIndex1, randomIndex2) = (randomIndex2, randomIndex1);

        Array.Reverse(solution, randomIndex1, randomIndex2 - randomIndex1 + 1); // [i, j] dahil
    }
}

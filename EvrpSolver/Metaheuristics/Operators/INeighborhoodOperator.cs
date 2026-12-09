namespace EvrpSolver.Metaheuristics.Operators;

/// <summary>
/// Komşuluk operatörü: verilen permütasyonu YERİNDE küçük bir değişiklikle bozar.
/// Hocanın PerturbATourUsing...MutationOperator fonksiyonlarının karşılığı.
/// </summary>
public interface INeighborhoodOperator
{
    string Name { get; }
    void Apply(int[] solution, Random rng);
}

public static class NeighborhoodOperators
{
    public static INeighborhoodOperator ByName(string name) => name.ToLowerInvariant() switch
    {
        "swap" => new SwapOperator(),
        "insertion" => new InsertionOperator(),
        "inversion" => new InversionOperator(),
        _ => throw new ArgumentException($"Bilinmeyen operatör: {name} (swap | insertion | inversion)"),
    };

    /// <summary>Hocadaki GenerateARandomInteger(min, max): iki uç dahil.</summary>
    public static int RandomInteger(Random rng, int min, int max) => rng.Next(min, max + 1);
}

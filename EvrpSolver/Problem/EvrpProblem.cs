using EvrpSolver.Metaheuristics;

namespace EvrpSolver.Problem;

/// <summary>
/// EVRP'yi metasezgisellerin anlayacağı dile çeviren köprü.
/// Permütasyondaki i değeri, i. müşteriyi (düğüm Customers[i]) temsil eder.
/// Evaluate = decoder ile rotaları kur + toplam mesafeyi döndür.
/// </summary>
public sealed class EvrpProblem : IPermutationProblem
{
    public EvrpInstance Instance { get; }
    public Decoder Decoder { get; }

    /// <summary>Toplam değerlendirme sayısı (yarışmadaki 25000·n bütçesiyle karşılaştırmak için).</summary>
    public long Evaluations { get; private set; }

    private readonly int[] customerOrder;

    public EvrpProblem(EvrpInstance instance)
    {
        Instance = instance;
        Decoder = new Decoder(instance);
        customerOrder = new int[instance.NumCustomers];
    }

    public int Size => Instance.NumCustomers;

    public double Evaluate(int[] permutation)
    {
        Evaluations++;
        for (int i = 0; i < permutation.Length; i++)
            customerOrder[i] = Instance.Customers[permutation[i]];
        return Decoder.Cost(customerOrder);
    }

    /// <summary>Permütasyonu tam rotalara çevirir (sonuç raporu için).</summary>
    public DecodedSolution DecodeFull(int[] permutation) =>
        Decoder.Decode(permutation.Select(i => Instance.Customers[i]).ToArray());
}

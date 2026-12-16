namespace EvrpSolver.Metaheuristics;

/// <summary>
/// Metasezgisellerin (SA, ileride GA/TS/ACO) problemden gördüğü TEK şey.
/// Hocanın TSP kodundaki üç parçanın karşılığı:
///   Size                         → tur vektörünün uzunluğu
///   CreateARandomInitialSolution → CreateARandomInitialTour
///   Evaluate                     → EvaluateATour (küçük olan daha iyi)
/// Çözüm tek bir int[] dizisidir; dizinin ne anlama geldiğini sadece problem bilir.
/// </summary>
public interface IProblem
{
    int Size { get; }
    void CreateARandomInitialSolution(int[] solution, Random rng);
    double Evaluate(int[] solution);
}

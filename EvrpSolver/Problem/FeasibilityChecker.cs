namespace EvrpSolver.Problem;

/// <summary>
/// Değerlendirme fonksiyonundan (EvrpProblem.Evaluate) BAĞIMSIZ uygunluk kontrolcüsü. Resmi yarışma kodundaki check_solution'ın karşılığı.
/// Hiçbir karar vermez; düz tur dizisini baştan sona yürüyüp sadece sayar ve karşılaştırır.
/// SA döngüsünde çağrılmaz: değerlendirme fonksiyonunu test etmek ve bulunan en iyi çözümü doğrulamak için kullanılır.
/// </summary>
public static class FeasibilityChecker
{
    private const double Eps = 1e-9;

    public sealed record Report(bool IsFeasible, double Distance, int NumRoutes, List<string> Errors);

    /// <param name="tour">Düz tur, ör. [0, 5, 6, 0, 1, 22, 2, 0]</param>
    public static Report Check(EvrpInstance inst, IReadOnlyList<int> tour)
    {
        var errors = new List<string>();

        if (tour.Count < 2 || tour[0] != inst.Depot || tour[^1] != inst.Depot)
            errors.Add("Tur depoda başlayıp depoda bitmiyor.");

        var visits = new int[inst.NumNodes];
        double remainingLoad = inst.Capacity;      // kalan yük: depodan tam yükle çıkılır
        double battery = inst.EnergyCapacity;      // depodan tam şarjla çıkılır
        double distance = 0;
        int routes = 0;

        for (int i = 0; i < tour.Count - 1; i++)
        {
            int from = tour[i], to = tour[i + 1];
            if (to < 0 || to >= inst.NumNodes) { errors.Add($"Geçersiz düğüm {to}"); break; }
            if (from == to) errors.Add($"Ardışık aynı düğüm: {from}");
            if (from == inst.Depot) routes++;

            distance += inst.Distance[from, to];
            battery -= inst.Energy(from, to);
            remainingLoad -= inst.Demand[to];

            if (battery < -Eps)
                errors.Add($"Batarya bitti: {from} → {to} (kalan {battery:F3})");
            if (remainingLoad < -Eps)
                errors.Add($"Kapasite aşıldı: müşteri {to} (kalan yük {remainingLoad})");

            if (inst.IsCustomer(to)) visits[to]++;
            if (inst.IsChargingPoint(to)) battery = inst.EnergyCapacity; // istasyon veya depo: tam şarj
            if (to == inst.Depot) remainingLoad = inst.Capacity;         // depo: yeniden tam yük
        }

        foreach (int c in inst.Customers)
            if (visits[c] != 1)
                errors.Add($"Müşteri {c} {visits[c]} kez ziyaret edildi (1 olmalı).");

        return new Report(errors.Count == 0, distance, routes, errors);
    }
}

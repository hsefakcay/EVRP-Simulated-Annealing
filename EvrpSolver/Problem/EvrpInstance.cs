namespace EvrpSolver.Problem;

/// <summary>
/// Bir E-CVRP örneğinin (instance) tüm verisi. Sadece veri tutar, hiçbir algoritma içermez.
///
/// Düğüm numaralandırması (dosyadaki ID - 1, yani 0 tabanlı):
///   0                      : depo (dosyadaki DEPOT_SECTION'a göre; tüm benchmarklarda 1 → 0)
///   1 .. Dimension-1       : müşteriler
///   Dimension .. NumNodes-1: şarj istasyonları
/// Depo da şarj noktası sayılır (araç depoda tam şarj olur).
/// </summary>
public sealed class EvrpInstance
{
    // ---- Dosya başlığından gelen parametreler ----
    public required string Name { get; init; }
    public required double UpperBound { get; init; }       // OPTIMAL_VALUE (X-serisinde 0 = bilinmiyor)
    public required int MinVehicles { get; init; }         // VEHICLES
    public required int Dimension { get; init; }           // müşteri + depo
    public required int NumStations { get; init; }        // STATIONS
    public required int Capacity { get; init; }            // C: aracın yük kapasitesi
    public required double EnergyCapacity { get; init; }   // Q: batarya kapasitesi
    public required double EnergyConsumption { get; init; } // h: birim mesafe başına enerji

    // ---- Düğüm verisi (indeks = 0 tabanlı düğüm numarası) ----
    public required double[] X { get; init; }
    public required double[] Y { get; init; }
    public required int[] Demand { get; init; }            // istasyonlar ve depo için 0
    public required int Depot { get; init; }
    public required int[] Customers { get; init; }         // müşteri düğümleri (depo hariç)
    public required int[] Stations { get; init; }          // şarj istasyonu düğümleri (depo hariç)

    /// <summary>d_ij: Öklid mesafesi, yuvarlama YOK (resmi yarışma kodu da double kullanıyor).</summary>
    public required double[,] Distance { get; init; }

    public int NumNodes => Dimension + NumStations;
    public int NumCustomers => Dimension - 1;

    /// <summary>Araç bu düğümde tam şarj olur mu? (istasyon veya depo)</summary>
    public bool IsChargingPoint(int node) => node == Depot || node >= Dimension;

    public bool IsCustomer(int node) => node != Depot && node < Dimension;

    /// <summary>i → j yayında harcanan enerji: h · d_ij</summary>
    public double Energy(int from, int to) => EnergyConsumption * Distance[from, to];

    /// <summary>
    /// Düz bir tur dizisinin toplam mesafesi, ör. [0, 5, 6, 0, 1, 22, 2, 0].
    /// Resmi kodun fitness_evaluation fonksiyonu ile aynı biçim: rotalar depoyla ayrılır.
    /// </summary>
    public double TourDistance(IReadOnlyList<int> tour)
    {
        double total = 0.0;
        for (int i = 0; i < tour.Count - 1; i++)
            total += Distance[tour[i], tour[i + 1]];
        return total;
    }
}

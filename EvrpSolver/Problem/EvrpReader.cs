using System.Globalization;

namespace EvrpSolver.Problem;

/// <summary>
/// .evrp dosya okuyucu (WCCI-2020 EVRP yarışma formatı).
///
/// Dosyanın yapısı (E-n22-k4 örneği):
///   OPTIMAL_VALUE: 384.678035      ENERGY_CAPACITY: 94
///   DIMENSION: 22  (müşteri + depo) ENERGY_CONSUMPTION: 1.20
///   STATIONS: 8                     CAPACITY: 6000
///   NODE_COORD_SECTION     → DIMENSION + STATIONS satır: "id x y" (istasyonlar da burada!)
///   DEMAND_SECTION         → DIMENSION satır: "id talep"
///   STATIONS_COORD_SECTION → STATIONS satır: sadece "id" (koordinat yok)
///   DEPOT_SECTION          → depo id'si, ardından -1
///   EOF
/// ID'ler dosyada 1 tabanlıdır; burada hepsini 1 azaltıp 0 tabanlı yapıyoruz.
/// </summary>
public static class EvrpReader
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static EvrpInstance Read(string path)
    {
        string[] lines = File.ReadAllLines(path);

        // Başlıktaki "ANAHTAR: değer" satırları
        var header = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        double[]? x = null, y = null;
        int[]? demand = null;
        var stationIds = new List<int>();
        int depot = -1;

        int dimension = 0, numStations = 0;

        int i = 0;
        while (i < lines.Length)
        {
            string line = lines[i].Trim();
            i++;
            if (line.Length == 0 || line == "EOF") continue;

            switch (line)
            {
                case "NODE_COORD_SECTION":
                {
                    dimension = GetInt(header, "DIMENSION");
                    numStations = GetInt(header, "STATIONS");
                    int n = dimension + numStations;
                    x = new double[n];
                    y = new double[n];
                    for (int k = 0; k < n; k++, i++)
                    {
                        string[] t = Split(lines[i]);
                        int id = int.Parse(t[0], Inv) - 1;
                        x[id] = double.Parse(t[1], Inv);
                        y[id] = double.Parse(t[2], Inv);
                    }
                    break;
                }
                case "DEMAND_SECTION":
                {
                    demand = new int[dimension + numStations]; // istasyonların talebi 0 kalır
                    for (int k = 0; k < dimension; k++, i++)
                    {
                        string[] t = Split(lines[i]);
                        demand[int.Parse(t[0], Inv) - 1] = int.Parse(t[1], Inv);
                    }
                    break;
                }
                case "STATIONS_COORD_SECTION":
                {
                    for (int k = 0; k < numStations; k++, i++)
                        stationIds.Add(int.Parse(Split(lines[i])[0], Inv) - 1);
                    break;
                }
                case "DEPOT_SECTION":
                {
                    depot = int.Parse(Split(lines[i])[0], Inv) - 1;
                    i++;
                    // ardından gelen "-1" satırı bir sonraki turda atlanacak
                    break;
                }
                default:
                {
                    int colon = line.IndexOf(':');
                    if (colon > 0)
                        header[line[..colon].Trim()] = line[(colon + 1)..].Trim();
                    // "-1" gibi tanımadığımız satırlar yok sayılır
                    break;
                }
            }
        }

        if (x is null || y is null || demand is null || depot < 0)
            throw new FormatException($"Eksik bölüm: {path}");

        // Okuyucu, formatın beklediğimiz gibi olduğunu doğrulasın:
        // istasyonlar müşterilerden SONRA numaralanmış olmalı (EvrpInstance bunu varsayıyor).
        for (int k = 0; k < stationIds.Count; k++)
            if (stationIds[k] != dimension + k)
                throw new FormatException("İstasyonlar beklenen sırada değil.");
        if (depot != 0)
            throw new FormatException("Depo 0 numaralı düğüm değil.");

        int numNodes = dimension + numStations;
        var dist = new double[numNodes, numNodes];
        for (int a = 0; a < numNodes; a++)
            for (int b = a + 1; b < numNodes; b++)
            {
                double dx = x[a] - x[b], dy = y[a] - y[b];
                dist[a, b] = dist[b, a] = Math.Sqrt(dx * dx + dy * dy);
            }

        return new EvrpInstance
        {
            Name = Path.GetFileNameWithoutExtension(path),
            UpperBound = GetDouble(header, "OPTIMAL_VALUE"),
            MinVehicles = GetInt(header, "VEHICLES"),
            Dimension = dimension,
            NumStations = numStations,
            Capacity = GetInt(header, "CAPACITY"),
            EnergyCapacity = GetDouble(header, "ENERGY_CAPACITY"),
            EnergyConsumption = GetDouble(header, "ENERGY_CONSUMPTION"),
            X = x,
            Y = y,
            Demand = demand,
            Depot = depot,
            Customers = Enumerable.Range(1, dimension - 1).ToArray(),
            Stations = stationIds.ToArray(),
            Distance = dist,
        };
    }

    private static string[] Split(string line) =>
        line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static int GetInt(Dictionary<string, string> h, string key) =>
        h.TryGetValue(key, out var v) ? int.Parse(v, Inv)
            : throw new FormatException($"Başlıkta '{key}' yok.");

    private static double GetDouble(Dictionary<string, string> h, string key) =>
        h.TryGetValue(key, out var v) ? double.Parse(v, Inv)
            : throw new FormatException($"Başlıkta '{key}' yok.");
}

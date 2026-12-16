# EvrpSolver — E-CVRP için Simulated Annealing (SA), C#

Ayrıntılı açıklama için ana [README](../README.md) dosyasına bakın.

## Çalıştırma
```bash
cd EvrpSolver
dotnet run -c Release -- test E-n22-k4                      # değerlendirme ↔ bağımsız kontrolcü testleri
dotnet run -c Release -- run E-n22-k4 --op inversion --seed 1 --verbose
dotnet run -c Release -- experiment E-n22-k4 --runs 20      # 3 operatör × 20 seed + hill climbing
dotnet run -c Release -- tune E-n22-k4 --runs 20 --lambdas 100,300,1000,3000
```
Ayarlar: `--lambda 1000`, `--pstation 0.5`, `--alpha 0.995`, `--lmul 10` (L = 10·çözüm uzunluğu), `--t0 auto|<sayı>`, `--epsratio 1e-4` (ε = T0·oran).
Çıktılar `../results/` klasörüne yazılır:
- `<örnek>_SA_tek_kosu_<operatör>_seed<n>.html` (+ `_log.csv`): tek SA koşusunun rotası, kabul oranı, maliyet seyri
- `<örnek>_SA_deney_raporu.html`: operatör karşılaştırması ve hill climbing kontrolü

## Klasörler
| Klasör | İçerik | Problemi bilir mi? |
|---|---|---|
| `Metaheuristics/` | `IProblem`, `SimulatedAnnealing`, sıra operatörleri | **Hayır** |
| `Problem/` | Okuyucu, örnek verisi, çözüm temsili ve maliyet (`EvrpProblem`), istasyon hamlesi (`EvrpMoves`), uygunluk kontrolcüsü | Evet |
| `Visualization/` | HTML/SVG rapor | — |
| `Tests/` | Değerlendirme testleri | Evet |

## Ders örneği (TSP_SA1) ile eşleşme
`Metaheuristics/SimulatedAnnealing.cs` içindeki `Run`, `TSP.cpp`'deki
`FindTheBestTourUsingSAWithInversionOperatorV1`'in satır satır karşılığıdır; her satırın yanında C++ karşılığı yorum olarak yazılı.
`CreateARandomInitialTour` → `problem.CreateARandomInitialSolution`, `EvaluateATour` → `problem.Evaluate` (mesafe + ceza).

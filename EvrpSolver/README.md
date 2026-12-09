# EvrpSolver — E-CVRP için Simulated Annealing (SA), C#

Ayrıntılı açıklama için ana [README](../README.md) dosyasına bakın.

## Çalıştırma
```bash
cd EvrpSolver
dotnet run -c Release -- test E-n22-k4                      # decoder + kontrolcü testleri
dotnet run -c Release -- run E-n22-k4 --op inversion --seed 1 --verbose
dotnet run -c Release -- experiment E-n22-k4 --runs 10      # 3 operatör × 10 seed + hill climbing + rastgele arama (~4 dk)
dotnet run -c Release -- experiment E-n22-k4 --runs 10 --nocontrols   # kontrol deneyleri olmadan
```
Ayarlar: `--alpha 0.995`, `--lmul 10` (L = 10·müşteri), `--t0 auto|<sayı>`, `--epsratio 1e-4` (ε = T0·oran).
Çıktılar `../results/` klasörüne yazılır:
- `<örnek>_SA_tek_kosu_<operatör>_seed<n>.html` (+ `_log.csv`): tek SA koşusunun rotası, kabul oranı, maliyet seyri
- `<örnek>_SA_deney_raporu.html`: operatör karşılaştırması, kontrol deneyleri, T'nin anlamı

## Klasörler
| Klasör | İçerik | Problemi bilir mi? |
|---|---|---|
| `Problem/` | Okuyucu, örnek verisi, decoder, uygunluk kontrolcüsü, `EvrpProblem` köprüsü | Evet |
| `Metaheuristics/` | `IPermutationProblem`, `SimulatedAnnealing`, operatörler | **Hayır** |
| `Visualization/` | HTML/SVG rapor | — |
| `Tests/` | Decoder testleri | Evet |

## Ders örneği (TSP_SA1) ile eşleşme
`Metaheuristics/SimulatedAnnealing.cs` içindeki `Run`, `TSP.cpp`'deki
`FindTheBestTourUsingSAWithInversionOperatorV1`'in satır satır karşılığıdır; her satırın yanında C++ karşılığı yorum olarak yazılı.
Tek fark değerlendirme: `EvaluateATour(tour)` yerine `problem.Evaluate(perm)` (decoder + mesafe).

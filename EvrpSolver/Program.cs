using System.Globalization;
using EvrpSolver.Metaheuristics;
using EvrpSolver.Metaheuristics.Operators;
using EvrpSolver.Problem;
using EvrpSolver.Tests;
using EvrpSolver.Visualization;

// ============================================================================
// Kullanım (EvrpSolver klasöründe):
//   dotnet run -c Release -- run        [örnek] [--op inversion] [--seed 1] [--verbose]
//   dotnet run -c Release -- experiment [örnek] [--runs 10] [--ops swap,insertion,inversion]
//   dotnet run -c Release -- tune       [örnek] [--lambdas 100,1000] [--lmuls 10,20] [--pstations 0.3,0.5] [--runs 5]
//   dotnet run -c Release -- test       [örnek]
//   dotnet run -c Release -- ornek      E-n22-k4 [--swap 13,15]   (çözüm dizisi + iki müşterinin yerini değiştirme)
// Ortak ayarlar:
//   --lambda 1000     ceza katsayısı λ (f = mesafe + λ·(batarya açığı/Q + kapasite aşımı/C))
//   --pstation 0.5    bir adımın istasyon kutusu hamlesi olma olasılığı (gerisi sıra hamlesi)
//   --alpha 0.995     soğutma oranı
//   --lmul 10         L = lmul · çözüm uzunluğu (her sıcaklıktaki deneme sayısı)
//   --t0 auto         başlangıç sıcaklığı (auto: rastgele hamlelerden ölç)
//   --epsratio 1e-4   ε = T0 · oran
// Örnek: dosya adı (E-n22-k4) ya da .evrp yolu. Varsayılan: run E-n22-k4. Çıktılar: E-VRP/results/
// ============================================================================

var inv = CultureInfo.InvariantCulture;
string command = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "run";
var positional = args.Skip(1).TakeWhile(a => !a.StartsWith("--")).ToList();
string instanceArg = positional.Count > 0 ? positional[0] : "E-n22-k4";

string Opt(string name, string def)
{
    int i = Array.IndexOf(args, "--" + name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : def;
}
bool Flag(string name) => args.Contains("--" + name);
double[] Doubles(string s) => s.Split(',').Select(v => double.Parse(v, inv)).ToArray();

EvrpInstance inst = EvrpReader.Read(ResolveInstance(instanceArg));
string resultsDir = Path.Combine(FindProjectRoot(), "results");

double lambda = double.Parse(Opt("lambda", "1000"), inv);
double pStation = double.Parse(Opt("pstation", "0.5"), inv);
double alpha = double.Parse(Opt("alpha", "0.995"), inv);
double lmul = double.Parse(Opt("lmul", "10"), inv);
double epsRatio = double.Parse(Opt("epsratio", "1e-4"), inv);
string t0Arg = Opt("t0", "auto");

Console.WriteLine($"{inst.Name}: {inst.NumCustomers} müşteri, {inst.NumStations} istasyon, {inst.MinVehicles} araç, UB = {inst.UpperBound:F2}");

switch (command)
{
    case "test":
        EvaluationTests.RunAll(inst);
        break;

    case "run":
    {
        int seed = int.Parse(Opt("seed", "1"), inv);
        string opName = Opt("op", "inversion");
        var (problem, r) = RunOnce(opName, seed, lambda, pStation, lmul, Flag("verbose"));
        var v = Verify(problem, r);
        Summarize(problem, r, v);

        string baseName = Path.Combine(resultsDir, $"{inst.Name}_SA_tek_kosu_{opName}_seed{seed}");
        var info = new HtmlReport.ReportInfo(
            $"SA tek koşu raporu: {inst.Name}, {opName} operatörü, seed {seed}",
            "<p>Tek bir Simulated Annealing (SA) koşusunun ayrıntısı. Amaç, algoritmanın bir koşu boyunca nasıl davrandığını göstermek:</p><ul>" +
            "<li><b>En iyi çözüm:</b> SA'nın bulduğu rotalar ve istasyonlar; bağımsız kontrolcüden geçmiş toplam mesafe.</li>" +
            "<li><b>Kötü hamle kabul oranı:</b> her sıcaklıkta Metropolis kriteriyle kabul edilen kötüleştirici komşuların oranı; SA olduğunun kanıtı.</li>" +
            "<li><b>Maliyetin seyri:</b> mevcut çözümün yüksek sıcaklıkta dalgalanıp soğudukça en iyiye yaklaşması.</li></ul>",
            $"dotnet run -c Release -- run {inst.Name} --op {opName} --seed {seed}");
        HtmlReport.Write(baseName + ".html", info, inst, r, v, Settings(problem));
        WriteLogCsv(baseName + "_log.csv", r);
        Console.WriteLine($"Rapor: {baseName}.html");
        break;
    }

    case "experiment":
    {
        int runs = int.Parse(Opt("runs", "10"), inv);
        string[] ops = Opt("ops", "swap,insertion,inversion").Split(',');
        bool controls = !Flag("nocontrols");
        var results = new List<(EvrpProblem problem, SAResult r, HtmlReport.Verified v)>();
        var rows = new List<HtmlReport.RunRow>();
        Console.WriteLine($"{"yöntem",-30} {"seed",4} {"en iyi",9} {"gap %",7} {"uygun",5} {"süre",6}");
        void Row(string method, int seed, HtmlReport.Verified v, double secs)
        {
            rows.Add(new HtmlReport.RunRow(method, seed, v.Distance, v.Feasible, secs));
            Console.WriteLine($"{method,-30} {seed,4} {v.Distance,9:F2} {Gap(v.Distance),7} {(v.Feasible ? "evet" : "HAYIR"),5} {secs,6:F1}");
        }

        // 1) SA: her sıra operatörü için runs adet bağımsız koşu
        foreach (string opName in ops)
            for (int seed = 1; seed <= runs; seed++)
            {
                var (problem, r) = RunOnce(opName, seed, lambda, pStation, lmul, verbose: false);
                var v = Verify(problem, r);
                results.Add((problem, r, v));
                Row($"SA ({opName})", seed, v, r.Seconds);
            }

        // Raporda gösterilecek koşu: ortalaması en iyi olan operatörün en iyi (uygun) koşusu
        string bestOp = results.GroupBy(x => x.r.OperatorName).MinBy(g => g.Average(x => x.r.BestCost))!.Key;
        var best = results.Where(x => x.r.OperatorName == bestOp).MinBy(x => x.r.BestCost);

        // 2) Kontrol deneyi: hill climbing = AYNI SA kodu, T0 ≈ 0 → exp(−Δ/T) = 0, kötü hamle asla kabul edilmez
        if (controls)
            for (int seed = 1; seed <= runs; seed++)
            {
                var problem = new EvrpProblem(inst, lambda);
                var move = new EvrpNeighborhood(problem, NeighborhoodOperators.ByName(bestOp), pStation);
                var bp = best.r.Parameters;
                var p = new SAParameters(1e-6, bp.Alpha, 1e-6 * epsRatio, bp.IterationsPerTemperature);
                SAResult h = SimulatedAnnealing.Run(problem, move, p, seed);
                Row($"Hill climbing ({bestOp}, T0≈0)", seed, Verify(problem, h), h.Seconds);
            }

        string tag = Opt("tag", "");
        string file = Path.Combine(resultsDir, $"{inst.Name}_SA_deney_raporu{(tag == "" ? "" : "_" + tag)}.html");
        var info = new HtmlReport.ReportInfo(
            $"SA deney raporu: {inst.Name} için operatör karşılaştırması ve hill climbing kontrolü",
            $"<p>Simulated Annealing (SA) kodunun hem <b>doğru çalıştığını</b> hem de <b>gerçekten SA olduğunu</b> göstermek için üretildi. İçerik:</p><ul>" +
            $"<li><b>Operatör karşılaştırması:</b> sıra hamlesi olarak {string.Join(", ", ops)} (istasyon kutusu hamlesiyle birlikte), her biri {runs} farklı seed ile; en iyi, ortalama, std, UB'ye göre gap ve uygun çözüm bulan koşu sayısı.</li>" +
            (controls
                ? "<li><b>Hill climbing kontrolü:</b> aynı SA kodu, aynı hamleler, aynı değerlendirme sayısı; tek fark T0 ≈ 0, yani Metropolis kötü hamleyi hiç kabul etmiyor. Aradaki fark, SA'nın kötü hamle kabul etmesinin katkısıdır.</li>"
                : "") +
            $"<li><b>Grafikler ve rota:</b> ortalaması en iyi olan operatörün ({bestOp}) en iyi koşusu.</li></ul>",
            $"dotnet run -c Release -- experiment {inst.Name} --runs {runs}" + (Opt("ops", "") == "" ? "" : $" --ops {Opt("ops", "")}"));
        HtmlReport.Write(file, info, inst, best.r, best.v, Settings(best.problem), rows);
        Console.WriteLine($"En iyi: {best.v.Distance:F2} ({best.r.OperatorName}, seed {best.r.Seed}). Rapor: {file}");
        break;
    }

    case "tune":
    {
        // Parametre ayarı: her kombinasyon için runs koşu → uygun çözüm bulan koşu sayısı, en iyi ve ortalama mesafe
        int runs = int.Parse(Opt("runs", "5"), inv);
        string opName = Opt("op", "inversion");
        var lambdas = Doubles(Opt("lambdas", lambda.ToString(inv)));
        var lmuls = Doubles(Opt("lmuls", lmul.ToString(inv)));
        var pstations = Doubles(Opt("pstations", pStation.ToString(inv)));
        Console.WriteLine($"{"λ",7} {"lmul",5} {"p_ist",6} {"uygun",6} {"en iyi",9} {"ortalama",9} {"gap ort.%",9} {"değerl.",10} {"sn/koşu",7}");
        foreach (double lam in lambdas)
            foreach (double lm in lmuls)
                foreach (double ps in pstations)
                {
                    var vs = new List<(HtmlReport.Verified v, SAResult r)>();
                    for (int seed = 1; seed <= runs; seed++)
                    {
                        var (problem, r) = RunOnce(opName, seed, lam, ps, lm, verbose: false);
                        vs.Add((Verify(problem, r), r));
                    }
                    var feas = vs.Where(x => x.v.Feasible).Select(x => x.v.Distance).ToList();
                    string bestS = feas.Count > 0 ? feas.Min().ToString("F2", inv) : "—";
                    string meanS = feas.Count > 0 ? feas.Average().ToString("F2", inv) : "—";
                    string gapS = feas.Count > 0 ? Gap(feas.Average()) : "—";
                    Console.WriteLine($"{lam,7} {lm,5} {ps,6} {feas.Count + "/" + runs,6} {bestS,9} {meanS,9} {gapS,9} {vs[0].r.Evaluations,10:N0} {vs.Average(x => x.r.Seconds),7:F1}");
                }
        break;
    }

    case "ornek":
    {
        // Canlı gösterim: çözüm bilgisayarda TEK bir int[] dizisi. İki müşterinin yerini değiştir (swap hamlesi)
        // ve SA'nın yaptığı gibi yeni çözümü değerlendir. Varsayılan: E-n22-k4'ün en iyi çözümünde 13 ↔ 15.
        if (inst.Name != "E-n22-k4") { Console.WriteLine("ornek komutu E-n22-k4 için yazıldı."); break; }
        var problem = new EvrpProblem(inst, lambda);
        int[] s = EvaluationTests.Encode(problem,
            new[] { new[] { 13, 11, 4, 3, 6, 8 }, new[] { 17, 20, 18, 15, 12 }, new[] { 14, 21, 19, 16 }, new[] { 10, 1, 2, 5, 7, 9 } },
            new Dictionary<int, int> { [3] = 25, [15] = 27, [10] = 29 });   // SA'nın seed 1 koşusunda bulduğu çözüm
        int[] pair = Opt("swap", "13,15").Split(',').Select(int.Parse).ToArray();

        Console.WriteLine("\n=== 1) Çözüm bilgisayarda TEK bir int[] dizisi (uzunluk " + problem.Size + ") ===");
        PrintSolution(problem, s, null);
        double before = problem.Evaluate(s);
        PrintEvaluation(problem, s);

        // swap: iki müşterinin sıradaki konumlarını bul ve yer değiştir (SwapOperator'ın yaptığının aynısı)
        int pa = Array.IndexOf(s, Array.IndexOf(inst.Customers, pair[0]));
        int pb = Array.IndexOf(s, Array.IndexOf(inst.Customers, pair[1]));
        int[] t = (int[])s.Clone();
        (t[pa], t[pb]) = (t[pb], t[pa]);
        Console.WriteLine($"\n=== 2) Swap hamlesi: konum {pa} (müşteri {pair[0]}) ↔ konum {pb} (müşteri {pair[1]}) ===");
        Console.WriteLine("Dizide sadece bu iki eleman yer değiştirdi; ayırıcılar yerinde kaldığı için iki müşteri araç değiştirdi.");
        Console.WriteLine("İstasyon kutuları müşteriye bağlı olduğu için müşterilerle birlikte taşındı.");
        PrintSolution(problem, t, new HashSet<int> { pa, pb });
        double after = problem.Evaluate(t);
        PrintEvaluation(problem, t);

        double delta = after - before;
        Console.WriteLine($"\n=== 3) SA'nın kararı: Δ = {after:F2} − {before:F2} = {delta:F2} ===");
        if (delta < 0) Console.WriteLine("Δ < 0 → daha iyi → her zaman kabul.");
        else
            foreach (double temp in new[] { 1000.0, 100, 20, 5, 1 })
                Console.WriteLine($"  T = {temp,6}: kabul olasılığı exp(−Δ/T) = {Math.Exp(-delta / temp):P2}");
        break;
    }

    default:
        Console.WriteLine($"Bilinmeyen komut: {command} (run | experiment | tune | test | ornek)");
        break;
}

// ---------------------------------------------------------------------------------------------

(EvrpProblem, SAResult) RunOnce(string opName, int seed, double lam, double ps, double lm, bool verbose)
{
    var problem = new EvrpProblem(inst, lam);
    var move = new EvrpNeighborhood(problem, NeighborhoodOperators.ByName(opName), ps);
    double t0 = t0Arg == "auto"
        ? SimulatedAnnealing.EstimateInitialTemperature(problem, move, seed)
        : double.Parse(t0Arg, inv);
    var p = new SAParameters(
        InitialTemperature: t0,
        Alpha: alpha,
        Epsilon: t0 * epsRatio,
        IterationsPerTemperature: (int)Math.Round(lm * problem.Size));
    return (problem, SimulatedAnnealing.Run(problem, move, p, seed, verbose));
}

// En iyi çözümü BAĞIMSIZ kontrolcüyle doğrula: mesafeler eşleşmeli, uygunluk kararları aynı olmalı.
HtmlReport.Verified Verify(EvrpProblem problem, SAResult r)
{
    var m = problem.Measure(r.BestSolution);
    var rep = FeasibilityChecker.Check(inst, problem.ToFlatTour(r.BestSolution));
    if (Math.Abs(rep.Distance - m.Distance) > 1e-6 || rep.IsFeasible != m.IsFeasible)
        throw new InvalidOperationException("Değerlendirme ile kontrolcü uyuşmuyor: " + string.Join("; ", rep.Errors));
    return new HtmlReport.Verified(problem.ToRoutes(r.BestSolution), m.Distance, m.IsFeasible, m.BatteryDeficit, m.CapacityExcess);
}

string Settings(EvrpProblem problem) =>
    $"λ = {problem.Lambda.ToString(inv)}, istasyon hamlesi olasılığı = {pStation.ToString(inv)}, araç sayısı = {problem.NumVehicles}, çözüm uzunluğu = {problem.Size}";

void Summarize(EvrpProblem problem, SAResult r, HtmlReport.Verified v)
{
    var p = r.Parameters;
    Console.WriteLine($"Operatör {r.OperatorName} + istasyon, seed {r.Seed}, {Settings(problem)}");
    Console.WriteLine($"T0 = {p.InitialTemperature:F2}, α = {p.Alpha}, ε = {p.Epsilon:F4}, L = {p.IterationsPerTemperature}, sıcaklık seviyesi = {r.Log.Count}");
    Console.WriteLine($"Başlangıç f: {r.InitialCost:F2} → En iyi mesafe: {v.Distance:F2} (gap {Gap(v.Distance)} %), uygun = {v.Feasible}");
    Console.WriteLine($"Değerlendirme: {r.Evaluations:N0} (yarışma bütçesi 25000·n = {25000L * inst.NumNodes:N0}), süre {r.Seconds:F1} sn");
    Console.WriteLine("Kötü hamle kabul oranı (seçilmiş sıcaklıklar):");
    int every = Math.Max(1, r.Log.Count / 10);
    foreach (var rec in r.Log.Where((_, i) => i % every == 0 || i == r.Log.Count - 1))
        Console.WriteLine($"  T = {rec.Temperature,10:F4}   kabul = {100 * rec.WorseAcceptanceRate,6:F2} %   mevcut = {rec.CurrentCost,9:F2}   en iyi = {rec.BestCost,9:F2}");
    foreach (var route in v.Routes)
        Console.WriteLine("  " + string.Join(" → ", route.Select(i => inst.IsCustomer(i) || i == inst.Depot ? i.ToString() : "S" + i)));
}

// Çözüm dizisini üç satır olarak yazar: konum, bilgisayardaki ham değer ve anlamı.
void PrintSolution(EvrpProblem problem, int[] s, HashSet<int>? marked)
{
    int n = inst.NumCustomers, seqLen = problem.SeqLength;
    string Meaning(int k) => k < seqLen
        ? (s[k] >= n ? "|" : inst.Customers[s[k]].ToString())
        : (s[k] == 0 ? "-" : "S" + inst.Stations[s[k] - 1]);
    void Rows(int from, int to, string title)
    {
        Console.WriteLine(title);
        Console.WriteLine("  konum : " + string.Join(" ", Enumerable.Range(from, to - from).Select(k => $"{k,3}")));
        Console.WriteLine("  değer : " + string.Join(" ", Enumerable.Range(from, to - from).Select(k => $"{s[k],3}")));
        Console.WriteLine("  anlamı: " + string.Join(" ", Enumerable.Range(from, to - from).Select(k => $"{Meaning(k),3}")));
        if (marked != null)
            Console.WriteLine("          " + string.Join(" ", Enumerable.Range(from, to - from).Select(k => marked.Contains(k) ? "^^^" : "   ")));
    }
    Rows(0, seqLen, $"SIRA (konum 0–{seqLen - 1}): değer 0–{n - 1} = müşteri (değer+1), değer {n}–{seqLen - 1} = araç ayırıcısı |");
    Rows(seqLen, problem.Size, $"İSTASYON KUTULARI (konum {seqLen}–{problem.Size - 1}): konum {seqLen}+c = müşteri c+1'in kutusu; 0 = yok, 1–{inst.NumStations} = S{inst.Stations[0]}–S{inst.Stations[^1]}");
    Console.WriteLine("Bu dizinin okunuşu (rotalar):");
    int i = 1;
    foreach (var route in problem.ToRoutes(s))
        Console.WriteLine($"  Araç {i++}: " + string.Join(" → ", route.Select(v => inst.IsCustomer(v) || v == inst.Depot ? v.ToString() : "S" + v))
                          + $"   (yük {route.Sum(v => inst.Demand[v])}/{inst.Capacity})");
}

void PrintEvaluation(EvrpProblem problem, int[] s)
{
    var m = problem.Measure(s);
    Console.WriteLine($"Evaluate: mesafe {m.Distance:F2}, batarya açığı {m.BatteryDeficit:F2}, kapasite aşımı {m.CapacityExcess}");
    Console.WriteLine($"  f = {m.Distance:F2} + {problem.Lambda} · ({m.BatteryDeficit:F2}/{inst.EnergyCapacity} + {m.CapacityExcess}/{inst.Capacity}) = {problem.Evaluate(s):F2}   ({(m.IsFeasible ? "uygun" : "UYGUNSUZ")})");
}

string Gap(double cost) => inst.UpperBound > 0
    ? (100 * (cost - inst.UpperBound) / inst.UpperBound).ToString("F2", inv)
    : "—";

void WriteLogCsv(string path, SAResult r)
{
    using var w = new StreamWriter(path);
    w.WriteLine("step,temperature,improving,equal,worse,worse_accepted,worse_acceptance_rate,current_cost,best_cost");
    foreach (var x in r.Log)
        w.WriteLine(string.Join(",", x.Step, x.Temperature.ToString("G6", inv), x.Improving, x.Equal, x.Worse,
            x.WorseAccepted, x.WorseAcceptanceRate.ToString("F4", inv), x.CurrentCost.ToString("F4", inv), x.BestCost.ToString("F4", inv)));
}

static string ResolveInstance(string arg)
{
    if (File.Exists(arg)) return arg;
    string name = arg.EndsWith(".evrp") ? arg : arg + ".evrp";
    string path = Path.Combine(FindProjectRoot(), "evrp-benchmark-set", name);
    return File.Exists(path) ? path : throw new FileNotFoundException(name);
}

// evrp-benchmark-set klasörünü içeren üst klasör (E-VRP)
static string FindProjectRoot()
{
    foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "evrp-benchmark-set")))
                return dir.FullName;
    throw new DirectoryNotFoundException("evrp-benchmark-set bulunamadı");
}

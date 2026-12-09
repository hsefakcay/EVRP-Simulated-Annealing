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
//   dotnet run -c Release -- test       [örnek]
// Ortak SA ayarları: --alpha 0.995  --lmul 10 (L = lmul · müşteri sayısı)  --t0 <sayı>  --epsratio 1e-4
// Örnek: dosya adı (E-n22-k4) ya da .evrp yolu. Varsayılan: run E-n22-k4
// Çıktılar: E-VRP/results/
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

EvrpInstance inst = EvrpReader.Read(ResolveInstance(instanceArg));
string resultsDir = Path.Combine(FindProjectRoot(), "results");

double alpha = double.Parse(Opt("alpha", "0.995"), inv);
int lmul = int.Parse(Opt("lmul", "10"), inv);
double epsRatio = double.Parse(Opt("epsratio", "1e-4"), inv);
string t0Arg = Opt("t0", "auto");

Console.WriteLine($"{inst.Name}: {inst.NumCustomers} müşteri, {inst.NumStations} istasyon, UB = {inst.UpperBound:F2}");

switch (command)
{
    case "test":
        DecoderTests.RunAll(inst);
        break;

    case "run":
    {
        int seed = int.Parse(Opt("seed", "1"), inv);
        var problem = new EvrpProblem(inst);
        var op = NeighborhoodOperators.ByName(Opt("op", "inversion"));
        SAResult r = RunOnce(problem, op, seed, Flag("verbose"));
        DecodedSolution sol = Verify(problem, r);
        Summarize(r);

        string baseName = Path.Combine(resultsDir, $"{inst.Name}_SA_tek_kosu_{op.Name}_seed{seed}");
        var info = new HtmlReport.ReportInfo(
            $"SA tek koşu raporu: {inst.Name}, {op.Name} operatörü, seed {seed}",
            "<p>Tek bir Simulated Annealing (SA) koşusunun ayrıntısı. Amaç, algoritmanın bir koşu boyunca nasıl davrandığını göstermek:</p><ul>" +
            "<li><b>En iyi çözüm:</b> SA'nın bulduğu rotalar (decoder'ın eklediği istasyonlarla) ve bağımsız kontrolcüden geçmiş toplam mesafe.</li>" +
            "<li><b>Kötü hamle kabul oranı:</b> her sıcaklıkta Metropolis kriteriyle kabul edilen kötüleştirici komşuların oranı; SA olduğunun kanıtı.</li>" +
            "<li><b>Maliyetin seyri:</b> mevcut çözümün yüksek sıcaklıkta dalgalanıp soğudukça en iyiye yaklaşması.</li></ul>",
            $"dotnet run -c Release -- run {inst.Name} --op {op.Name} --seed {seed}");
        HtmlReport.Write(baseName + ".html", info, inst, r, sol,
                         deltas: EvrpSolver.Analysis.DeltaAnalysis.Analyze(problem, r.BestSolution, op));
        WriteLogCsv(baseName + "_log.csv", r);
        Console.WriteLine($"Rapor: {baseName}.html");
        break;
    }

    case "experiment":
    {
        int runs = int.Parse(Opt("runs", "10"), inv);
        string[] ops = Opt("ops", "swap,insertion,inversion").Split(',');
        bool controls = !Flag("nocontrols");
        var results = new List<SAResult>();
        var rows = new List<HtmlReport.RunRow>();
        Console.WriteLine($"{"yöntem",-28} {"seed",4} {"en iyi",9} {"gap %",7} {"süre",6}");
        void Row(string method, int seed, double cost, double secs)
        {
            rows.Add(new HtmlReport.RunRow(method, seed, cost, secs));
            Console.WriteLine($"{method,-28} {seed,4} {cost,9:F2} {Gap(cost),7} {secs,6:F1}");
        }

        // 1) SA: her operatör için runs adet bağımsız koşu
        foreach (string opName in ops)
            for (int seed = 1; seed <= runs; seed++)
            {
                var problem = new EvrpProblem(inst);
                SAResult r = RunOnce(problem, NeighborhoodOperators.ByName(opName), seed, verbose: false);
                Verify(problem, r);
                results.Add(r);
                Row($"SA ({opName})", seed, r.BestCost, r.Seconds);
            }

        // Raporda gösterilecek koşu: ortalaması en iyi olan operatörün en iyi koşusu
        string bestOp = results.GroupBy(r => r.OperatorName).MinBy(g => g.Average(r => r.BestCost))!.Key;
        SAResult best = results.Where(r => r.OperatorName == bestOp).MinBy(r => r.BestCost)!;

        // 2) Kontrol deneyleri: aynı bütçeyle SA'sız aramalar
        if (controls)
        {
            var bestOperator = NeighborhoodOperators.ByName(bestOp);
            for (int seed = 1; seed <= runs; seed++)
            {
                // Hill climbing = AYNI SA kodu, T0 ≈ 0: exp(−Δ/T) = 0 → kötü hamle asla kabul edilmez
                var problem = new EvrpProblem(inst);
                var p = new SAParameters(1e-6, best.Parameters.Alpha, 1e-6 * epsRatio, best.Parameters.IterationsPerTemperature);
                SAResult h = SimulatedAnnealing.Run(problem, bestOperator, p, seed);
                Verify(problem, h);
                Row($"Hill climbing ({bestOp}, T0≈0)", seed, h.BestCost, h.Seconds);
            }
            for (int seed = 1; seed <= runs; seed++)
            {
                var (cost, secs) = RandomSearch.Run(new EvrpProblem(inst), best.Evaluations, seed);
                Row("Rastgele arama", seed, cost, secs);
            }
        }

        var bestProblem = new EvrpProblem(inst);
        DecodedSolution bestSol = Verify(bestProblem, best);
        var deltas = EvrpSolver.Analysis.DeltaAnalysis.Analyze(bestProblem, best.BestSolution, NeighborhoodOperators.ByName(bestOp));

        string tag = Opt("tag", "");
        string file = Path.Combine(resultsDir, $"{inst.Name}_SA_deney_raporu{(tag == "" ? "" : "_" + tag)}.html");
        var info = new HtmlReport.ReportInfo(
            $"SA deney raporu: {inst.Name} için operatör karşılaştırması ve kontrol deneyleri",
            $"<p>Simulated Annealing (SA) kodunun hem <b>doğru çalıştığını</b> hem de <b>gerçekten SA olduğunu</b> göstermek için üretildi. İçerik:</p><ul>" +
            $"<li><b>Operatör karşılaştırması:</b> {string.Join(", ", ops)} komşuluk operatörlerinin her biri {runs} farklı seed ile; en iyi, ortalama, std ve UB'ye göre gap.</li>" +
            (controls
                ? "<li><b>Kontrol deneyleri:</b> aynı değerlendirme bütçesiyle (1) <i>hill climbing</i>: aynı SA kodu ama T0 ≈ 0, yani Metropolis kötü hamleyi hiç kabul etmiyor; " +
                  "(2) <i>rastgele arama</i>: komşuluk ve Metropolis olmadan sıfırdan rastgele çözümler. SA'nın üstünlüğü bu ikisinden ayrıldığı yerden gelir.</li>"
                : "") +
            $"<li><b>Grafikler ve rota:</b> ortalaması en iyi olan operatörün ({bestOp}) en iyi koşusu.</li>" +
            "<li><b>T'nin anlamı:</b> sıcaklığın bu problemde hangi büyüklükte kötüleşmelere karşılık geldiği, veriyle.</li></ul>",
            $"dotnet run -c Release -- experiment {inst.Name} --runs {runs}" + (Opt("ops", "") == "" ? "" : $" --ops {Opt("ops", "")}"));
        HtmlReport.Write(file, info, inst, best, bestSol, rows, deltas);
        Console.WriteLine($"En iyi: {best.BestCost:F2} ({best.OperatorName}, seed {best.Seed}). Rapor: {file}");
        break;
    }

    default:
        Console.WriteLine($"Bilinmeyen komut: {command} (run | experiment | test)");
        break;
}

// ---------------------------------------------------------------------------------------------

SAResult RunOnce(EvrpProblem problem, INeighborhoodOperator op, int seed, bool verbose)
{
    double t0 = t0Arg == "auto"
        ? SimulatedAnnealing.EstimateInitialTemperature(problem, op, seed)
        : double.Parse(t0Arg, inv);
    var p = new SAParameters(
        InitialTemperature: t0,
        Alpha: alpha,
        Epsilon: t0 * epsRatio,
        IterationsPerTemperature: lmul * problem.Size);
    return SimulatedAnnealing.Run(problem, op, p, seed, verbose);
}

// En iyi çözümü decoder'dan geçirip BAĞIMSIZ kontrolcüyle doğrula.
DecodedSolution Verify(EvrpProblem problem, SAResult r)
{
    DecodedSolution sol = problem.DecodeFull(r.BestSolution);
    var rep = FeasibilityChecker.Check(inst, sol.ToFlatTour());
    if (!rep.IsFeasible || Math.Abs(rep.Distance - r.BestCost) > 1e-6)
        throw new InvalidOperationException("Doğrulama başarısız: " + string.Join("; ", rep.Errors));
    return sol;
}

void Summarize(SAResult r)
{
    var p = r.Parameters;
    Console.WriteLine($"Operatör {r.OperatorName}, seed {r.Seed}");
    Console.WriteLine($"T0 = {p.InitialTemperature:F2}, α = {p.Alpha}, ε = {p.Epsilon:F4}, L = {p.IterationsPerTemperature}, sıcaklık seviyesi = {r.Log.Count}");
    Console.WriteLine($"Başlangıç: {r.InitialCost:F2} → En iyi: {r.BestCost:F2} (gap {Gap(r.BestCost)} %)");
    Console.WriteLine($"Değerlendirme: {r.Evaluations:N0} (yarışma bütçesi 25000·n = {25000L * inst.NumNodes:N0}), süre {r.Seconds:F1} sn");
    Console.WriteLine("Kötü hamle kabul oranı (seçilmiş sıcaklıklar):");
    int every = Math.Max(1, r.Log.Count / 10);
    foreach (var rec in r.Log.Where((_, i) => i % every == 0 || i == r.Log.Count - 1))
        Console.WriteLine($"  T = {rec.Temperature,10:F4}   kabul = {100 * rec.WorseAcceptanceRate,6:F2} %   mevcut = {rec.CurrentCost,8:F2}   en iyi = {rec.BestCost,8:F2}");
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

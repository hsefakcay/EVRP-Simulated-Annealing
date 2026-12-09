using System.Globalization;
using System.Text;
using EvrpSolver.Metaheuristics;
using EvrpSolver.Problem;

namespace EvrpSolver.Visualization;

/// <summary>
/// Tek dosyalık HTML rapor: SVG rota çizimi, kabul oranı grafiği, maliyet grafiği, sonuç tablosu.
/// Dış kütüphane yok; tarayıcıda doğrudan açılır.
/// </summary>
public static class HtmlReport
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string F(double v, int d = 2) => v.ToString("F" + d, Inv);

    private static readonly string[] RouteColors =
    {
        "#2563eb", "#dc2626", "#059669", "#d97706", "#7c3aed",
        "#db2777", "#0891b2", "#65a30d", "#ea580c", "#4f46e5",
    };

    /// <summary>Raporun başlığı, neden üretildiği (HTML) ve onu üreten komut.</summary>
    public sealed record ReportInfo(string Title, string PurposeHtml, string Command);

    /// <summary>Deney tablosunun bir satırı (SA koşusu ya da kontrol deneyi).</summary>
    public sealed record RunRow(string Method, int Seed, double Cost, double Seconds);

    public static void Write(string path, ReportInfo info, EvrpInstance inst, SAResult best, DecodedSolution solution,
                             IReadOnlyList<RunRow>? rows = null, Analysis.DeltaAnalysis.Result? deltas = null)
    {
        var sb = new StringBuilder();
        double ub = inst.UpperBound;
        string gap = ub > 0 ? F(100 * (best.BestCost - ub) / ub) + " %" : "—";
        var p = best.Parameters;

        sb.Append($$"""
<!DOCTYPE html>
<html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{{info.Title}}</title>
<style>
 :root { --bg:#fafaf9; --card:#fff; --ink:#1c1917; --muted:#78716c; --line:#e7e5e4; --grid:#f0efed; --accent:#2563eb; }
 @media (prefers-color-scheme: dark) { :root { --bg:#1c1917; --card:#262321; --ink:#f5f5f4; --muted:#a8a29e; --line:#3f3a36; --grid:#302c29; --accent:#60a5fa; } }
 body { background:var(--bg); color:var(--ink); font:15px/1.5 system-ui,-apple-system,sans-serif; margin:0; padding:24px 16px; }
 main { max-width:1000px; margin:0 auto; }
 h1 { font-size:24px; margin:0 0 4px; } h2 { font-size:17px; margin:0 0 12px; }
 .sub { color:var(--muted); margin-bottom:20px; }
 .card { background:var(--card); border:1px solid var(--line); border-radius:10px; padding:16px; margin-bottom:16px; overflow-x:auto; }
 .kpis { display:grid; grid-template-columns:repeat(auto-fit,minmax(140px,1fr)); gap:12px; }
 .kpi b { display:block; font-size:22px; font-variant-numeric:tabular-nums; } .kpi span { color:var(--muted); font-size:13px; }
 table { border-collapse:collapse; width:100%; font-variant-numeric:tabular-nums; font-size:14px; }
 th, td { text-align:right; padding:6px 10px; border-bottom:1px solid var(--line); white-space:nowrap; }
 th:first-child, td:first-child, td.l { text-align:left; } td.l { white-space:normal; }
 svg text { fill:var(--ink); font-family:system-ui,sans-serif; }
 .note { color:var(--muted); font-size:13px; margin-top:8px; }
 .purpose { border-left:4px solid var(--accent); } .purpose p { margin:0 0 8px; } .purpose ul { margin:0 0 8px; padding-left:20px; }
 code { font-family:ui-monospace,Menlo,monospace; font-size:12.5px; background:var(--grid); padding:1px 5px; border-radius:4px; word-break:break-all; }
 h3 { font-size:15px; margin:16px 0 8px; }
 .legend span { display:inline-flex; align-items:center; gap:6px; margin-right:16px; font-size:13px; color:var(--muted); }
</style></head><body><main>
<h1>{{info.Title}}</h1>
<div class="sub">E-CVRP örneği {{inst.Name}} · {{inst.NumCustomers}} müşteri · {{inst.NumStations}} istasyon · C={{inst.Capacity}} · Q={{F(inst.EnergyCapacity, 0)}} · h={{F(inst.EnergyConsumption)}} · üretildi {{DateTime.Now:yyyy-MM-dd HH:mm}}</div>

<div class="card purpose">
<h2>Bu rapor neden üretildi?</h2>
{{info.PurposeHtml}}
<div class="note">Üreten komut (EvrpSolver klasöründe): <code>{{info.Command}}</code></div>
</div>

<div class="card kpis">
 <div class="kpi"><b>{{F(best.BestCost)}}</b><span>en iyi mesafe</span></div>
 <div class="kpi"><b>{{(ub > 0 ? F(ub) : "—")}}</b><span>bilinen üst sınır (UB)</span></div>
 <div class="kpi"><b>{{gap}}</b><span>UB'ye göre fark</span></div>
 <div class="kpi"><b>{{solution.Routes.Count}}</b><span>araç (rota)</span></div>
 <div class="kpi"><b>{{F(best.InitialCost)}}</b><span>başlangıç (rastgele) çözüm</span></div>
 <div class="kpi"><b>{{best.Evaluations:N0}}</b><span>değerlendirme · {{F(best.Seconds, 1)}} sn</span></div>
</div>

<div class="card">
<h2>SA parametreleri (grafiklerdeki koşu: {{best.OperatorName}}, seed {{best.Seed}})</h2>
<table>
<tr><th>Operatör</th><th>Seed</th><th>T0</th><th>α</th><th>ε</th><th>L (iter./sıcaklık)</th><th>Sıcaklık seviyesi</th></tr>
<tr><td>{{best.OperatorName}}</td><td>{{best.Seed}}</td><td>{{F(p.InitialTemperature)}}</td><td>{{F(p.Alpha, 4)}}</td><td>{{F(p.Epsilon, 4)}}</td><td>{{p.IterationsPerTemperature}}</td><td>{{best.Log.Count}}</td></tr>
</table>
<div class="note">T0 = −Δ̄ / ln(0.8): rastgele hamlelerin ortalama kötüleşmesinden ölçüldü. Soğutma geometrik (T ← α·T), T &lt; ε olunca durur.</div>
</div>

""");

        // ---------- Rota çizimi ----------
        sb.Append("<div class=\"card\"><h2>En iyi çözüm</h2>");
        sb.Append(RouteSvg(inst, solution));
        sb.Append("""
<div class="legend"><span><svg width="14" height="14"><rect x="1" y="1" width="12" height="12" fill="currentColor"/></svg>depo</span>
<span><svg width="14" height="14"><circle cx="7" cy="7" r="5" fill="none" stroke="currentColor" stroke-width="1.5"/></svg>müşteri</span>
<span><svg width="14" height="14"><polygon points="7,1 13,13 1,13" fill="#16a34a"/></svg>ziyaret edilen istasyon</span>
<span><svg width="14" height="14"><polygon points="7,1 13,13 1,13" fill="none" stroke="#16a34a"/></svg>kullanılmayan istasyon</span></div>
""");
        sb.Append(RouteTable(inst, solution));
        sb.Append("</div>");

        // ---------- Kabul oranı grafiği ----------
        var log = best.Log;
        sb.Append("<div class=\"card\"><h2>SA kanıtı: kötü hamle kabul oranı sıcaklıkla birlikte düşüyor</h2>");
        sb.Append(LineChart(
            new[] { ("kötü hamle kabul oranı (%)", "var(--accent)", log.Select(r => (r.Temperature, 100 * r.WorseAcceptanceRate)).ToList()) },
            xLabel: "sıcaklık T (log ölçek, soldan sağa soğuyor)", yLabel: "%", yMin: 0, yMax: 100, logX: true));
        sb.Append("<div class=\"note\">Her sıcaklıkta Δ &gt; 0 olan komşulardan Metropolis kriteriyle (r &lt; exp(−Δ/T)) kabul edilenlerin oranı. " +
                  "Yüksek sıcaklıkta yüksek, soğudukça sıfıra iner: algoritma rastgele aramadan başlayıp yerel aramaya dönüşür.</div></div>");

        // ---------- Maliyet grafiği ----------
        sb.Append("<div class=\"card\"><h2>Maliyetin seyri</h2>");
        var series = new List<(string, string, List<(double, double)>)>
        {
            ("mevcut çözüm", "#94a3b8", log.Select(r => (r.Temperature, r.CurrentCost)).ToList()),
            ("en iyi çözüm", "var(--accent)", log.Select(r => (r.Temperature, r.BestCost)).ToList()),
        };
        if (ub > 0) series.Add(("UB", "#16a34a", log.Select(r => (r.Temperature, ub)).ToList()));
        double yMin = Math.Min(log.Min(r => r.BestCost), ub > 0 ? ub : double.MaxValue);
        double yMax = log.Max(r => r.CurrentCost);
        sb.Append(LineChart(series, "sıcaklık T (log ölçek)", "mesafe", yMin * 0.98, yMax * 1.02, logX: true));
        sb.Append("<div class=\"note\">Mevcut çözüm yüksek sıcaklıkta kötüleşebiliyor (kötü hamleler kabul ediliyor); en iyi çözüm ayrı tutulduğu için hiç kötüleşmez.</div></div>");

        // ---------- T'nin anlamı ----------
        if (deltas != null)
            sb.Append(TemperatureMeaning(deltas, p.InitialTemperature, best.BestCost));

        // ---------- Deney tablosu ----------
        if (rows is { Count: > 1 })
            sb.Append(ExperimentTable(inst, rows));

        sb.Append("</main></body></html>");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, sb.ToString());
    }

    // ------------------------------------------------------------------------------------------
    private static string RouteSvg(EvrpInstance inst, DecodedSolution sol)
    {
        const double W = 640, H = 560, pad = 30;
        double minX = inst.X.Min(), maxX = inst.X.Max(), minY = inst.Y.Min(), maxY = inst.Y.Max();
        double scale = Math.Min((W - 2 * pad) / Math.Max(1, maxX - minX), (H - 2 * pad) / Math.Max(1, maxY - minY));
        double PX(int i) => pad + (inst.X[i] - minX) * scale;
        double PY(int i) => H - pad - (inst.Y[i] - minY) * scale; // y ekseni yukarı

        double w = (maxX - minX) * scale + 2 * pad, h = (maxY - minY) * scale + 2 * pad;
        var sb = new StringBuilder();
        sb.Append($"<svg viewBox=\"0 {F(H - h)} {F(w)} {F(h)}\" style=\"width:100%;max-width:{F(w, 0)}px;height:auto\" role=\"img\">");

        var usedStations = new HashSet<int>();
        for (int r = 0; r < sol.Routes.Count; r++)
        {
            int[] route = sol.Routes[r];
            string color = RouteColors[r % RouteColors.Length];
            string pts = string.Join(" ", route.Select(i => $"{F(PX(i))},{F(PY(i))}"));
            sb.Append($"<polyline points=\"{pts}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"2.2\" stroke-linejoin=\"round\" opacity=\"0.85\"/>");
            foreach (int i in route) if (inst.IsChargingPoint(i) && i != inst.Depot) usedStations.Add(i);
        }

        foreach (int s in inst.Stations)
        {
            double x = PX(s), y = PY(s);
            bool used = usedStations.Contains(s);
            sb.Append($"<polygon points=\"{F(x)},{F(y - 8)} {F(x + 7)},{F(y + 5)} {F(x - 7)},{F(y + 5)}\" " +
                      $"fill=\"{(used ? "#16a34a" : "none")}\" stroke=\"#16a34a\" stroke-width=\"1.5\"><title>istasyon {s}</title></polygon>");
            sb.Append($"<text x=\"{F(x + 9)}\" y=\"{F(y + 4)}\" font-size=\"10\" opacity=\"0.6\">S{s}</text>");
        }
        foreach (int c in inst.Customers)
        {
            double x = PX(c), y = PY(c);
            sb.Append($"<circle cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"{(inst.NumCustomers > 120 ? 2.5 : 5)}\" fill=\"var(--card)\" stroke=\"var(--ink)\" stroke-width=\"1.5\">" +
                      $"<title>müşteri {c}, talep {inst.Demand[c]}</title></circle>");
            if (inst.NumCustomers <= 120)
                sb.Append($"<text x=\"{F(x + 7)}\" y=\"{F(y - 6)}\" font-size=\"11\">{c}</text>");
        }
        double dx = PX(inst.Depot), dy = PY(inst.Depot);
        sb.Append($"<rect x=\"{F(dx - 7)}\" y=\"{F(dy - 7)}\" width=\"14\" height=\"14\" fill=\"var(--ink)\"><title>depo</title></rect>");
        sb.Append("</svg>");
        return sb.ToString();
    }

    private static string RouteTable(EvrpInstance inst, DecodedSolution sol)
    {
        var sb = new StringBuilder("<table style=\"margin-top:12px\"><tr><th>Rota</th><th>Sıra (S = istasyon)</th><th>Yük</th><th>Mesafe</th></tr>");
        for (int r = 0; r < sol.Routes.Count; r++)
        {
            int[] route = sol.Routes[r];
            string seq = string.Join(" → ", route.Select(i => i == inst.Depot ? "0" : inst.IsChargingPoint(i) ? $"<b>S{i}</b>" : i.ToString()));
            int load = route.Sum(i => inst.Demand[i]);
            sb.Append($"<tr><td><span style=\"color:{RouteColors[r % RouteColors.Length]}\">■</span> {r + 1}</td>" +
                      $"<td class=\"l\">{seq}</td><td>{load} / {inst.Capacity}</td><td>{F(inst.TourDistance(route))}</td></tr>");
        }
        sb.Append($"<tr><th colspan=\"3\">Toplam</th><th>{F(sol.Cost)}</th></tr></table>");
        return sb.ToString();
    }

    private static string TemperatureMeaning(Analysis.DeltaAnalysis.Result d, double t0, double bestCost)
    {
        double[] temps = { t0, t0 / 6, t0 / 30, t0 / 150 };
        int worseTotal = d.Buckets.Sum(b => b.Count);
        string Pct(double v) => F(100 * v, 1) + " %";

        var sb = new StringBuilder("<div class=\"card\"><h2>T bu problemde neyi ifade ediyor?</h2>");
        sb.Append($$"""
<p>SA'nın kabul kuralı <b>exp(−Δ/T)</b>. Δ iki çözümün <b>toplam rota mesafesi</b> farkı olduğu için T de <b>mesafe birimindedir</b>.
T, SA'nın o anda <b>göze aldığı kötüleşme miktarıdır</b>: Δ = T kadar uzayan bir rota %37, Δ = 3T kadar uzayan %5 olasılıkla kabul edilir.
Hocanın TSP örneğindeki T0 = 5000, berlin52'nin ~7500'lük tur uzunluğuna göre seçilmişti; burada toplam mesafe ~{{F(bestCost, 0)}} olduğu için T0 ≈ {{F(t0, 0)}} ölçüldü.</p>
<p>Aşağıdaki tablo en iyi çözümün {{d.Samples:N0}} rastgele <b>{{d.OperatorName}}</b> komşusundan kötüleştirenleri ({{worseTotal:N0}} tane) Δ büyüklüğüne göre grupluyor.
Her grupta hamlenin <b>müşterilerin araçlara dağılımını</b> ve <b>istasyon ziyaretlerini</b> ne sıklıkla değiştirdiği ve farklı sıcaklıklarda kabul olasılığı var.</p>
<table><tr><th>Δ (mesafe)</th><th>Pay</th><th>Ort. Δ</th><th>Araç ataması değişen</th><th>İstasyon sayısı değişen</th>
""");
        foreach (double t in temps) sb.Append($"<th>P(kabul)<br>T={F(t, 1)}</th>");
        sb.Append("</tr>");
        foreach (var b in d.Buckets)
        {
            if (b.Count == 0) continue;
            sb.Append($"<tr><td>{b.Label}</td><td>{Pct((double)b.Count / worseTotal)}</td><td>{F(b.MeanDelta, 1)}</td>" +
                      $"<td>{Pct((double)b.AssignmentChanged / b.Count)}</td><td>{Pct((double)b.StationsChanged / b.Count)}</td>");
            foreach (double t in temps) sb.Append($"<td>{Pct(Math.Exp(-b.MeanDelta / t))}</td>");
            sb.Append("</tr>");
        }
        sb.Append("</table>");
        sb.Append("""
<div class="note">P(kabul) = exp(−ort.Δ / T). "Araç ataması değişen": hamleden sonra en az bir müşteri başka bir araca geçmiş.
Okuma: büyük Δ'lı hamleler çoğunlukla müşterileri araçlar arasında taşıyıp rota yapısını bozar; bunları ancak yüksek T kabul eder.
Küçük Δ (&lt; 5) hamlelerin hiçbiri müşteriyi başka araca taşımaz, sadece aynı araç içindeki sırayı ve istasyon seçimini değiştirir. Yani soğudukça SA önce müşterilerin araçlara dağılımını sabitler, en sonda her aracın içindeki sırayı ve şarj noktalarını ince ayarlar.</div></div>
""");
        return sb.ToString();
    }

    private static string ExperimentTable(EvrpInstance inst, IReadOnlyList<RunRow> runs)
    {
        double ub = inst.UpperBound;
        string Gap(double v) => ub > 0 ? F(100 * (v - ub) / ub) : "—";
        var sb = new StringBuilder("<div class=\"card\"><h2>Deney sonuçları: SA operatörleri ve kontrol deneyleri</h2><table>" +
            "<tr><th>Yöntem</th><th>Koşu</th><th>En iyi</th><th>Ortalama</th><th>Std</th><th>En kötü</th>" +
            "<th>Gap en iyi %</th><th>Gap ort. %</th><th>UB'ye ulaşan</th><th>Süre/koşu (sn)</th></tr>");
        foreach (var g in runs.GroupBy(r => r.Method))
        {
            double[] c = g.Select(r => r.Cost).ToArray();
            double mean = c.Average();
            double std = Math.Sqrt(c.Sum(v => (v - mean) * (v - mean)) / Math.Max(1, c.Length - 1));
            int hit = ub > 0 ? c.Count(v => v <= ub + 1e-3) : 0;
            sb.Append($"<tr><td>{g.Key}</td><td>{c.Length}</td><td>{F(c.Min())}</td><td>{F(mean)}</td><td>{F(std)}</td><td>{F(c.Max())}</td>" +
                      $"<td>{Gap(c.Min())}</td><td>{Gap(mean)}</td><td>{(ub > 0 ? $"{hit}/{c.Length}" : "—")}</td><td>{F(g.Average(r => r.Seconds), 1)}</td></tr>");
        }
        sb.Append("</table><div class=\"note\">Her koşu farklı seed (1, 2, …) ile bağımsız; tüm yöntemler aynı değerlendirme sayısını kullanır. " +
                  "<b>Hill climbing</b>: aynı SA kodu, T0 ≈ 0 → kötü hamle hiç kabul edilmez. " +
                  "<b>Rastgele arama</b>: her adımda sıfırdan rastgele permütasyon, komşuluk ve Metropolis yok. " +
                  "Std: örneklem standart sapması.</div></div>");
        return sb.ToString();
    }

    // ------------------------------------------------------------------------------------------
    private static string LineChart(IEnumerable<(string name, string color, List<(double x, double y)> pts)> series,
                                    string xLabel, string yLabel, double yMin, double yMax, bool logX)
    {
        const double W = 900, H = 300, L = 56, R = 16, T = 12, B = 44;
        var all = series.ToList();
        double xs0 = all.SelectMany(s => s.pts).Min(p => p.x), xs1 = all.SelectMany(s => s.pts).Max(p => p.x);
        double Tx(double x) => logX ? Math.Log10(x) : x;
        double x0 = Tx(xs1), x1 = Tx(xs0); // ters: sıcak solda, soğuk sağda
        if (Math.Abs(x1 - x0) < 1e-12) x1 = x0 + 1;
        if (yMax - yMin < 1e-9) yMax = yMin + 1;
        double PX(double x) => L + (Tx(x) - x0) / (x1 - x0) * (W - L - R);
        double PY(double y) => T + (1 - (y - yMin) / (yMax - yMin)) * (H - T - B);

        var sb = new StringBuilder($"<svg viewBox=\"0 0 {W} {H}\" style=\"width:100%;height:auto\" role=\"img\">");
        // y ızgarası
        for (int k = 0; k <= 4; k++)
        {
            double y = yMin + k * (yMax - yMin) / 4;
            sb.Append($"<line x1=\"{L}\" x2=\"{W - R}\" y1=\"{F(PY(y))}\" y2=\"{F(PY(y))}\" stroke=\"var(--grid)\"/>");
            sb.Append($"<text x=\"{L - 6}\" y=\"{F(PY(y) + 4)}\" font-size=\"11\" text-anchor=\"end\">{F(y, yMax - yMin > 20 ? 0 : 1)}</text>");
        }
        // x işaretleri: 10'un kuvvetleri
        if (logX)
            for (int e = (int)Math.Floor(Math.Log10(xs0)); e <= (int)Math.Ceiling(Math.Log10(xs1)); e++)
            {
                double x = Math.Pow(10, e);
                if (x < xs0 || x > xs1) continue;
                sb.Append($"<line x1=\"{F(PX(x))}\" x2=\"{F(PX(x))}\" y1=\"{T}\" y2=\"{H - B}\" stroke=\"var(--grid)\"/>");
                sb.Append($"<text x=\"{F(PX(x))}\" y=\"{H - B + 16}\" font-size=\"11\" text-anchor=\"middle\">{x.ToString("G", Inv)}</text>");
            }
        sb.Append($"<line x1=\"{L}\" x2=\"{W - R}\" y1=\"{H - B}\" y2=\"{H - B}\" stroke=\"var(--muted)\"/>");
        sb.Append($"<text x=\"{(L + W - R) / 2}\" y=\"{H - 6}\" font-size=\"12\" text-anchor=\"middle\" opacity=\"0.7\">{xLabel}</text>");
        sb.Append($"<text x=\"14\" y=\"{(T + H - B) / 2}\" font-size=\"12\" text-anchor=\"middle\" opacity=\"0.7\" transform=\"rotate(-90 14 {(T + H - B) / 2})\">{yLabel}</text>");

        foreach (var (name, color, pts) in all)
        {
            string poly = string.Join(" ", pts.Select(p => $"{F(PX(p.x))},{F(PY(Math.Clamp(p.y, yMin, yMax)))}"));
            sb.Append($"<polyline points=\"{poly}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"1.6\"><title>{name}</title></polyline>");
        }
        sb.Append("</svg><div class=\"legend\">");
        foreach (var (name, color, _) in all)
            sb.Append($"<span><svg width=\"18\" height=\"4\"><rect width=\"18\" height=\"4\" fill=\"{color}\"/></svg>{name}</span>");
        sb.Append("</div>");
        return sb.ToString();
    }
}

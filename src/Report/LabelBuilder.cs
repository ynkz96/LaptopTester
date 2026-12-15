using System.Text.RegularExpressions;

namespace LaptopTester;

/// <summary>Code 128 (skup B) barkod kao SVG – bez vanjskih biblioteka.</summary>
static class Code128
{
    // širine bar/razmak/bar/razmak/bar/razmak za vrijednosti 0–105, 106 = STOP (7 elemenata)
    static readonly string[] W = (
        "212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 221312 231212 112232 122132 122231 113222 123122 123221 " +
        "223211 221132 221231 213212 223112 312131 311222 321122 321221 312212 322112 322211 212123 212321 232121 111323 131123 131321 " +
        "112313 132113 132311 211313 231113 231311 112133 112331 132131 113123 113321 133121 313121 211331 231131 213113 213311 213131 " +
        "311123 311321 331121 312113 312311 332111 314111 221411 431111 111224 111422 121124 121421 141122 141221 112214 112412 122114 " +
        "122411 142112 142211 241211 221114 413111 241112 134111 111242 121142 121241 114212 124112 124211 411212 421112 421211 212141 " +
        "214121 412121 111143 111341 131141 114113 114311 411113 411311 113141 114131 311141 411131 211412 211214 211232 2331112").Split(' ');

    public static List<int> Encode(string text)
    {
        var v = new List<int> { 104 };
        foreach (char c in text ?? "") v.Add(c >= 32 && c <= 126 ? c - 32 : '?' - 32);
        int sum = 104;
        for (int i = 1; i < v.Count; i++) sum += v[i] * i;
        v.Add(sum % 103);
        v.Add(106);
        return v;
    }

    /// <summary>Ukupan broj modula uključujući tihe zone (10 s obje strane).</summary>
    public static int Modules(string text) => Encode(text).Sum(x => W[x].Sum(c => c - '0')) + 20;

    public static string Svg(string text, double moduleMm, double heightMm)
    {
        var sb = new StringBuilder();
        int x = 10;
        foreach (var val in Encode(text))
        {
            bool bar = true;
            foreach (char d in W[val])
            {
                int n = d - '0';
                if (bar) sb.Append($"<rect x='{x}' y='0' width='{n}' height='1'/>");
                x += n; bar = !bar;
            }
        }
        int total = x + 10;
        string w = (total * moduleMm).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        string h = heightMm.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        return $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 {total} 1' width='{w}mm' height='{h}mm' preserveAspectRatio='none' shape-rendering='crispEdges'>{sb}</svg>";
    }
}

/// <summary>Naljepnica sa specifikacijom (za štampu) i tekst za oglas.</summary>
static class LabelBuilder
{
    static string E(string s) => System.Net.WebUtility.HtmlEncode(s ?? "");

    public static string CpuShort(string n)
    {
        n = Regex.Replace(n ?? "", @"\((R|TM|tm|r)\)|®|™", "");
        n = Regex.Replace(n, @"\s*@.*$", "");
        n = Regex.Replace(n, @"\b\d+(th|st|nd|rd) Gen\s+", "", RegexOptions.IgnoreCase);
        n = Regex.Replace(n, @"\s+(CPU|Processor|with Radeon.*|Mobile Processor)\b.*$", "", RegexOptions.IgnoreCase);
        return Regex.Replace(n, @"\s+", " ").Trim();
    }

    static string Cores(string c)
    {
        var m = Regex.Match(c ?? "", @"(\d+)\s*C\s*/\s*(\d+)\s*T", RegexOptions.IgnoreCase);
        return m.Success ? $"{m.Groups[1].Value} jezgri / {m.Groups[2].Value} niti" : c ?? "";
    }

    static string ResName(string screen)
    {
        var m = Regex.Match(screen ?? "", @"(\d{3,4})\s*[x×]\s*(\d{3,4})");
        if (!m.Success) return "";
        return (m.Groups[1].Value + "x" + m.Groups[2].Value) switch
        {
            "1366x768" => "HD", "1600x900" => "HD+", "1920x1080" => "Full HD", "1920x1200" => "WUXGA", "2160x1350" => "2K", "2240x1400" => "2.2K",
            "2560x1440" => "QHD", "2560x1600" => "WQXGA", "2880x1800" => "2.8K", "3840x2160" => "4K UHD", "3840x2400" => "4K+", _ => ""
        };
    }

    static string Screen(HwInfo h)
    {
        string s = h.Get("Screen"), r = ResName(s);
        return s + (r.Length > 0 ? " (" + r + ")" : "") + (h.Get("Touch") == "Da" ? ", touch" : "");
    }

    static string Windows(HwInfo h) => h.Get("WindowsShort") + (h.Get("Activation") == "Aktiviran" ? " – aktiviran" : "");

    public static string Html(HwInfo h)
    {
        var tests = App.Results.Tests;
        int pass = tests.Count(t => t.Status == TStatus.Pass), fail = tests.Count(t => t.Status == TStatus.Fail);
        string sn = h.Get("Serial"), code = h.Get("ProductCode"), grade = App.Meta.Grade.Trim(), no = App.Meta.InternalNo.Trim();
        int mods = Code128.Modules(sn.Length > 0 ? sn : "-");
        double mod = Math.Min(0.38, 86.0 / mods);
        string bar = sn.Length > 0 ? Code128.Svg(sn, mod, 11) : "";
        string gpu = h.Get("Gpu");
        bool dgpu = Regex.IsMatch(gpu, "NVIDIA|GeForce|Quadro|RTX|Radeon (Pro|RX)", RegexOptions.IgnoreCase);

        var rows = new List<(string, string)>
        {
            ("CPU", CpuShort(h.Get("Cpu")) + (h.Get("CpuCores").Length > 0 ? " · " + h.Get("CpuCores") : "")),
            ("RAM", h.Get("Ram")),
            ("Disk", h.Get("Storage")),
            ("Ekran", Screen(h)),
        };
        if (dgpu) rows.Add(("GPU", gpu.Split('+').Select(x => x.Trim()).FirstOrDefault(x => Regex.IsMatch(x, "NVIDIA|GeForce|Quadro|RTX|Radeon", RegexOptions.IgnoreCase)) ?? gpu));
        rows.Add(("Baterija", h.Get("BatteryHealth") + (h.Get("BatteryCycles").Length > 0 ? " · " + h.Get("BatteryCycles") + " ciklusa" : "")));
        rows.Add(("OS", Windows(h)));

        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang='bs'><head><meta charset='utf-8'><title>Naljepnica – " + E(h.DisplayName) + "</title><style>");
        sb.Append(@"@page{size:100mm 62mm;margin:0}
*{box-sizing:border-box}body{margin:0;font-family:'Segoe UI',Arial,sans-serif;background:#e9edf3;color:#111}
.bar{padding:10px;text-align:center;font-size:13px;color:#445}.bar button{font:inherit;padding:6px 16px;margin:0 4px;border:0;border-radius:6px;background:#2563eb;color:#fff;cursor:pointer}
.label{width:100mm;height:62mm;margin:10px auto;background:#fff;padding:3mm 3.5mm;display:flex;flex-direction:column;overflow:hidden;box-shadow:0 2px 10px rgba(0,0,0,.15)}
.top{display:flex;justify-content:space-between;align-items:flex-start;gap:2mm}
.name{font-weight:700;font-size:11.5pt;line-height:1.1}.code{font-size:7pt;color:#333;margin-top:.5mm}
.grade{border:.5mm solid #111;border-radius:1.5mm;font-weight:800;font-size:13pt;min-width:9mm;text-align:center;padding:0 1.5mm}
table{border-collapse:collapse;margin-top:1.2mm;font-size:7.3pt;line-height:1.22}td{padding:0;vertical-align:top}td.k{color:#555;width:13mm}
.bc{margin-top:auto;text-align:center}.bc svg{display:block;margin:0 auto}
.foot{display:flex;justify-content:space-between;font-size:6.5pt;color:#333;margin-top:.6mm}.sn{font-weight:700;font-size:8pt;letter-spacing:.3mm;color:#111}
@media print{body{background:#fff}.bar{display:none}.label{margin:0;box-shadow:none}}
</style></head><body>");
        sb.Append("<div class='bar'>Naljepnica 100 × 62 mm (npr. Brother/Zebra). Za drugu veličinu podesite papir u dijalogu za štampu. <button onclick='window.print()'>Štampaj</button></div>");
        sb.Append("<div class='label'><div class='top'><div><div class='name'>" + E(h.DisplayName) + "</div>");
        sb.Append("<div class='code'>" + E(string.Join(" · ", new[] { code, no.Length > 0 ? "br. " + no : "" }.Where(x => x.Length > 0))) + "</div></div>");
        if (grade.Length > 0) sb.Append("<div class='grade'>" + E(grade) + "</div>");
        sb.Append("</div><table>");
        foreach (var (k, v) in rows.Where(r => r.Item2.Trim().Length > 0)) sb.Append("<tr><td class='k'>" + E(k) + "</td><td>" + E(v) + "</td></tr>");
        sb.Append("</table><div class='bc'>" + bar + "</div><div class='foot'><span class='sn'>S/N " + E(sn) + "</span><span>");
        sb.Append(E((fail > 0 ? $"testovi: {fail} neispravno" : pass > 0 ? $"testirano {pass}/{tests.Count()} ✔" : "") + " · " + DateTime.Now.ToString("dd.MM.yyyy") +
                    (Settings.Technician.Length > 0 ? " · " + Settings.Technician : "")));
        sb.Append("</span></div></div></body></html>");
        return sb.ToString();
    }

    public static void OpenLabel()
    {
        var h = App.Hw;
        if (h == null) { App.Main?.Toast("Konfiguracija još nije iščitana."); return; }
        Directory.CreateDirectory(AppPaths.ReportsDir);
        string p = Path.Combine(AppPaths.ReportsDir, "Naljepnica_" + AppPaths.Safe(h.DisplayName.Replace(' ', '_'), 40) + "_" + AppPaths.Safe(h.Get("Serial"), 20) + ".html");
        File.WriteAllText(p, Html(h), new UTF8Encoding(true));
        App.Launch(p);
    }

    // ---------------------------------------------------------------- OGLAS
    public static string AdText(HwInfo h)
    {
        var sb = new StringBuilder();
        sb.AppendLine(h.DisplayName);
        sb.AppendLine();
        void L(string k, string v) { if (!string.IsNullOrWhiteSpace(v)) sb.AppendLine("• " + k + ": " + v.Trim()); }
        string cores = Cores(h.Get("CpuCores"));
        L("Procesor", CpuShort(h.Get("Cpu")) + (cores.Length > 0 ? " (" + cores + ")" : ""));
        L("RAM", h.Get("Ram"));
        string sh = h.Get("StorageHealth");
        L("Disk", h.Get("Storage") + (sh.Length > 0 ? " – zdravlje " + Regex.Replace(sh, @"^.*?\((\d+ ?%)\).*$", "$1") : ""));
        L("Ekran", Screen(h));
        L("Grafika", h.Get("Gpu"));
        string bh = h.Get("BatteryHealth");
        if (bh.Length > 0) L("Baterija", bh + " originalnog kapaciteta");
        L("Operativni sistem", h.Get("WindowsShort") + (h.Get("Activation") == "Aktiviran" ? " – aktiviran, originalna licenca" : ""));
        var eq = new List<string>();
        if (h.Get("Wifi").Length > 0) eq.Add("WiFi");
        if (h.Get("Bluetooth") == "Da") eq.Add("Bluetooth");
        if (h.Get("Camera").Length > 0) eq.Add(h.Get("Camera").IndexOf("IR", StringComparison.OrdinalIgnoreCase) >= 0 ? "kamera (+ IR za Windows Hello)" : "kamera");
        if (h.Get("Fingerprint") == "Da") eq.Add("čitač otiska prsta");
        if (h.Get("Thunderbolt") == "Da") eq.Add("Thunderbolt");
        if (h.Get("CardReader") == "Da") eq.Add("čitač SD kartica");
        if (h.Get("SmartCard") == "Da") eq.Add("čitač smart kartica");
        if (h.Get("Wwan").Length > 0) eq.Add("LTE modem (SIM)");
        if (h.Get("Lan").Length > 0) eq.Add("LAN");
        if (eq.Count > 0) L("Oprema", string.Join(", ", eq));

        var tests = App.Results.Tests;
        var ok = tests.Where(t => t.Status == TStatus.Pass).Select(t => t.Name.ToLowerInvariant()).ToList();
        var bad = tests.Where(t => t.Status == TStatus.Fail).ToList();
        if (ok.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Laptop je servisiran i testiran (" + string.Join(", ", ok) + ")" + (bad.Count == 0 ? " – sve ispravno." : "."));
        }
        if (bad.Count > 0) sb.AppendLine("Napomena: " + string.Join("; ", bad.Select(t => t.Name + (t.Note.Length > 0 ? " – " + t.Note : " – ne radi ispravno"))));
        string st = string.Join(", ", new[] { App.Meta.Grade.Trim().Length > 0 ? "ocjena " + App.Meta.Grade.Trim() : "", App.Meta.Cosmetic.Trim() }.Where(x => x.Length > 0));
        if (st.Length > 0) sb.AppendLine("Stanje: " + st);
        return sb.ToString().TrimEnd();
    }

    public static void ShowAd()
    {
        var h = App.Hw;
        if (h == null) { App.Main?.Toast("Konfiguracija još nije iščitana."); return; }
        using var f = new Form { Text = "Tekst za oglas", StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, Font = Theme.Base, Size = new Size(Theme.S(720), Theme.S(560)), BackColor = Theme.Bg };
        Ui.FitToScreen(f);
        var info = new WrapLabel("Tekst je generisan iz iščitanih podataka i rezultata testova. Možete ga urediti prije kopiranja.", Theme.Small, Theme.Muted) { Padding = new Padding(Theme.S(12), Theme.S(8), Theme.S(12), Theme.S(6)) };
        var tb = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Font = Theme.F("Segoe UI", 10.5f), Text = AdText(h).Replace("\n", Environment.NewLine).Replace("\r\r", "\r"), BorderStyle = BorderStyle.None };
        var host = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(12)) };
        Ui.AddFill(host, tb);
        var bar = Ui.Flow(false, FlowDirection.RightToLeft); bar.Height = Theme.S(50); bar.Padding = new Padding(Theme.S(6));
        bar.Controls.Add(new UiButton("Zatvori", BtnKind.Secondary, f.Close));
        bar.Controls.Add(new UiButton("Kopiraj", BtnKind.Primary, () => { App.Copy(tb.Text); App.Main?.Toast("Tekst oglasa kopiran."); }));
        Ui.AddFill(f, host);
        Ui.AddTop(f, info);
        Ui.AddBottom(f, bar);
        f.ShowDialog(App.Main);
    }
}

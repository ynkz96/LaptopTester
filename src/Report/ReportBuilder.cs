using System.Globalization;

namespace LaptopTester;

static class ReportBuilder
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Kolone za CSV / Excel red. Redoslijed je fiksan da se inventar može uvoziti.</summary>
    public static List<KeyValuePair<string, string>> Row(HwInfo hw)
    {
        var r = new List<KeyValuePair<string, string>>();
        void A(string k, string v) => r.Add(new(k, (v ?? "").Trim()));
        var m = App.Meta;
        A("Datum", DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        A("Tehničar", Settings.Technician);
        A("Interni broj", m.InternalNo);
        A("Status", m.Status);
        A("Ocjena", m.Grade);
        A("Proizvođač", HwInfo.ShortMfg(hw?.Get("Manufacturer")));
        A("Model", hw?.Get("ModelName"));
        A("Šifra modela (MTM/SKU)", hw?.Get("ProductCode"));
        A("Serijski broj", hw?.Get("Serial"));
        A("BIOS", hw?.Get("Bios"));
        A("Procesor", hw?.Get("Cpu"));
        A("Jezgre/Niti", hw?.Get("CpuCores"));
        A("RAM (GB)", hw?.Get("RamGB"));
        A("RAM detalji", hw?.Get("Ram") + (hw?.Get("RamSlots").Length > 0 ? " [" + hw.Get("RamSlots") + " slotova]" : ""));
        A("Disk", hw?.Get("Storage"));
        A("Disk model", hw?.Get("StorageModel"));
        A("Disk zdravlje", hw?.Get("StorageHealth"));
        A("Grafika", hw?.Get("Gpu"));
        A("Ekran", hw?.Get("Screen"));
        A("Panel", hw?.Get("ScreenPanel"));
        A("Touchscreen", hw?.Get("Touch"));
        A("Baterija zdravlje", hw?.Get("BatteryHealth"));
        A("Baterija ciklusi", hw?.Get("BatteryCycles"));
        A("Baterija kapacitet", (hw?.Get("BatteryFull") + " / " + hw?.Get("BatteryDesign")).Trim(' ', '/'));
        A("WiFi", hw?.Get("Wifi"));
        A("Bluetooth", hw?.Get("Bluetooth"));
        A("Kamera", hw?.Get("Camera"));
        A("Čitač otiska", hw?.Get("Fingerprint"));
        A("LTE/WWAN", hw?.Get("Wwan"));
        A("Windows", hw?.Get("WindowsShort"));
        A("Aktivacija", hw?.Get("Activation"));
        A("OEM ključ (BIOS)", App.Redact(hw?.Get("OemKey")));
        A("BitLocker", hw?.Get("BitLocker"));
        A("BIOS lozinka", hw?.Get("BiosPassword"));
        A("Autopilot / MDM", string.Join("; ", new[] { hw?.Get("Autopilot"), hw?.Get("Mdm"), hw?.Get("AzureAd") }.Where(x => x?.StartsWith("Da") == true)).Replace("Da – ", "") is var am && am.Length > 0 ? am : (hw?.Get("Autopilot").Length > 0 ? "Ne" : ""));
        A("Computrace", hw?.Get("Computrace"));
        A("Stabilnost (60 d)", hw == null || hw.Get("Bsod").Length == 0 ? "" : $"BSOD {hw.Get("Bsod")}, WHEA {hw.Get("Whea")}, gašenja {hw.Get("UnexpectedShutdowns")}, greške diska {hw.Get("DiskErrors")}");
        foreach (var t in App.Results.Tests) A("Test: " + t.Name, TestResults.Short(t.Status) + (t.Note.Length > 0 ? " (" + t.Note + ")" : ""));
        A("Ručne provjere", string.Join(", ", App.Results.Manual.Where(x => x.Status != TStatus.None).Select(x => x.Name + ": " + TestResults.Short(x.Status) + (x.Note.Length > 0 ? " (" + x.Note + ")" : ""))));
        A("Upozorenja", hw?.Get("Warnings"));
        A("Kozmetika", m.Cosmetic);
        A("Napomena", m.Notes);
        return r;
    }

    public static string Summary(HwInfo hw)
    {
        if (hw == null) return "";
        var sb = new StringBuilder();
        sb.AppendLine(hw.DisplayName + (hw.Get("ProductCode").Length > 0 ? "  [" + hw.Get("ProductCode") + "]" : ""));
        sb.AppendLine("S/N: " + hw.Get("Serial"));
        sb.AppendLine("CPU: " + hw.Get("Cpu") + " (" + hw.Get("CpuCores") + ")");
        sb.AppendLine("RAM: " + hw.Get("Ram") + (hw.Get("RamSlots").Length > 0 ? " [" + hw.Get("RamSlots") + "]" : ""));
        sb.AppendLine("Disk: " + hw.Get("Storage") + " – " + hw.Get("StorageHealth"));
        sb.AppendLine("GPU: " + hw.Get("Gpu"));
        sb.AppendLine("Ekran: " + hw.Get("Screen") + (hw.Get("Touch") == "Da" ? " (touch)" : ""));
        sb.AppendLine("Baterija: " + hw.Get("BatteryHealth") + (hw.Get("BatteryCycles").Length > 0 ? ", ciklusi " + hw.Get("BatteryCycles") : ""));
        sb.AppendLine("Windows: " + hw.Get("WindowsShort") + " – " + hw.Get("Activation"));
        return sb.ToString();
    }

    public static string Text(HwInfo hw)
    {
        var sb = new StringBuilder();
        string line = new string('=', 72);
        sb.AppendLine(line);
        sb.AppendLine(" IZVJEŠTAJ O UREĐAJU — LaptopTester " + Program.Version);
        sb.AppendLine(line);
        sb.AppendLine($" Uređaj:        {hw?.DisplayName}");
        sb.AppendLine($" Serijski broj: {hw?.Get("Serial")}");
        sb.AppendLine($" Datum:         {DateTime.Now:dd.MM.yyyy HH:mm}");
        sb.AppendLine($" Tehničar:      {Settings.Technician}");
        if (App.Meta.InternalNo.Length > 0) sb.AppendLine($" Interni broj:  {App.Meta.InternalNo}");
        if (App.Meta.Status.Length > 0) sb.AppendLine($" Status:        {App.Meta.Status}");
        if (App.Meta.Grade.Length > 0) sb.AppendLine($" Ocjena:        {App.Meta.Grade}");
        sb.AppendLine();
        sb.AppendLine("-- SAŽETAK " + new string('-', 61));
        sb.AppendLine(Summary(hw));
        if (hw != null && hw.Warnings.Count > 0)
        {
            sb.AppendLine("-- UPOZORENJA " + new string('-', 58));
            foreach (var w in hw.Warnings) sb.AppendLine((w.lvl == Lvl.Bad ? " [!!] " : " [!]  ") + w.text);
            sb.AppendLine();
        }
        sb.AppendLine("-- TESTOVI " + new string('-', 61));
        foreach (var t in App.Results.Tests)
        {
            sb.AppendLine($" {t.Name,-22} {TestResults.Text(t.Status),-15}{(t.Note.Length > 0 ? " – " + t.Note : "")}");
            if (t.Details.Length > 0) foreach (var dl in t.Details.Split('\n')) sb.AppendLine("      " + dl.TrimEnd());
        }
        var man = App.Results.Manual.ToList();
        if (man.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("-- RUČNE PROVJERE " + new string('-', 54));
            foreach (var t in man) sb.AppendLine($" {t.Name,-34} {TestResults.Text(t.Status)}{(t.Note.Length > 0 ? " – " + t.Note : "")}");
        }
        if (App.Meta.Cosmetic.Length > 0 || App.Meta.Notes.Length > 0)
        {
            sb.AppendLine();
            sb.AppendLine("-- NAPOMENE " + new string('-', 60));
            if (App.Meta.Cosmetic.Length > 0) sb.AppendLine(" Kozmetika: " + App.Meta.Cosmetic);
            if (App.Meta.Notes.Length > 0) sb.AppendLine(" Napomena:  " + App.Meta.Notes.Replace("\r\n", "\n").Replace("\n", Environment.NewLine + "            "));
        }
        if (hw != null)
        {
            sb.AppendLine();
            sb.AppendLine("-- DETALJI " + new string('-', 61));
            foreach (var s in hw.Sections)
            {
                sb.AppendLine();
                sb.AppendLine("[" + s.Title + "]");
                foreach (var it in s.Items) sb.AppendLine($"  {it.K,-34} {it.V}");
            }
        }
        sb.AppendLine();
        sb.AppendLine(line);
        return sb.ToString();
    }

    static string H(string s) => System.Net.WebUtility.HtmlEncode(s ?? "");

    public static string Html(HwInfo hw)
    {
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"bs\"><head><meta charset=\"utf-8\"><title>")
          .Append(H(hw?.DisplayName + " – " + hw?.Get("Serial"))).Append("</title><style>")
          .Append("body{font-family:'Segoe UI',Arial,sans-serif;background:#f2f4f8;color:#1c212b;margin:0;padding:24px}")
          .Append(".wrap{max-width:960px;margin:0 auto}.card{background:#fff;border:1px solid #dee3eb;border-radius:8px;padding:16px 20px;margin-bottom:14px}")
          .Append("h1{font-size:22px;margin:0 0 4px}h2{font-size:15px;margin:0 0 10px;color:#2563eb;text-transform:uppercase;letter-spacing:.04em}")
          .Append(".sub{color:#69728a;font-size:13px}table{border-collapse:collapse;width:100%;font-size:13px}td{padding:5px 8px;border-bottom:1px solid #eef1f5;vertical-align:top}")
          .Append("td.k{color:#69728a;width:34%}.ok{color:#169648;font-weight:600}.bad{color:#d62828;font-weight:600}.warn{color:#c46e00;font-weight:600}.mut{color:#888}")
          .Append(".grid{display:grid;grid-template-columns:repeat(4,1fr);gap:10px}.tile{background:#f7f9fc;border-radius:6px;padding:10px}.tile b{display:block;font-size:12px;color:#69728a;font-weight:600}")
          .Append(".pill{display:inline-block;padding:2px 10px;border-radius:10px;font-size:12px;font-weight:600}.p-ok{background:#dcf7e6;color:#169648}.p-bad{background:#fee2e2;color:#d62828}.p-na{background:#ebeef3;color:#69728a}")
          .Append("@media print{body{background:#fff;padding:0}.card{break-inside:avoid}}</style></head><body><div class=\"wrap\">");

        sb.Append("<div class=\"card\"><h1>").Append(H(hw?.DisplayName)).Append("</h1><div class=\"sub\">")
          .Append(H($"S/N: {hw?.Get("Serial")}   ·   {hw?.Get("ProductCode")}   ·   {DateTime.Now:dd.MM.yyyy HH:mm}   ·   Tehničar: {Settings.Technician}"));
        if (App.Meta.InternalNo.Length > 0) sb.Append(H("   ·   Interni broj: " + App.Meta.InternalNo));
        sb.Append("</div>");
        if (App.Meta.Status.Length > 0 || App.Meta.Grade.Length > 0)
            sb.Append("<p><span class=\"pill p-na\">").Append(H(App.Meta.Status)).Append("</span> <span class=\"pill p-na\">Ocjena: ").Append(H(App.Meta.Grade)).Append("</span></p>");
        sb.Append("</div>");

        if (hw != null)
        {
            sb.Append("<div class=\"card\"><h2>Sažetak</h2><div class=\"grid\">");
            void T(string k, string v) => sb.Append("<div class=\"tile\"><b>").Append(H(k)).Append("</b>").Append(H(v)).Append("</div>");
            T("Procesor", hw.Get("Cpu")); T("RAM", hw.Get("Ram")); T("Disk", hw.Get("Storage")); T("Disk zdravlje", hw.Get("StorageHealth"));
            T("Ekran", hw.Get("Screen")); T("Grafika", hw.Get("Gpu")); T("Baterija", hw.Get("BatteryHealth") + (hw.Get("BatteryCycles").Length > 0 ? " · " + hw.Get("BatteryCycles") + " cikl." : ""));
            T("Windows", hw.Get("WindowsShort") + " · " + hw.Get("Activation"));
            sb.Append("</div></div>");
            if (hw.Warnings.Count > 0)
            {
                sb.Append("<div class=\"card\"><h2>Upozorenja</h2><table>");
                foreach (var w in hw.Warnings) sb.Append("<tr><td class=\"").Append(w.lvl == Lvl.Bad ? "bad" : "warn").Append("\">").Append(H(w.text)).Append("</td></tr>");
                sb.Append("</table></div>");
            }
        }

        sb.Append("<div class=\"card\"><h2>Testovi</h2><table>");
        foreach (var t in App.Results.All)
        {
            string cls = t.Status == TStatus.Pass ? "p-ok" : t.Status == TStatus.Fail ? "p-bad" : "p-na";
            sb.Append("<tr><td class=\"k\">").Append(H(t.Name)).Append("</td><td><span class=\"pill ").Append(cls).Append("\">").Append(H(TestResults.Text(t.Status))).Append("</span>");
            if (t.Note.Length > 0) sb.Append(" ").Append(H(t.Note));
            if (t.Details.Length > 0) sb.Append("<div class=\"mut\">").Append(H(t.Details).Replace("\n", "<br>")).Append("</div>");
            sb.Append("</td></tr>");
        }
        sb.Append("</table></div>");
        if (App.Meta.Cosmetic.Length > 0 || App.Meta.Notes.Length > 0)
        {
            sb.Append("<div class=\"card\"><h2>Napomene</h2><table>");
            if (App.Meta.Cosmetic.Length > 0) sb.Append("<tr><td class=\"k\">Kozmetika</td><td>").Append(H(App.Meta.Cosmetic).Replace("\n", "<br>")).Append("</td></tr>");
            if (App.Meta.Notes.Length > 0) sb.Append("<tr><td class=\"k\">Napomena</td><td>").Append(H(App.Meta.Notes).Replace("\n", "<br>")).Append("</td></tr>");
            sb.Append("</table></div>");
        }
        if (hw != null)
            foreach (var s in hw.Sections)
            {
                sb.Append("<div class=\"card\"><h2>").Append(H(s.Title)).Append("</h2><table>");
                foreach (var it in s.Items)
                {
                    string c = it.L == Lvl.Good ? " class=\"ok\"" : it.L == Lvl.Bad ? " class=\"bad\"" : it.L == Lvl.Warn ? " class=\"warn\"" : "";
                    sb.Append("<tr><td class=\"k\">").Append(H(it.K)).Append("</td><td").Append(c).Append(">").Append(H(it.V)).Append("</td></tr>");
                }
                sb.Append("</table></div>");
            }
        sb.Append("<div class=\"sub\" style=\"text-align:center\">LaptopTester ").Append(Program.Version).Append("</div></div></body></html>");
        return sb.ToString();
    }

    static string J(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s ?? "")
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': break;
                case '\t': sb.Append("\\t"); break;
                default: if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); break;
            }
        }
        return sb.Append('"').ToString();
    }

    public static string Json(HwInfo hw)
    {
        var sb = new StringBuilder();
        sb.Append("{\n  \"generator\": ").Append(J("LaptopTester " + Program.Version)).Append(",\n");
        sb.Append("  \"datum\": ").Append(J(DateTime.Now.ToString("s"))).Append(",\n");
        sb.Append("  \"inventar\": {\n");
        var row = Row(hw);
        for (int i = 0; i < row.Count; i++) sb.Append("    ").Append(J(row[i].Key)).Append(": ").Append(J(row[i].Value)).Append(i < row.Count - 1 ? ",\n" : "\n");
        sb.Append("  },\n  \"testovi\": [\n");
        var all = App.Results.All.ToList();
        for (int i = 0; i < all.Count; i++)
        {
            var t = all[i];
            sb.Append("    {\"kljuc\": ").Append(J(t.Key)).Append(", \"naziv\": ").Append(J(t.Name)).Append(", \"status\": ").Append(J(TestResults.Short(t.Status)))
              .Append(", \"napomena\": ").Append(J(t.Note)).Append(", \"detalji\": ").Append(J(t.Details)).Append("}").Append(i < all.Count - 1 ? ",\n" : "\n");
        }
        sb.Append("  ],\n  \"detalji\": {\n");
        if (hw != null)
            for (int i = 0; i < hw.Sections.Count; i++)
            {
                var s = hw.Sections[i];
                sb.Append("    ").Append(J(s.Title)).Append(": [\n");
                for (int k = 0; k < s.Items.Count; k++)
                    sb.Append("      [").Append(J(s.Items[k].K)).Append(", ").Append(J(s.Items[k].V)).Append("]").Append(k < s.Items.Count - 1 ? ",\n" : "\n");
                sb.Append("    ]").Append(i < hw.Sections.Count - 1 ? ",\n" : "\n");
            }
        sb.Append("  }\n}\n");
        return sb.ToString();
    }

    public static string ExcelCell(string value)
    {
        var s = (value ?? "").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim();
        return s.Length > 1 && "=+-@".Contains(s[0]) ? "'" + s : s;
    }

    static string Csv(string v, string sep)
    {
        v = ExcelCell(v);
        if (v.Contains(sep) || v.Contains("\"") || v.StartsWith(" ")) v = "\"" + v.Replace("\"", "\"\"") + "\"";
        return v;
    }

    public static string CsvHeader(HwInfo hw, string sep) => string.Join(sep, Row(hw).Select(x => Csv(x.Key, sep)));
    public static string CsvLine(HwInfo hw, string sep) => string.Join(sep, Row(hw).Select(x => Csv(x.Value, sep)));
    public static string TsvRow(HwInfo hw) => string.Join("\t", Row(hw).Select(x => ExcelCell(x.Value)));
    public static string TsvHeader(HwInfo hw) => string.Join("\t", Row(hw).Select(x => x.Key));

    /// <summary>Snima izvještaj u izabranim formatima. Vraća listu kreiranih fajlova.</summary>
    public static List<string> Save(HwInfo hw, out string error)
    {
        error = null;
        var files = new List<string>();
        try
        {
            Directory.CreateDirectory(AppPaths.ReportsDir);
            string baseName = $"{DateTime.Now:yyyy-MM-dd_HHmmss_fff}_{AppPaths.Safe(hw?.DisplayName, 40)}_{AppPaths.Safe(hw?.Get("Serial"), 30)}";
            string Path0(string ext) => Path.Combine(AppPaths.ReportsDir, baseName + ext);
            var utf8 = new UTF8Encoding(true);
            if (Settings.FmtTxt) { File.WriteAllText(Path0(".txt"), Text(hw), utf8); files.Add(Path0(".txt")); }
            if (Settings.FmtHtml) { File.WriteAllText(Path0(".html"), Html(hw), new UTF8Encoding(false)); files.Add(Path0(".html")); }
            if (Settings.FmtJson) { File.WriteAllText(Path0(".json"), Json(hw), new UTF8Encoding(false)); files.Add(Path0(".json")); }
            if (Settings.FmtCsv)
            {
                string sep = Settings.CsvSeparator;
                string csv = Path.Combine(AppPaths.ReportsDir, "inventar.csv");
                string header = CsvHeader(hw, sep);
                try
                {
                    bool exists = File.Exists(csv);
                    if (exists)
                    {
                        string first = File.ReadLines(csv, Encoding.UTF8).FirstOrDefault() ?? "";
                        if (first.TrimStart('﻿') != header)
                        {
                            // Druga verzija kolona -> novi fajl da se ne pokvari postojeći
                            csv = Path.Combine(AppPaths.ReportsDir, $"inventar_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.csv");
                            exists = false;
                        }
                    }
                    using var fs = new FileStream(csv, FileMode.Append, FileAccess.Write, FileShare.Read);
                    using var w = new StreamWriter(fs, exists ? new UTF8Encoding(false) : new UTF8Encoding(true));
                    if (!exists) w.WriteLine(header);
                    w.WriteLine(CsvLine(hw, sep));
                    files.Add(csv);
                }
                catch (IOException)
                {
                    // inventar.csv je vjerovatno otvoren u Excelu
                    string alt = Path.Combine(AppPaths.ReportsDir, $"inventar_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.csv");
                    File.WriteAllText(alt, header + Environment.NewLine + CsvLine(hw, sep) + Environment.NewLine, new UTF8Encoding(true));
                    files.Add(alt);
                    error = "inventar.csv je zaključan (otvoren u Excelu?) – red je spremljen u " + Path.GetFileName(alt);
                }
            }
        }
        catch (Exception ex) { error = ex.Message; Log.Write("Spremanje izvještaja: " + ex); }
        return files;
    }
}

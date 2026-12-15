namespace LaptopTester;

/// <summary>Za kupca se koriste samo izabrane specifikacije i statusi standardnih testova.</summary>
static class CustomerReport
{
    public static string Html(HwInfo h)
    {
        string H(string value) => System.Net.WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(value) ? "Nije očitano" : value);
        var b = new StringBuilder(@"<!doctype html><html lang='bs'><meta charset='utf-8'>
<meta name='viewport' content='width=device-width,initial-scale=1'>
<title>Izvještaj o laptopu</title><style>
@page{size:A4;margin:15mm}*{box-sizing:border-box}body{font:14px/1.4 'Segoe UI',sans-serif;color:#17243b;max-width:780px;margin:32px auto;padding:0 18px}
header{border-bottom:3px solid #2563eb;padding-bottom:15px}h1{font-size:25px;margin:6px 0}small,footer{color:#53647a}
h2{font-size:16px;color:#2458b8;margin:22px 0 8px}section{display:grid;grid-template-columns:1fr 1fr;gap:8px}
article{background:#f3f6fb;padding:8px 12px;border:1px solid #e2e8f0;border-radius:6px;overflow-wrap:anywhere}
small{display:block}table{width:100%;border-collapse:collapse;font-size:inherit}td{padding:6px 10px;border-bottom:1px solid #e2e8f0}
td+td{text-align:right;font-weight:600;color:#56677c}.Pass{color:#087445}.Fail{color:#b12424}footer{font-size:12px;margin:18px 0}
@media print{body{font-size:10pt;margin:0;padding:0}td{padding:4px 8px}article{padding:6px 10px}}
</style><header><small>LaptopTester &nbsp; · &nbsp; Izvještaj o laptopu &nbsp; · &nbsp; ");
        b.Append(DateTime.Now.ToString("dd.MM.yyyy HH:mm")).Append("</small><h1>").Append(H(h.DisplayName))
            .Append("</h1>S/N ").Append(H(h.Get("Serial"))).Append("</header><h2>Konfiguracija</h2><section>");
        foreach (var (name, key) in new[] { ("Procesor", "Cpu"), ("Memorija", "Ram"), ("Disk", "Storage"),
            ("Stanje diska", "StorageHealth"), ("Grafika", "Gpu"), ("Ekran", "Screen"),
            ("Zdravlje baterije", "BatteryHealth"), ("Operativni sistem", "WindowsShort") })
            b.Append("<article><small>").Append(name).Append("</small>").Append(H(h.Get(key))).Append("</article>");
        b.Append("</section><h2>Rezultati provjera</h2><table>");
        foreach (var test in App.Results.Tests)
        {
            string title = test.Key == "disk" && test.Automatic ? "Disk (SMART)" : test.Name;
            b.Append("<tr><td>").Append(H(title)).Append("</td><td class='").Append(test.Status).Append("'>")
                .Append(TestResults.Text(test.Status)).Append("</td></tr>");
        }
        return b.Append("</table><footer>N/A označava provjeru koja se ne primjenjuje. Rezultati se odnose na stanje uređaja u vrijeme provjere.</footer></html>").ToString();
    }

    public static void Save()
    {
        var h = App.Hw;
        if (h == null) { App.Main.Toast("Sačekajte da se konfiguracija iščita."); return; }
        try
        {
            string dir = Path.Combine(AppPaths.ReportsDir, "Za kupca");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, $"Kupac_{AppPaths.Safe(h.Get("Serial"), 32)}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.html");
            File.WriteAllText(file, Html(h), new UTF8Encoding(false));
            App.Main.Toast("Izvještaj za kupca spremljen u " + dir);
            App.Launch(file);
        }
        catch (Exception ex) { MessageBox.Show(App.Main, ex.Message, "Izvještaj za kupca", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}

using System.Globalization;

namespace LaptopTester;

/// <summary>Posljednje dovršeno mjerenje istog uređaja i odabranih faza, prije upisa novog.</summary>
static class ServiceComparison
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string FileName(PerfResult r)
    {
        var h = App.Hw;
        if (h == null || h.Get("Serial").Length == 0 || h.Get("ModelName").Length == 0 ||
            r.CpuName.Length == 0 || r.Profile.Length == 0) return null;
        var id = string.Join("\n", h.Get("Serial"), h.DisplayName, r.CpuName, r.Profile,
            r.StressSec, r.Bench.Count, r.RamRan, r.Gpu.Count, r.ComboRan, r.AcOnline);
        using var sha = System.Security.Cryptography.SHA256.Create();
        string key = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(id))).Replace("-", "");
        return Path.Combine(AppPaths.SessionsDir, "perf_" + key + ".txt");
    }

    static Dictionary<string, double> Values(PerfResult r)
    {
        var d = new Dictionary<string, double>();
        void Put(string label, double n) { if (n > 0 && !double.IsInfinity(n)) d[label] = n; }
        Put("CPU bodovi", r.MultiScore);
        Put("Održana brzina CPU (%)", r.Sustained * 100);
        if (!r.TempStuck) Put("Vršna temperatura (°C)", r.MaxTemp);
        if (r.GHzStart > 0 && r.GHzEnd > 0)
            d["Pad takta (GHz)"] = r.GHzStart - r.GHzEnd;
        if (r.CpuUnitsChecked > 0) d["CPU greške"] = r.CpuErrors;
        Put("RAM čitanje (GB/s)", r.RamRead);
        if (r.RamPassesDone > 0) d["RAM greške"] = r.RamErrors;
        foreach (var g in r.Gpu.Where(g => g.Ran && g.Score > 0))
        {
            Put("GPU bodovi (" + g.Mode + ")", g.Score);
            if (g.HashErrors >= 0 && g.VramErrors >= 0) d["GPU greške (" + g.Mode + ")"] = g.HashErrors + g.VramErrors;
        }
        return d;
    }

    public static void Update(PerfResult r)
    {
        if (r.Stopped || r.Incomplete) return;
        try
        {
            string file = FileName(r);
            if (file == null) return;
            var values = Values(r);
            if (values.Count == 0) return;
            var changes = new List<string>();
            string date = "";
            if (File.Exists(file))
            {
                var lines = File.ReadAllLines(file);
                if (lines.Length > 0) date = lines[0];
                foreach (var line in lines.Skip(1))
                {
                    var pair = line.Split('\t');
                    if (pair.Length == 2 && values.TryGetValue(pair[0], out double now) &&
                        double.TryParse(pair[1], NumberStyles.Float, Inv, out double before))
                        changes.Add($"{pair[0]}  {before:0.##} → {now:0.##}");
                }
            }
            Directory.CreateDirectory(AppPaths.SessionsDir);
            File.WriteAllLines(file, new[] { r.Start.ToString("dd.MM.yyyy HH:mm") }
                .Concat(values.Select(x => x.Key + "\t" + x.Value.ToString("R", Inv))));
            r.Findings.Insert(0, changes.Count > 0
                ? new Finding(FSev.Info, "Poređenje", "Prije i poslije servisa • " + date + " → sada", string.Join("   ·   ", changes))
                : new Finding(FSev.Info, "Poređenje", "Prvo mjerenje za poređenje", "Ponovite isti profil, odabrane faze i način napajanja na ovom uređaju."));
        }
        catch (Exception ex)
        {
            Log.Write("Poređenje uređaja: " + ex.Message);
            r.Findings.Add(new Finding(FSev.Warn, "Poređenje", "Nije moguće spremiti poređenje uređaja", ex.Message));
        }
    }
}

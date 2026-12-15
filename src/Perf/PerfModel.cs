namespace LaptopTester;

enum FSev { Ok, Info, Warn, Bad }

/// <summary>Jedan nalaz testa performansi, objašnjen jednostavnim jezikom.</summary>
class Finding
{
    public FSev Sev;
    public string Area, Title, What, Fix;
    public Finding(FSev sev, string area, string title, string what = "", string fix = "")
    { Sev = sev; Area = area; Title = title; What = what ?? ""; Fix = fix ?? ""; }

    public static Lvl ToLvl(FSev s) => s switch { FSev.Ok => Lvl.Good, FSev.Warn => Lvl.Warn, FSev.Bad => Lvl.Bad, _ => Lvl.Normal };
    /// <summary>Redoslijed prikaza: problemi, napomene, ispravno, informacije.</summary>
    public static int Order(FSev s) => s switch { FSev.Bad => 0, FSev.Warn => 1, FSev.Ok => 2, _ => 3 };
    public static string Icon(FSev s) => s switch { FSev.Ok => "✔", FSev.Warn => "⚠", FSev.Bad => "✖", _ => "ℹ" };
}

/// <summary>Koliko dugo i koliko temeljito traje kompletna analiza.</summary>
class PerfProfile
{
    public string Name = "", Desc = "";
    public int IdleSec, BenchSingleMs, BenchMultiMs, StressSec, RamPct, RamPasses, VramMB, GpuSec, ComboSec;

    public static readonly PerfProfile[] All =
    {
        new() { Name = "Brzo", Desc = "≈ 4 min – za brzu provjeru prije predaje", IdleSec = 5, BenchSingleMs = 1000, BenchMultiMs = 1500, StressSec = 60, RamPct = 30, RamPasses = 1, VramMB = 256, GpuSec = 45, ComboSec = 0 },
        new() { Name = "Standardno", Desc = "≈ 11 min – preporučeno za svaki laptop", IdleSec = 8, BenchSingleMs = 1500, BenchMultiMs = 2000, StressSec = 240, RamPct = 60, RamPasses = 2, VramMB = 512, GpuSec = 120, ComboSec = 120 },
        new() { Name = "Temeljito", Desc = "≈ 28 min – sumnja na kvar, reklamacije", IdleSec = 10, BenchSingleMs = 2000, BenchMultiMs = 3000, StressSec = 600, RamPct = 75, RamPasses = 3, VramMB = 1024, GpuSec = 300, ComboSec = 300 },
    };

    public int EstimateSec(bool cpu, bool stress, bool ram, bool gpu, bool combo)
    {
        int t = IdleSec + 5;
        if (cpu) t += 5 * (BenchSingleMs + BenchMultiMs) / 1000 + 6;
        if (stress) t += StressSec;
        if (ram) t += 15 + (int)(RamPasses * RamPct * 0.25);
        if (gpu) t += GpuSec + VramMB / 40 + 25;
        if (combo && ComboSec > 0) t += ComboSec + 15;
        return t;
    }
}

class CpuBenchItem
{
    public string Name = "", Unit = "", Explain = "";
    public double Single = -1, Multi = -1;
    public double Ref;
}

class GpuResult
{
    public string Mode = "", Renderer = "", Vendor = "", Api = "", Error = "", Browser = "";
    public bool Ran, Software, ContextLost, Aborted;
    public double Score = -1, ScoreStart = -1, ScoreEnd = -1, Sustained = -1, PassMs = -1;
    public int K, W, H, Seconds, HashChecks, HashErrors;
    public long VramTestedMB, VramErrors;
    public List<float> Series = new();
}

/// <summary>Sva mjerenja jedne kompletne analize.</summary>
class PerfResult
{
    public DateTime Start = DateTime.Now, End;
    public string Profile = "";
    public bool Stopped, Incomplete;

    // Sistem i napajanje
    public bool AcOnline = true, BatterySaver, HasBattery;
    public int BatteryPct = -1;
    public string PowerPlan = "", PowerMode = "";
    public int MaxProcAc = -1, MaxProcDc = -1, MinProcAc = -1;
    public int LogicalWmi, LogicalOs, Cores;
    public string CpuName = "";
    public double BaseGHz;
    public bool HasTempSensor;

    // Mirovanje
    public double IdleLoad = -1, IdleTemp = -1, IdleGHz = -1;
    public List<(string name, double pct)> TopProcs = new();

    // CPU benchmark
    public List<CpuBenchItem> Bench = new();
    public double SingleScore = -1, MultiScore = -1;
    public double SingleGHz = -1, MultiGHz = -1;
    public bool Simd; public int SimdBits;

    // Dugotrajno opterećenje
    public bool StressRan;
    public int StressSec;
    public double StressPeak = -1, StressEnd = -1, Sustained = -1;
    public double MaxTemp = -1, EndTemp = -1;
    public double GHzStart = -1, GHzEnd = -1, GHzMin = -1;
    public long CpuUnitsChecked, CpuErrors;
    public bool TempStuck, AcLost, DrainOnAc;
    public int WorstDrainMW;
    public List<float> SerThroughput = new(), SerTemp = new(), SerGHz = new();

    // RAM
    public bool RamRan;
    public double RamRead = -1, RamWrite = -1, RamCopy = -1, RamLatency = -1, RamTheory = -1;
    public string RamType = "", RamModulesText = "";
    public int RamMTs, RamRatedMTs, RamModules, RamSlots, RamChannels;
    public bool RamMixed, RamLp;
    public long RamInstalled, RamVisible;
    public long RamTestedBytes, RamErrors; public int RamPassesDone; public string RamFirstErr = "";

    // GPU
    public List<GpuResult> Gpu = new();
    public List<string> GpuNames = new();
    public string DiscreteGpu = "";

    // CPU + GPU zajedno
    public bool ComboRan;
    public double ComboCpuSustained = -1, ComboCpuVsAlone = -1, ComboMaxTemp = -1;
    public long ComboErrors;
    public GpuResult ComboGpu;

    // Poređenje s istim modelom
    public int SameModelCount;
    public double SameModelMulti = -1, SameModelSustainedScore = -1, SameModelGpu = -1;
    public int AllCount; public double PercentileMulti = -1;

    public List<Finding> Findings = new();
    /// <summary>Problem &gt; napomena &gt; ispravno (informativni nalazi ne mijenjaju zaključak).</summary>
    public FSev Verdict => Combine(Findings);

    public FSev AreaSev(string area) => Combine(Findings.Where(f => f.Area == area));

    static FSev Combine(IEnumerable<Finding> l)
    {
        var s = l.Select(f => f.Sev).ToList();
        return s.Contains(FSev.Bad) ? FSev.Bad : s.Contains(FSev.Warn) ? FSev.Warn : s.Contains(FSev.Ok) || s.Count == 0 ? FSev.Ok : FSev.Info;
    }
}

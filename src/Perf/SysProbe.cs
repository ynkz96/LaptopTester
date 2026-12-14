namespace LaptopTester;

/// <summary>Napajanje, plan napajanja, pozadinski procesi i senzori (temperatura, takt, opterećenje).</summary>
static class SysProbe
{
    [StructLayout(LayoutKind.Sequential)]
    struct SYSTEM_POWER_STATUS { public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag; public int BatteryLifeTime, BatteryFullLifeTime; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr guid);
    [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")] static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buffer, ref uint size);
    [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid overlay);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

    static Guid SubProcessor = new("54533251-82be-4824-96c1-47b60b740d00");
    static Guid ProcMax = new("bc5038f7-23e0-4960-96da-33abaf5935ec");
    static Guid ProcMin = new("893dee8e-2bef-41e0-89c6-b55d0929964c");

    public static void ReadPower(PerfResult r)
    {
        try
        {
            if (GetSystemPowerStatus(out var s))
            {
                r.AcOnline = s.ACLineStatus != 0;          // 1 = priključen, 255 = nepoznato (desktop) → tretiraj kao priključen
                r.HasBattery = (s.BatteryFlag & 128) == 0 && s.BatteryFlag != 255;
                r.BatteryPct = s.BatteryLifePercent <= 100 ? s.BatteryLifePercent : -1;
                r.BatterySaver = s.SystemStatusFlag == 1;
            }
        }
        catch { }
        try
        {
            if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr p) == 0)
            {
                var g = (Guid)Marshal.PtrToStructure(p, typeof(Guid));
                LocalFree(p);
                uint size = 0;
                PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, null, ref size);
                if (size > 0 && size < 4096)
                {
                    var b = new byte[size];
                    if (PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, ref size) == 0)
                        r.PowerPlan = Encoding.Unicode.GetString(b).TrimEnd('\0');
                }
                if (PowerReadACValueIndex(IntPtr.Zero, ref g, ref SubProcessor, ref ProcMax, out uint v) == 0) r.MaxProcAc = (int)v;
                if (PowerReadDCValueIndex(IntPtr.Zero, ref g, ref SubProcessor, ref ProcMax, out v) == 0) r.MaxProcDc = (int)v;
                if (PowerReadACValueIndex(IntPtr.Zero, ref g, ref SubProcessor, ref ProcMin, out v) == 0) r.MinProcAc = (int)v;
            }
        }
        catch { }
        try
        {
            if (PowerGetEffectiveOverlayScheme(out Guid o) == 0)
            {
                string k = o.ToString().ToLowerInvariant();
                r.PowerMode = k.StartsWith("961cc777") ? "Najbolja energetska efikasnost"
                    : k.StartsWith("3af9b8d9") ? "Uravnoteženo (bolja baterija)"
                    : k.StartsWith("ded574b5") ? "Najbolje performanse"
                    : "Uravnoteženo";
            }
        }
        catch { }
    }

    /// <summary>Procesi koji troše procesor u mirovanju (% ukupnog CPU-a), mjereno kroz zadani interval.</summary>
    public static List<(string name, double pct)> TopProcesses(int ms)
    {
        Dictionary<int, (string n, double cpu)> Snap()
        {
            var d = new Dictionary<int, (string, double)>();
            foreach (var p in Process.GetProcesses())
            {
                try { if (p.Id != 0) d[p.Id] = (p.ProcessName, p.TotalProcessorTime.TotalMilliseconds); } catch { }
                finally { p.Dispose(); }
            }
            return d;
        }
        var res = new List<(string, double)>();
        try
        {
            var a = Snap();
            var sw = Stopwatch.StartNew();
            Thread.Sleep(ms);
            var b = Snap();
            double wall = sw.Elapsed.TotalMilliseconds * Environment.ProcessorCount;
            int self = Process.GetCurrentProcess().Id;
            res = b.Where(kv => kv.Key != self && a.ContainsKey(kv.Key))
                   .GroupBy(kv => kv.Value.n, kv => kv.Value.cpu - a[kv.Key].cpu)
                   .Select(g => (g.Key, g.Sum() * 100.0 / wall))
                   .Where(x => x.Item2 >= 1.5 && !x.Key.Equals("Idle", StringComparison.OrdinalIgnoreCase))
                   .OrderByDescending(x => x.Item2).Take(5).ToList();
        }
        catch (Exception ex) { Log.Write("TopProcesses: " + ex.Message); }
        return res;
    }

    public static string ExplainProcess(string n)
    {
        var l = n.ToLowerInvariant();
        if (l == "msmpeng" || l == "mpdefendercoreservice" || l == "nissrv") return "Windows Defender skenira disk";
        if (l is "tiworker" or "trustedinstaller" or "mousocoreworker" or "wuauclt" or "usoclient" or "sihclient") return "Windows Update instalira ažuriranja";
        if (l.StartsWith("searchindexer") || l.StartsWith("searchprotocolhost") || l.StartsWith("searchfilterhost")) return "Windows indeksira fajlove za pretragu";
        if (l is "compattelrunner" or "devicecensus") return "Windows telemetrija";
        if (l.StartsWith("onedrive")) return "OneDrive sinhronizacija";
        if (l is "msiexec" or "setup" or "installer") return "instalacija programa";
        if (l == "svchost") return "Windows servisi";
        if (l is "msedge" or "chrome" or "firefox") return "web preglednik";
        if (l is "ngen" or "ngentask" or "mscorsvw") return ".NET optimizacija (nakon ažuriranja)";
        return "";
    }

    public static double ReadTemp()
    {
        double temp = -1;
        try
        {
            foreach (var tz in Wmi.Query("SELECT Temperature, HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation", timeoutSec: 4))
            {
                double hp = Wmi.Long(tz, "HighPrecisionTemperature"), t = hp > 0 ? hp / 10.0 - 273.15 : Wmi.Long(tz, "Temperature") - 273.15;
                if (t > 5 && t < 125) temp = Math.Max(temp, t);
            }
            if (temp < 0)
                foreach (var tz in Wmi.Query("SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature", @"root\wmi", 4))
                {
                    double t = Wmi.Long(tz, "CurrentTemperature") / 10.0 - 273.15;
                    if (t > 5 && t < 125) temp = Math.Max(temp, t);
                }
        }
        catch { }
        return temp;
    }

    public static double ReadWmiGHz()
    {
        try
        {
            var pi = Wmi.First("SELECT PercentProcessorPerformance, ProcessorFrequency FROM Win32_PerfFormattedData_Counters_ProcessorInformation WHERE Name='_Total'");
            if (pi != null)
            {
                double perf = Wmi.Long(pi, "PercentProcessorPerformance"), f = Wmi.Long(pi, "ProcessorFrequency");
                if (perf > 0 && f > 0) return f * perf / 100.0 / 1000.0;
            }
        }
        catch { }
        return -1;
    }
}

/// <summary>Ukupno opterećenje procesora između dva poziva (GetSystemTimes).</summary>
sealed class LoadMeter
{
    long _i, _k, _u;
    public LoadMeter() { try { Native.GetSystemTimes(out _i, out _k, out _u); } catch { } }
    public double Read()
    {
        try
        {
            Native.GetSystemTimes(out long i, out long k, out long u);
            long di = i - _i, tot = (k - _k) + (u - _u);
            _i = i; _k = k; _u = u;
            return tot <= 0 ? -1 : Math.Max(0, Math.Min(100, (tot - di) * 100.0 / tot));
        }
        catch { return -1; }
    }
}

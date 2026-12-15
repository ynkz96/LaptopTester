using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace LaptopTester;

static class MemBench
{
    static string TypeName(long t) => t switch
    {
        20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", 27 => "LPDDR", 28 => "LPDDR2", 29 => "LPDDR3", 30 => "LPDDR4", 34 => "DDR5", 35 => "LPDDR5", _ => ""
    };

    /// <summary>Raspored modula, brzine, kanali i teoretska propusnost.</summary>
    public static void ReadConfig(PerfResult r)
    {
        try
        {
            var mods = Wmi.Query("SELECT Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType, DeviceLocator, BankLabel, PartNumber FROM Win32_PhysicalMemory");
            var arr = Wmi.Query("SELECT MemoryDevices, Use FROM Win32_PhysicalMemoryArray").Where(a => Wmi.Long(a, "Use", 3) == 3).ToList();
            r.RamModules = mods.Count;
            r.RamSlots = (int)arr.Sum(a => Wmi.Long(a, "MemoryDevices"));
            r.RamInstalled = mods.Sum(m => Wmi.Long(m, "Capacity"));
            r.RamType = mods.Select(m => TypeName(Wmi.Long(m, "SMBIOSMemoryType"))).FirstOrDefault(x => x.Length > 0) ?? "";
            r.RamLp = r.RamType.StartsWith("LP");
            r.RamRatedMTs = (int)mods.Select(m => Wmi.Long(m, "Speed")).DefaultIfEmpty(0).Max();
            int conf = (int)mods.Select(m => Wmi.Long(m, "ConfiguredClockSpeed")).Where(x => x > 0).DefaultIfEmpty(0).Min();
            if (conf > 0 && r.RamRatedMTs > 0 && conf < r.RamRatedMTs * 0.55) conf *= 2; // neki BIOS-i prijavljuju takt umjesto MT/s
            r.RamMTs = conf > 0 ? conf : r.RamRatedMTs;
            r.RamMixed = mods.Select(m => Wmi.Long(m, "Capacity")).Distinct().Count() > 1
                         || mods.Select(m => Wmi.Str(m, "PartNumber").Trim()).Where(p => p.Length > 0).Distinct().Count() > 1;
            r.RamModulesText = string.Join(" + ", mods.Select(m =>
                $"{Math.Round(Wmi.Long(m, "Capacity") / 1073741824.0)} GB ({(Wmi.Str(m, "DeviceLocator") + " " + Wmi.Str(m, "BankLabel")).Trim()})"));
            var chan = new HashSet<string>();
            foreach (var m in mods)
            {
                var mm = Regex.Match(Wmi.Str(m, "DeviceLocator") + " " + Wmi.Str(m, "BankLabel"), @"(?:Channel|CHANNEL|Ch)\s*-?\s*([A-H])\b");
                if (mm.Success) chan.Add(mm.Groups[1].Value.ToUpperInvariant());
            }
            r.RamChannels = chan.Count > 0 ? Math.Min(chan.Count, 2) : Math.Min(Math.Max(1, r.RamModules), 2);
            if (r.RamMTs > 0)
                r.RamTheory = r.RamLp ? r.RamMTs * 16 / 1000.0 : r.RamMTs * 8.0 * r.RamChannels / 1000.0;
        }
        catch (Exception ex) { Log.Write("RAM konfiguracija: " + ex.Message); }
        try
        {
            var ms = new Native.MEMORYSTATUSEX();
            if (Native.GlobalMemoryStatusEx(ms)) r.RamVisible = (long)ms.ullTotalPhys;
        }
        catch { }
    }

    static long AvailPhys()
    {
        try { var ms = new Native.MEMORYSTATUSEX(); if (Native.GlobalMemoryStatusEx(ms)) return (long)ms.ullAvailPhys; } catch { }
        return 1L << 30;
    }

    static long _sink;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static long ReadOp(long[] a)
    {
        long s0 = 0, s1 = 0, s2 = 0, s3 = 0;
        int n = a.Length - 8, i = 0;
        for (; i <= n; i += 8)
        {
            s0 += a[i] + a[i + 4]; s1 += a[i + 1] + a[i + 5];
            s2 += a[i + 2] + a[i + 6]; s3 += a[i + 3] + a[i + 7];
        }
        _sink += s0 + s1 + s2 + s3;
        return (long)i * 8;
    }

    static double ParRun(long[][] arrs, Func<long[], long> op)
    {
        int n = arrs.Length;
        var ready = new CountdownEvent(n);
        var go = new ManualResetEventSlim(false);
        long bytes = 0;
        var ths = new Thread[n];
        for (int t = 0; t < n; t++)
        {
            int ti = t;
            ths[t] = new Thread(() => { ready.Signal(); go.Wait(); Interlocked.Add(ref bytes, op(arrs[ti])); }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            ths[t].Start();
        }
        ready.Wait();
        var sw = Stopwatch.StartNew();
        go.Set();
        foreach (var th in ths) th.Join();
        sw.Stop();
        return bytes / sw.Elapsed.TotalSeconds / 1e9;
    }

    /// <summary>Propusnost memorije (GB/s) za čitanje, pisanje i kopiranje – sve jezgre, najbolji od 3 pokušaja.</summary>
    public static void Bandwidth(PerfResult r, Func<bool> cancel)
    {
        int threads = Math.Max(1, Math.Min(Environment.ProcessorCount, 16));
        long total = Math.Max(128L << 20, Math.Min(1L << 30, (long)(AvailPhys() * 0.25)));
        if (IntPtr.Size == 4) total = Math.Min(total, 256L << 20);
        int per = (int)(total / threads / 8);
        per -= per % 64;
        var arrs = new long[threads][];
        try
        {
            for (int t = 0; t < threads; t++) { arrs[t] = new long[per]; for (int i = 0; i < per; i += 512) arrs[t][i] = i; }
            double rd = 0, wr = 0, cp = 0;
            for (int rep = 0; rep < 3 && !cancel(); rep++)
            {
                rd = Math.Max(rd, ParRun(arrs, ReadOp));
                wr = Math.Max(wr, ParRun(arrs, a => { Array.Clear(a, 0, a.Length); return a.Length * 8L; }));
                cp = Math.Max(cp, ParRun(arrs, a => { int h = a.Length / 2; Array.Copy(a, 0, a, h, h); return h * 8L; }));
            }
            r.RamRead = rd; r.RamWrite = wr; r.RamCopy = cp;
        }
        catch (OutOfMemoryException) { Log.Write("RAM bandwidth: nedovoljno memorije"); }
        finally { for (int t = 0; t < threads; t++) arrs[t] = null; GC.Collect(); }
    }

    /// <summary>Latencija (ns): nasumično skakanje kroz 64 MB, svaki korak čeka prethodni (nema keša koji pomaže).</summary>
    public static void Latency(PerfResult r)
    {
        try
        {
            const int lines = 1 << 20;            // 1M linija x 64 B = 64 MB
            var next = new int[lines * 16];
            var perm = new int[lines];
            for (int i = 0; i < lines; i++) perm[i] = i;
            var rnd = new Random(1234);
            for (int i = lines - 1; i > 0; i--) { int j = rnd.Next(i); int t = perm[i]; perm[i] = perm[j]; perm[j] = t; } // Sattolo → jedan veliki ciklus
            for (int i = 0; i < lines; i++) next[perm[i] * 16] = perm[(i + 1) % lines] * 16;
            int p = 0;
            for (int i = 0; i < 200_000; i++) p = next[p];
            const int steps = 3_000_000;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < steps; i++) p = next[p];
            sw.Stop();
            _sink += p;
            r.RamLatency = sw.Elapsed.TotalMilliseconds * 1e6 / steps;
        }
        catch (Exception ex) { Log.Write("RAM latencija: " + ex.Message); }
        finally { GC.Collect(); }
    }

    static long Pat(int pass, long g)
    {
        ulong h = (ulong)g * 0x9E3779B97F4A7C15UL;
        switch (pass % 3)
        {
            case 0: return (long)(h ^ 0x5555AAAA3C3CC3C3UL);
            case 1: return ~(long)(h ^ 0x5555AAAA3C3CC3C3UL);       // svi bitovi obrnuto – hvata "zaglavljene" bitove
            default: return (long)(((g & 1) == 0 ? 0x5555555555555555UL : 0xAAAAAAAAAAAAAAAAUL) ^ (h >> 32));
        }
    }

    /// <summary>Upiše uzorke u veliki dio slobodne memorije, pa SVE provjeri (upis cijelog bloka prije provjere → keš ne može sakriti grešku).</summary>
    public static void Integrity(PerfResult r, int pct, int passes, Action<double, string> progress, Func<bool> cancel, long maxBytes = long.MaxValue)
    {
        var chunks = new List<long[]>();
        const int chunkLongs = 4 * 1024 * 1024; // 32 MB
        try
        {
            long target = Math.Min(maxBytes, (long)(AvailPhys() * pct / 100.0));
            if (IntPtr.Size == 4) target = Math.Min(target, 1L << 30);
            long allocated = 0;
            while (allocated + chunkLongs * 8L <= target && !cancel())
            {
                try { chunks.Add(new long[chunkLongs]); allocated += chunkLongs * 8L; }
                catch (OutOfMemoryException) { break; }
                if (chunks.Count % 16 == 0) progress(0, $"Rezervišem memoriju… {Ui.FmtBytes(allocated)}");
            }
            r.RamTestedBytes = allocated;
            long errors = 0; string first = null;
            int nc = chunks.Count;
            if (nc == 0) return;
            long stepTotal = (long)passes * nc * 2, stepDone = 0;
            var po = new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };
            for (int pass = 0; pass < passes && !cancel(); pass++)
            {
                int ps = pass;
                System.Threading.Tasks.Parallel.For(0, nc, po, (ci, st) =>
                {
                    if (cancel()) { st.Stop(); return; }
                    var c = chunks[ci]; long b = (long)ci * chunkLongs;
                    for (int i = 0; i < c.Length; i++) c[i] = Pat(ps, b + i);
                    long d = Interlocked.Increment(ref stepDone);
                    if ((d & 7) == 0) progress((double)d / stepTotal, $"Prolaz {ps + 1}/{passes} · upis uzorka · greške: {Interlocked.Read(ref errors)}");
                });
                System.Threading.Tasks.Parallel.For(0, nc, po, (ci, st) =>
                {
                    if (cancel()) { st.Stop(); return; }
                    var c = chunks[ci]; long b = (long)ci * chunkLongs;
                    for (int i = 0; i < c.Length; i++)
                    {
                        long exp = Pat(ps, b + i);
                        if (c[i] != exp)
                        {
                            Interlocked.Increment(ref errors);
                            if (first == null) first = $"prolaz {ps + 1}, adresa ~{Ui.FmtBytes((b + i) * 8.0)}, očekivano {exp:X16}, pročitano {c[i]:X16}";
                        }
                    }
                    long d = Interlocked.Increment(ref stepDone);
                    if ((d & 7) == 0) progress((double)d / stepTotal, $"Prolaz {ps + 1}/{passes} · provjera · greške: {Interlocked.Read(ref errors)}");
                });
                if (!cancel()) r.RamPassesDone = pass + 1;
            }
            r.RamErrors = errors;
            r.RamFirstErr = first ?? "";
        }
        catch (Exception ex) { Log.Write("RAM provjera: " + ex.Message); }
        finally { chunks.Clear(); GC.Collect(); }
    }
}

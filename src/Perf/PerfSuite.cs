namespace LaptopTester;

class PerfPhase
{
    public string Key = "", Title = "", Detail = "", Area = "";
    public bool Failed;
    public int State;          // 0 čeka, 1 radi, 2 gotovo, 3 napomena, 4 problem, 5 preskočeno
    public double Progress;
    public TimeSpan Took;
}

class LiveSample
{
    public double T, Load = -1, Temp = -1, GHz = -1, Rate = -1, RatePct = -1;
    public string Phase = "";
    public BatteryLive Bat;
}

/// <summary>Vodi kompletnu analizu performansi kroz faze; radi u pozadinskoj niti.</summary>
sealed class PerfSuite
{
    public readonly PerfResult R = new();
    public readonly List<PerfPhase> Phases = new();
    public PerfProfile Prof;
    public bool DoCpu = true, DoStress = true, DoRam = true, DoGpu = true, DoCombo = true;
    public int StressSecOverride;

    volatile bool _cancel, _finished;
    public void Cancel() => _cancel = true;
    bool C() => _cancel;

    public event Action<PerfPhase> PhaseChanged;
    public event Action<LiveSample> Sampled;
    public event Action Finished;

    readonly List<LiveSample> _samples = new();
    volatile string _phase = "";
    CpuLoad _active;
    long _lastUnits; double _lastT;
    double _peakRate;
    int _tempFails;
    readonly Stopwatch _clock = new();

    public void Build()
    {
        void P(string key, string title, string area, bool on) => Phases.Add(new PerfPhase { Key = key, Title = title, Area = area, State = on ? 0 : 5 });
        P("sys", "Sistem i napajanje", "Napajanje", true);
        P("idle", "Mirovanje i pozadinski procesi", "Sistem", true);
        P("cpu", "Procesor – benchmark (1 i sve jezgre)", "Procesor", DoCpu);
        P("stress", "Procesor – dugotrajno opterećenje", "Hlađenje", DoStress);
        P("ram", "RAM – brzina, latencija, greške", "RAM", DoRam);
        P("gpu", "Grafika – benchmark, VRAM, stres", "Grafika", DoGpu);
        P("combo", "Procesor + grafika zajedno", "Hlađenje", DoCombo && DoGpu && Prof.ComboSec > 0);
        P("an", "Analiza i zaključak", "", true);
    }

    PerfPhase Ph(string k) => Phases.First(p => p.Key == k);
    void Set(PerfPhase p, int state, string detail = null, double prog = -1)
    {
        p.State = state;
        if (detail != null) p.Detail = detail;
        if (prog >= 0) p.Progress = prog;
        try { PhaseChanged?.Invoke(p); } catch { }
    }

    public void Run()
    {
        R.Profile = Prof.Name;
        R.Start = DateTime.Now;
        _clock.Start();
        var mon = new Thread(MonitorLoop) { IsBackground = true, Name = "perf-monitor" };
        mon.Start();
        try
        {
            foreach (var p in Phases)
            {
                if (p.State == 5) { Set(p, 5); continue; }
                if (_cancel && p.Key != "an") { Set(p, 5, "preskočeno (prekinuto)"); continue; }
                _phase = p.Key;
                var sw = Stopwatch.StartNew();
                Set(p, 1, "", 0);
                try
                {
                    switch (p.Key)
                    {
                        case "sys": PhaseSys(p); break;
                        case "idle": PhaseIdle(p); break;
                        case "cpu": PhaseCpu(p); break;
                        case "stress": PhaseStress(p); break;
                        case "ram": PhaseRam(p); break;
                        case "gpu": PhaseGpu(p); break;
                        case "combo": PhaseCombo(p); break;
                        case "an": PhaseAnalyze(p); break;
                    }
                }
                catch (Exception ex)
                {
                    Log.Write($"Perf faza {p.Key}: {ex}");
                    StopLoad();
                    p.Failed = R.Incomplete = true;
                    Set(p, 3, "Greška: " + ex.Message);
                    if (p.Key == "an") R.Findings.Add(new Finding(FSev.Warn, "Sistem", "Analiza nije dovršena", p.Detail));
                }
                p.Took = sw.Elapsed;
                if (p.State == 1) Set(p, _cancel && p.Key != "an" ? 5 : 2, null, 1);
            }
        }
        finally
        {
            _active?.Stop(); _active = null;
            _finished = true;
            R.End = DateTime.Now;
            R.Stopped = _cancel;
            try { Finished?.Invoke(); } catch { }
        }
    }

    // ------------------------------------------------------------------ praćenje uživo
    void MonitorLoop()
    {
        var lm = new LoadMeter();
        long lastBat = -10000;
        while (!_finished)
        {
            Thread.Sleep(1000);
            if (_finished) break;
            var s = new LiveSample { T = _clock.Elapsed.TotalSeconds, Phase = _phase, Load = lm.Read() };
            if (_tempFails < 3) { s.Temp = SysProbe.ReadTemp(); if (s.Temp < 0) _tempFails++; else _tempFails = 0; }
            var a = _active;
            if (a != null)
            {
                long u = a.Total();
                double dt = s.T - _lastT;
                if (_lastT > 0 && dt > 0.2) { s.Rate = (u - _lastUnits) / dt; if (s.Rate > _peakRate) _peakRate = s.Rate; s.RatePct = _peakRate > 0 ? s.Rate * 100 / _peakRate : -1; }
                _lastUnits = u; _lastT = s.T;
                s.GHz = a.AvgGHz();
            }
            else s.GHz = SysProbe.ReadWmiGHz();
            if (s.T * 1000 - lastBat >= 3000 && R.HasBattery)
            {
                lastBat = (long)(s.T * 1000);
                try { s.Bat = BatteryReader.ReadLive(); } catch { }
            }
            lock (_samples) _samples.Add(s);
            try { Sampled?.Invoke(s); } catch { }
        }
    }

    List<LiveSample> SamplesOf(string phase) { lock (_samples) return _samples.Where(s => s.Phase == phase).ToList(); }

    void StartLoad(int threads, ThreadPriority pr)
    {
        _lastUnits = 0; _lastT = 0; _peakRate = 0;
        var l = new CpuLoad(threads);
        _active = l;
        l.Start(pr);
    }
    CpuLoad StopLoad() { var l = _active; _active = null; l?.Stop(); Thread.Sleep(200); return l; }

    void Wait(int sec, PerfPhase p, Func<double, string> text)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < sec && !_cancel)
        {
            Thread.Sleep(250);
            double f = sw.Elapsed.TotalSeconds / sec;
            Set(p, 1, text(sw.Elapsed.TotalSeconds), f);
        }
    }

    // ------------------------------------------------------------------ faze
    void PhaseSys(PerfPhase p)
    {
        SysProbe.ReadPower(R);
        R.LogicalOs = Environment.ProcessorCount;
        foreach (var c in Wmi.Query("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor"))
        {
            R.Cores += (int)Wmi.Long(c, "NumberOfCores");
            R.LogicalWmi += (int)Wmi.Long(c, "NumberOfLogicalProcessors");
            if (R.CpuName.Length == 0) R.CpuName = Ui.CleanName(Wmi.Str(c, "Name"));
            if (R.BaseGHz <= 0) R.BaseGHz = Wmi.Long(c, "MaxClockSpeed") / 1000.0;
        }
        if (R.CpuName.Length == 0) R.CpuName = App.Hw?.Get("Cpu") ?? "";
        if (App.Hw != null && long.TryParse(App.Hw.Get("CpuBaseMHz"), out long mhz) && mhz > 0) R.BaseGHz = mhz / 1000.0;
        if (R.Cores == 0) R.Cores = Math.Max(1, Environment.ProcessorCount / 2);
        if (R.LogicalWmi == 0) R.LogicalWmi = Environment.ProcessorCount;
        R.Simd = Environment.Is64BitProcess;   // RyuJIT x64 ubrzava Vector4 (SSE)
        R.SimdBits = 128;
        MemBench.ReadConfig(R);
        foreach (var v in Wmi.Query("SELECT Name, AdapterRAM FROM Win32_VideoController"))
        {
            string n = Wmi.Str(v, "Name");
            if (n.Length == 0) continue;
            R.GpuNames.Add(n);
            string l = n.ToLowerInvariant();
            bool discrete = l.Contains("nvidia") || l.Contains("geforce") || l.Contains("quadro") || l.Contains("radeon rx") || l.Contains("radeon pro") || l.Contains("firepro") || System.Text.RegularExpressions.Regex.IsMatch(l, @"arc\(tm\) a\d|arc a\d");
            if (discrete && R.DiscreteGpu.Length == 0) R.DiscreteGpu = n;
        }
        R.HasTempSensor = SysProbe.ReadTemp() > 0;
        Set(p, 1, $"{R.CpuName} · {(R.AcOnline ? "na punjaču" : "NA BATERIJI")}" + (R.PowerPlan.Length > 0 ? " · " + R.PowerPlan : ""), 1);
    }

    void PhaseIdle(PerfPhase p)
    {
        Set(p, 1, "Mjerim opterećenje i temperaturu bez rada…", 0);
        var t = new Thread(() => R.TopProcs = SysProbe.TopProcesses(Prof.IdleSec * 1000)) { IsBackground = true };
        t.Start();
        Wait(Prof.IdleSec, p, s => $"Mjerim mirovanje… {s:0} / {Prof.IdleSec} s");
        t.Join(5000);
        var ss = SamplesOf("idle");
        var loads = ss.Where(x => x.Load >= 0).Select(x => x.Load).ToList();
        var temps = ss.Where(x => x.Temp > 0).Select(x => x.Temp).ToList();
        var ghz = ss.Where(x => x.GHz > 0).Select(x => x.GHz).ToList();
        if (loads.Count > 0) R.IdleLoad = loads.Skip(loads.Count > 2 ? 1 : 0).DefaultIfEmpty(loads[0]).Average();
        if (temps.Count > 0) R.IdleTemp = temps.Average();
        if (ghz.Count > 0) R.IdleGHz = ghz.Average();
        Set(p, 1, $"Opterećenje {(R.IdleLoad >= 0 ? R.IdleLoad.ToString("0") + " %" : "n/d")} · temperatura {(R.IdleTemp > 0 ? R.IdleTemp.ToString("0") + " °C" : "n/d")}" +
                  (R.TopProcs.Count > 0 ? " · najviše: " + R.TopProcs[0].name : ""));
    }

    void PhaseCpu(PerfPhase p)
    {
        var defs = CpuBench.Defs();
        var g1 = new List<double>(); var gN = new List<double>();
        int n = Environment.ProcessorCount, i = 0;
        foreach (var d in defs)
        {
            if (_cancel) return;
            var item = new CpuBenchItem { Name = d.Name, Unit = d.Unit, Explain = d.Explain, Ref = d.Ref };
            Set(p, 1, $"{d.Name} – jedna jezgra…", (double)i / (defs.Count * 2));
            item.Single = CpuBench.Run(d, 1, Prof.BenchSingleMs, g1, C);
            i++;
            Set(p, 1, $"{d.Name} – sve jezgre ({n})…", (double)i / (defs.Count * 2));
            item.Multi = CpuBench.Run(d, n, Prof.BenchMultiMs, gN, C);
            i++;
            R.Bench.Add(item);
        }
        R.SingleScore = CpuBench.Score(R.Bench.Select(b => (b.Single, b.Ref)));
        R.MultiScore = CpuBench.Score(R.Bench.Select(b => (b.Multi, b.Ref)));
        if (g1.Count > 0) R.SingleGHz = g1.Max();
        if (gN.Count > 0) { var s = gN.OrderBy(x => x).ToList(); R.MultiGHz = s[s.Count / 2]; }
        Set(p, 1, $"{R.SingleScore:0} bodova (1 jezgra) · {R.MultiScore:0} bodova (sve jezgre)" + (R.SingleGHz > 0 ? $" · do {R.SingleGHz:0.00} GHz" : ""));
    }

    void PhaseStress(PerfPhase p)
    {
        int sec = StressSecOverride > 0 ? StressSecOverride : Prof.StressSec;
        R.StressSec = sec; R.StressRan = true;
        StartLoad(Environment.ProcessorCount, ThreadPriority.BelowNormal);
        Wait(sec, p, s =>
        {
            var last = SamplesOf("stress").LastOrDefault();
            return $"{(int)s / 60}:{(int)s % 60:00} / {sec / 60}:{sec % 60:00}" +
                   (last != null && last.RatePct > 0 ? $" · brzina {last.RatePct:0} %" : "") +
                   (last != null && last.Temp > 0 ? $" · {last.Temp:0} °C" : "") +
                   (last != null && last.GHz > 0 ? $" · {last.GHz:0.00} GHz" : "") +
                   $" · greške: {_active?.Errors ?? 0}";
        });
        var l = StopLoad();
        R.CpuErrors = l?.Errors ?? 0;
        R.CpuUnitsChecked = l?.Total() ?? 0;
        if (_cancel) R.StressSec = (int)SamplesOf("stress").Count;
        var ss = SamplesOf("stress").Where(x => x.Rate > 0).ToList();
        if (ss.Count >= 4)
        {
            var rates = ss.Select(x => x.Rate).ToList();
            double peak = 0;
            int lim = Math.Min(rates.Count, 30);
            for (int k = 0; k + 3 <= lim; k++) peak = Math.Max(peak, rates.Skip(k).Take(3).Average());
            if (peak <= 0) peak = rates.Max();
            var tail = rates.Skip((int)(rates.Count * 0.75)).ToList();
            if (tail.Count == 0) tail = rates;
            R.StressPeak = peak; R.StressEnd = tail.Average();
            R.Sustained = Math.Min(1.0, R.StressEnd / peak);
            R.SerThroughput = rates.Select(x => (float)(x * 100 / peak)).ToList();
        }
        var all = SamplesOf("stress");
        var temps = all.Where(x => x.Temp > 0).Select(x => x.Temp).ToList();
        if (temps.Count > 0)
        {
            R.MaxTemp = temps.Max();
            R.EndTemp = temps.Skip((int)(temps.Count * 0.75)).DefaultIfEmpty(temps.Last()).Average();
            R.SerTemp = temps.Select(x => (float)x).ToList();
            R.TempStuck = R.IdleTemp > 0 && R.MaxTemp - R.IdleTemp < 2.5 && temps.Select(x => Math.Round(x)).Distinct().Count() <= 2 && temps.Count >= 10;
        }
        var gh = all.Where(x => x.GHz > 0).Select(x => x.GHz).ToList();
        if (gh.Count >= 3)
        {
            R.GHzStart = gh.Take(Math.Min(6, gh.Count)).Average();
            R.GHzEnd = gh.Skip((int)(gh.Count * 0.75)).DefaultIfEmpty(gh.Last()).Average();
            R.GHzMin = gh.Min();
            R.SerGHz = gh.Select(x => (float)x).ToList();
        }
        var bats = all.Where(x => x.Bat != null).Select(x => x.Bat).ToList();
        if (R.AcOnline && bats.Any(b => !b.AcOnline && !b.NoBattery)) R.AcLost = true;
        var drains = bats.Where(b => b.AcOnline && b.Discharging && b.RateMW < -2000).ToList();
        if (drains.Count >= 2) { R.DrainOnAc = true; R.WorstDrainMW = drains.Min(b => b.RateMW); }
        Set(p, 1, (R.Sustained > 0 ? $"održivost {R.Sustained * 100:0} %" : "") + (R.MaxTemp > 0 ? $" · maks. {R.MaxTemp:0} °C" : "") + $" · greške: {R.CpuErrors}");
    }

    void PhaseRam(PerfPhase p)
    {
        R.RamRan = true;
        Set(p, 1, "Brzina čitanja/pisanja…", 0.02);
        MemBench.Bandwidth(R, C);
        if (_cancel) return;
        Set(p, 1, $"Čitanje {R.RamRead:0.0} GB/s · mjerim latenciju…", 0.08);
        MemBench.Latency(R);
        if (_cancel) return;
        MemBench.Integrity(R, Prof.RamPct, Prof.RamPasses, (f, t) => Set(p, 1, t, 0.1 + f * 0.9), C);
        Set(p, 1, $"{R.RamRead:0.0} GB/s · {R.RamLatency:0} ns · provjereno {Ui.FmtBytes(R.RamTestedBytes)} · greške: {R.RamErrors}");
    }

    int VramFor(bool discrete)
    {
        long mb = Prof.VramMB;
        if (discrete)
        {
            foreach (var v in Wmi.Query("SELECT Name, AdapterRAM FROM Win32_VideoController"))
                if (Wmi.Str(v, "Name") == R.DiscreteGpu) { long ram = Wmi.Long(v, "AdapterRAM"); if (ram > 0) mb = Math.Min(mb, ram / 1048576 / 2); }
        }
        else if (R.RamVisible > 0) mb = Math.Min(mb, R.RamVisible / 1048576 / 8);
        return (int)Math.Max(64, mb);
    }

    void PhaseGpu(PerfPhase p)
    {
        using var gb = new GpuBench();
        gb.Start();
        bool hybrid = R.DiscreteGpu.Length > 0 && R.GpuNames.Count >= 2;
        if (hybrid)
        {
            int d1 = Math.Max(20, Prof.GpuSec / 4);
            Set(p, 1, "Integrisana grafika – pokrećem preglednik…", 0);
            R.Gpu.Add(gb.Run("integrisana", "Test grafike – integrisana", d1, 0, 1, C, (f, t) => Set(p, 1, "Integrisana: " + t, f * 0.25)));
            if (_cancel) return;
            Set(p, 1, "Diskretna grafika – pokrećem preglednik…", 0.25);
            R.Gpu.Add(gb.Run("diskretna", "Test grafike – diskretna (visoke performanse)", Prof.GpuSec, VramFor(true), 2, C, (f, t) => Set(p, 1, "Diskretna: " + t, 0.25 + f * 0.75)));
        }
        else
        {
            bool disc = R.DiscreteGpu.Length > 0;
            R.Gpu.Add(gb.Run(disc ? "diskretna" : "grafika", "Test grafike", Prof.GpuSec, VramFor(disc), 0, C, (f, t) => Set(p, 1, t, f)));
        }
        var last = R.Gpu.LastOrDefault();
        if (last != null)
            Set(p, 1, last.Ran ? $"{Ui.CleanName(last.Renderer)} · {(last.Score > 0 ? last.Score.ToString("0") + " bodova" : "")}" + (last.Sustained > 0 ? $" · održivost {Math.Min(100, last.Sustained * 100):0} %" : "") +
                                 $" · greške: {last.HashErrors + last.VramErrors}" : "Nije izvršeno: " + last.Error);
    }

    void PhaseCombo(PerfPhase p)
    {
        using var gb = new GpuBench();
        gb.Start();
        int threads = Math.Max(1, Environment.ProcessorCount - 1);
        bool hybrid = R.DiscreteGpu.Length > 0 && R.GpuNames.Count >= 2;
        StartLoad(threads, ThreadPriority.BelowNormal);
        var g = gb.Run("CPU+GPU", "Procesor + grafika zajedno", Prof.ComboSec, 0, hybrid ? 2 : 0, C, (f, t) =>
        {
            var last = SamplesOf("combo").LastOrDefault();
            Set(p, 1, t + (last != null && last.Temp > 0 ? $" · CPU {last.Temp:0} °C" : ""), f);
        });
        var l = StopLoad();
        R.ComboGpu = g;
        R.ComboRan = g.Ran;
        R.ComboErrors = l?.Errors ?? 0;
        var ss = SamplesOf("combo");
        var rates = ss.Where(x => x.Rate > 0).Select(x => x.Rate).ToList();
        if (rates.Count >= 6 && R.StressEnd > 0)
        {
            double comboEnd = rates.Skip(rates.Count / 2).Average() * Environment.ProcessorCount / threads;
            R.ComboCpuVsAlone = Math.Min(1.2, comboEnd / R.StressEnd);
        }
        var temps = ss.Where(x => x.Temp > 0).Select(x => x.Temp).ToList();
        if (temps.Count > 0) R.ComboMaxTemp = temps.Max();
        Set(p, 1, g.Ran ? $"GPU {(g.Score > 0 ? g.Score.ToString("0") : "–")} bod. · CPU {(R.ComboCpuVsAlone > 0 ? (R.ComboCpuVsAlone * 100).ToString("0") + " %" : "–")}" + (R.ComboMaxTemp > 0 ? $" · maks. {R.ComboMaxTemp:0} °C" : "") + $" · greške: {R.ComboErrors}"
                         : "Nije izvršeno: " + g.Error);
    }

    void PhaseAnalyze(PerfPhase p)
    {
        R.Stopped = _cancel;
        foreach (var ph in Phases.Where(x => x.State == 2))
        {
            bool missing = ph.Key switch
            {
                "cpu" => R.MultiScore <= 0 || R.SingleScore <= 0 || R.Bench.Any(b => b.Single <= 0 || b.Multi <= 0),
                "stress" => R.CpuUnitsChecked <= 0,
                "ram" => R.RamRead <= 0 || R.RamWrite <= 0 || R.RamLatency <= 0 || R.RamTestedBytes <= 0 || R.RamPassesDone < Prof.RamPasses,
                "gpu" => R.Gpu.Count == 0 || R.Gpu.Any(g => !g.Ran || g.Aborted || g.Error.Length > 0 || g.Score <= 0),
                "combo" => !R.ComboRan || R.ComboGpu.Error.Length > 0 || R.ComboGpu.Score <= 0,
                _ => false
            };
            if (missing)
            {
                R.Incomplete = ph.Failed = true;
                Set(ph, 3, "Nepotpuno mjerenje • " + ph.Detail);
            }
        }
        PerfAnalyzer.CompareHistory(R);
        PerfAnalyzer.Analyze(R);
        foreach (var failed in Phases.Where(x => x.Failed))
            R.Findings.Add(new Finding(FSev.Warn, failed.Area, failed.Title + " • nepotpuno", failed.Detail));
        if (!_cancel && !R.Incomplete)
        {
            ServiceComparison.Update(R);
            PerfAnalyzer.SaveHistory(R);
        }
        // obojeni status svake faze prema nalazima
        foreach (var ph in Phases.Where(x => x.State == 2 && x.Area.Length > 0))
        {
            var areas = ph.Key switch
            {
                "sys" => new[] { "Napajanje" }, "idle" => new[] { "Sistem" }, "cpu" => new[] { "Procesor" }, "stress" => new[] { "Hlađenje", "Napajanje" },
                "ram" => new[] { "RAM" }, "gpu" => new[] { "Grafika" }, _ => new[] { "Hlađenje" }
            };
            var sev = R.Findings.Where(f => areas.Contains(f.Area)).Select(f => f.Sev).DefaultIfEmpty(FSev.Ok).Max();
            ph.State = sev == FSev.Bad ? 4 : sev == FSev.Warn ? 3 : 2;
            try { PhaseChanged?.Invoke(ph); } catch { }
        }
        Set(p, 1, PerfAnalyzer.Verdict(R.Verdict) + $" · {R.Findings.Count(f => f.Sev >= FSev.Warn)} napomena/problema", 1);
    }
}

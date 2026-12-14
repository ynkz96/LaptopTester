namespace LaptopTester;

class PerfPage : Page
{
    // CPU
    readonly Label _load = Ui.Lbl("–", Theme.Big), _freq = Ui.Lbl("–", Theme.Big), _temp = Ui.Lbl("–", Theme.Big), _time = Ui.Lbl("–", Theme.Big);
    readonly Label _cpuSum = Ui.Lbl("", Theme.Base, Theme.Text, false);
    readonly ComboBox _dur = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Base, Width = 150 };
    readonly MiniChart _chart = new() { Max = 100, Capacity = 300 };
    MiniChart.Series _sLoad, _sTemp, _sFreq;
    readonly UiButton _cpuBtn;
    readonly WinTimer _mon = new() { Interval = 1000 };
    volatile bool _stress;
    DateTime _stressStart; TimeSpan _stressDur;
    long _pIdle, _pKern, _pUser;
    double _maxTemp, _freqEarly, _freqMinLate = double.MaxValue, _freqSum; int _freqN;
    double _lastGHz = -1, _lastTemp = -1, _baseGHz;
    bool _wmiBusy;
    string _cpuResult = "";

    // RAM
    readonly Meter _ramProg = new() { Height = 18, BarColor = Theme.Accent };
    readonly Label _ramInfo = Ui.Lbl("", Theme.Base, Theme.Muted, false), _ramStatus = Ui.Lbl("", Theme.H3, Theme.Text, false);
    readonly UiButton _ramBtn;
    volatile bool _ramRun;
    string _ramResult = "";

    public PerfPage()
    {
        Subtitle = "CPU stres test (temperatura, frekvencija, throttling) i brza provjera RAM memorije";
        // ---- CPU kartica
        var cpu = new Card("CPU stres test", "opterećuje sve jezgre 100 % – prati temperaturu i da li frekvencija pada (throttling)");
        var stats = new TableLayoutPanel { ColumnCount = 4, RowCount = 2, BackColor = Color.White };
        for (int i = 0; i < 4; i++) stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        stats.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(20)));
        stats.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(36)));
        string[] caps = { "OPTEREĆENJE", "FREKVENCIJA", "TEMPERATURA", "VRIJEME" };
        for (int i = 0; i < 4; i++) stats.Controls.Add(Ui.Lbl(caps[i], Theme.SmallBold, Theme.Muted), i, 0);
        stats.Controls.Add(_load, 0, 1); stats.Controls.Add(_freq, 1, 1); stats.Controls.Add(_temp, 2, 1); stats.Controls.Add(_time, 3, 1);
        var ctr = Ui.Flow(); ctr.Height = Theme.S(46);
        _dur.Items.AddRange(new object[] { "1 minuta", "3 minute", "5 minuta", "10 minuta", "30 minuta" });
        _dur.SelectedIndex = 1;
        var dl = Ui.Lbl("Trajanje:", Theme.Base, Theme.Muted); dl.Margin = new Padding(0, Theme.S(10), Theme.S(4), 0);
        _dur.Margin = new Padding(0, Theme.S(6), Theme.S(10), 0);
        _cpuBtn = new UiButton("▶  Pokreni stres test", BtnKind.Primary, ToggleStress) { MinimumSize = new Size(Theme.S(190), Theme.S(38)) };
        ctr.Controls.Add(dl); ctr.Controls.Add(_dur); ctr.Controls.Add(_cpuBtn);
        _cpuSum.Height = Theme.S(40);
        _sLoad = _chart.Add("Opterećenje %", Theme.Accent);
        _sTemp = _chart.Add("Temperatura °C", Theme.Fail);
        _sFreq = _chart.Add("Frekvencija (% od maks.)", Theme.Ok);
        var cpuStrip = new ResultStrip("cpu", "CPU:") { DetailsProvider = () => _cpuResult };
        Ui.AddFill(cpu, _chart);
        Ui.AddTop(cpu, stats, Theme.S(60));
        Ui.AddTop(cpu, ctr);
        Ui.AddTop(cpu, _cpuSum);
        Ui.AddBottom(cpu, cpuStrip);

        // ---- RAM kartica
        var ram = new Card("RAM test", "upisuje i provjerava uzorke u slobodnoj memoriji (user-mode)");
        _ramInfo.Height = Theme.S(64);
        _ramBtn = new UiButton("▶  Pokreni RAM test", BtnKind.Primary, ToggleRam) { MinimumSize = new Size(Theme.S(190), Theme.S(38)) };
        var rb = Ui.Flow(true); rb.Height = Theme.S(48); rb.Controls.Add(_ramBtn);
        rb.Controls.Add(new UiButton("Windows test memorije", BtnKind.Ghost, () => App.Launch("mdsched.exe")));
        _ramStatus.Height = Theme.S(56);
        var note = Ui.Lbl("Napomena: ovo je brza provjera iz Windowsa (testira ~70 % slobodne RAM). Za temeljit test koristite Windows dijagnostiku memorije (restart) ili MemTest86.", Theme.Small, Theme.Muted, false);
        note.Height = Theme.S(48);
        var ramStrip = new ResultStrip("ram", "RAM:") { DetailsProvider = () => _ramResult };
        _ramProg.Dock = DockStyle.Top;
        Ui.AddTop(ram, _ramInfo);
        Ui.AddTop(ram, rb);
        Ui.AddTop(ram, _ramProg, Theme.S(18));
        Ui.AddTop(ram, Ui.Gap(8));
        Ui.AddTop(ram, _ramStatus);
        Ui.AddTop(ram, note);
        Ui.AddBottom(ram, ramStrip);

        Ui.AddFill(this, cpu);
        Ui.AddRight(this, ram, Theme.S(440));
        Ui.AddRight(this, Ui.Gap(12));
        _mon.Tick += (s, e) => MonitorTick();
    }

    public override void OnActivated()
    {
        if (App.Hw != null && long.TryParse(App.Hw.Get("CpuBaseMHz"), out long mhz)) _baseGHz = mhz / 1000.0;
        UpdateRamInfo();
        try { Native.GetSystemTimes(out _pIdle, out _pKern, out _pUser); } catch { }
        _mon.Start();
    }
    public override void OnDeactivated() { if (!_stress && !_ramRun) _mon.Stop(); }

    void UpdateRamInfo()
    {
        var m = new Native.MEMORYSTATUSEX();
        try { Native.GlobalMemoryStatusEx(m); } catch { }
        _ramInfo.Text = $"Ukupno: {Ui.FmtBytes(m.ullTotalPhys)}   ·   Slobodno: {Ui.FmtBytes(m.ullAvailPhys)}   ·   Zauzeto: {m.dwMemoryLoad} %\n{App.Hw?.Get("Ram")}  {(App.Hw?.Get("RamDetail").Length > 0 ? "(" + App.Hw.Get("RamDetail") + ")" : "")}";
    }

    double CpuUsage()
    {
        try
        {
            Native.GetSystemTimes(out long idle, out long kern, out long user);
            long di = idle - _pIdle, dk = kern - _pKern, du = user - _pUser;
            _pIdle = idle; _pKern = kern; _pUser = user;
            long total = dk + du;
            return total <= 0 ? 0 : Math.Max(0, Math.Min(100, (total - di) * 100.0 / total));
        }
        catch { return 0; }
    }

    void MonitorTick()
    {
        double load = CpuUsage();
        _load.Text = $"{load:0} %";
        _chart.Push(_sLoad, (float)load);
        if (!_wmiBusy)
        {
            _wmiBusy = true;
            Task.Run(() =>
            {
                double ghz = -1, temp = -1;
                var pi = Wmi.First("SELECT PercentProcessorPerformance, ProcessorFrequency FROM Win32_PerfFormattedData_Counters_ProcessorInformation WHERE Name='_Total'");
                if (pi != null)
                {
                    double perf = Wmi.Long(pi, "PercentProcessorPerformance"), f = Wmi.Long(pi, "ProcessorFrequency");
                    if (perf > 0 && f > 0) ghz = f * perf / 100.0 / 1000.0;
                }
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
                _lastGHz = ghz; _lastTemp = temp;
                _wmiBusy = false;
            });
        }
        if (_lastGHz > 0)
        {
            _freq.Text = $"{_lastGHz:0.00} GHz";
            double maxRef = Math.Max(_baseGHz, Math.Max(_freqEarly, _lastGHz));
            if (maxRef > 0) _chart.Push(_sFreq, (float)Math.Min(100, _lastGHz * 100 / maxRef));
        }
        else _freq.Text = _baseGHz > 0 ? $"osnov. {_baseGHz:0.00}" : "n/d";
        if (_lastTemp > 0)
        {
            _temp.Text = $"{_lastTemp:0} °C";
            _temp.ForeColor = _lastTemp >= 95 ? Theme.Fail : _lastTemp >= 85 ? Theme.Warn : Theme.Text;
            _chart.Push(_sTemp, (float)_lastTemp);
        }
        else _temp.Text = "n/d";

        if (_stress)
        {
            var el = DateTime.Now - _stressStart;
            _time.Text = $"{(int)el.TotalMinutes}:{el.Seconds:00} / {(int)_stressDur.TotalMinutes}:00";
            if (_lastTemp > 0) _maxTemp = Math.Max(_maxTemp, _lastTemp);
            if (_lastGHz > 0)
            {
                if (el.TotalSeconds < 15) _freqEarly = Math.Max(_freqEarly, _lastGHz);
                else { _freqMinLate = Math.Min(_freqMinLate, _lastGHz); _freqSum += _lastGHz; _freqN++; }
            }
            if (el >= _stressDur) StopStress();
        }
        if (_ramRun) UpdateRamInfo();
    }

    void ToggleStress() { if (_stress) StopStress(); else StartStress(); }

    void StartStress()
    {
        int[] mins = { 1, 3, 5, 10, 30 };
        _stressDur = TimeSpan.FromMinutes(mins[Math.Max(0, _dur.SelectedIndex)]);
        _stressStart = DateTime.Now;
        _maxTemp = 0; _freqEarly = 0; _freqMinLate = double.MaxValue; _freqSum = 0; _freqN = 0;
        _stress = true;
        _cpuBtn.Text = "■  Zaustavi"; _cpuBtn.Kind = BtnKind.Danger;
        _cpuSum.Text = $"Stres test radi na {Environment.ProcessorCount} niti… Pratite temperaturu i ventilator.";
        _cpuSum.ForeColor = Theme.Text;
        _chart.ClearData();
        for (int t = 0; t < Environment.ProcessorCount; t++)
        {
            var th = new Thread(() =>
            {
                double x = 1.0001, y = 0;
                while (_stress)
                {
                    for (int i = 0; i < 2_000_000; i++) { x = x * 1.0000001 + Math.Sqrt(i + y); y = x % 7.3; }
                }
                GC.KeepAlive(y);
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            th.Start();
        }
        _mon.Start();
    }

    void StopStress()
    {
        if (!_stress) return;
        _stress = false;
        _cpuBtn.Text = "▶  Pokreni stres test"; _cpuBtn.Kind = BtnKind.Primary;
        var el = DateTime.Now - _stressStart;
        double avg = _freqN > 0 ? _freqSum / _freqN : 0;
        bool throttle = _freqEarly > 0 && _freqMinLate < double.MaxValue && _freqMinLate < _freqEarly * 0.6;
        var parts = new List<string> { $"Trajanje {(int)el.TotalMinutes} min {el.Seconds} s" };
        if (_maxTemp > 0) parts.Add($"maks. temperatura {_maxTemp:0} °C");
        if (avg > 0) parts.Add($"prosj. frekvencija {avg:0.00} GHz (početna {_freqEarly:0.00}, min {_freqMinLate:0.00})");
        parts.Add(throttle ? "MOGUĆ THERMAL THROTTLING (frekvencija pala >40 %)" : "bez značajnog throttlinga");
        _cpuResult = string.Join(", ", parts);
        _cpuSum.Text = "Rezultat: " + _cpuResult;
        _cpuSum.ForeColor = throttle || _maxTemp >= 98 ? Theme.Warn : Theme.Ok;
        _time.Text = "gotovo";
    }

    void ToggleRam()
    {
        if (_ramRun) { _ramRun = false; return; }
        _ramRun = true;
        _ramBtn.Text = "■  Zaustavi"; _ramBtn.Kind = BtnKind.Danger;
        _ramStatus.ForeColor = Theme.Text;
        _ramStatus.Text = "Alociram memoriju…";
        _mon.Start();
        Task.Run(RamTest);
    }

    void UiRam(Action a) { if (!IsDisposed) BeginInvoke(a); }

    void RamTest()
    {
        var chunks = new List<long[]>();
        long errors = 0; string firstErr = null;
        var sw = Stopwatch.StartNew();
        try
        {
            var m = new Native.MEMORYSTATUSEX();
            Native.GlobalMemoryStatusEx(m);
            long target = (long)(m.ullAvailPhys * 0.7);
            if (IntPtr.Size == 4) target = Math.Min(target, 1L << 30);
            const int chunkLongs = 8 * 1024 * 1024; // 64 MB
            long allocated = 0;
            while (allocated + chunkLongs * 8L <= target && _ramRun)
            {
                try { chunks.Add(new long[chunkLongs]); allocated += chunkLongs * 8L; }
                catch (OutOfMemoryException) { break; }
                if (chunks.Count % 8 == 0) { long a = allocated; UiRam(() => _ramStatus.Text = $"Alocirano {Ui.FmtBytes(a)}…"); }
            }
            long total = allocated * 4; // 2 prolaza x (upis + provjera)
            long done = 0;
            ulong[] seeds = { 0x5555AAAA5555AAAAUL, 0xA5A5A5A5C3C3C3C3UL };
            for (int pass = 0; pass < 2 && _ramRun; pass++)
            {
                ulong seed = seeds[pass];
                Parallel.ForEach(chunks, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, (c, st) =>
                {
                    if (!_ramRun) { st.Stop(); return; }
                    long baseIdx = (long)c.GetHashCode() << 24;
                    for (int i = 0; i < c.Length; i++) c[i] = (long)(seed ^ (ulong)(baseIdx + i) * 0x9E3779B97F4A7C15UL);
                    Interlocked.Add(ref done, c.Length * 8L);
                    for (int i = 0; i < c.Length; i++)
                    {
                        long exp = (long)(seed ^ (ulong)(baseIdx + i) * 0x9E3779B97F4A7C15UL);
                        if (c[i] != exp)
                        {
                            Interlocked.Increment(ref errors);
                            if (firstErr == null) firstErr = $"prolaz {pass + 1}, očekivano {exp:X16}, pročitano {c[i]:X16}";
                        }
                    }
                    Interlocked.Add(ref done, c.Length * 8L);
                    long d = Interlocked.Read(ref done);
                    UiRam(() => { _ramProg.Value = (double)d / total; _ramStatus.Text = $"Prolaz {pass + 1}/2 · {Ui.FmtBytes(d / 2)} provjereno · greške: {Interlocked.Read(ref errors)}"; });
                });
            }
            bool stopped = !_ramRun;
            long errs = errors;
            _ramResult = $"Testirano {Ui.FmtBytes(allocated)} x2 prolaza za {sw.Elapsed.TotalSeconds:0} s, greške: {errs}" + (firstErr != null ? $" ({firstErr})" : "") + (stopped ? " (prekinuto)" : "");
            UiRam(() =>
            {
                _ramProg.Value = stopped ? _ramProg.Value : 1;
                _ramStatus.Text = (errs == 0 ? (stopped ? "Prekinuto – bez grešaka do sada. " : "✔ Bez grešaka. ") : "✖ PRONAĐENE GREŠKE! ") + _ramResult;
                _ramStatus.ForeColor = errs == 0 ? Theme.Ok : Theme.Fail;
            });
        }
        catch (Exception ex) { UiRam(() => { _ramStatus.Text = "Greška: " + ex.Message; _ramStatus.ForeColor = Theme.Fail; }); }
        finally
        {
            chunks.Clear();
            GC.Collect();
            _ramRun = false;
            UiRam(() => { _ramBtn.Text = "▶  Pokreni RAM test"; _ramBtn.Kind = BtnKind.Primary; UpdateRamInfo(); });
        }
    }
}

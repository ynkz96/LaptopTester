using System.Net;
using System.Net.NetworkInformation;

namespace LaptopTester;

class BatteryPage : Page
{
    readonly FlowLayoutPanel _bats = new() { WrapContents = false, AutoScroll = true, BackColor = Theme.Bg };
    readonly Label _livePct = Ui.Lbl("–", Theme.Huge, Theme.Text);
    readonly Label _liveState = Ui.Lbl("", Theme.H3);
    readonly Label _liveRate = Ui.Lbl("", Theme.Base, Theme.Muted);
    readonly Meter _liveBar = new() { BarColor = Theme.Ok };
    readonly WinTimer _timer = new() { Interval = 2000 };
    readonly MiniChart _chart = new() { Max = 100, Capacity = 360 };
    MiniChart.Series _sPct;
    readonly Label _drain = Ui.Lbl("", Theme.Base, Theme.Text);
    DateTime? _drainStart; int _drainStartPct; long _drainStartMWh;
    readonly UiButton _drainBtn;

    public BatteryPage()
    {
        Subtitle = "Kapacitet, istrošenost, ciklusi i stanje punjenja u realnom vremenu";
        var live = new Card("Trenutno stanje");
        _livePct.Location = new Point(Theme.S(14), Theme.S(36));
        _liveState.Location = new Point(Theme.S(150), Theme.S(44));
        _liveRate.Location = new Point(Theme.S(150), Theme.S(72));
        _liveBar.Location = new Point(Theme.S(16), Theme.S(104));
        _liveBar.Size = new Size(Theme.S(380), Theme.S(14));
        _liveBar.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        live.Controls.Add(_livePct); live.Controls.Add(_liveState); live.Controls.Add(_liveRate); live.Controls.Add(_liveBar);
        live.Resize += (s, e) => _liveBar.Width = live.Width - Theme.S(32);

        var actions = new Card("Alati");
        var af = Ui.Flow(true);
        af.Controls.Add(new UiButton("Windows izvještaj o bateriji (powercfg)", BtnKind.Primary, GenerateReport));
        _drainBtn = new UiButton("▶ Test pražnjenja", BtnKind.Secondary, ToggleDrain);
        af.Controls.Add(_drainBtn);
        af.Controls.Add(new UiButton("Opcije napajanja", BtnKind.Secondary, () => App.Launch("powercfg.cpl")));
        af.Controls.Add(new UiButton("Postavke baterije", BtnKind.Ghost, () => App.Launch("ms-settings:batterysaver")));
        _drain.Margin = new Padding(Theme.S(3), Theme.S(8), 0, 0);
        _drain.MaximumSize = new Size(Theme.S(380), 0);
        af.Controls.Add(_drain);
        af.SetFlowBreak(af.Controls[af.Controls.Count - 2], true);
        Ui.AddFill(actions, af);

        var chartCard = new Card("Napunjenost (%) – zadnjih 12 min");
        _sPct = _chart.Add("Baterija %", Theme.Ok);
        Ui.AddFill(chartCard, _chart);

        var right = new Panel { BackColor = Theme.Bg };
        Ui.AddFill(right, chartCard);
        Ui.AddTop(right, live, Theme.S(140));
        Ui.AddTop(right, Ui.Gap(10));
        Ui.AddTop(right, actions, Theme.S(190));
        Ui.AddTop(right, Ui.Gap(10));

        var strip = new ResultStrip("battery", "Baterija:") { DetailsProvider = () => App.Hw == null ? "" : $"Zdravlje {App.Hw.Get("BatteryHealth")}, ciklusi {App.Hw.Get("BatteryCycles")}" + DrainText() };
        var left = new Panel { BackColor = Theme.Bg };
        Ui.AddFill(left, _bats);
        Ui.AddBottom(left, strip);
        Ui.AddBottom(left, Ui.Gap(10));

        Ui.AddFill(this, left);
        Ui.AddRight(this, right, Theme.S(430));
        Ui.AddRight(this, Ui.Gap(12));
        _timer.Tick += async (s, e) => await PollLive();
    }

    string DrainText()
    {
        if (_drainStart == null) return "";
        var live = BatteryReader.ReadLive();
        double hrs = (DateTime.Now - _drainStart.Value).TotalHours;
        if (hrs < 0.05) return "";
        double pctPerH = (_drainStartPct - live.Percent) / hrs;
        return pctPerH > 0 ? $"; pražnjenje {pctPerH:0.0} %/h (≈ {100 / pctPerH:0.0} h autonomije)" : "";
    }

    void ToggleDrain()
    {
        if (_drainStart == null)
        {
            var l = BatteryReader.ReadLive();
            if (l.AcOnline) { MessageBox.Show("Za test pražnjenja isključite punjač.", "Test pražnjenja", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            _drainStart = DateTime.Now; _drainStartPct = l.Percent; _drainStartMWh = l.RemainingMWh;
            _drainBtn.Text = "■ Zaustavi test pražnjenja";
            _drain.Text = $"Test pražnjenja pokrenut u {DateTime.Now:HH:mm} na {l.Percent} %. Ostavite laptop da radi (npr. video) 15+ min.";
        }
        else
        {
            _drain.Text = "Rezultat: " + DrainText().TrimStart(';', ' ');
            _drainStart = null;
            _drainBtn.Text = "▶ Test pražnjenja";
        }
    }

    public static void GenerateReport()
    {
        string serial = AppPaths.Safe(App.Hw?.Get("Serial") ?? "uredjaj", 30);
        string file = Path.Combine(AppPaths.ReportsDir, $"baterija_{serial}_{DateTime.Now:yyyyMMdd_HHmm}.html");
        App.Main?.Toast("Generišem izvještaj o bateriji…");
        Task.Run(() =>
        {
            Directory.CreateDirectory(AppPaths.ReportsDir);
            var r = Shell.Run(App.Sys32("powercfg.exe"), $"/batteryreport /output \"{file}\"", 60000);
            App.Main?.BeginInvoke((Action)(() =>
            {
                if (File.Exists(file)) { App.Launch(file); App.Main.Toast("Izvještaj o bateriji: " + file); }
                else MessageBox.Show("powercfg nije uspio:\n" + r.output, "Baterija", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }));
        });
    }

    public override void OnActivated() { _timer.Start(); _ = PollLive(); }
    public override void OnDeactivated() { if (_drainStart == null) _timer.Stop(); }

    async Task PollLive()
    {
        var l = await Task.Run(BatteryReader.ReadLive);
        if (IsDisposed) return;
        if (l.NoBattery) { _livePct.Text = "–"; _liveState.Text = "Baterija nije prisutna"; _liveState.ForeColor = Theme.Fail; return; }
        _livePct.Text = l.Percent >= 0 ? l.Percent + "%" : "?";
        _liveState.Text = l.AcOnline ? (l.Charging ? "Punjač priključen · puni se" : "Punjač priključen") : "Rad na bateriji";
        _liveState.ForeColor = l.AcOnline ? Theme.Ok : Theme.Warn;
        var parts = new List<string>();
        if (l.RateMW != 0) parts.Add((l.RateMW > 0 ? "punjenje " : "potrošnja ") + $"{Math.Abs(l.RateMW) / 1000.0:0.0} W");
        if (l.VoltageV > 0) parts.Add($"{l.VoltageV:0.00} V");
        if (l.RemainingMWh > 0) parts.Add($"{l.RemainingMWh / 1000.0:0.0} Wh preostalo");
        if (l.SecondsLeft > 0) parts.Add($"≈ {l.SecondsLeft / 3600} h {l.SecondsLeft / 60 % 60} min");
        _liveRate.Text = string.Join("  ·  ", parts);
        _liveBar.Value = l.Percent / 100.0;
        _liveBar.BarColor = l.Percent < 20 ? Theme.Fail : l.Percent < 50 ? Theme.Warn : Theme.Ok;
        if (l.Percent >= 0) _chart.Push(_sPct, l.Percent);
        if (_drainStart != null) _drain.Text = $"Test pražnjenja traje {(DateTime.Now - _drainStart.Value).TotalMinutes:0} min: {_drainStartPct} % → {l.Percent} %" + DrainText();
    }

    public override void OnHwLoaded()
    {
        _bats.Controls.Clear();
        var h = App.Hw;
        if (h.Batteries.Count == 0)
        {
            _bats.Controls.Add(Ui.Lbl("Baterija nije detektovana.", Theme.H2, Theme.Fail));
            return;
        }
        int i = 0;
        foreach (var b in h.Batteries)
        {
            var c = new Card(h.Batteries.Count > 1 ? $"Baterija {++i}" : "Baterija") { Size = new Size(Theme.S(440), Theme.S(420)), Margin = new Padding(0, 0, Theme.S(10), 0) };
            var hp = Ui.Lbl(b.HealthPct >= 0 ? $"{b.HealthPct:0} %" : "?", Theme.Huge, Theme.Fore(b.Level));
            hp.Location = new Point(Theme.S(14), Theme.S(40));
            var hl = Ui.Lbl("zdravlje baterije" + (b.HealthPct >= 0 ? (b.HealthPct >= 80 ? " – dobro" : b.HealthPct >= 60 ? " – prosječno" : " – za zamjenu") : ""), Theme.Base, Theme.Muted);
            hl.Location = new Point(Theme.S(16), Theme.S(92));
            var m = new Meter { Location = new Point(Theme.S(16), Theme.S(118)), Size = new Size(Theme.S(408), Theme.S(16)), Value = Math.Max(0, b.HealthPct) / 100.0, BarColor = Theme.Fore(b.Level == Lvl.Normal ? Lvl.Muted : b.Level) };
            var kv = new KvList { Location = new Point(Theme.S(10), Theme.S(146)), Size = new Size(Theme.S(420), Theme.S(260)), HeaderStyle = ColumnHeaderStyle.None };
            var sec = new InfoSection("Detalji");
            sec.Add("Model", b.Name); sec.Add("Proizvođač", b.Manufacturer); sec.Add("Serijski broj", b.Serial);
            sec.Add("Hemija", b.Chemistry); sec.Add("Datum proizvodnje", b.ManufactureDate);
            if (b.DesignMWh > 0) sec.Add("Projektovani kapacitet", $"{b.DesignMWh / 1000.0:0.00} Wh");
            if (b.FullMWh > 0) sec.Add("Puni kapacitet sada", $"{b.FullMWh / 1000.0:0.00} Wh");
            if (b.WearPct >= 0) sec.Add("Istrošenost", $"{b.WearPct:0.0} %", b.Level);
            if (b.Cycles != null) sec.Add("Ciklusi punjenja", b.Cycles.ToString());
            sec.Add("Izvor podataka", b.Source);
            kv.SetSections(new[] { sec });
            kv.ShowGroups = false;
            c.Controls.Add(hp); c.Controls.Add(hl); c.Controls.Add(m); c.Controls.Add(kv);
            _bats.Controls.Add(c);
        }
    }
}

class NetworkPage : Page
{
    readonly ListView _adapters = new() { View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None, Font = Theme.Base, HeaderStyle = ColumnHeaderStyle.Nonclickable };
    readonly ListView _nets = new() { View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None, Font = Theme.Base, HeaderStyle = ColumnHeaderStyle.Nonclickable };
    readonly WrapLabel _wifi = new("", Theme.Bold, Theme.Text) { MinLines = 2, Padding = new Padding(0, 0, 0, Theme.S(4)) };
    readonly TextBox _out = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = Theme.Mono, BorderStyle = BorderStyle.None, BackColor = Color.White };
    bool _busy;

    public NetworkPage()
    {
        Subtitle = "Mrežni adapteri, WiFi mreže u dometu, ping i brzina interneta";
        _adapters.Columns.Add("Adapter", Theme.S(330)); _adapters.Columns.Add("Tip", Theme.S(110)); _adapters.Columns.Add("Status", Theme.S(100));
        _adapters.Columns.Add("Brzina", Theme.S(90)); _adapters.Columns.Add("MAC", Theme.S(150)); _adapters.Columns.Add("IP", Theme.S(140));
        var ad = new Card("Mrežni adapteri");
        Ui.AddFill(ad, _adapters);

        _nets.Columns.Add("Mreža (SSID)", Theme.S(240)); _nets.Columns.Add("Signal", Theme.S(80)); _nets.Columns.Add("Zaštita", Theme.S(100));
        var wf = new Card("WiFi");
        var wb = Ui.Flow(); wb.Height = Theme.S(44);
        wb.Controls.Add(new UiButton("↻ Skeniraj WiFi", BtnKind.Primary, () => ScanWifi()));
        wb.Controls.Add(new UiButton("WiFi postavke", BtnKind.Secondary, () => App.Launch("ms-settings:network-wifi")));
        Ui.AddFill(wf, _nets);
        Ui.AddTop(wf, _wifi);
        Ui.AddTop(wf, wb);

        var tools = new Card("Testovi veze");
        var tb = Ui.Flow(true); tb.AutoSize = true;
        tb.Controls.Add(new UiButton("Ping test ↗", BtnKind.Primary, PingTest));
        tb.Controls.Add(new UiButton("Brzina interneta (25 MB) ↗", BtnKind.Secondary, SpeedTest));
        tb.Controls.Add(new UiButton("Info o IP konfiguraciji", BtnKind.Secondary, () => RunCmd("ipconfig.exe", "/all")));
        tb.Controls.Add(new UiButton("Bluetooth postavke", BtnKind.Ghost, () => App.Launch("ms-settings:bluetooth")));
        tb.Controls.Add(new UiButton("Mrežne veze", BtnKind.Ghost, () => App.Launch("ncpa.cpl")));
        Ui.AddFill(tools, _out);
        Ui.AddTop(tools, tb);

        var bottom = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, BackColor = Theme.Bg };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(12)));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        wf.Dock = DockStyle.Fill; tools.Dock = DockStyle.Fill; wf.Margin = tools.Margin = Padding.Empty;
        bottom.Controls.Add(wf, 0, 0); bottom.Controls.Add(tools, 2, 0);

        Ui.AddFill(this, bottom);
        Ui.AddTop(this, ad, Theme.S(200));
        Ui.AddTop(this, Ui.Gap(12));
    }

    public override void OnActivated() { LoadAdapters(); if (_nets.Items.Count == 0) ScanWifi(false); }

    void LoadAdapters()
    {
        _adapters.BeginUpdate();
        _adapters.Items.Clear();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                string d = ni.Description.ToLowerInvariant();
                if (d.Contains("hyper-v") || d.Contains("virtual") || d.Contains("wan miniport") || d.Contains("kernel debug")) continue;
                var li = new ListViewItem(ni.Description);
                li.SubItems.Add(ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "WiFi" : ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? (d.Contains("bluetooth") ? "Bluetooth" : "Ethernet") : ni.NetworkInterfaceType.ToString());
                li.SubItems.Add(ni.OperationalStatus == OperationalStatus.Up ? "Povezan" : "Nije povezan");
                li.SubItems.Add(ni.OperationalStatus == OperationalStatus.Up && ni.Speed > 0 ? (ni.Speed >= 1_000_000_000 ? $"{ni.Speed / 1e9:0.#} Gbps" : $"{ni.Speed / 1e6:0} Mbps") : "");
                var mac = ni.GetPhysicalAddress().GetAddressBytes();
                li.SubItems.Add(mac.Length == 6 ? string.Join(":", mac.Select(b => b.ToString("X2"))) : "");
                var ip = ni.GetIPProperties().UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
                li.SubItems.Add(ip?.Address.ToString() ?? "");
                li.ForeColor = ni.OperationalStatus == OperationalStatus.Up ? Theme.Ok : Theme.Muted;
                _adapters.Items.Add(li);
            }
        }
        catch (Exception ex) { _adapters.Items.Add("Greška: " + ex.Message); }
        _adapters.EndUpdate();
    }

    async void ScanWifi(bool scan = true)
    {
        _wifi.Text = "Skeniram WiFi mreže…";
        var st = await Task.Run(() => { if (scan) { Wlan.Scan(); Thread.Sleep(3500); } return Wlan.Read(); });
        if (IsDisposed) return;
        _nets.Items.Clear();
        if (!st.HasInterface) { _wifi.Text = st.Error.Length > 0 ? st.Error : "WiFi adapter nije pronađen"; _wifi.ForeColor = Theme.Fail; return; }
        _wifi.ForeColor = Theme.Text;
        _wifi.Text = st.Interface + " · " + st.State + (st.ConnectedSsid.Length > 0 ? $"\n\"{st.ConnectedSsid}\" · {st.ConnectedSignal} % · {st.Phy} · {st.RxMbps} Mbps" : (st.Error.Length > 0 ? "\n" + st.Error : $"\nMreža u dometu: {st.Networks.Count}"));
        foreach (var n in st.Networks)
        {
            var li = new ListViewItem(n.Ssid + (n.Connected ? " (povezan)" : ""));
            li.SubItems.Add(n.Signal + " %"); li.SubItems.Add(n.Secured ? "Zaštićena" : "Otvorena");
            li.ForeColor = n.Signal >= 60 ? Theme.Ok : n.Signal >= 35 ? Theme.Text : Theme.Muted;
            _nets.Items.Add(li);
        }
    }

    void Out(string s) { if (!IsDisposed) BeginInvoke((Action)(() => { _out.AppendText(s + Environment.NewLine); })); }

    async void PingTest()
    {
        if (_busy) return; _busy = true;
        _out.Clear();
        await Task.Run(() =>
        {
            var targets = new List<(string name, string host)> { ("Google DNS", "8.8.8.8"), ("Cloudflare DNS", "1.1.1.1"), ("google.com", "google.com") };
            try
            {
                var gw = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up)
                    .SelectMany(n => n.GetIPProperties().GatewayAddresses).Select(g => g.Address)
                    .FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
                if (gw != null) targets.Insert(0, ("Ruter (gateway)", gw.ToString()));
            }
            catch { }
            using var p = new Ping();
            foreach (var (name, host) in targets)
            {
                var times = new List<long>(); int lost = 0;
                for (int i = 0; i < 4; i++)
                {
                    try { var r = p.Send(host, 2000); if (r.Status == IPStatus.Success) times.Add(r.RoundtripTime); else lost++; }
                    catch { lost++; }
                }
                Out($"{name,-16} {host,-16} " + (times.Count > 0 ? $"prosjek {times.Average():0} ms  (min {times.Min()} / max {times.Max()})" : "NEDOSTUPAN") + (lost > 0 ? $"  izgubljeno {lost}/4" : ""));
            }
            Out("Gotovo.");
        });
        _busy = false;
    }

    async void SpeedTest()
    {
        if (_busy) return; _busy = true;
        _out.Clear();
        Out("Preuzimam 25 MB sa speed.cloudflare.com …");
        await Task.Run(() =>
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create("https://speed.cloudflare.com/__down?bytes=25000000");
                req.Timeout = 30000; req.ReadWriteTimeout = 30000; req.UserAgent = "LaptopTester";
                var sw = Stopwatch.StartNew();
                long total = 0;
                using (var resp = req.GetResponse())
                using (var s = resp.GetResponseStream())
                {
                    var buf = new byte[65536]; int n;
                    while (total < 25000000 && (n = s.Read(buf, 0, (int)Math.Min(buf.Length, 25000000 - total))) > 0) total += n;
                    if (total != 25000000) throw new IOException("Preuzimanje nije završeno.");
                }
                double secs = sw.Elapsed.TotalSeconds;
                Out($"Preuzeto {total / 1e6:0.0} MB za {secs:0.0} s  →  {total * 8 / 1e6 / secs:0.0} Mbit/s");
            }
            catch (Exception ex) { Out("Greška: " + ex.Message); }
        });
        _busy = false;
    }

    async void RunCmd(string exe, string args)
    {
        _out.Clear();
        var r = await Task.Run(() => Shell.Run(App.Sys32(exe), args, 20000));
        _out.Text = r.output.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
    }
}

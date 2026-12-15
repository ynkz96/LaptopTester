namespace LaptopTester;

class CameraTestForm : TestFormBase
{
    bool _opened;
    public CameraTestForm() : base("camera", "Test kamere",
        "Otvorite Windows aplikaciju Kamera i provjerite sliku (oštrina, boje, mrlje na objektivu), te LED lampicu pored kamere. " +
        "Ako slika nije vidljiva: provjerite privacy zatvarač/prekidač (ThinkPad, Dell F9/F8, HP), privatnost kamere u Windowsu i drajver.", 820, 560)
    {
        var list = new Card("Detektovane kamere");
        var lv = new ListView { View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.None, Font = Theme.Base };
        lv.Columns.Add("Uređaj", Theme.S(420)); lv.Columns.Add("Status", Theme.S(160));
        var cams = Wmi.Query("SELECT Name, Status, PNPClass, PNPDeviceID, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE PNPClass = 'Camera' OR PNPClass = 'Image'");
        foreach (var c in cams)
        {
            if (Wmi.Str(c, "PNPDeviceID").StartsWith("ROOT", StringComparison.OrdinalIgnoreCase)) continue;
            string n = Wmi.Str(c, "Name");
            bool ir = n.ToLowerInvariant().Contains("ir ") || n.ToLowerInvariant().Contains("infrared");
            long err = Wmi.Long(c, "ConfigManagerErrorCode");
            var li = new ListViewItem(n + (ir ? "   (IR – za Windows Hello)" : ""));
            li.SubItems.Add(err == 0 ? "Radi" : err == 22 ? "Onemogućena" : "Greška (kod " + err + ")");
            if (err != 0) li.ForeColor = Theme.Fail;
            lv.Items.Add(li);
        }
        if (lv.Items.Count == 0) lv.Items.Add(new ListViewItem("Nijedna kamera nije pronađena (privacy prekidač u BIOS-u / drajver?)") { ForeColor = Theme.Fail });
        Ui.AddFill(list, lv);

        var act = new Card("Akcije");
        var flow = Ui.Flow(true);
        flow.Controls.Add(new UiButton("▶  Otvori Windows Kameru", BtnKind.Primary, () => { _opened = App.Launch("microsoft.windows.camera:"); }) { MinimumSize = new Size(Theme.S(250), Theme.S(46)), Font = Theme.H3 });
        flow.Controls.Add(new UiButton("Privatnost kamere", BtnKind.Secondary, () => App.Launch("ms-settings:privacy-webcam")));
        flow.Controls.Add(new UiButton("Windows Hello (lice)", BtnKind.Secondary, () => App.Launch("ms-settings:signinoptions")));
        flow.Controls.Add(new UiButton("Upravitelj uređaja", BtnKind.Secondary, () => App.Launch("devmgmt.msc")));
        Ui.AddFill(act, flow);

        Ui.AddFill(Body, list);
        Ui.AddTop(Body, act, Theme.S(130));
        Ui.AddTop(Body, Ui.Gap(10));
    }

    protected override string Details() => (App.Hw?.Get("Camera") ?? "") + (_opened ? "; aplikacija Kamera otvorena" : "");
}

class BatteryTestForm : TestFormBase
{
    readonly Label _ac = Ui.Lbl("", Theme.H2);
    readonly Label _pct = Ui.Lbl("", Theme.Base, Theme.Muted);
    readonly Chip _unplug = new("1. Isključi punjač", Lvl.Normal) { Width = 200, Height = 30 };
    readonly Chip _plug = new("2. Ponovo priključi", Lvl.Normal) { Width = 200, Height = 30 };
    readonly WinTimer _t = new() { Interval = 700 };
    bool _sawOff, _sawOnAfter;
    readonly bool _startOnline;

    public BatteryTestForm() : base("battery", "Test baterije i punjača",
        "Pregledajte zdravlje baterije. Za test punjača: izvucite punjač (program mora prepoznati rad na bateriji), pa ga ponovo priključite (mora prepoznati punjenje). " +
        "Provjerite i LED indikator punjenja.", 900, 640)
    {
        var bat = new Card("Baterija");
        var kv = new KvList();
        var sec = App.Hw?.Sections.FirstOrDefault(s => s.Title == "Baterija");
        kv.SetSections(sec != null ? new[] { sec } : new InfoSection[0]);
        Ui.AddFill(bat, kv);

        var chg = new Card("Test punjača");
        _unplug.Width = _plug.Width = Theme.S(200); _unplug.Height = _plug.Height = Theme.S(30);
        _ac.Location = new Point(Theme.S(14), Theme.S(40));
        _pct.Location = new Point(Theme.S(14), Theme.S(72));
        _unplug.Location = new Point(Theme.S(14), Theme.S(100));
        _plug.Location = new Point(Theme.S(224), Theme.S(100));
        var rep = new UiButton("Windows izvještaj o bateriji", BtnKind.Secondary, BatteryPage.GenerateReport);
        rep.Location = new Point(Theme.S(440), Theme.S(96));
        chg.Controls.Add(_ac); chg.Controls.Add(_pct); chg.Controls.Add(_unplug); chg.Controls.Add(_plug); chg.Controls.Add(rep);

        Ui.AddFill(Body, bat);
        Ui.AddTop(Body, chg, Theme.S(150));
        Ui.AddTop(Body, Ui.Gap(10));
        _startOnline = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
        _t.Tick += (s, e) => Poll();
        Shown += (s, e) => { Poll(); _t.Start(); };
        Disposed += (s, e) => _t.Dispose();
    }

    void Poll()
    {
        var ps = SystemInformation.PowerStatus;
        if (ps.PowerLineStatus == PowerLineStatus.Unknown)
        {
            _ac.Text = "Stanje napajanja nije dostupno";
            _ac.ForeColor = Theme.Muted;
            return;
        }
        bool on = ps.PowerLineStatus == PowerLineStatus.Online;
        bool charging = (ps.BatteryChargeStatus & BatteryChargeStatus.Charging) != 0;
        _ac.Text = on ? (charging ? "Punjač priključen – puni se" : "Punjač priključen") : "Rad na bateriji (punjač isključen)";
        _ac.ForeColor = on ? Theme.Ok : Theme.Warn;
        int pct = ps.BatteryLifePercent <= 1 ? (int)(ps.BatteryLifePercent * 100) : -1;
        _pct.Text = (pct >= 0 ? $"Napunjenost: {pct} %" : "") + (ps.BatteryLifeRemaining > 0 ? $"   ·   procjena: {ps.BatteryLifeRemaining / 3600} h {ps.BatteryLifeRemaining / 60 % 60} min" : "");
        if (!on && !_sawOff) { _sawOff = true; _unplug.Set("✔ Na bateriji – OK", Lvl.Good); }
        if (on && _sawOff && !_sawOnAfter) { _sawOnAfter = true; _plug.Set("✔ Punjač prepoznat – OK", Lvl.Good); }
        if (_sawOff && _sawOnAfter) HighlightPass(true);
    }

    protected override string Details()
    {
        var b = App.Hw;
        string s = b == null ? "" : $"Zdravlje {b.Get("BatteryHealth")}, ciklusi {b.Get("BatteryCycles")}, kapacitet {b.Get("BatteryFull")} / {b.Get("BatteryDesign")}";
        s += _sawOff && _sawOnAfter ? "; test punjača OK (isključen → priključen)" : _sawOff ? "; punjač isključen, ponovno priključenje nije potvrđeno" : "; test punjača nije rađen";
        return s;
    }
}

class WirelessTestForm : TestFormBase
{
    readonly ListView _nets = new() { View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.None };
    readonly Label _wifi = Ui.Lbl("", Theme.Bold), _wifiSub = Ui.Lbl("", Theme.Base, Theme.Muted), _bt = Ui.Lbl("", Theme.Bold);
    WlanStatus _last;

    public WirelessTestForm() : base("wireless", "Test WiFi i Bluetooth",
        "Program skenira WiFi mreže u dometu i prikazuje jačinu signala (provjera WiFi kartice i antena). " +
        "Za Bluetooth otvorite postavke i potražite telefon ili slušalice.", 900, 640)
    {
        var top = new Card("Status");
        _wifi.Location = new Point(Theme.S(14), Theme.S(40));
        _wifiSub.Location = new Point(Theme.S(14), Theme.S(64));
        _bt.Location = new Point(Theme.S(14), Theme.S(92));
        var flow = Ui.Flow();
        flow.AutoSize = true;
        flow.Controls.Add(new UiButton("↻ Skeniraj ponovo", BtnKind.Primary, () => DoScan(true)));
        flow.Controls.Add(new UiButton("WiFi postavke", BtnKind.Secondary, () => App.Launch("ms-settings:network-wifi")));
        flow.Controls.Add(new UiButton("Bluetooth postavke", BtnKind.Secondary, () => App.Launch("ms-settings:bluetooth")));
        flow.Controls.Add(new UiButton("Lokacija (Win11)", BtnKind.Ghost, () => App.Launch("ms-settings:privacy-location")));
        flow.Location = new Point(Theme.S(10), Theme.S(118));
        top.Controls.Add(_wifi); top.Controls.Add(_wifiSub); top.Controls.Add(_bt); top.Controls.Add(flow);

        var list = new Card("WiFi mreže u dometu");
        _nets.Font = Theme.Base;
        _nets.Columns.Add("Mreža (SSID)", Theme.S(300)); _nets.Columns.Add("Signal", Theme.S(110)); _nets.Columns.Add("Zaštita", Theme.S(110)); _nets.Columns.Add("Pristupnih tačaka", Theme.S(130));
        Ui.AddFill(list, _nets);

        Ui.AddFill(Body, list);
        Ui.AddTop(Body, top, Theme.S(175));
        Ui.AddTop(Body, Ui.Gap(10));
        var bts = App.Hw?.BluetoothRadios ?? new List<string>();
        _bt.Text = bts.Count > 0 ? "Bluetooth: " + string.Join(", ", bts) : "Bluetooth adapter nije pronađen";
        _bt.ForeColor = bts.Count > 0 ? Theme.Text : Theme.Warn;
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); DoScan(true); }

    async void DoScan(bool scan)
    {
        _wifi.Text = "Skeniram…";
        var st = await Task.Run(() => { if (scan) { Wlan.Scan(); Thread.Sleep(3500); } return Wlan.Read(); });
        if (IsDisposed) return;
        _last = st;
        _nets.Items.Clear();
        if (!st.HasInterface)
        {
            _wifi.Text = "WiFi: " + (st.Error.Length > 0 ? st.Error : "adapter nije pronađen");
            _wifi.ForeColor = Theme.Fail; _wifiSub.Text = "";
            return;
        }
        _wifi.ForeColor = Theme.Text;
        _wifi.Text = $"WiFi: {st.Interface}  ·  {st.State}";
        _wifiSub.Text = st.ConnectedSsid.Length > 0
            ? $"Povezan na \"{st.ConnectedSsid}\" · signal {st.ConnectedSignal} % · {st.Phy} · {st.RxMbps}/{st.TxMbps} Mbps"
            : (st.Error.Length > 0 ? st.Error : $"Vidljivo mreža: {st.Networks.Count}");
        if (st.Error.Length > 0) _wifiSub.ForeColor = Theme.Warn;
        foreach (var n in st.Networks)
        {
            var li = new ListViewItem(n.Ssid + (n.Connected ? "  (povezan)" : ""));
            li.SubItems.Add(n.Signal + " %"); li.SubItems.Add(n.Secured ? "Zaštićena" : "Otvorena"); li.SubItems.Add(n.Bssids.ToString());
            li.ForeColor = n.Signal >= 60 ? Theme.Ok : n.Signal >= 35 ? Theme.Text : Theme.Muted;
            _nets.Items.Add(li);
        }
        if (st.Networks.Count > 0) HighlightPass(true);
    }

    protected override string Details()
    {
        if (_last == null || !_last.HasInterface) return "WiFi adapter nije pronađen";
        var best = _last.Networks.FirstOrDefault();
        return $"{_last.Interface}; vidljivo mreža: {_last.Networks.Count}" + (best != null ? $", najjači signal {best.Signal} %" : "") +
               "; BT: " + (App.Hw?.Get("Bluetooth") ?? "?");
    }
}

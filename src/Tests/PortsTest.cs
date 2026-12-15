using System.Net.NetworkInformation;

namespace LaptopTester;

class PortItem
{
    public string Name = "", Type = "OTHER", Note = "";
    public TStatus Status;
}

class PortRow : Control
{
    public PortItem Item;
    public bool Active;
    public event Action<PortRow> Activated;
    public event Action<PortRow, TStatus> StatusClicked;
    Rectangle _ok, _fail, _na;

    public PortRow(PortItem it)
    {
        Item = it;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = Theme.S(52);
        Cursor = Cursors.Hand;
    }

    static string TypeName(string t) => t switch
    {
        "USB" => "USB-A", "USBC" => "USB-C / TB (USB, monitor ili punjenje)", "HDMI" => "Video izlaz (HDMI/DP/VGA)", "LAN" => "Mreža (kabl)",
        "SD" => "Čitač kartica", "AUDIO" => "Audio priključak", "PWR" => "Napajanje", _ => "Ručna provjera"
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Color.White);
        var r = new RectangleF(1, 1, Width - 3, Height - 5);
        using (var p = Theme.Round(r, Theme.S(6)))
        {
            using (var b = new SolidBrush(Active ? Theme.AccentLight : Color.White)) g.FillPath(b, p);
            using var pen = new Pen(Active ? Theme.Accent : Theme.Border, Active ? 2f : 1f);
            g.DrawPath(pen, p);
        }
        int x = Theme.S(12);
        TextRenderer.DrawText(g, (Active ? "▶ " : "") + Item.Name, Theme.Bold, new Point(x, Theme.S(6)), Theme.Text);
        string sub = TypeName(Item.Type) + (Item.Note.Length > 0 ? "  ·  " + Item.Note : "");
        TextRenderer.DrawText(g, sub, Theme.Small, new Rectangle(x, Theme.S(26), Width - Theme.S(170), Theme.S(18)), Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        int bw = Theme.S(42), bh = Theme.S(30), by = (Height - 4 - bh) / 2;
        _na = new Rectangle(Width - Theme.S(10) - bw, by, bw, bh);
        _fail = new Rectangle(_na.X - bw - Theme.S(4), by, bw, bh);
        _ok = new Rectangle(_fail.X - bw - Theme.S(4), by, bw, bh);
        DrawBtn(g, _ok, "✔", Item.Status == TStatus.Pass, Theme.Ok);
        DrawBtn(g, _fail, "✖", Item.Status == TStatus.Fail, Theme.Fail);
        DrawBtn(g, _na, "N/A", Item.Status == TStatus.Skip, Theme.Neutral);
    }

    void DrawBtn(Graphics g, Rectangle r, string t, bool on, Color c)
    {
        using var p = Theme.Round(r, Theme.S(5));
        using (var b = new SolidBrush(on ? c : Color.White)) g.FillPath(b, p);
        using (var pen = new Pen(on ? c : Theme.Border)) g.DrawPath(pen, p);
        TextRenderer.DrawText(g, t, Theme.SmallBold, r, on ? Color.White : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_ok.Contains(e.Location)) StatusClicked?.Invoke(this, TStatus.Pass);
        else if (_fail.Contains(e.Location)) StatusClicked?.Invoke(this, TStatus.Fail);
        else if (_na.Contains(e.Location)) StatusClicked?.Invoke(this, TStatus.Skip);
        else Activated?.Invoke(this);
    }
}

class PortsTestForm : TestFormBase
{
    readonly List<PortRow> _rows = new();
    readonly Panel _list = new() { AutoScroll = true, BackColor = Color.White };
    readonly ListBox _log = new() { BorderStyle = BorderStyle.None, IntegralHeight = false, Font = Theme.Base, HorizontalScrollbar = true };
    readonly WinTimer _poll = new() { Interval = 1500 };
    readonly WinTimer _debounce = new() { Interval = 900 };
    Dictionary<string, string> _usb = new();
    HashSet<string> _drives = new();
    int _screens;
    bool _power, _lan;
    HashSet<string> _audio = new();
    bool _scanning, _ready;

    public PortsTestForm() : base("ports", "Test portova",
        "Ubacujte USB stick (ili miš) u portove redom – program automatski prepoznaje priključenje i označava aktivni port (plava strelica) kao ispravan. " +
        "Isto važi za HDMI monitor, LAN kabl, SD karticu, slušalice i punjač. Klik na red bira aktivni port; ✔ ✖ N/A za ručno označavanje.", 1080, 720)
    {
        var left = new Card("Portovi");
        var edit = new UiButton("Uredi listu portova…", BtnKind.Ghost, EditList);
        var tools = Ui.Flow(); tools.Height = Theme.S(42);
        tools.Controls.Add(edit);
        tools.Controls.Add(new UiButton("Sve preostale N/A", BtnKind.Ghost, () => { foreach (var r in _rows.Where(r => r.Item.Status == TStatus.None)) r.Item.Status = TStatus.Skip; AfterChange(); }));
        Ui.AddFill(left, _list);
        Ui.AddBottom(left, tools);

        var right = new Card("Događaji (automatska detekcija)");
        Ui.AddFill(right, _log);

        Ui.AddFill(Body, right);
        Ui.AddLeft(Body, left, Theme.S(470));
        Ui.AddLeft(Body, Ui.Gap(12));
        BuildRows();

        _poll.Tick += (s, e) => PollCheap(true);
        _debounce.Tick += (s, e) => { _debounce.Stop(); ScanUsb(true); };
        FormClosed += (s, e) => { _poll.Stop(); _debounce.Stop(); };
    }

    void BuildRows()
    {
        _list.Controls.Clear();
        _rows.Clear();
        foreach (var raw in Settings.Ports)
        {
            var parts = raw.Split(':');
            var it = new PortItem { Name = parts[0].Trim(), Type = parts.Length > 1 ? parts[1].Trim().ToUpperInvariant() : "OTHER" };
            var row = new PortRow(it);
            row.Activated += r => { foreach (var x in _rows) x.Active = x == r; Inval(); };
            row.StatusClicked += (r, st) => { r.Item.Status = r.Item.Status == st ? TStatus.None : st; if (st != TStatus.None) r.Item.Note = r.Item.Note.Length > 0 ? r.Item.Note : "ručno"; AfterChange(); };
            _rows.Add(row);
        }
        // BringToFront => kasnije dodani su "unutra", pa je prvi red na vrhu
        foreach (var r in _rows) { r.Dock = DockStyle.Top; _list.Controls.Add(r); r.BringToFront(); }
        if (_rows.Count > 0) _rows[0].Active = true;
    }

    void Inval() { foreach (var r in _rows) r.Invalidate(); }

    void AfterChange()
    {
        // pomjeri aktivni na sljedeći netestirani
        var act = _rows.FirstOrDefault(r => r.Active);
        if (act == null || act.Item.Status != TStatus.None)
        {
            var next = _rows.FirstOrDefault(r => r.Item.Status == TStatus.None);
            foreach (var r in _rows) r.Active = r == next;
        }
        Inval();
        if (_rows.Count > 0 && _rows.All(r => r.Item.Status != TStatus.None)) HighlightPass(_rows.All(r => r.Item.Status != TStatus.Fail));
    }

    void EditList()
    {
        using var f = new Form { Text = "Lista portova", Size = new Size(Theme.S(520), Theme.S(460)), StartPosition = FormStartPosition.CenterParent, Font = Theme.Base, MinimizeBox = false, MaximizeBox = false, ShowIcon = false };
        Ui.FitToScreen(f);
        var help = new WrapLabel("Jedan port po liniji u formatu  Naziv:TIP\nTIP = USB, USBC, HDMI, LAN, SD, AUDIO, PWR, OTHER", Theme.Small, Theme.Muted) { Padding = new Padding(0, 0, 0, Theme.S(4)) };
        var tb = Ui.Text(multi: true);
        tb.Font = Theme.Mono;
        tb.Text = string.Join(Environment.NewLine, Settings.Ports);
        var ok = new UiButton("Spremi", BtnKind.Primary, () => { f.DialogResult = DialogResult.OK; f.Close(); });
        var bottom = Ui.Flow(false, FlowDirection.RightToLeft); bottom.Height = Theme.S(46);
        bottom.Controls.Add(ok);
        bottom.Controls.Add(new UiButton("Zadano", BtnKind.Secondary, () => tb.Text = "USB-A lijevo:USB\r\nUSB-A desno:USB\r\nUSB-C / Thunderbolt:USBC\r\nHDMI:HDMI\r\nLAN (RJ45):LAN\r\nSD čitač kartica:SD\r\nAudio 3.5 mm:AUDIO\r\nPunjač / DC ulaz:PWR"));
        f.Padding = new Padding(Theme.S(10));
        Ui.AddFill(f, tb); Ui.AddTop(f, help); Ui.AddBottom(f, bottom);
        if (f.ShowDialog(this) == DialogResult.OK)
        {
            Settings.Ports = tb.Lines.Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            Settings.Save();
            BuildRows();
        }
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        AddLog("Pokrećem praćenje portova… sačekajte trenutak.");
        PollCheap(false);
        await Task.Run(() => _usb = ReadUsb());
        _ready = true;
        AddLog($"Spremno. Trenutno USB uređaja: {_usb.Count}, ekrana: {_screens}, punjač: {(_power ? "priključen" : "nije")}.");
        _poll.Start();
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_DEVICECHANGE = 0x0219;
        if (m.Msg == WM_DEVICECHANGE && _ready) { _debounce.Stop(); _debounce.Start(); }
        base.WndProc(ref m);
    }

    static Dictionary<string, string> ReadUsb()
    {
        var d = new Dictionary<string, string>();
        foreach (var o in Wmi.Query("SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'USB%'", timeoutSec: 10))
        {
            string id = Wmi.Str(o, "PNPDeviceID");
            if (id.Length > 0) d[id] = Wmi.Str(o, "Name");
        }
        return d;
    }

    async void ScanUsb(bool emit)
    {
        if (_scanning) { _debounce.Start(); return; }
        _scanning = true;
        try
        {
            var now = await Task.Run(ReadUsb);
            if (IsDisposed) return;
            var added = now.Where(kv => !_usb.ContainsKey(kv.Key)).ToList();
            var removed = _usb.Where(kv => !now.ContainsKey(kv.Key)).ToList();
            _usb = now;
            var drivesBefore = _drives;
            PollCheap(false);
            var newDrives = _drives.Except(drivesBefore).ToList();
            if (added.Count > 0)
            {
                string[] generic = { "usb composite device", "usb mass storage device", "generic usb hub", "usb root hub", "usb input device", "hid-compliant", "usb attached scsi" };
                var best = added.Select(a => a.Value).Where(n => n.Length > 0)
                    .OrderBy(n => generic.Any(g => n.ToLowerInvariant().Contains(g)) ? 1 : 0)
                    .ThenBy(n => n.Length).FirstOrDefault() ?? "USB uređaj";
                bool uas = added.Any(a => a.Value.ToLowerInvariant().Contains("usb attached scsi"));
                string note = best + (uas ? " · USB 3 (UASP)" : "") + (newDrives.Count > 0 ? " · " + string.Join(",", newDrives) : "");
                AddLog("[+] USB priključen: " + note);
                Match("USB", note);
            }
            else if (newDrives.Count > 0)
            {
                AddLog("[+] Nova memorijska kartica/disk: " + string.Join(", ", newDrives));
                Match("SD", string.Join(", ", newDrives));
            }
            if (removed.Count > 0)
            {
                var n = removed.Select(a => a.Value).Where(x => x.Length > 0).OrderBy(x => x.Length).FirstOrDefault() ?? "USB uređaj";
                AddLog("[-] USB isključen: " + n);
            }
        }
        finally { _scanning = false; }
    }

    void PollCheap(bool emit)
    {
        // Ekrani
        int screens = Screen.AllScreens.Length;
        if (emit && screens > _screens)
        {
            var ext = Screen.AllScreens.FirstOrDefault(s => !s.Primary) ?? Screen.AllScreens.Last();
            string n = $"{ext.Bounds.Width}x{ext.Bounds.Height}";
            AddLog("[+] Vanjski monitor detektovan: " + n);
            Match("HDMI", "monitor " + n);
        }
        else if (emit && screens < _screens) AddLog("Vanjski monitor isključen");
        _screens = screens;

        // Punjač
        bool power = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
        if (emit && power != _power)
        {
            AddLog(power ? "[+] Punjač priključen" : "Punjač isključen (rad na bateriji)");
            if (power) Match("PWR", "punjenje detektovano");
        }
        _power = power;

        // LAN
        bool lan = false; string lanInfo = "";
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.NetworkInterfaceType != NetworkInterfaceType.Ethernet && ni.NetworkInterfaceType != NetworkInterfaceType.GigabitEthernet) continue;
                var d = ni.Description.ToLowerInvariant();
                if (d.Contains("virtual") || d.Contains("hyper-v") || d.Contains("vpn") || d.Contains("bluetooth") || d.Contains("tap-") || d.Contains("loopback")) continue;
                if (ni.OperationalStatus == OperationalStatus.Up) { lan = true; lanInfo = $"{ni.Description} · {(ni.Speed >= 1_000_000_000 ? ni.Speed / 1_000_000_000 + " Gbps" : ni.Speed / 1_000_000 + " Mbps")}"; }
            }
        }
        catch { }
        if (emit && lan && !_lan) { AddLog("[+] LAN kabl priključen: " + lanInfo); Match("LAN", lanInfo); }
        else if (emit && !lan && _lan) AddLog("LAN kabl isključen");
        _lan = lan;

        // Diskovi (SD / USB)
        var drives = new HashSet<string>();
        try
        {
            foreach (var di in DriveInfo.GetDrives())
                if (di.DriveType == DriveType.Removable || di.DriveType == DriveType.Fixed)
                    drives.Add(di.Name.TrimEnd('\\') + (di.IsReady ? $" ({Ui.FmtBytes(di.TotalSize, 0)})" : ""));
        }
        catch { }
        if (emit && drives.Except(_drives).Any() && !_scanning) { _debounce.Stop(); _debounce.Start(); }
        if (!emit || !_scanning) _drives = drives;

        // Audio uređaji
        var audio = new HashSet<string>(CoreAudio.ActiveNames(CoreAudio.Render).Concat(CoreAudio.ActiveNames(CoreAudio.Capture)));
        if (emit && _audio.Count > 0)
        {
            var add = audio.Except(_audio).ToList();
            if (add.Count > 0) { AddLog("[+] Novi audio uređaj: " + string.Join(", ", add)); Match("AUDIO", add[0]); }
            var rem = _audio.Except(audio).ToList();
            if (rem.Count > 0) AddLog("Audio uređaj uklonjen: " + string.Join(", ", rem));
        }
        _audio = audio;
    }

    static bool Fits(string portType, string evType) => portType == evType ||
        (portType == "USBC" && (evType == "USB" || evType == "HDMI" || evType == "PWR" || evType == "LAN" || evType == "AUDIO"));

    void Match(string evType, string note)
    {
        var act = _rows.FirstOrDefault(r => r.Active && r.Item.Status == TStatus.None);
        PortRow target = act != null && Fits(act.Item.Type, evType) ? act
            : _rows.FirstOrDefault(r => r.Item.Status == TStatus.None && r.Item.Type == evType)
              ?? _rows.FirstOrDefault(r => r.Item.Status == TStatus.None && Fits(r.Item.Type, evType));
        if (target == null) return;
        target.Item.Status = TStatus.Pass;
        target.Item.Note = note;
        AddLog($"   ✔ Označeno: {target.Item.Name}");
        AfterChange();
    }

    void AddLog(string s)
    {
        if (IsDisposed) return;
        _log.Items.Insert(0, DateTime.Now.ToString("HH:mm:ss") + "   " + s);
    }

    protected override string Details() =>
        string.Join("; ", _rows.Select(r => $"{r.Item.Name}: {TestResults.Short(r.Item.Status)}" + (r.Item.Note.Length > 0 && r.Item.Note != "ručno" ? $" ({r.Item.Note})" : "")));

    protected override void Finish(TStatus st)
    {
        // automatski predloži NOK ako je neki port neispravan
        if (st == TStatus.Pass && _rows.Any(r => r.Item.Status == TStatus.Fail) &&
            MessageBox.Show("Neki portovi su označeni kao neispravni. Ipak označiti test kao ispravan?", "Portovi", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        if (NoteBox.Text.Trim().Length == 0)
        {
            var bad = _rows.Where(r => r.Item.Status == TStatus.Fail).Select(r => r.Item.Name).ToList();
            if (bad.Count > 0) NoteBox.Text = "Ne radi: " + string.Join(", ", bad);
        }
        base.Finish(st);
    }
}

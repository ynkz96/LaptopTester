namespace LaptopTester;

class KeyDef
{
    public int Id;
    public float X, Y, W = 1, H = 1;
    public string Label;
    public bool Optional, Disabled, IsoEnter;
}

static class KeyLayout
{
    public const int PAUSE = 0x1045, NUMLOCK = 0x145, PRTSC = 0x137;
    public static float UnitsW, UnitsH;

    static string KeyName(int sc, bool ext)
    {
        try
        {
            var sb = new StringBuilder(64);
            int lp = (sc << 16) | (ext ? 1 << 24 : 0);
            if (Native.GetKeyNameText(lp, sb, 64) > 0)
            {
                var s = sb.ToString();
                if (s.Length == 1) return s.ToUpperInvariant();
                if (s.Length <= 3) return s;
            }
        }
        catch { }
        return null;
    }

    public static List<KeyDef> Build(bool iso, bool numpad)
    {
        var k = new List<KeyDef>();
        void Add(int id, float x, float y, float w, string label, float h = 1, bool opt = false, bool charKey = false)
        {
            if (charKey) label = KeyName(id & 0xFF, (id & 0x100) != 0) ?? label;
            k.Add(new KeyDef { Id = id, X = x, Y = y, W = w, H = h, Label = label, Optional = opt });
        }
        float[] ry = { 0f, 0.9f, 1.9f, 2.9f, 3.9f, 4.9f };
        // Red 0: Esc, F1-F12, PrtSc, Ins, Del (16 tipki na 15u)
        float fw = 15f / 16f;
        int[] r0 = { 0x01, 0x3B, 0x3C, 0x3D, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x43, 0x44, 0x57, 0x58, PRTSC, 0x152, 0x153 };
        string[] r0l = { "Esc", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12", "PrtSc", "Ins", "Del" };
        for (int i = 0; i < r0.Length; i++) Add(r0[i], i * fw, ry[0], fw, r0l[i], 0.8f, opt: r0[i] == PRTSC || r0[i] == 0x152);
        // Red 1
        Add(0x29, 0, ry[1], 1, "`", charKey: true);
        string[] num = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
        for (int i = 0; i < 12; i++) Add(0x02 + i, 1 + i, ry[1], 1, num[i], charKey: true);
        Add(0x0E, 13, ry[1], 2, "⟵ Backspace");
        // Red 2
        Add(0x0F, 0, ry[2], 1.5f, "Tab");
        string[] r2 = { "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "[", "]" };
        for (int i = 0; i < 12; i++) Add(0x10 + i, 1.5f + i, ry[2], 1, r2[i], charKey: true);
        if (!iso) Add(0x2B, 13.5f, ry[2], 1.5f, "\\", charKey: true);
        // Red 3
        Add(0x3A, 0, ry[3], 1.75f, "Caps");
        string[] r3 = { "A", "S", "D", "F", "G", "H", "J", "K", "L", ";", "'" };
        for (int i = 0; i < 11; i++) Add(0x1E + i, 1.75f + i, ry[3], 1, r3[i], charKey: true);
        if (iso)
        {
            Add(0x2B, 12.75f, ry[3], 1, "#", charKey: true);
            k.Add(new KeyDef { Id = 0x1C, X = 13.5f, Y = ry[2], W = 1.5f, H = 2, Label = "Enter", IsoEnter = true });
        }
        else Add(0x1C, 12.75f, ry[3], 2.25f, "Enter ⏎");
        // Red 4
        float x4;
        if (iso) { Add(0x2A, 0, ry[4], 1.25f, "Shift"); Add(0x56, 1.25f, ry[4], 1, "<", charKey: true); x4 = 2.25f; }
        else { Add(0x2A, 0, ry[4], 2.25f, "⇧ Shift"); x4 = 2.25f; }
        string[] r4 = { "Z", "X", "C", "V", "B", "N", "M", ",", ".", "/" };
        for (int i = 0; i < 10; i++) Add(0x2C + i, x4 + i, ry[4], 1, r4[i], charKey: true);
        Add(0x36, 12.25f, ry[4], 2.75f, "Shift ⇧");
        // Red 5
        Add(0x1D, 0, ry[5], 1.25f, "Ctrl");
        k.Add(new KeyDef { Id = -1, X = 1.25f, Y = ry[5], W = 1, H = 1, Label = "Fn", Disabled = true });
        Add(0x15B, 2.25f, ry[5], 1.25f, "Win");
        Add(0x38, 3.5f, ry[5], 1.25f, "Alt");
        Add(0x39, 4.75f, ry[5], 4.75f, "Space");
        Add(0x138, 9.5f, ry[5], 1.25f, "AltGr");
        Add(0x11D, 10.75f, ry[5], 1.25f, "Ctrl");
        Add(0x14B, 12, ry[5], 1, "←");
        Add(0x148, 13, ry[5], 1, "↑", 0.5f);
        Add(0x150, 13, ry[5] + 0.5f, 1, "↓", 0.5f);
        Add(0x14D, 14, ry[5], 1, "→");
        // Dodatne tipke (nemaju svi laptopi)
        float ex = 15.4f;
        Add(0x147, ex, ry[1], 1, "Home", opt: true); Add(0x149, ex + 1, ry[1], 1, "PgUp", opt: true);
        Add(0x14F, ex, ry[2], 1, "End", opt: true); Add(0x151, ex + 1, ry[2], 1, "PgDn", opt: true);
        Add(PAUSE, ex, ry[3], 1, "Pause", opt: true); Add(0x46, ex + 1, ry[3], 1, "ScrLk", opt: true);
        Add(0x15D, ex, ry[4], 1, "Menu", opt: true); Add(0x15C, ex + 1, ry[4], 1, "RWin", opt: true);
        UnitsW = ex + 2;
        if (numpad)
        {
            float nx = ex + 2.4f;
            Add(NUMLOCK, nx, ry[1], 1, "Num", opt: true); Add(0x135, nx + 1, ry[1], 1, "/", opt: true);
            Add(0x37, nx + 2, ry[1], 1, "*", opt: true); Add(0x4A, nx + 3, ry[1], 1, "-", opt: true);
            Add(0x47, nx, ry[2], 1, "7", opt: true); Add(0x48, nx + 1, ry[2], 1, "8", opt: true); Add(0x49, nx + 2, ry[2], 1, "9", opt: true);
            Add(0x4E, nx + 3, ry[2], 1, "+", 2, opt: true);
            Add(0x4B, nx, ry[3], 1, "4", opt: true); Add(0x4C, nx + 1, ry[3], 1, "5", opt: true); Add(0x4D, nx + 2, ry[3], 1, "6", opt: true);
            Add(0x4F, nx, ry[4], 1, "1", opt: true); Add(0x50, nx + 1, ry[4], 1, "2", opt: true); Add(0x51, nx + 2, ry[4], 1, "3", opt: true);
            Add(0x11C, nx + 3, ry[4], 1, "Ent", 2, opt: true);
            Add(0x52, nx, ry[5], 2, "0", opt: true); Add(0x53, nx + 2, ry[5], 1, ".", opt: true);
            UnitsW = nx + 4;
        }
        UnitsH = ry[5] + 1;
        return k;
    }
}

class KeyboardView : Control
{
    public List<KeyDef> Keys = new();
    public HashSet<int> Down = new(), Tested = new();
    public Dictionary<int, DateTime> DownSince = new();
    public KeyboardView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Keys.Count == 0) return;
        float pad = Theme.S(12);
        float u = Math.Min((Width - 2 * pad) / KeyLayout.UnitsW, (Height - 2 * pad) / KeyLayout.UnitsH);
        float ox = (Width - u * KeyLayout.UnitsW) / 2, oy = (Height - u * KeyLayout.UnitsH) / 2;
        float gap = Math.Max(2, u * 0.08f);
        using var fNormal = new Font("Segoe UI", Math.Max(6f, u * 0.26f * 72 / (Theme.Scale * 96)), FontStyle.Bold);
        using var fSmall = new Font("Segoe UI", Math.Max(5.5f, u * 0.19f * 72 / (Theme.Scale * 96)), FontStyle.Bold);
        var now = DateTime.Now;
        foreach (var k in Keys)
        {
            var r = new RectangleF(ox + k.X * u + gap / 2, oy + k.Y * u + gap / 2, k.W * u - gap, k.H * u - gap);
            bool down = Down.Contains(k.Id), tested = Tested.Contains(k.Id);
            bool stuck = down && DownSince.TryGetValue(k.Id, out var t0) && (now - t0).TotalSeconds > 2.5;
            Color fill, border, fore;
            if (k.Disabled) { fill = Color.FromArgb(246, 247, 249); border = Theme.Border; fore = Color.FromArgb(185, 190, 200); }
            else if (stuck) { fill = Theme.Warn; border = Theme.Warn; fore = Color.White; }
            else if (down) { fill = Theme.Accent; border = Theme.AccentHover; fore = Color.White; }
            else if (tested) { fill = Theme.OkBg; border = Theme.Ok; fore = Theme.Ok; }
            else { fill = Color.White; border = k.Optional ? Color.FromArgb(200, 206, 216) : Color.FromArgb(160, 168, 182); fore = Theme.Text; }

            GraphicsPath path;
            if (k.IsoEnter)
            {
                // L-oblik: gornji dio širi (1.5u), donji uži (1.25u)
                float x0 = ox + k.X * u + gap / 2, y0 = oy + k.Y * u + gap / 2;
                float x1 = ox + (k.X + k.W) * u - gap / 2, xm = ox + (k.X + 0.25f) * u + gap / 2;
                float ym = oy + (k.Y + 1) * u - gap / 2, y1 = oy + (k.Y + k.H) * u - gap / 2;
                path = new GraphicsPath();
                path.AddPolygon(new[] { new PointF(x0, y0), new PointF(x1, y0), new PointF(x1, y1), new PointF(xm, y1), new PointF(xm, ym), new PointF(x0, ym) });
            }
            else path = Theme.Round(r, u * 0.12f);
            using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            using (var p = new Pen(border, k.Optional && !tested && !down ? 1f : 1.4f) { DashStyle = k.Optional && !tested && !down ? DashStyle.Dash : DashStyle.Solid })
                g.DrawPath(p, path);
            path.Dispose();
            var f = (k.Label?.Length ?? 0) > 2 ? fSmall : fNormal;
            var tr = k.IsoEnter ? new RectangleF(r.X + u * 0.25f, r.Y, r.Width - u * 0.25f, u - gap) : r;
            TextRenderer.DrawText(g, k.Label, f, Rectangle.Round(tr), fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }
}

class KeyboardTestForm : TestFormBase
{
    readonly KeyboardView _view = new();
    readonly Label _stats, _last, _other;
    readonly CheckBox _iso, _num;
    readonly List<string> _otherKeys = new();
    readonly WinTimer _timer = new() { Interval = 250 };
    IntPtr _hook = IntPtr.Zero;
    Native.LowLevelKeyboardProc _proc;
    bool _allDone;

    public KeyboardTestForm() : base("keyboard", "Test tastature",
        "Pritisnite svaku tipku. Pritisnuta tipka svijetli plavo, testirana postaje zelena, a ona koja se \"drži\" duže od 2,5 s narandžasto (zaglavljena?). " +
        "Win, Alt+Tab i ostale prečice su blokirane dok je ovaj prozor aktivan. Isprekidane tipke nisu na svim laptopima. Fn se ne može detektovati.", 1180, 720)
    {
        var top = new Panel { BackColor = Theme.Bg };
        _stats = Ui.Lbl("", Theme.H3);
        _stats.Location = new Point(0, Theme.S(4));
        _last = Ui.Lbl("Zadnja tipka: –", Theme.Base, Theme.Muted);
        _last.Location = new Point(0, Theme.S(30));
        _iso = new CheckBox { Text = "ISO raspored (tipka < > pored lijevog Shift-a)", Checked = Settings.KeyboardIso, AutoSize = true, Font = Theme.Base };
        _num = new CheckBox { Text = "Numerička tastatura", Checked = Settings.KeyboardNumpad, AutoSize = true, Font = Theme.Base };
        var reset = new UiButton("↺ Resetuj", BtnKind.Secondary, ResetTest);
        var opts = Ui.Flow();
        opts.AutoSize = true;
        opts.Controls.Add(_iso); opts.Controls.Add(_num); opts.Controls.Add(reset);
        _iso.Margin = _num.Margin = new Padding(0, Theme.S(9), Theme.S(14), 0);
        top.Controls.Add(_stats); top.Controls.Add(_last); top.Controls.Add(opts);
        top.Resize += (s, e) => opts.Location = new Point(top.Width - opts.Width, 0);
        _iso.CheckedChanged += (s, e) => { Settings.KeyboardIso = _iso.Checked; Settings.Save(); Rebuild(); };
        _num.CheckedChanged += (s, e) => { Settings.KeyboardNumpad = _num.Checked; Settings.Save(); Rebuild(); };

        _other = Ui.Lbl("Ostale tipke (multimedija / Fn kombinacije): –", Theme.Small, Theme.Muted, false);
        var card = new Card { Padding = new Padding(Theme.S(4)) };
        Ui.AddFill(card, _view);
        Ui.AddFill(Body, card);
        Ui.AddTop(Body, top, Theme.S(56));
        Ui.AddBottom(Body, _other, Theme.S(26));
        _other.TextAlign = ContentAlignment.MiddleLeft;

        _timer.Tick += (s, e) => { if (_view.Down.Count > 0) _view.Invalidate(); };
        Rebuild();
    }

    void Rebuild()
    {
        _view.Keys = KeyLayout.Build(_iso.Checked, _num.Checked);
        UpdateStats();
        _view.Invalidate();
    }

    void ResetTest()
    {
        _view.Tested.Clear(); _view.Down.Clear(); _view.DownSince.Clear(); _otherKeys.Clear();
        _other.Text = "Ostale tipke (multimedija / Fn kombinacije): –";
        _allDone = false; HighlightPass(false);
        UpdateStats(); _view.Invalidate();
    }

    void UpdateStats()
    {
        var main = _view.Keys.Where(k => !k.Optional && !k.Disabled).ToList();
        var opt = _view.Keys.Where(k => k.Optional).ToList();
        int mt = main.Count(k => _view.Tested.Contains(k.Id)), ot = opt.Count(k => _view.Tested.Contains(k.Id));
        _stats.Text = $"Glavne tipke: {mt} / {main.Count}      Dodatne: {ot} / {opt.Count}";
        _stats.ForeColor = mt == main.Count ? Theme.Ok : Theme.Text;
        if (mt == main.Count && main.Count > 0 && !_allDone) { _allDone = true; HighlightPass(true); }
    }

    protected override string Details()
    {
        var main = _view.Keys.Where(k => !k.Optional && !k.Disabled).ToList();
        var missing = main.Where(k => !_view.Tested.Contains(k.Id)).Select(k => k.Label).ToList();
        string s = $"Testirano {main.Count - missing.Count}/{main.Count} glavnih tipki";
        if (missing.Count > 0) s += "; netestirane: " + string.Join(" ", missing);
        if (_otherKeys.Count > 0) s += "; dodatno: " + string.Join(", ", _otherKeys);
        return s;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            _proc = HookProc;
            _hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _proc, Native.GetModuleHandle(null), 0);
            if (_hook == IntPtr.Zero) Log.Write("Keyboard hook nije postavljen: " + Marshal.GetLastWin32Error());
        }
        catch (Exception ex) { Log.Write("Hook: " + ex.Message); }
        _timer.Start();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        if (_hook != IntPtr.Zero) { try { Native.UnhookWindowsHookEx(_hook); } catch { } _hook = IntPtr.Zero; }
        base.OnFormClosed(e);
    }

    IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !IsDisposed && Native.GetForegroundWindow() == Handle && !NoteBox.Focused)
        {
            try
            {
                var k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                int msg = (int)wParam;
                bool isDown = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                HandleKey(k, isDown);
            }
            catch (Exception ex) { Log.Write("HookProc: " + ex.Message); }
            return (IntPtr)1; // proguta tipku (Win, Alt+Tab, Alt+F4...)
        }
        return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    void HandleKey(Native.KBDLLHOOKSTRUCT k, bool isDown)
    {
        uint vk = k.vkCode, sc = k.scanCode;
        bool ext = (k.flags & 0x01) != 0, injected = (k.flags & 0x10) != 0;
        if (sc > 0xFF) return; // lažni LCtrl od AltGr
        int id;
        if (vk == 0x13 || vk == 0x03) id = KeyLayout.PAUSE;
        else if (vk == 0x90) id = KeyLayout.NUMLOCK;
        else if (vk == 0x2C) id = KeyLayout.PRTSC;
        else if (vk == 0xA1) id = 0x36;
        else if (vk == 0xA0) id = 0x2A;
        else id = (int)sc | (ext ? 0x100 : 0);
        if (id == 0x12A || id == 0x136) return; // lažni shift (numpad)

        var def = injected || sc == 0 ? null : _view.Keys.FirstOrDefault(x => x.Id == id);
        string name = ((Keys)vk).ToString();
        _last.Text = $"Zadnja tipka: {(def?.Label ?? name)}   ·   VK 0x{vk:X2} ({name})   ·   scan 0x{sc:X2}{(ext ? " E0" : "")}{(injected ? "  [softverska]" : "")}";
        if (def == null)
        {
            if (isDown && !_otherKeys.Contains(name))
            {
                _otherKeys.Add(name);
                _other.Text = "Ostale tipke (multimedija / Fn kombinacije): " + string.Join(", ", _otherKeys);
            }
            return;
        }
        if (isDown)
        {
            if (_view.Down.Add(id)) _view.DownSince[id] = DateTime.Now;
            _view.Tested.Add(id);
        }
        else
        {
            _view.Down.Remove(id);
            _view.DownSince.Remove(id);
            _view.Tested.Add(id);
        }
        UpdateStats();
        _view.Invalidate();
    }
}

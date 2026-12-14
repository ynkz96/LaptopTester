using System.Management;

namespace LaptopTester;

static class Brightness
{
    public static int Get()
    {
        var o = Wmi.First("SELECT CurrentBrightness FROM WmiMonitorBrightness", @"root\wmi");
        return o == null ? -1 : (int)Wmi.Long(o, "CurrentBrightness", -1);
    }

    public static bool Set(int pct)
    {
        try
        {
            using var mc = new ManagementClass(new ManagementScope(@"root\wmi"), new ManagementPath("WmiMonitorBrightnessMethods"), null);
            foreach (ManagementObject m in mc.GetInstances())
            {
                m.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Max(0, Math.Min(100, pct)) });
                return true;
            }
        }
        catch (Exception ex) { Log.Write("Brightness: " + ex.Message); }
        return false;
    }
}

class FullscreenPatternForm : Form
{
    readonly List<(string name, Action<Graphics, Rectangle> draw)> _patterns = new();
    int _idx;
    bool _hint = true;
    readonly WinTimer _hintTimer = new() { Interval = 1800 };
    public int Shown_ => _maxSeen + 1;
    int _maxSeen;

    public FullscreenPatternForm(Screen screen)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = screen.Bounds;
        TopMost = true;
        ShowInTaskbar = false;
        KeyPreview = true;
        DoubleBuffered = true;
        BackColor = Color.Black;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        void Solid(string n, Color c) => _patterns.Add((n, (g, r) => { using var b = new SolidBrush(c); g.FillRectangle(b, r); }));
        Solid("Bijela – provjera mrtvih (crnih) piksela i mrlja", Color.White);
        Solid("Crna – provjera zaglavljenih (svijetlih) piksela i curenja pozadinskog svjetla", Color.Black);
        Solid("Crvena", Color.FromArgb(255, 0, 0));
        Solid("Zelena", Color.FromArgb(0, 255, 0));
        Solid("Plava", Color.FromArgb(0, 0, 255));
        Solid("Cijan", Color.FromArgb(0, 255, 255));
        Solid("Magenta", Color.FromArgb(255, 0, 255));
        Solid("Žuta", Color.FromArgb(255, 255, 0));
        Solid("Siva 50 % – ujednačenost osvjetljenja", Color.FromArgb(128, 128, 128));
        Solid("Tamno siva – mrlje i curenje svjetla (pogledati pod uglom)", Color.FromArgb(24, 24, 24));
        _patterns.Add(("Sivi gradijent – trake / banding", (g, r) =>
        {
            using var lb = new LinearGradientBrush(r, Color.Black, Color.White, 0f);
            g.FillRectangle(lb, r);
        }));
        _patterns.Add(("RGB gradijenti", (g, r) =>
        {
            int h = r.Height / 4;
            Color[] cs = { Color.Red, Color.Lime, Color.Blue, Color.White };
            for (int i = 0; i < 4; i++)
            {
                var rr = new Rectangle(r.X, r.Y + i * h, r.Width, i == 3 ? r.Height - 3 * h : h);
                using var lb = new LinearGradientBrush(rr, Color.Black, cs[i], 0f);
                g.FillRectangle(lb, rr);
            }
        }));
        _patterns.Add(("Stepenice sive (0–255 u 16 koraka) – razlikuju li se sva polja?", (g, r) =>
        {
            for (int i = 0; i < 16; i++)
            {
                int v = i * 17;
                using var b = new SolidBrush(Color.FromArgb(v, v, v));
                int x0 = r.Width * i / 16, x1 = r.Width * (i + 1) / 16;
                g.FillRectangle(b, x0, 0, x1 - x0, r.Height);
            }
        }));
        _patterns.Add(("Šahovnica – oštrina / treperenje", (g, r) =>
        {
            g.Clear(Color.White);
            int s = Math.Max(8, r.Width / 48);
            for (int y = 0; y < r.Height; y += s)
                for (int x = 0; x < r.Width; x += s)
                    if (((x / s) + (y / s)) % 2 == 0) g.FillRectangle(Brushes.Black, x, y, s, s);
        }));
        _patterns.Add(("Mreža – geometrija i ivice ekrana", (g, r) =>
        {
            g.Clear(Color.Black);
            int s = Math.Max(20, r.Width / 32);
            for (int x = 0; x < r.Width; x += s) g.DrawLine(Pens.White, x, 0, x, r.Height);
            for (int y = 0; y < r.Height; y += s) g.DrawLine(Pens.White, 0, y, r.Width, y);
            g.DrawRectangle(Pens.Red, 0, 0, r.Width - 1, r.Height - 1);
            g.DrawLine(Pens.Lime, 0, 0, r.Width, r.Height);
            g.DrawLine(Pens.Lime, r.Width, 0, 0, r.Height);
            int c = Math.Min(r.Width, r.Height) / 3;
            g.DrawEllipse(Pens.Cyan, r.Width / 2 - c, r.Height / 2 - c, 2 * c, 2 * c);
        }));
        _patterns.Add(("Pikselna linija 1 px (moiré / treperenje)", (g, r) =>
        {
            g.Clear(Color.Black);
            for (int y = 0; y < r.Height; y += 2) g.DrawLine(Pens.White, 0, y, r.Width, y);
        }));

        _hintTimer.Tick += (s, e) => { _hint = false; _hintTimer.Stop(); Invalidate(); };
        Cursor.Hide();
        _hintTimer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = ClientRectangle;
        _patterns[_idx].draw(g, r);
        if (_hint)
        {
            string t = $"{_idx + 1}/{_patterns.Count}  ·  {_patterns[_idx].name}\nKlik / Space / → = dalje   ·   Desni klik / ← = nazad   ·   H = uputa   ·   Esc = kraj";
            var f = Theme.H3;
            var sz = TextRenderer.MeasureText(t, f);
            var box = new Rectangle((r.Width - sz.Width) / 2 - Theme.S(16), r.Height - sz.Height - Theme.S(70), sz.Width + Theme.S(32), sz.Height + Theme.S(20));
            using (var b = new SolidBrush(Color.FromArgb(210, 20, 24, 32))) g.FillRectangle(b, box);
            TextRenderer.DrawText(g, t, f, box, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    void Go(int d)
    {
        int n = _idx + d;
        if (n >= _patterns.Count) { Close(); return; }
        if (n < 0) n = 0;
        _idx = n;
        _maxSeen = Math.Max(_maxSeen, _idx);
        _hint = true; _hintTimer.Stop(); _hintTimer.Start();
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) Go(1); else if (e.Button == MouseButtons.Right) Go(-1);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.KeyCode)
        {
            case Keys.Escape: Close(); break;
            case Keys.Space: case Keys.Right: case Keys.Enter: case Keys.Down: case Keys.PageDown: Go(1); break;
            case Keys.Left: case Keys.Back: case Keys.Up: case Keys.PageUp: Go(-1); break;
            case Keys.H: _hint = !_hint; Invalidate(); break;
        }
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { Cursor.Show(); _hintTimer.Stop(); base.OnFormClosed(e); }
    public int Total => _patterns.Count;
}

class DisplayTestForm : TestFormBase
{
    readonly ComboBox _screens = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Base };
    readonly TrackBar _bright = new() { Minimum = 0, Maximum = 100, TickFrequency = 10, LargeChange = 10, SmallChange = 5 };
    readonly Label _brightLbl = Ui.Lbl("Svjetlina: ?");
    readonly WinTimer _auto = new() { Interval = 60 };
    int _autoStep;
    int _patternsSeen, _patternsTotal;
    bool _brightTested;

    public DisplayTestForm() : base("display", "Test ekrana",
        "Pokrenite test boja preko cijelog ekrana i pažljivo pregledajte svaku boju: mrtvi/zaglavljeni pikseli, mrlje, curenje svjetla, trake u gradijentu. " +
        "Zatim provjerite da li svjetlina radi u cijelom opsegu.", 900, 640)
    {
        var info = new Card("Informacije o ekranu");
        var kv = new KvList();
        var items = new List<InfoSection>();
        var sec = App.Hw?.Sections.FirstOrDefault(s => s.Title == "Ekran");
        if (sec != null) items.Add(sec);
        kv.SetSections(items);
        Ui.AddFill(info, kv);

        var colors = new Card("1. Test boja i piksela");
        var big = new UiButton("▶  Pokreni test boja preko cijelog ekrana", BtnKind.Primary, RunPatterns) { MinimumSize = new Size(Theme.S(340), Theme.S(46)), Font = Theme.H3 };
        var row = Ui.Flow(); row.AutoSize = true;
        row.Controls.Add(Ui.Lbl("Ekran:", Theme.Base, Theme.Muted));
        row.Controls[0].Margin = new Padding(0, Theme.S(8), Theme.S(6), 0);
        _screens.Width = Theme.S(260);
        row.Controls.Add(_screens);
        int i = 0;
        foreach (var s in Screen.AllScreens) _screens.Items.Add($"{++i}: {s.Bounds.Width}x{s.Bounds.Height}{(s.Primary ? " (primarni)" : "")}");
        if (_screens.Items.Count > 0) _screens.SelectedIndex = Array.IndexOf(Screen.AllScreens, Screen.FromControl(App.Main ?? (Control)this));
        if (_screens.SelectedIndex < 0 && _screens.Items.Count > 0) _screens.SelectedIndex = 0;
        var cflow = Ui.Flow(true, FlowDirection.TopDown);
        var extra = Ui.Flow(); extra.AutoSize = true;
        Screen Scr() => Screen.AllScreens.ElementAtOrDefault(Math.Max(0, _screens.SelectedIndex)) ?? Screen.PrimaryScreen;
        extra.Controls.Add(new UiButton("Test odziva (ghosting)", BtnKind.Secondary, () => { using var f = new MotionTestForm(Scr()); f.ShowDialog(this); }));
        extra.Controls.Add(new UiButton("Popravak piksela", BtnKind.Secondary, () => PixelFixerForm.Run(Scr(), this)));
        extra.Margin = new Padding(0, Theme.S(6), 0, 0);
        cflow.Controls.Add(big); cflow.Controls.Add(row); cflow.Controls.Add(extra);
        Ui.AddFill(colors, cflow);

        var br = new Card("2. Svjetlina");
        _bright.Width = Theme.S(360);
        int cur = Brightness.Get();
        _bright.Value = cur >= 0 ? cur : 50;
        _brightLbl.Text = cur >= 0 ? $"Svjetlina: {cur} %" : "Svjetlina: nije dostupna preko WMI (koristite Fn tipke)";
        _bright.Enabled = cur >= 0;
        _bright.Scroll += (s, e) => { Brightness.Set(_bright.Value); _brightLbl.Text = $"Svjetlina: {_bright.Value} %"; _brightTested = true; };
        var autoBtn = new UiButton("Automatski: 100 → 0 → 100 %", BtnKind.Secondary, () => { if (_bright.Enabled) { _autoStep = 0; _auto.Start(); _brightTested = true; } });
        autoBtn.Enabled = cur >= 0;
        _auto.Tick += (s, e) =>
        {
            _autoStep += 2;
            int v = _autoStep <= 100 ? 100 - _autoStep : _autoStep - 100;
            if (_autoStep >= 200) { v = 100; _auto.Stop(); }
            Brightness.Set(v); _bright.Value = v; _brightLbl.Text = $"Svjetlina: {v} %";
        };
        var bflow = Ui.Flow(true, FlowDirection.TopDown);
        bflow.Controls.Add(_brightLbl); bflow.Controls.Add(_bright); bflow.Controls.Add(autoBtn);
        Ui.AddFill(br, bflow);

        var left = new Panel();
        Ui.AddFill(left, br);
        Ui.AddTop(left, colors, Theme.S(200));
        Ui.AddTop(left, Ui.Gap(10));
        Ui.AddFill(Body, info);
        Ui.AddLeft(Body, left, Theme.S(420));
        Ui.AddLeft(Body, Ui.Gap(12));
        FormClosed += (s, e) => _auto.Stop();
    }

    void RunPatterns()
    {
        var scr = Screen.AllScreens.ElementAtOrDefault(Math.Max(0, _screens.SelectedIndex)) ?? Screen.PrimaryScreen;
        using var f = new FullscreenPatternForm(scr);
        f.ShowDialog(this);
        _patternsSeen = Math.Max(_patternsSeen, f.Shown_);
        _patternsTotal = f.Total;
    }

    protected override string Details() =>
        (_patternsTotal > 0 ? $"Pregledano {_patternsSeen}/{_patternsTotal} test uzoraka" : "Test boja nije pokrenut") +
        (_brightTested ? "; svjetlina testirana" : "");
}

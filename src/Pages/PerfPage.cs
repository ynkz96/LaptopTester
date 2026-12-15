namespace LaptopTester;

/// <summary>Izbor profila (Brzo / Standardno / Temeljito) kao velika "radio" polja.</summary>
class ProfilePicker : Control
{
    public int Selected = 1;
    public event Action Changed;
    int _hover = -1;
    static int RowH => Theme.S(44);
    static int GapH => Theme.S(5);

    public ProfilePicker()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = PerfProfile.All.Length * (RowH + GapH);
        Cursor = Cursors.Hand;
    }

    Rectangle Row(int i) => new(1, i * (RowH + GapH), Width - 3, RowH);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.EffectiveBack(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < PerfProfile.All.Length; i++)
        {
            var p = PerfProfile.All[i];
            var r = Row(i);
            bool sel = i == Selected, hov = i == _hover && Enabled;
            using (var path = Theme.Round(r, Theme.S(9)))
            {
                using (var b = new SolidBrush(sel ? Color.FromArgb(238, 243, 255) : hov ? Theme.Hover : Color.White)) g.FillPath(b, path);
                using (var pen = new Pen(sel ? Theme.Accent : Theme.Border, sel ? 1.6f : 1f)) g.DrawPath(pen, path);
            }
            int cx = r.X + Theme.S(12), cy = r.Y + r.Height / 2 - Theme.S(8);
            using (var pen = new Pen(sel ? Theme.Accent : Theme.Muted, 1.6f)) g.DrawEllipse(pen, cx, cy, Theme.S(16), Theme.S(16));
            if (sel) using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, cx + Theme.S(4), cy + Theme.S(4), Theme.S(8), Theme.S(8));
            var fc = Enabled ? Theme.Text : Theme.Muted;
            TextRenderer.DrawText(g, p.Name, Theme.Bold, new Point(r.X + Theme.S(38), r.Y + Theme.S(5)), fc, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, StatTile.Fit(p.Desc, Theme.Small, r.Width - Theme.S(46)), Theme.Small, new Point(r.X + Theme.S(38), r.Y + Theme.S(24)), Theme.Muted, TextFormatFlags.NoPadding);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = -1;
        for (int i = 0; i < PerfProfile.All.Length; i++) if (Row(i).Contains(e.Location)) h = i;
        if (h != _hover) { _hover = h; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (!Enabled) return;
        for (int i = 0; i < PerfProfile.All.Length; i++)
            if (Row(i).Contains(e.Location) && i != Selected) { Selected = i; Invalidate(); Changed?.Invoke(); }
    }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
}

/// <summary>Spisak faza testa sa statusom (čeka / radi / ✔ / ⚠ / ✖).</summary>
class PhaseList : Control
{
    public List<PerfPhase> Items = new();
    readonly WinTimer _anim = new() { Interval = 80 };
    float _angle;
    int RowH => Items.Count == 0 ? Theme.S(44) : Math.Max(Theme.S(34), Math.Min(Theme.S(44), Height / Items.Count));

    public PhaseList()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        _anim.Tick += (s, e) => { _angle = (_angle + 24) % 360; if (Items.Any(i => i.State == 1)) Invalidate(); };
        _anim.Start();
    }

    public void SetItems(List<PerfPhase> items) { Items = items; Invalidate(); }

    protected override void Dispose(bool disposing) { if (disposing) _anim.Dispose(); base.Dispose(disposing); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.EffectiveBack(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < Items.Count; i++)
        {
            var p = Items[i];
            int y = i * RowH;
            if (p.State == 1) using (var b = new SolidBrush(Color.FromArgb(244, 247, 255))) g.FillRectangle(b, 0, y, Width, RowH);
            var ic = new Rectangle(Theme.S(8), y + (RowH - Theme.S(22)) / 2, Theme.S(22), Theme.S(22));
            Color c; string sym;
            switch (p.State)
            {
                case 1: c = Theme.Accent; sym = ""; break;
                case 2: c = Theme.Ok; sym = "✔"; break;
                case 3: c = Theme.Warn; sym = "!"; break;
                case 4: c = Theme.Fail; sym = "✖"; break;
                case 5: c = Color.FromArgb(203, 213, 225); sym = "–"; break;
                default: c = Color.FromArgb(203, 213, 225); sym = (i + 1).ToString(); break;
            }
            if (p.State == 1)
            {
                using (var pen = new Pen(Color.FromArgb(50, c), Theme.S(3))) g.DrawEllipse(pen, ic);
                using (var pen = new Pen(c, Theme.S(3)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, ic, _angle, 100);
            }
            else if (p.State == 0 || p.State == 5)
            {
                using (var pen = new Pen(c, 1.5f)) g.DrawEllipse(pen, ic);
                TextRenderer.DrawText(g, sym, Theme.SmallBold, ic, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else
            {
                using (var b = new SolidBrush(c)) g.FillEllipse(b, ic);
                TextRenderer.DrawText(g, sym, Theme.SmallBold, ic, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            int x = Theme.S(40), w = Width - x - Theme.S(8);
            var tf = p.State == 1 ? Theme.Bold : Theme.Base;
            string took = p.Took.TotalSeconds >= 1 && p.State >= 2 && p.State <= 4 ? (p.Took.TotalMinutes >= 1 ? $"{(int)p.Took.TotalMinutes}:{p.Took.Seconds:00}" : $"{p.Took.Seconds} s") : "";
            int tw = took.Length > 0 ? TextRenderer.MeasureText(took, Theme.Small).Width + Theme.S(4) : 0;
            int ty = y + Math.Max(Theme.S(2), (RowH - Theme.S(38)) / 2);
            TextRenderer.DrawText(g, StatTile.Fit(p.Title, tf, w - tw), tf, new Point(x, ty), p.State == 5 ? Theme.Muted : Theme.Text, TextFormatFlags.NoPadding);
            if (tw > 0) TextRenderer.DrawText(g, took, Theme.Small, new Point(Width - tw - Theme.S(6), ty + Theme.S(2)), Theme.Muted, TextFormatFlags.NoPadding);
            string det = p.State == 5 && p.Detail.Length == 0 ? "preskočeno" : p.Detail;
            if (det.Length > 0)
                TextRenderer.DrawText(g, StatTile.Fit(det, Theme.Small, w), Theme.Small, new Point(x, ty + Theme.S(18)),
                    p.State == 4 ? Theme.Fail : p.State == 3 ? Theme.Warn : Theme.Muted, TextFormatFlags.NoPadding);
            if (p.State == 1 && p.Progress > 0)
            {
                var pr = new Rectangle(x, y + RowH - Theme.S(5), w, Theme.S(3));
                using (var b = new SolidBrush(Color.FromArgb(226, 232, 240))) g.FillRectangle(b, pr);
                using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, pr.X, pr.Y, (int)(pr.Width * Math.Min(1, p.Progress)), pr.Height);
            }
            else using (var pen = new Pen(Color.FromArgb(241, 245, 249))) g.DrawLine(pen, x, y + RowH - 1, Width - Theme.S(6), y + RowH - 1);
        }
    }
}

/// <summary>Kartica jednog nalaza: naslov, "šta to znači" i "šta uraditi".</summary>
class FindingCard : Control
{
    public readonly Finding F;
    int _titleH, _whatH, _fixH;
    const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

    public FindingCard(Finding f)
    {
        F = f;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    string FixText => F.Fix.Length > 0 && F.Sev >= FSev.Warn ? "Šta uraditi: " + F.Fix : F.Fix.Length > 0 && F.Sev == FSev.Info ? F.Fix : "";

    public void FitWidth(int w)
    {
        int tw = w - Theme.S(52);
        _titleH = TextRenderer.MeasureText(F.Title, Theme.Bold, new Size(tw - Theme.S(80), int.MaxValue), Wrap).Height;
        _whatH = F.What.Length > 0 ? TextRenderer.MeasureText(F.What, Theme.Base, new Size(tw, int.MaxValue), Wrap).Height : 0;
        _fixH = FixText.Length > 0 ? TextRenderer.MeasureText(FixText, Theme.Base, new Size(tw - Theme.S(16), int.MaxValue), Wrap).Height : 0;
        Size = new Size(w, Theme.S(12) + _titleH + (_whatH > 0 ? Theme.S(4) + _whatH : 0) + (_fixH > 0 ? Theme.S(10) + _fixH + Theme.S(8) : 0) + Theme.S(12));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.EffectiveBack(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var lvl = Finding.ToLvl(F.Sev);
        Color fore = F.Sev == FSev.Info ? Theme.Neutral : Theme.Fore(lvl);
        Color back = F.Sev switch { FSev.Ok => Color.FromArgb(240, 253, 244), FSev.Warn => Color.FromArgb(255, 251, 235), FSev.Bad => Color.FromArgb(254, 242, 242), _ => Color.FromArgb(248, 250, 252) };
        var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        using (var p = Theme.Round(r, Theme.S(9)))
        {
            using (var b = new SolidBrush(back)) g.FillPath(b, p);
            using (var pen = new Pen(Theme.Mix(fore, Color.White, 0.75))) g.DrawPath(pen, p);
        }
        using (var p = Theme.Round(new RectangleF(r.X + Theme.S(1), r.Y + Theme.S(10), Theme.S(4), Math.Max(Theme.S(8), r.Height - Theme.S(20))), Theme.S(2)))
        using (var b = new SolidBrush(fore)) g.FillPath(b, p);
        var ic = new Rectangle(Theme.S(14), Theme.S(11), Theme.S(22), Theme.S(22));
        using (var b = new SolidBrush(fore)) g.FillEllipse(b, ic);
        TextRenderer.DrawText(g, F.Sev == FSev.Info ? "i" : F.Sev == FSev.Warn ? "!" : Finding.Icon(F.Sev), Theme.SmallBold, ic, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        int x = Theme.S(46), tw = Width - Theme.S(52);
        int y = Theme.S(12);
        TextRenderer.DrawText(g, F.Title, Theme.Bold, new Rectangle(x, y, tw - Theme.S(80), _titleH), F.Sev == FSev.Ok || F.Sev == FSev.Info ? Theme.Text : fore, Wrap);
        var aw = TextRenderer.MeasureText(F.Area, Theme.Small).Width;
        TextRenderer.DrawText(g, F.Area, Theme.Small, new Point(Width - aw - Theme.S(14), y + Theme.S(2)), Theme.Muted, TextFormatFlags.NoPadding);
        y += _titleH;
        if (_whatH > 0) { y += Theme.S(4); TextRenderer.DrawText(g, F.What, Theme.Base, new Rectangle(x, y, tw, _whatH + 2), Color.FromArgb(51, 65, 85), Wrap); y += _whatH; }
        if (_fixH > 0)
        {
            y += Theme.S(8);
            var fr = new Rectangle(x - Theme.S(2), y - Theme.S(4), tw - Theme.S(4), _fixH + Theme.S(10));
            using (var p = Theme.Round(fr, Theme.S(6))) using (var b = new SolidBrush(Color.FromArgb(150, 255, 255, 255))) g.FillPath(b, p);
            TextRenderer.DrawText(g, FixText, Theme.Base, new Rectangle(x + Theme.S(6), y + Theme.S(1), tw - Theme.S(16), _fixH + 2), Theme.Text, Wrap);
        }
    }
}

/// <summary>Skrolabilna lista kartica s nalazima.</summary>
class FindingsView : Panel
{
    readonly List<FindingCard> _cards = new();
    public FindingsView() { AutoScroll = true; BackColor = Color.White; DoubleBuffered = true; }

    public void SetFindings(IEnumerable<Finding> list)
    {
        SuspendLayout();
        foreach (var c in _cards) { Controls.Remove(c); c.Dispose(); }
        _cards.Clear();
        foreach (var f in list) { var c = new FindingCard(f); _cards.Add(c); Controls.Add(c); }
        AutoScrollPosition = Point.Empty;
        Relayout();
        ResumeLayout();
    }

    void Relayout()
    {
        int w = ClientSize.Width - (VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth) - Theme.S(4);
        if (w < 100) return;
        int y = AutoScrollPosition.Y + Theme.S(2);
        foreach (var c in _cards) { c.FitWidth(w); c.Location = new Point(Theme.S(1), y); y += c.Height + Theme.S(8); }
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Relayout(); }
}

/// <summary>Veliki obojeni zaključak testa.</summary>
class VerdictBanner : Control
{
    public string Title = "Kompletna analiza performansi", Sub = "Procesor, RAM i grafika – mjeri, opterećuje i provjerava greške, a rezultat objašnjava jednostavnim riječima.";
    public FSev? Sev;
    public List<(string area, FSev sev)> Areas = new();

    public VerdictBanner()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = Theme.S(96);
    }

    const TextFormatFlags SubFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
    string Icon => Sev switch { FSev.Bad => "✖", FSev.Warn => "!", FSev.Ok or FSev.Info => "✔", _ => "" };
    int TextX => Theme.S(20) + (Icon.Length > 0 ? Theme.S(54) : 0);
    int TitleH() { using var tf = Theme.F("Segoe UI", 15f, FontStyle.Bold); return Theme.LineHeight(tf); }
    int SubTop => Theme.S(12) + TitleH() + Theme.S(4);
    int SubHeight()
    {
        int w = Math.Max(Theme.S(80), Width - TextX - Theme.S(16));
        int h = TextRenderer.MeasureText(string.IsNullOrEmpty(Sub) ? "Ag" : Sub, Theme.Base, new Size(w, int.MaxValue), SubFlags).Height;
        return Math.Min(h, Theme.LineHeight(Theme.Base) * 4);   // najviše 4 reda
    }

    /// <summary>Visina prema tekstu: naslov + zaključak (do 4 reda) + red oznaka oblasti.</summary>
    public void FitHeight()
    {
        if (Width <= 0) return;
        int h = SubTop + SubHeight() + Theme.S(8) + (Areas.Count > 0 ? Theme.S(21) + Theme.S(12) : Theme.S(8));
        h = Math.Max(Theme.S(96), h);
        if (Height != h) Height = h;
        Invalidate();
    }

    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (!_inFit) { _inFit = true; try { FitHeight(); } finally { _inFit = false; } } }
    bool _inFit;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.EffectiveBack(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var (a, b) = Sev switch
        {
            FSev.Bad => (Color.FromArgb(220, 38, 38), Color.FromArgb(190, 24, 93)),
            FSev.Warn => (Color.FromArgb(217, 119, 6), Color.FromArgb(234, 88, 12)),
            FSev.Ok or FSev.Info => (Color.FromArgb(22, 163, 74), Color.FromArgb(13, 148, 136)),
            _ => (Color.FromArgb(37, 99, 235), Color.FromArgb(124, 58, 237)),
        };
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = Theme.Round(r, Theme.S(12)))
        using (var br = new LinearGradientBrush(r, a, b, LinearGradientMode.ForwardDiagonal)) g.FillPath(br, p);
        using (var p = Theme.Round(r, Theme.S(12)))
        {
            g.SetClip(p);
            using (var w = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
            {
                g.FillEllipse(w, Width - Theme.S(150), -Theme.S(70), Theme.S(220), Theme.S(220));
                g.FillEllipse(w, Width - Theme.S(260), Theme.S(40), Theme.S(130), Theme.S(130));
            }
            g.ResetClip();
        }
        string icon = Icon;
        int x = Theme.S(20);
        if (icon.Length > 0)
        {
            var ic = new Rectangle(x, Theme.S(18), Theme.S(40), Theme.S(40));
            using (var w = new SolidBrush(Color.FromArgb(60, 255, 255, 255))) g.FillEllipse(w, ic);
            using (var f = Theme.F("Segoe UI", 15f, FontStyle.Bold)) TextRenderer.DrawText(g, icon, f, ic, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            x += Theme.S(54);
        }
        using (var tf = Theme.F("Segoe UI", 15f, FontStyle.Bold))
            TextRenderer.DrawText(g, StatTile.Fit(Title, tf, Width - x - Theme.S(16)), tf, new Point(x, Theme.S(12)), Color.White, TextFormatFlags.NoPadding);
        int subH = SubHeight();
        TextRenderer.DrawText(g, Sub ?? "", Theme.Base, new Rectangle(x, SubTop, Math.Max(Theme.S(80), Width - x - Theme.S(16)), subH), Color.FromArgb(235, 255, 255, 255), SubFlags);
        int cx = x, cy = SubTop + subH + Theme.S(8);
        foreach (var (area, sev) in Areas)
        {
            string t = (sev == FSev.Bad ? "✖ " : sev == FSev.Warn ? "! " : sev == FSev.Ok ? "✔ " : "") + area;
            int w = TextRenderer.MeasureText(t, Theme.SmallBold).Width + Theme.S(16);
            if (cx + w > Width - Theme.S(10)) break;
            var cr = new Rectangle(cx, cy, w, Theme.S(21));
            using (var p = Theme.Round(cr, cr.Height / 2f))
            using (var br = new SolidBrush(sev == FSev.Bad ? Color.FromArgb(235, 255, 255, 255) : Color.FromArgb(50, 255, 255, 255))) g.FillPath(br, p);
            TextRenderer.DrawText(g, t, Theme.SmallBold, cr, sev == FSev.Bad ? Theme.Fail : Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            cx += w + Theme.S(6);
        }
    }
}

class PerfPage : Page
{
    readonly ProfilePicker _prof = new();
    readonly CheckBox _cCpu = Chk("Procesor – benchmark"), _cStress = Chk("Procesor – stres"), _cRam = Chk("RAM memorija"),
                      _cGpu = Chk("Grafika (GPU)"), _cCombo = Chk("CPU + GPU zajedno");
    readonly ComboBox _stressDur = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Base };
    readonly WrapLabel _est = new("", Theme.Small, Theme.Muted);
    readonly UiButton _start;
    readonly PhaseList _phases = new();
    readonly Label _vLoad = Ui.Lbl("–", Theme.Big), _vGhz = Ui.Lbl("–", Theme.Big), _vTemp = Ui.Lbl("–", Theme.Big), _vPerf = Ui.Lbl("–", Theme.Big), _vTime = Ui.Lbl("", Theme.Small, Theme.Muted);
    readonly MiniChart _chart = new() { Max = 110, Capacity = 600 };
    readonly MiniChart.Series _sLoad, _sTemp, _sPerf;
    readonly VerdictBanner _banner = new();
    readonly FindingsView _fv = new();
    readonly KvList _kv = new();
    readonly UiButton _tabF, _tabK, _save, _copy;
    readonly Panel _resultsHost = new() { BackColor = Color.White };
    PerfSuite _suite;
    bool _closeAfterTest;

    public bool WaitForStop()
    {
        if (_suite == null) return false;
        if (_closeAfterTest) return true;
        if (MessageBox.Show(App.Main, "Analiza je u toku. Prekinuti je i zatvoriti program nakon vraćanja postavki grafike?",
            "Performanse", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
        {
            _closeAfterTest = true;
            Toggle();
        }
        return true;
    }
    PerfResult _last;
    string _lastFile;
    static readonly int[] StressMins = { 0, 1, 3, 5, 10, 15, 30, 60 };

    static CheckBox Chk(string t) => new() { Text = t, Checked = true, AutoSize = true, Font = Theme.Base, ForeColor = Theme.Text, BackColor = Color.White, Margin = new Padding(0, Theme.S(2), Theme.S(8), Theme.S(2)) };

    public PerfPage()
    {
        Subtitle = "Kompletna analiza procesora, RAM-a i grafike – benchmark, stres, greške u računanju, hlađenje i napajanje";

        // ---------------- LIJEVO: postavke + tok testa
        var left = new Card("Analiza performansi", null, G.Speed);
        _prof.Changed += UpdateEstimate;
        var checks = new TableLayoutPanel { ColumnCount = 2, RowCount = 3, BackColor = Color.White, AutoSize = true };
        checks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); checks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        checks.Controls.Add(_cCpu, 0, 0); checks.Controls.Add(_cStress, 1, 0);
        checks.Controls.Add(_cRam, 0, 1); checks.Controls.Add(_cGpu, 1, 1);
        checks.Controls.Add(_cCombo, 0, 2);
        foreach (var c in new[] { _cCpu, _cStress, _cRam, _cGpu, _cCombo }) c.CheckedChanged += (s, e) => UpdateEstimate();
        var durRow = Ui.Flow(); durRow.Height = Theme.S(34); durRow.BackColor = Color.White;
        var dl = Ui.Lbl("Trajanje CPU stresa:", Theme.Base, Theme.Muted); dl.Margin = new Padding(0, Theme.S(7), Theme.S(6), 0);
        _stressDur.Items.AddRange(new object[] { "prema profilu", "1 min", "3 min", "5 min", "10 min", "15 min", "30 min", "60 min" });
        _stressDur.SelectedIndex = 0; _stressDur.Width = Theme.S(120); _stressDur.Margin = new Padding(0, Theme.S(3), 0, 0);
        _stressDur.SelectedIndexChanged += (s, e) => UpdateEstimate();
        durRow.Controls.Add(dl); durRow.Controls.Add(_stressDur);
        _start = new UiButton("Pokreni kompletnu analizu", BtnKind.Primary, Toggle) { Glyph = G.Play, AutoSize = false, Dock = DockStyle.Fill };
        var startHost = new Panel { BackColor = Color.White, Padding = new Padding(0, Theme.S(4), 0, Theme.S(4)) };
        startHost.Controls.Add(_start);
        var phTitle = Ui.Lbl("TOK TESTA", Theme.SmallBold, Theme.Muted, false); phTitle.Height = Theme.S(24); phTitle.TextAlign = ContentAlignment.BottomLeft;

        Ui.AddFill(left, _phases);
        Ui.AddTop(left, _prof);
        Ui.AddTop(left, Ui.Gap(4));
        Ui.AddTop(left, checks);
        Ui.AddTop(left, durRow);
        Ui.AddTop(left, _est);
        Ui.AddTop(left, startHost, Theme.S(50));
        Ui.AddTop(left, phTitle);

        // ---------------- DESNO GORE: uživo
        var live = new Card("Uživo", "opterećenje, takt, temperatura i brzina procesora tokom testa", G.Chart) { HeadColor = Theme.Violet };
        var stats = new TableLayoutPanel { ColumnCount = 4, RowCount = 2, BackColor = Color.White };
        for (int i = 0; i < 4; i++) stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        stats.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(18)));
        stats.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(34)));
        string[] caps = { "OPTEREĆENJE", "TAKT", "TEMPERATURA", "BRZINA (od početne)" };
        for (int i = 0; i < 4; i++) stats.Controls.Add(Ui.Lbl(caps[i], Theme.SmallBold, Theme.Muted), i, 0);
        stats.Controls.Add(_vLoad, 0, 1); stats.Controls.Add(_vGhz, 1, 1); stats.Controls.Add(_vTemp, 2, 1); stats.Controls.Add(_vPerf, 3, 1);
        _sLoad = _chart.Add("Opterećenje %", Theme.Accent);
        _sTemp = _chart.Add("Temperatura °C", Theme.Fail);
        _sPerf = _chart.Add("Brzina CPU %", Theme.Ok);
        _vTime.Height = Theme.S(18);
        Ui.AddFill(live, _chart);
        Ui.AddTop(live, stats, Theme.S(54));
        Ui.AddBottom(live, _vTime);

        // ---------------- DESNO DOLE: rezultati
        var res = new Card("Rezultat i objašnjenje", null, G.Checklist) { HeadColor = Theme.Ok };
        var tabs = Ui.Flow(); tabs.Height = Theme.S(46); tabs.BackColor = Color.White; tabs.Padding = new Padding(0, Theme.S(8), 0, 0);
        _tabF = new UiButton("Nalazi", BtnKind.Primary, () => ShowTab(true)) { Radius = Theme.S(16), MinimumSize = new Size(Theme.S(90), Theme.S(32)) };
        _tabK = new UiButton("Sva mjerenja", BtnKind.Ghost, () => ShowTab(false)) { Radius = Theme.S(16), MinimumSize = new Size(Theme.S(110), Theme.S(32)) };
        _save = new UiButton("Otvori izvještaj", BtnKind.Secondary, OpenReport) { Glyph = G.Doc, Enabled = false };
        _copy = new UiButton("Kopiraj tekst", BtnKind.Ghost, () => { if (_last != null) App.Copy(PerfAnalyzer.ToText(_last)); }) { Glyph = G.Copy, Enabled = false };
        tabs.Controls.Add(_tabF); tabs.Controls.Add(_tabK); tabs.Controls.Add(_save); tabs.Controls.Add(_copy);
        _resultsHost.Controls.Add(_fv); _fv.Dock = DockStyle.Fill;
        _resultsHost.Controls.Add(_kv); _kv.Dock = DockStyle.Fill; _kv.Visible = false;
        Ui.AddFill(res, _resultsHost);
        Ui.AddTop(res, _banner);
        Ui.AddTop(res, tabs);

        var right = new Panel { BackColor = Theme.Bg };
        Ui.AddFill(right, res);
        Ui.AddTop(right, live, Theme.S(250));
        Ui.AddTop(right, Ui.Gap(12));

        Ui.AddFill(this, right);
        Ui.AddLeft(this, left, Theme.S(370));
        Ui.AddLeft(this, Ui.Gap(12));

        ShowIntro();
        UpdateEstimate();
    }

    PerfProfile Prof => PerfProfile.All[Math.Max(0, Math.Min(PerfProfile.All.Length - 1, _prof.Selected))];

    void UpdateEstimate()
    {
        var p = Prof;
        int stressOverride = StressMins[Math.Max(0, _stressDur.SelectedIndex)] * 60;
        int t = p.EstimateSec(_cCpu.Checked, _cStress.Checked, _cRam.Checked, _cGpu.Checked, _cCombo.Checked && _cGpu.Checked);
        if (stressOverride > 0 && _cStress.Checked) t += stressOverride - p.StressSec;
        _cCombo.Enabled = _cGpu.Checked && p.ComboSec > 0 && _suite == null;
        _est.Text = $"Procijenjeno trajanje: ~{Math.Max(1, (int)Math.Round(t / 60.0))} min" + (_cGpu.Checked ? " · za grafiku se otvara prozor preglednika" : "");
        if (_suite == null) PreviewPhases();
    }

    void PreviewPhases()
    {
        var s = MakeSuite();
        s.Build();
        _phases.SetItems(s.Phases);
    }

    PerfSuite MakeSuite() => new()
    {
        Prof = Prof, DoCpu = _cCpu.Checked, DoStress = _cStress.Checked, DoRam = _cRam.Checked, DoGpu = _cGpu.Checked,
        DoCombo = _cCombo.Checked && _cGpu.Checked, StressSecOverride = StressMins[Math.Max(0, _stressDur.SelectedIndex)] * 60
    };

    void ShowIntro()
    {
        _banner.Sev = null; _banner.Areas.Clear();
        _banner.Title = "Kompletna analiza performansi";
        _banner.Sub = "Izaberite profil i kliknite \"Pokreni\". Sve se radi automatski – rezultat je objašnjen jednostavnim riječima.";
        _banner.FitHeight();
        _fv.SetFindings(new[]
        {
            new Finding(FSev.Info, "Napajanje", "1. Sistem i napajanje", "Provjerava da li je punjač priključen, plan i režim napajanja, ograničenja procesora (maks. stanje procesora), uštedu baterije i da li Windows koristi sve jezgre."),
            new Finding(FSev.Info, "Sistem", "2. Mirovanje", "Mjeri opterećenje i temperaturu bez rada i pronalazi programe koji u pozadini troše procesor (Windows Update, antivirus…)."),
            new Finding(FSev.Info, "Procesor", "3. Procesor – benchmark", "5 realnih zadataka (cijeli brojevi, SIMD/AVX, kompresija, AES šifriranje, sortiranje) na jednoj i na svim jezgrama + mjerenje stvarnog takta. Otkriva \"zakočen\" procesor (neoriginalan punjač, BD PROCHOT), Turbo koji ne radi i jezgre koje ne rade punom snagom."),
            new Finding(FSev.Info, "Hlađenje", "4. Procesor – dugotrajno opterećenje", "Svi proračuni se provjeravaju (ispravan procesor nikad ne griješi). Prati pad brzine nakon zagrijavanja (thermal throttling), temperaturu, takt i da li punjač drži opterećenje."),
            new Finding(FSev.Info, "RAM", "5. RAM memorija", "Brzina čitanja/pisanja, latencija, single/dual-channel, brzina modula i provjera grešaka u velikom dijelu memorije različitim uzorcima."),
            new Finding(FSev.Info, "Grafika", "6. Grafika", "3D benchmark u pregledniku (WebGL, hardversko ubrzanje), provjera grešaka u iscrtavanju, test grafičke memorije i pad performansi pod opterećenjem. Kod laptopa s dvije grafike testira obje."),
            new Finding(FSev.Info, "Hlađenje", "7. Procesor + grafika zajedno", "Najteži scenarij (kao igre): da li laptop izdrži puno opterećenje bez grešaka, pregrijavanja i pada snage."),
            new Finding(FSev.Info, "Poređenje", "Prije i poslije servisa", "Ponovite isti test na istom laptopu i istom načinu napajanja. Ovdje će se prikazati prethodne i nove vrijednosti."),
            new Finding(FSev.Info, "Poređenje", "Poređenje s istim modelom", "Svaki rezultat se čuva u Izvjestaji\\performanse.csv. Kad testirate više komada istog modela (npr. 20× Dell 5510), program automatski kaže da li je neki komad slabiji od ostalih."),
        });
    }

    void ShowTab(bool findings)
    {
        _fv.Visible = findings; _kv.Visible = !findings;
        _tabF.Kind = findings ? BtnKind.Primary : BtnKind.Ghost;
        _tabK.Kind = findings ? BtnKind.Ghost : BtnKind.Primary;
    }

    void SetConfigEnabled(bool on)
    {
        _prof.Enabled = on;
        foreach (var c in new Control[] { _cCpu, _cStress, _cRam, _cGpu, _stressDur }) c.Enabled = on;
        _cCombo.Enabled = on && _cGpu.Checked && Prof.ComboSec > 0;
    }

    void Toggle()
    {
        if (_suite != null) { _suite.Cancel(); _start.Text = "Zaustavljam…"; _start.Enabled = false; return; }
        if (!_cCpu.Checked && !_cStress.Checked && !_cRam.Checked && !_cGpu.Checked) { App.Main?.Toast("Označite bar jedan dio testa.", Lvl.Warn); return; }
        var s = MakeSuite();
        s.Build();
        _suite = s;
        _phases.SetItems(s.Phases);
        _chart.ClearData();
        _banner.Sev = null; _banner.Areas.Clear();
        _banner.Title = "Test je u toku…";
        _banner.Sub = "Ne radite ništa drugo na laptopu dok test traje. Nalazi se pojavljuju na kraju.";
        _banner.FitHeight();
        _fv.SetFindings(new[] { new Finding(FSev.Info, "", "Test radi", "Pratite tok testa lijevo i vrijednosti uživo iznad. Ventilator će se ubrzati – to je normalno. Za test grafike otvoriće se prozor preglednika; ne zatvarajte ga, zatvoriće se sam.") });
        ShowTab(true);
        _save.Enabled = _copy.Enabled = false;
        SetConfigEnabled(false);
        _start.Text = "Zaustavi test"; _start.Glyph = G.Stop; _start.Kind = BtnKind.Danger;
        App.SetKeepAwake(true);
        var started = DateTime.Now;
        s.PhaseChanged += ph => UiDo(() => _phases.Invalidate());
        s.Sampled += smp => UiDo(() => OnSample(smp, started));
        s.Finished += () => UiDo(() => OnFinished(s));
        new Thread(s.Run) { IsBackground = true, Name = "perf-suite" }.Start();
    }

    void UiDo(Action a) { if (IsDisposed || !IsHandleCreated) return; try { BeginInvoke(a); } catch { } }

    void OnSample(LiveSample s, DateTime started)
    {
        if (s.Load >= 0) { _vLoad.Text = $"{s.Load:0} %"; _chart.Push(_sLoad, (float)s.Load); }
        _vGhz.Text = s.GHz > 0 ? $"{s.GHz:0.00} GHz" : "–";
        if (s.Temp > 0)
        {
            _vTemp.Text = $"{s.Temp:0} °C";
            _vTemp.ForeColor = s.Temp >= 95 ? Theme.Fail : s.Temp >= 88 ? Theme.Warn : Theme.Text;
            _chart.Push(_sTemp, (float)s.Temp);
        }
        else _vTemp.Text = "n/d";
        if (s.RatePct > 0)
        {
            _vPerf.Text = $"{s.RatePct:0} %";
            _vPerf.ForeColor = s.RatePct < 70 ? Theme.Fail : s.RatePct < 85 ? Theme.Warn : Theme.Ok;
            _chart.Push(_sPerf, (float)Math.Min(110, s.RatePct));
        }
        else { _vPerf.Text = "–"; _vPerf.ForeColor = Theme.Text; }
        var el = DateTime.Now - started;
        var ph = _suite?.Phases.FirstOrDefault(p => p.State == 1);
        _vTime.Text = $"Proteklo {(int)el.TotalMinutes}:{el.Seconds:00}" + (ph != null ? "  ·  " + ph.Title : "") + (s.Bat != null && s.Bat.RateMW != 0 ? $"  ·  baterija {(s.Bat.RateMW > 0 ? "+" : "")}{s.Bat.RateMW / 1000.0:0.0} W" : "");
    }

    void OnFinished(PerfSuite s)
    {
        _suite = null;
        if (_closeAfterTest) App.Main.BeginInvoke((Action)App.Main.Close);
        App.SetKeepAwake(Settings.KeepAwake);
        _start.Enabled = true; _start.Text = "Pokreni kompletnu analizu"; _start.Glyph = G.Play; _start.Kind = BtnKind.Primary;
        SetConfigEnabled(true);
        _phases.Invalidate();
        var r = s.R;
        _last = r;
        var v = r.Verdict;
        _banner.Sev = v;
        _banner.Title = r.Stopped ? "Test je prekinut – djelimični rezultati" : r.Incomplete ? "Analiza nije potpuna • provjerite nalaze" : v == FSev.Bad ? "Pronađeni su problemi" : v == FSev.Warn ? "Ispravno, uz napomene" : "Sve ispravno";
        _banner.Sub = PerfAnalyzer.Summary(r);
        _banner.Areas = new[] { "Napajanje", "Procesor", "Hlađenje", "RAM", "Grafika" }
            .Where(a => r.Findings.Any(f => f.Area == a)).Select(a => (a, r.AreaSev(a))).ToList();
        _banner.FitHeight();
        _fv.SetFindings(r.Findings.OrderBy(f => Finding.Order(f.Sev)));
        _kv.SetSections(PerfAnalyzer.Sections(r));
        _copy.Enabled = true;
        try
        {
            Directory.CreateDirectory(AppPaths.ReportsDir);
            _lastFile = Path.Combine(AppPaths.ReportsDir, $"Performanse_{AppPaths.Safe(App.Hw?.DisplayName ?? "laptop", 40)}_{AppPaths.Safe(App.Hw?.Get("Serial") ?? "", 24)}_{r.Start:yyyyMMdd_HHmmss_fff}.html");
            File.WriteAllText(_lastFile, PerfAnalyzer.ToHtml(r), new UTF8Encoding(true));
            _save.Enabled = true;
        }
        catch (Exception ex) { Log.Write("Perf HTML: " + ex.Message); }
        RecordResults(s);
        App.Main?.Toast(r.Stopped ? "Test prekinut." : $"Analiza završena: {PerfAnalyzer.Verdict(v)}", v == FSev.Bad ? Lvl.Bad : v == FSev.Warn ? Lvl.Warn : Lvl.Good);
    }

    /// <summary>Upisuje rezultat u izvještaj (testovi Procesor, RAM, Grafika).</summary>
    internal static void RecordResults(PerfSuite s)
    {
        var r = s.R;
        string details = PerfAnalyzer.ToText(r);
        bool Done(string key) => s.Phases.Any(p => p.Key == key && p.State >= 2 && p.State <= 4);
        string Notes(params string[] areas) => string.Join("; ", r.Findings.Where(f => areas.Contains(f.Area) && f.Sev >= FSev.Warn).Select(f => f.Title));
        bool Failed(params string[] keys) => s.Phases.Any(p => p.Failed && keys.Contains(p.Key));
        if (Done("cpu") || Done("stress") || Failed("cpu", "stress"))
        {
            bool bad = r.CpuErrors > 0 || r.ComboErrors > 0 || r.Findings.Any(f => (f.Area == "Procesor" || f.Area == "Hlađenje") && f.Sev == FSev.Bad);
            string n = Notes("Procesor", "Hlađenje", "Napajanje");
            App.Results.Set("cpu", bad ? TStatus.Fail : Failed("cpu", "stress", "an") ? TStatus.None : TStatus.Pass,
                (r.MultiScore > 0 ? $"{r.SingleScore:0}/{r.MultiScore:0} bod." : "CPU stres") + (r.Sustained > 0 ? $", održivost {r.Sustained * 100:0} %" : "") + (r.MaxTemp > 0 ? $", maks. {r.MaxTemp:0} °C" : "") + (n.Length > 0 ? " – " + n : ""), details);
        }
        if (Done("ram") || Failed("ram"))
            App.Results.Set("ram", r.RamErrors > 0 || r.Findings.Any(f => f.Area == "RAM" && f.Sev == FSev.Bad) ? TStatus.Fail : Failed("ram", "an") ? TStatus.None : TStatus.Pass,
                $"{r.RamRead:0.0} GB/s, {Ui.FmtBytes(r.RamTestedBytes)}×{r.RamPassesDone}, greške: {r.RamErrors}" + (Notes("RAM") is var rn && rn.Length > 0 ? " – " + rn : ""), details);
        if (Failed("gpu") && !r.Gpu.Any(g => g.Ran))
            App.Results.Set("gpu", TStatus.None, "Test nije dovršen", details);
        if (Done("gpu") && r.Gpu.Any(g => g.Ran))
        {
            var g = r.Gpu.Last(x => x.Ran);
            bool bad = r.Findings.Any(f => f.Area == "Grafika" && f.Sev == FSev.Bad);
            App.Results.Set("gpu", bad ? TStatus.Fail : Failed("gpu", "an") ? TStatus.None : TStatus.Pass,
                $"{Ui.CleanName(g.Renderer)}: {g.Score:0} bod." + (g.Sustained > 0 ? $", održivost {Math.Min(100, g.Sustained * 100):0} %" : "") + $", greške {g.HashErrors + g.VramErrors}" + (Notes("Grafika") is var gn && gn.Length > 0 ? " – " + gn : ""), details);
        }
    }

    void OpenReport()
    {
        if (_lastFile != null && File.Exists(_lastFile)) App.Launch(_lastFile);
    }

    public override void OnActivated() { UpdateEstimate(); }
}

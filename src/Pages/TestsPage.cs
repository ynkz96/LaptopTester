namespace LaptopTester;

class TestCard : Control
{
    public readonly TestDef Def;
    readonly UiButton _run;
    readonly Font _icon = Theme.Icon(15f);
    static Color CardColor(string key) => key switch
    {
        "keyboard" => Theme.Indigo, "display" => Theme.Cyan, "speakers" => Theme.Pink, "mic" => Theme.Violet, "touchpad" => Theme.Teal,
        "camera" => Theme.Orange, "ports" => Theme.Accent, "battery" => Theme.Ok, "wireless" => Theme.Cyan, "disk" => Theme.Indigo,
        "cpu" => Theme.Fail, "ram" => Theme.Violet, "gpu" => Theme.Pink, _ => Theme.Accent
    };
    bool _hover;

    public TestCard(TestDef def, Action run)
    {
        Def = def;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(Theme.S(262), Theme.S(150));
        Margin = new Padding(Theme.S(6));
        Cursor = Cursors.Hand;
        _run = new UiButton(def.Interactive ? "Pokreni ▶" : "Otvori ▶", BtnKind.Primary, run) { MinimumSize = new Size(Theme.S(96), Theme.S(32)) };
        Controls.Add(_run);
        MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) run(); };
        var cm = new ContextMenuStrip();
        cm.Items.Add("Označi: Ispravno", null, (s, e) => App.Results.Set(def.Key, TStatus.Pass));
        cm.Items.Add("Označi: Neispravno", null, (s, e) => App.Results.Set(def.Key, TStatus.Fail));
        cm.Items.Add("Označi: N/A (nema na uređaju)", null, (s, e) => App.Results.Set(def.Key, TStatus.Skip));
        cm.Items.Add("Poništi rezultat", null, (s, e) => App.Results.Set(def.Key, TStatus.None, "", ""));
        ContextMenuStrip = cm;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_run != null) _run.Location = new Point(Width - _run.Width - Theme.S(12), Height - _run.Height - Theme.S(12));
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        var r = App.Results.Get(Def.Key);
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var p = Theme.Round(rect, Theme.S(8)))
        {
            using (var b = new SolidBrush(Color.White)) g.FillPath(b, p);
            var bc = r.Status == TStatus.Pass ? Theme.Ok : r.Status == TStatus.Fail ? Theme.Fail : _hover ? Theme.Accent : Theme.Border;
            using var pen = new Pen(bc, r.Status == TStatus.None && !_hover ? 1f : 2f);
            g.DrawPath(pen, p);
        }
        int x = Theme.S(14);
        var tint = r.Status == TStatus.Pass ? Theme.Ok : r.Status == TStatus.Fail ? Theme.Fail : CardColor(Def.Key);
        if (Theme.HasIconFont)
        {
            IconBadge.PaintBadge(g, new Rectangle(x, Theme.S(12), Theme.S(36), Theme.S(36)), Def.Glyph, tint, _icon);
            x += Theme.S(46);
        }
        TextRenderer.DrawText(g, Def.Name, Theme.H3, new Point(x, Theme.S(20)), Theme.Text);
        TextRenderer.DrawText(g, Def.Desc, Theme.Small, new Rectangle(Theme.S(14), Theme.S(54), Width - Theme.S(28), Theme.S(33)), Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        // status pilula
        string st = TestResults.Text(r.Status);
        var lvl = TestResults.Level(r.Status);
        var sz = TextRenderer.MeasureText(st, Theme.SmallBold);
        var chip = new Rectangle(Theme.S(14), Height - Theme.S(40), sz.Width + Theme.S(18), Theme.S(24));
        using (var p = Theme.Round(chip, chip.Height / 2f)) using (var b = new SolidBrush(Theme.Back(lvl))) g.FillPath(b, p);
        TextRenderer.DrawText(g, st, Theme.SmallBold, chip, Theme.Fore(lvl == Lvl.Normal ? Lvl.Muted : lvl), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (r.Note.Length > 0)
            TextRenderer.DrawText(g, r.Note, Theme.Small, new Rectangle(Theme.S(14), Theme.S(88), Width - Theme.S(28), Theme.S(18)), lvl == Lvl.Bad ? Theme.Fail : Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}

class ManualRow : Control
{
    public readonly string Name_;
    Rectangle _ok, _fail, _na;
    public ManualRow(string name)
    {
        Name_ = name;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = Theme.S(40);
        Cursor = Cursors.Hand;
    }
    string Key => "m:" + Name_;
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);
        using (var p = new Pen(Color.FromArgb(238, 241, 245))) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        var r = App.Results.Get(Key);
        int bw = Theme.S(38), bh = Theme.S(26), by = (Height - bh) / 2;
        _na = new Rectangle(Width - bw - Theme.S(4), by, bw, bh);
        _fail = new Rectangle(_na.X - bw - Theme.S(3), by, bw, bh);
        _ok = new Rectangle(_fail.X - bw - Theme.S(3), by, bw, bh);
        string label = Name_ + (r.Note.Length > 0 ? "  –  " + r.Note : "");
        TextRenderer.DrawText(g, label, Theme.Base, new Rectangle(Theme.S(4), 0, _ok.X - Theme.S(8), Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        Btn(g, _ok, "✔", r.Status == TStatus.Pass, Theme.Ok);
        Btn(g, _fail, "✖", r.Status == TStatus.Fail, Theme.Fail);
        Btn(g, _na, "N/A", r.Status == TStatus.Skip, Theme.Neutral);
    }
    static void Btn(Graphics g, Rectangle r, string t, bool on, Color c)
    {
        using var p = Theme.Round(r, Theme.S(5));
        using (var b = new SolidBrush(on ? c : Color.White)) g.FillPath(b, p);
        using (var pen = new Pen(on ? c : Theme.Border)) g.DrawPath(pen, p);
        TextRenderer.DrawText(g, t, Theme.SmallBold, r, on ? Color.White : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        var cur = App.Results.Get(Key).Status;
        TStatus? st = _ok.Contains(e.Location) ? TStatus.Pass : _fail.Contains(e.Location) ? TStatus.Fail : _na.Contains(e.Location) ? TStatus.Skip : null;
        if (st != null) App.Results.Set(Key, cur == st ? TStatus.None : st.Value);
        else
        {
            string note = Prompt.Show("Napomena za: " + Name_, App.Results.Get(Key).Note);
            if (note != null) App.Results.Set(Key, cur, note);
        }
    }
}

static class Prompt
{
    public static string Show(string title, string value = "", bool multi = false)
    {
        using var f = new Form { Text = title, StartPosition = FormStartPosition.CenterParent, Font = Theme.Base, MinimizeBox = false, MaximizeBox = false, ShowIcon = false, ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.FixedDialog };
        f.ClientSize = new Size(Theme.S(460), Theme.S(multi ? 260 : 110));
        f.Padding = new Padding(Theme.S(12));
        var tb = Ui.Text(multi: multi);
        tb.Text = value ?? "";
        var flow = Ui.Flow(false, FlowDirection.RightToLeft); flow.Height = Theme.S(46);
        var ok = new UiButton("U redu", BtnKind.Primary, () => { f.DialogResult = DialogResult.OK; f.Close(); });
        flow.Controls.Add(ok);
        flow.Controls.Add(new UiButton("Odustani", BtnKind.Secondary, () => { f.DialogResult = DialogResult.Cancel; f.Close(); }));
        if (multi) Ui.AddFill(f, tb); else Ui.AddTop(f, tb);
        Ui.AddBottom(f, flow);
        f.AcceptButton = multi ? null : ok;
        return f.ShowDialog(App.Main) == DialogResult.OK ? tb.Text : null;
    }
}

class TestsPage : Page
{
    readonly FlowLayoutPanel _grid = new() { AutoScroll = true, BackColor = Theme.Bg, Padding = new Padding(0) };
    readonly Panel _manualList = new() { AutoScroll = true, BackColor = Color.White };
    readonly Label _summary = Ui.Lbl("", Theme.H3);
    readonly Meter _progress = new() { BarColor = Theme.Ok };
    readonly List<TestCard> _cards = new();

    static readonly string[] WizardOrder = { "keyboard", "display", "speakers", "mic", "touchpad", "camera", "ports", "battery", "wireless" };

    public TestsPage()
    {
        Subtitle = "Kliknite na test ili pokrenite čarobnjak koji vodi kroz sve interaktivne testove redom";
        var top = new Panel { BackColor = Theme.Bg };
        _summary.Location = new Point(0, Theme.S(4));
        _progress.Location = new Point(0, Theme.S(34));
        _progress.Size = new Size(Theme.S(360), Theme.S(10));
        var btns = Ui.Flow(false, FlowDirection.RightToLeft); btns.AutoSize = true;
        btns.Controls.Add(new UiButton("▶  Pokreni sve redom (čarobnjak)", BtnKind.Primary, RunWizard) { MinimumSize = new Size(Theme.S(250), Theme.S(40)), Font = Theme.Bold });
        btns.Controls.Add(new UiButton("Resetuj rezultate", BtnKind.Secondary, () =>
        {
            if (MessageBox.Show("Obrisati sve rezultate testova za ovaj uređaj?", "Reset", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) App.Results.Reset();
        }) { MinimumSize = new Size(Theme.S(130), Theme.S(40)) });
        top.Controls.Add(_summary); top.Controls.Add(_progress); top.Controls.Add(btns);
        _top = top; _btns = btns;
        top.Resize += (s, e) => LayoutTop();
        _summary.TextChanged += (s, e) => LayoutTop();
        _grid.Resize += (s, e) => FitCards();

        foreach (var d in TestResults.Defs)
        {
            var c = new TestCard(d, () => Run(d.Key));
            _cards.Add(c);
            _grid.Controls.Add(c);
        }

        var manual = new Card("Ručne provjere", "✔ / ✖ / N/A · klik na naziv = napomena");
        var edit = new UiButton("Uredi listu…", BtnKind.Ghost, EditManual);
        var mb = Ui.Flow(); mb.Height = Theme.S(42); mb.Controls.Add(edit);
        Ui.AddFill(manual, _manualList);
        Ui.AddBottom(manual, mb);
        BuildManual();

        Ui.AddFill(this, _grid);
        Ui.AddTop(this, top, Theme.S(52));
        Ui.AddRight(this, manual, Theme.S(380));
        Ui.AddRight(this, Ui.Gap(10));
        App.Results.Changed += Refresh2;
        Refresh2();
    }

    Panel _top;
    FlowLayoutPanel _btns;
    bool _layingTop;

    /// <summary>Sažetak lijevo, dugmad desno; kad nema mjesta (uzak prozor / veliki zoom) sažetak ide ispod dugmadi.</summary>
    void LayoutTop()
    {
        if (_top == null || _layingTop) return;
        _layingTop = true;
        try
        {
            _btns.Location = new Point(Math.Max(0, _top.Width - _btns.Width), 0);
            bool below = _summary.PreferredWidth + Theme.S(16) > _btns.Left;
            int y = below ? _btns.Bottom + Theme.S(8) : Theme.S(4);
            _summary.Location = new Point(0, y);
            _progress.Location = new Point(0, _summary.Bottom + Theme.S(6));
            _progress.Width = Math.Min(Theme.S(360), Math.Max(Theme.S(120), (below ? _top.Width : _btns.Left - Theme.S(16))));
            int h = Math.Max(Theme.S(52), _progress.Bottom + Theme.S(8));
            if (_top.Height != h) _top.Height = h;
        }
        finally { _layingTop = false; }
    }

    /// <summary>Kartice testova se rastegnu na širinu kolone – bez praznog ruba desno i bez vodoravnog scrolla.</summary>
    void FitCards()
    {
        if (_cards.Count == 0) return;
        int gap = _cards[0].Margin.Horizontal;
        int avail = Ui.ContentWidth(_grid) - _grid.Padding.Horizontal - 2;
        if (avail <= 0) return;
        int cols = Math.Max(1, avail / (Theme.S(262) + gap));
        int w = Math.Max(Theme.S(200), avail / cols - gap);
        _grid.SuspendLayout();
        foreach (var c in _cards) if (c.Width != w) c.Width = w;
        _grid.ResumeLayout();
    }

    public void ApplyProfile()
    {
        BuildManual();
        App.Main?.SetSubtitle(this, "Profil • " + Settings.ProfileName + "   ·   portovi, tastatura i ručne provjere");
        Refresh2();
    }

    void BuildManual()
    {
        while (_manualList.Controls.Count > 0) _manualList.Controls[0].Dispose();
        foreach (var name in Settings.ManualChecks)
        {
            var row = new ManualRow(name) { Dock = DockStyle.Top };
            _manualList.Controls.Add(row);
            row.BringToFront();
        }
    }

    void EditManual()
    {
        string v = Prompt.Show("Ručne provjere – jedna stavka po liniji", string.Join(Environment.NewLine, Settings.ManualChecks), true);
        if (v == null) return;
        Settings.ManualChecks = v.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList();
        Settings.Save();
        BuildManual();
        App.Results.RaiseChanged();
    }

    void Refresh2()
    {
        if (InvokeRequired) { BeginInvoke((Action)Refresh2); return; }
        var all = App.Results.Tests.ToList();
        int done = all.Count(t => t.Status != TStatus.None), ok = all.Count(t => t.Status == TStatus.Pass), fail = all.Count(t => t.Status == TStatus.Fail);
        _summary.Text = $"Testirano {done} / {all.Count}     ✔ {ok} ispravno     ✖ {fail} neispravno";
        _summary.ForeColor = fail > 0 ? Theme.Fail : done == all.Count ? Theme.Ok : Theme.Text;
        _progress.Value = all.Count == 0 ? 0 : done / (double)all.Count;
        _progress.BarColor = fail > 0 ? Theme.Warn : Theme.Ok;
        foreach (var c in _cards) c.Invalidate();
        foreach (Control r in _manualList.Controls) r.Invalidate();
    }

    public static TestFormBase CreateForm(string key) => key switch
    {
        "keyboard" => new KeyboardTestForm(),
        "display" => new DisplayTestForm(),
        "speakers" => new SpeakerTestForm(),
        "mic" => new MicTestForm(),
        "touchpad" => new TouchpadTestForm(),
        "camera" => new CameraTestForm(),
        "ports" => new PortsTestForm(),
        "battery" => new BatteryTestForm(),
        "wireless" => new WirelessTestForm(),
        _ => null
    };

    public void Run(string key)
    {
        switch (key)
        {
            case "disk": App.Main.Navigate(App.Main.Disk); return;
            case "cpu": case "ram": case "gpu": App.Main.GoTo<PerfPage>(); return;
        }
        using var f = CreateForm(key);
        if (f == null) return;
        f.ShowDialog(App.Main);
    }

    void RunWizard()
    {
        int n = 0;
        foreach (var key in WizardOrder)
        {
            using var f = CreateForm(key);
            if (f == null) continue;
            f.WizardMode = true;
            n++;
            f.SetTitle($"Korak {n}/{WizardOrder.Length}:  {f.Text.Replace(" — LaptopTester", "")}");
            f.ShowDialog(App.Main);
            if (f.AbortWizard) { App.Main.Toast("Čarobnjak prekinut."); return; }
        }
        App.Main.Navigate(App.Main.Report);
        MessageBox.Show(App.Main, "Svi interaktivni testovi su prođeni.\n\nProvjerite još Disk (automatski iz SMART-a), po potrebi CPU/RAM test i ručne provjere, pa spremite izvještaj.",
            "Čarobnjak završen", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}

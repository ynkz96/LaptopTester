namespace LaptopTester;

class StatTile : Control
{
    public string Caption = "", Value = "", Sub = "";
    public Lvl Level = Lvl.Normal;
    public string Glyph = "";
    public Color Tint = Theme.Accent;
    readonly Font _icon = Theme.Icon(14f);
    static Font _valueSmall;
    bool _hover;

    public StatTile()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.White;
        Margin = new Padding(Theme.S(4));
        Cursor = Cursors.Hand;
        _valueSmall ??= Theme.F(Theme.Bold.FontFamily, 9f, FontStyle.Bold);
    }

    public void Set(string value, string sub, Lvl lvl = Lvl.Normal) { Value = value ?? ""; Sub = sub ?? ""; Level = lvl; Invalidate(); }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    const TextFormatFlags One = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top;

    static int W(string t, Font f) => TextRenderer.MeasureText(t, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
    /// <summary>Skraćuje tekst da stane u širinu (dodaje "…").</summary>
    public static string Fit(string t, Font f, int width)
    {
        if (string.IsNullOrEmpty(t) || W(t, f) <= width) return t;
        int lo = 0, hi = t.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (W(t.Substring(0, mid).TrimEnd(' ', '·', ',') + "…", f) <= width) lo = mid; else hi = mid - 1;
        }
        return t.Substring(0, lo).TrimEnd(' ', '·', ',') + "…";
    }

    static int LineH(Font f) => Theme.LineHeight(f);

    /// <summary>Najmanja visina pri kojoj se vide naslov, vrijednost i jedan red opisa (računa se iz fontova,
    /// pa vrijedi za svako Windows skaliranje i veličinu prikaza).</summary>
    public static int MinHeight() => Math.Max(Theme.S(58),
        Theme.S(10) + LineH(Theme.SmallBold) + Theme.S(4) + LineH(Theme.Bold) + Theme.S(3) + LineH(Theme.Small) + Theme.S(9));
    /// <summary>Visina za dva reda opisa.</summary>
    public static int PrefHeight() => MinHeight() + LineH(Theme.Small) + Theme.S(4);

    /// <summary>Prelama tekst po riječima u najviše maxLines redova; zadnji red nosi ostatak (crta se s "…").</summary>
    public static List<string> Wrap(string text, Font f, int width, int maxLines)
    {
        var lines = new List<string>();
        var words = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        int i = 0;
        while (i < words.Length)
        {
            if (lines.Count == maxLines - 1) { lines.Add(string.Join(" ", words.Skip(i))); break; }
            string line = words[i++];
            while (i < words.Length && W(line + " " + words[i], f) <= width) line += " " + words[i++];
            lines.Add(line);
        }
        return lines;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.EffectiveBack(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rr = new RectangleF(1f, 0.5f, Width - 3f, Height - 3f);
        using (var sp = Theme.Round(new RectangleF(rr.X, rr.Y + 1.5f, rr.Width, rr.Height), Theme.S(10)))
        using (var sb = new SolidBrush(Color.FromArgb(_hover ? 26 : 12, 15, 23, 42))) g.FillPath(sb, sp);
        using (var p = Theme.Round(rr, Theme.S(10)))
        {
            using (var b = new SolidBrush(_hover ? Color.FromArgb(250, 252, 255) : Color.White)) g.FillPath(b, p);
            using (var pen = new Pen(_hover || Focused ? Theme.Mix(Theme.Accent, Color.White, 0.3) : Theme.Border)) g.DrawPath(pen, p);
        }
        if (Level != Lvl.Normal)
            using (var lp = Theme.Round(new RectangleF(rr.X + Theme.S(1), rr.Y + Theme.S(14), Theme.S(4), rr.Height - Theme.S(28)), Theme.S(2)))
            using (var b = new SolidBrush(Theme.Fore(Level))) g.FillPath(b, lp);
        int x = Theme.S(16);
        if (Theme.HasIconFont)
        {
            IconBadge.PaintBadge(g, new Rectangle(x, Theme.S(12), Theme.S(34), Theme.S(34)), Glyph, Tint, _icon);
            x += Theme.S(44);
        }
        // naslov + "Detalji ›"
        string more = _hover ? "Detalji ›" : "›";
        int moreW = W(more, Theme.SmallBold);
        TextRenderer.DrawText(g, more, Theme.SmallBold, new Point(Width - moreW - Theme.S(10), Theme.S(10)), _hover ? Theme.Accent : Theme.Muted, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Fit(Caption.ToUpperInvariant(), Theme.SmallBold, Width - x - moreW - Theme.S(16)), Theme.SmallBold, new Point(x, Theme.S(10)), Theme.Muted, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        int textW = Width - x - Theme.S(14);
        if (textW < 20) return;

        // Vrijednost: normalni font -> manji font -> dva reda
        string v = string.IsNullOrEmpty(Value) ? "–" : Value;
        var vf = Theme.Bold;
        if (W(v, vf) > textW) vf = _valueSmall;
        int vlh = LineH(vf);
        int y = Theme.S(10) + LineH(Theme.SmallBold) + Theme.S(4);
        var subLines = Sub.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        int slh = LineH(Theme.Small);
        int bottom = Height - Theme.S(6);
        // ako vrijednost ne stane u jedan red, a ima mjesta, prelomi je u dva
        int maxValueLines = (bottom - y - slh * Math.Min(1, subLines.Count)) / vlh >= 2 ? 2 : 1;
        var vLines = W(v, vf) > textW ? Wrap(v, vf, textW, maxValueLines) : new List<string> { v };
        foreach (var l in vLines)
        {
            TextRenderer.DrawText(g, Fit(l, vf, textW), vf, new Rectangle(x, y, textW + Theme.S(4), vlh), Theme.Text, One);
            y += vlh;
        }
        y += Theme.S(3);

        // Podnaslov: redovi odvojeni '\n'; jedan dugi red se prelama
        int avail = Math.Max(0, (bottom - y) / slh);
        if (avail == 0 || subLines.Count == 0) return;
        if (subLines.Count == 1 && W(subLines[0], Theme.Small) > textW) subLines = Wrap(subLines[0], Theme.Small, textW, avail);
        else if (subLines.Count > avail)
        {
            var keep = subLines.Take(avail - 1).ToList();
            keep.Add(string.Join(" · ", subLines.Skip(avail - 1)));
            subLines = keep;
        }
        var sc = Level == Lvl.Normal ? Theme.Muted : Theme.Fore(Level);
        foreach (var l in subLines.Take(avail))
        {
            TextRenderer.DrawText(g, Fit(l, Theme.Small, textW), Theme.Small, new Rectangle(x, y, textW + Theme.S(4), slh), sc, One);
            y += slh;
        }
    }
}

/// <summary>Prozor s detaljnim informacijama o jednoj komponenti (otvara se klikom na pločicu).</summary>
class ComponentDetailsForm : Form
{
    readonly KvList _kv = new();
    /// <summary>Akcija koja se izvršava nakon zatvaranja prozora (npr. otvaranje testa).</summary>
    public Action Pending;

    public ComponentDetailsForm(string title, string glyph, string value, string sub, Lvl lvl, IEnumerable<InfoSection> sections, (string text, Action act)[] actions)
    {
        Text = title + " — detalji";
        Font = Theme.Base;
        BackColor = Theme.Bg;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        KeyPreview = true;
        var wa = Screen.FromControl(App.Main ?? (Control)this).WorkingArea;
        Size = new Size(Math.Min(Theme.S(860), wa.Width - 40), Math.Min(Theme.S(620), wa.Height - 40));
        MinimumSize = new Size(Math.Min(Theme.S(520), Width), Math.Min(Theme.S(360), Height));
        try { Icon = App.Main?.Icon; } catch { }

        // Zaglavlje
        var head = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(16), Theme.S(12), Theme.S(16), Theme.S(10)) };
        head.Paint += (s, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawLine(p, 0, head.Height - 1, head.Width, head.Height - 1); };
        int x = Theme.S(18);
        if (Theme.HasIconFont)
        {
            var ic = Ui.Lbl(glyph, Theme.Icon(22f), Theme.Accent);
            ic.Location = new Point(Theme.S(18), Theme.S(16));
            head.Controls.Add(ic);
            x += Theme.S(46);
        }
        var t = Ui.Lbl(title, Theme.H2, Theme.Text);
        t.Location = new Point(x, Theme.S(10));
        var v = Ui.Lbl(value, Theme.H3, Theme.Text, false);
        v.Location = new Point(x, Theme.S(36));
        var sb = Ui.Lbl(sub.Replace("\n", "   ·   "), Theme.Small, lvl == Lvl.Normal ? Theme.Muted : Theme.Fore(lvl), false);
        sb.Location = new Point(x, Theme.S(60));
        head.Controls.Add(t); head.Controls.Add(v); head.Controls.Add(sb);
        head.Resize += (s, e) =>
        {
            v.Size = new Size(Math.Max(50, head.Width - x - Theme.S(16)), Theme.S(22));
            sb.Size = new Size(Math.Max(50, head.Width - x - Theme.S(16)), Theme.S(34));
            v.AutoEllipsis = sb.AutoEllipsis = true;
        };

        // Lista
        var card = new Card();
        _kv.Columns[0].Width = Theme.S(250);
        var list = sections.ToList();
        if (list.Count == 0 || list.All(x2 => x2.Items.Count == 0))
        {
            var empty = new InfoSection(title);
            empty.Add("Info", App.Hw == null ? "Konfiguracija se još iščitava…" : "Nema dodatnih podataka.");
            list = new List<InfoSection> { empty };
        }
        _kv.SetSections(list);
        Ui.AddFill(card, _kv);

        // Dugmad
        var bar = Ui.Flow(false, FlowDirection.LeftToRight);
        bar.Padding = new Padding(Theme.S(12), Theme.S(8), Theme.S(12), Theme.S(8));
        bool first = true;
        foreach (var (text, act) in actions ?? new (string, Action)[0])
        {
            var a = act;
            bar.Controls.Add(new UiButton(text, first ? BtnKind.Primary : BtnKind.Secondary, () => { Pending = a; Close(); }));
            first = false;
        }
        bar.Controls.Add(new UiButton("Kopiraj sve", BtnKind.Ghost, () => App.Copy(title + Environment.NewLine + _kv.AllText())));
        var close = new UiButton("Zatvori", BtnKind.Secondary, Close);
        var barHost = new Panel { BackColor = Theme.Bg };
        barHost.Controls.Add(bar);
        barHost.Controls.Add(close);
        bar.AutoSize = true;
        barHost.Resize += (s, e) => close.Location = new Point(barHost.Width - close.Width - Theme.S(14), Theme.S(11));
        bar.Location = new Point(0, 0);
        CancelButton = close;

        var body = new Panel { BackColor = Theme.Bg, Padding = new Padding(Theme.S(14), Theme.S(12), Theme.S(14), 0) };
        Ui.AddFill(body, card);

        Ui.AddFill(this, body);
        Ui.AddTop(this, head, Theme.S(102));
        Ui.AddBottom(this, barHost, Theme.S(58));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
        base.OnKeyDown(e);
    }
}

class OverviewPage : Page
{
    readonly GradientPanel _hero = new() { From = Color.FromArgb(37, 99, 235), To = Color.FromArgb(109, 40, 217) };
    readonly ScoreRing _ring = new();
    readonly Spinner _spin = new() { Color = Color.White };
    readonly Dictionary<string, StatTile> _tiles = new();
    readonly ListView _warn = new() { View = View.Details, HeaderStyle = ColumnHeaderStyle.None, BorderStyle = BorderStyle.None, FullRowSelect = true, Font = Theme.Base, ShowItemToolTips = true };
    readonly ToolTip _tip = new() { InitialDelay = 400, AutoPopDelay = 15000 };
    readonly FlowLayoutPanel _heroBtns = Ui.Flow(false);
    readonly ScrollHost _body = new() { BackColor = Theme.Bg };
    Card _warnCard;
    int _chipsY;
    Label _warnTitle;
    string _name = "Iščitavam konfiguraciju…", _scoreText = "", _scoreSub = "";
    List<string> _chips = new() { "Ovo traje 5–20 sekundi (SMART, baterija, aktivacija…)" };

    static readonly (string key, string cap, string glyph, Color tint)[] TileDefs =
    {
        ("cpu", "Procesor", G.Speed, Theme.Indigo), ("ram", "Memorija", G.Memory, Theme.Violet), ("disk", "Disk", G.Disk, Theme.Accent),
        ("gpu", "Grafika", G.Video, Theme.Pink), ("screen", "Ekran", G.Monitor, Theme.Cyan), ("bat", "Baterija", G.Battery, Theme.Ok),
        ("win", "Windows", G.Home, Theme.Accent), ("net", "Mreža", G.Wifi, Theme.Teal), ("dev", "Uređaji i portovi", G.Devices, Theme.Orange),
        ("sec", "Sigurnost i vlasništvo", G.Lock, Theme.Fail), ("stab", "Stabilnost sistema", G.Health, Theme.Pink), ("tests", "Testovi", G.Checklist, Theme.Ok),
    };

    public OverviewPage()
    {
        // ---- Hero
        _hero.Padding = new Padding(Theme.S(24), Theme.S(16), Theme.S(24), Theme.S(14));
        _hero.Paint += PaintHero;
        _ring.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _hero.Controls.Add(_ring);
        _spin.Size = new Size(Theme.S(26), Theme.S(26));
        _spin.Location = new Point(Theme.S(24), Theme.S(22));
        _hero.Controls.Add(_spin);
        _heroBtns.AutoSize = true;
        _heroBtns.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _heroBtns.BackColor = Color.Transparent;
        void HB(string t, string glyph, Action a) => _heroBtns.Controls.Add(new UiButton(t, BtnKind.Light, a) { Glyph = glyph, MinimumSize = new Size(Theme.S(60), Theme.S(32)), Radius = Theme.S(16) });
        HB("Kopiraj S/N", G.Copy, () => App.Copy(App.Hw?.Get("Serial")));
        HB("Red za Excel", G.Copy, () => { if (App.Hw != null) App.Copy(ReportBuilder.TsvRow(App.Hw)); });
        HB("Sve informacije", G.Info, ShowAll);
        HB("Garancija ↗", G.Shield, () => Vendor.OpenWarranty(App.Hw));
        HB("Drajveri proizvođača ↗", G.Download, () => Vendor.OpenDrivers(App.Hw));
        _hero.Controls.Add(_heroBtns);
        _hero.Resize += (s, e) => LayoutHero();

        // ---- Pločice (raspored u ArrangeBody: 3, 4 ili 6 kolona prema prostoru)
        foreach (var (key, cap, glyph, tint) in TileDefs)
        {
            var t = new StatTile { Caption = cap, Glyph = glyph, Tint = tint, Margin = Padding.Empty };
            _tiles[key] = t;
            string k = key;
            t.Click += (s, e) => ShowDetails(k);
            _tip.SetToolTip(t, "Klikni za detalje");
            _body.Controls.Add(t);
        }

        // ---- Upozorenja
        var warnCard = _warnCard = new Card("Upozorenja i napomene", null, G.Warning) { HeadColor = Theme.Warn };
        _warnTitle = warnCard.TitleLabel;
        var intake = new UiButton("Brzi prijem", BtnKind.Ghost, ShowIntake)
            { AutoSize = false, Size = new Size(Theme.S(140), Theme.S(31)), Dock = DockStyle.Right };
        _warnTitle.Parent.Controls.Add(intake);
        _warn.Columns.Add("", Theme.S(600));
        _warn.Resize += (s, e) => { if (_warn.Columns.Count > 0) _warn.Columns[0].Width = Math.Max(100, _warn.ClientSize.Width - 4); };
        _warn.DoubleClick += (s, e) =>
        {
            if (_warn.SelectedItems.Count == 0) return;
            string t = _warn.SelectedItems[0].ToolTipText ?? "";
            if (t.IndexOf("drajver", StringComparison.OrdinalIgnoreCase) >= 0) DriverForm.ShowTool(); else App.Copy(t);
        };
        Ui.AddFill(warnCard, _warn);

        _hero.Height = Theme.S(152);
        _hero.Margin = warnCard.Margin = Padding.Empty; // ScrollHost računa margine u širinu sadržaja
        _body.Controls.Add(_hero);
        _body.Controls.Add(warnCard);
        _body.Arrange = ArrangeBody;
        Ui.AddFill(this, _body);
    }

    /// <summary>Visina zaglavlja iz stvarnih fontova (naziv, "pilule", dugmad), najmanje kao ranije.</summary>
    int HeroHeight()
    {
        using var nf = Theme.F("Segoe UI", 19f, FontStyle.Bold);
        _chipsY = Math.Max(Theme.S(56), Theme.S(14) + Theme.LineHeight(nf) + Theme.S(6));
        int h = _chipsY + Theme.S(24) + Theme.S(12) + _heroBtns.Height + Theme.S(12);
        return Math.Max(Math.Max(Theme.S(152), _ring.Height + Theme.S(28)), h);
    }

    int WarnHeight(int rows)
    {
        int rowH = _warn.Font.Height + Theme.S(5);
        try { if (_warn.IsHandleCreated && _warn.Items.Count > 0) rowH = Math.Max(rowH, _warn.GetItemRect(0).Height); } catch { }
        var head = _warnTitle?.Parent;
        return _warnCard.Padding.Vertical + (head?.Height ?? Theme.S(32)) + rows * rowH + Theme.S(8);
    }

    /// <summary>Raspored Pregleda: zaglavlje, pločice, upozorenja. Pločice nikad nisu niže od sadržaja
    /// (StatTile.MinHeight); ako prozor nije dovoljno visok, bira se više kolona (4 ili 6), a tek onda
    /// se stranica pomjera (scroll) – ništa se ne odsijeca, na bilo kojoj rezoluciji i skaliranju.</summary>
    void ArrangeBody(ScrollHost host)
    {
        int W = Ui.ContentWidth(host) - 1, H = host.ClientSize.Height;
        if (W < 60 || H < 60) return;
        int gap = Theme.S(10);
        var sp = host.AutoScrollPosition;
        var tiles = TileDefs.Select(d => _tiles[d.key]).ToList();
        int n = tiles.Count;

        int heroH = HeroHeight();
        int warnRows = Math.Max(2, Math.Min(6, _warn.Items.Count));
        int warnMin = WarnHeight(2), warnPref = WarnHeight(warnRows);
        int tMin = StatTile.MinHeight(), tPref = StatTile.PrefHeight(), tMax = tPref + Theme.S(22);

        int colsMax = Math.Max(1, (W + gap) / (Theme.S(230) + gap));
        int Rows(int c) => (n + c - 1) / c;
        int Need(int c) => Rows(c) * tMin + (Rows(c) - 1) * gap;
        int room = H - heroH - warnMin - 2 * gap;
        int cols = Math.Min(3, colsMax);
        if (colsMax >= 4 && Need(cols) > room) cols = 4;
        if (colsMax >= 6 && Need(cols) > room) cols = 6;
        int rows = Rows(cols);

        int th = (H - heroH - warnPref - 2 * gap - (rows - 1) * gap) / rows;
        if (th < tMin) th = (H - heroH - warnMin - 2 * gap - (rows - 1) * gap) / rows;
        th = Math.Max(tMin, Math.Min(tMax, th));
        int tilesH = rows * th + (rows - 1) * gap;
        int warnH = Math.Max(warnMin, H - heroH - tilesH - 2 * gap);

        _hero.SetBounds(sp.X, sp.Y, W, heroH);
        int y = heroH + gap;
        int tw = (W - (cols - 1) * gap) / cols;
        for (int i = 0; i < n; i++)
        {
            int c = i % cols, r = i / cols;
            int x = c * (tw + gap);
            int w = c == cols - 1 ? W - x : tw;
            tiles[i].SetBounds(sp.X + x, sp.Y + y + r * (th + gap), w, th);
        }
        y += tilesH + gap;
        _warnCard.SetBounds(sp.X, sp.Y + y, W, warnH);
        y += warnH;
        var min = y > H + 1 ? new Size(0, y) : Size.Empty;
        if (host.AutoScrollMinSize != min) host.AutoScrollMinSize = min;
    }

    void LayoutHero()
    {
        _ring.Location = new Point(_hero.Width - _ring.Width - Theme.S(28), (_hero.Height - _ring.Height) / 2);
        var buttons = _heroBtns.Controls.Cast<UiButton>().ToArray();
        var shortNames = new[] { "S/N", "Excel", "Detalji", "Garancija ↗", "Drajveri ↗" };
        int room = Math.Max(100, _ring.Left - Theme.S(30));
        bool compact = room < Theme.S(820);
        for (int i = 0; i < buttons.Length; i++)
        {
            var button = buttons[i];
            if (button.Tag == null) { button.Tag = (button.Text, button.Glyph); _tip.SetToolTip(button, button.Text); }
            var (title, glyph) = ((string, string))button.Tag;
            button.Glyph = compact ? "" : glyph;
            button.Text = compact && i < shortNames.Length ? shortNames[i] : title;
            button.AutoSize = !compact;
            if (compact) button.Width = room / buttons.Length - button.Margin.Horizontal;
        }
        _heroBtns.MaximumSize = new Size(room, 0);
        _heroBtns.Location = new Point(Theme.S(18), _hero.Height - _heroBtns.Height - Theme.S(12));
        _hero.Invalidate();
    }

    void PaintHero(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int x = Theme.S(24) + (_spin.Visible ? Theme.S(36) : 0);
        int maxW = _ring.Left - x - Theme.S(30);
        using (var nf = Theme.F("Segoe UI", 19f, FontStyle.Bold))
            TextRenderer.DrawText(g, StatTile.Fit(_name, nf, maxW), nf, new Point(x, Theme.S(14)), Color.White, TextFormatFlags.NoPadding);
        // "pilule" s podacima
        int cx = Theme.S(24), cy = _chipsY > 0 ? _chipsY : Theme.S(56);
        foreach (var c in _chips.Where(x => x.Length > 0))
        {
            var w = TextRenderer.MeasureText(c, Theme.SmallBold).Width + Theme.S(18);
            if (cx + w > _ring.Left - Theme.S(24) - TextRenderer.MeasureText(_scoreSub, Theme.Small).Width) break;
            var r = new Rectangle(cx, cy, w, Theme.S(24));
            using (var p = Theme.Round(r, r.Height / 2f)) using (var b = new SolidBrush(Color.FromArgb(48, 255, 255, 255))) g.FillPath(b, p);
            TextRenderer.DrawText(g, c, Theme.SmallBold, r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            cx += w + Theme.S(6);
        }
        // tekst ispod prstena
        if (_scoreSub.Length > 0)
        {
            var sw = TextRenderer.MeasureText(_scoreSub, Theme.Small).Width;
            int rx = _ring.Left - sw - Theme.S(16);
            TextRenderer.DrawText(g, _scoreText, Theme.H3, new Point(_ring.Left - TextRenderer.MeasureText(_scoreText, Theme.H3).Width - Theme.S(16), _ring.Top + Theme.S(28)), Color.White, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, _scoreSub, Theme.Small, new Point(rx, _ring.Top + Theme.S(54)), Color.FromArgb(220, 255, 255, 255), TextFormatFlags.NoPadding);
        }
    }

    public void ShowLoading()
    {
        if (App.Hw != null) return;
        _name = "Iščitavam konfiguraciju…";
        _chips = new List<string> { "Ovo traje 5–20 sekundi (SMART, baterija, aktivacija, sigurnost…)" };
        _spin.Visible = true;
        _ring.Set(-1, "", Color.White);
        _hero.Invalidate();
    }

    public override void OnActivated() { if (App.Hw != null) UpdateTestsTile(); }

    public override void OnHwLoaded()
    {
        var h = App.Hw;
        _spin.Visible = false;
        _name = h.DisplayName;
        _chips = new List<string>();
        if (h.Get("ProductCode").Length > 0) _chips.Add((h.Get("Manufacturer").ToUpperInvariant().Contains("LENOVO") ? "MTM " : "SKU ") + h.Get("ProductCode"));
        _chips.Add("S/N " + (h.Get("Serial").Length > 0 ? h.Get("Serial") : "?"));
        if (h.Get("Bios").Length > 0) _chips.Add("BIOS " + h.Get("Bios") + (h.Get("BiosDate").Length > 0 ? " · " + h.Get("BiosDate") : ""));
        _chips.Add(Join(" · ", h.Get("BootMode"), h.Get("SecureBoot").Length > 0 ? "Secure Boot " + h.Get("SecureBoot").ToLowerInvariant() : ""));
        if (h.Get("Tpm").Length > 0) _chips.Add(h.Get("Tpm").Split('·')[0].Trim());

        // Procesor
        string cpu = h.Get("Cpu");
        string cpuName = System.Text.RegularExpressions.Regex.Replace(cpu, @"\s*@.*$", "").Trim();
        string ghz = long.TryParse(h.Get("CpuBaseMHz"), out long mhz) && mhz > 0 ? (mhz / 1000.0).ToString("0.00") + " GHz" : "";
        _tiles["cpu"].Set(cpuName, Join(" · ", h.Get("CpuCores"), ghz, h.Get("CpuGen")));
        _tiles["ram"].Set(h.Get("Ram"), Join(" · ", h.Get("RamDetail"), h.Get("RamSlots").Length > 0 ? "slotovi " + h.Get("RamSlots") : ""));

        // Disk
        var disks = h.Disks.Where(d => !d.External).ToList();
        var dl = disks.Count == 0 ? Lvl.Warn : disks.Any(d => d.Health.Verdict == Lvl.Bad) ? Lvl.Bad : disks.Any(d => d.Health.Verdict == Lvl.Warn) ? Lvl.Warn : disks.All(d => d.Health.Verdict == Lvl.Good) ? Lvl.Good : Lvl.Normal;
        string diskVal = disks.Count == 0 ? "Nema diska" : string.Join(" + ", disks.GroupBy(d => Ui.FmtDisk(d.Size) + " " + DiskKind(d))
            .Select(gr => (gr.Count() > 1 ? gr.Count() + "× " : "") + gr.Key));
        bool sameSize = disks.Select(d => Ui.FmtDisk(d.Size)).Distinct().Count() <= 1;
        string Health(DiskData d) => Join(" ", d.Health.VerdictText, d.Health.LifeLeft != null ? d.Health.LifeLeft + " %" : "");
        string diskSub = disks.Count == 0 ? "Nije pronađen unutrašnji disk"
            : disks.Count == 1 ? Join(" · ", Health(disks[0]), disks[0].Health.PowerOnHours != null ? $"{disks[0].Health.PowerOnHours:N0} h rada" : "") + "\n" + ShortDiskModel(disks[0].Model)
            : string.Join("\n", disks.Select(d => Join(" · ", Health(d), (sameSize ? "" : Ui.FmtDisk(d.Size) + " ") + ShortDiskModel(d.Model))));
        _tiles["disk"].Set(diskVal, diskSub, dl);

        bool basic = h.Get("Gpu").Contains("Basic Display");
        _tiles["gpu"].Set(h.Get("Gpu"), basic ? "Drajver nije instaliran!" : GpuSub(h), basic ? Lvl.Bad : Lvl.Normal);
        _tiles["screen"].Set(h.Get("Screen"), Join(" · ", h.Get("ScreenPanel"), h.Get("Touch") == "Da" ? "touchscreen" : ""));

        string bh = h.Get("BatteryHealthNum");
        Lvl bl = int.TryParse(bh, out int bhv) ? (bhv >= 80 ? Lvl.Good : bhv >= 60 ? Lvl.Warn : Lvl.Bad) : (h.Batteries.Count == 0 ? Lvl.Bad : Lvl.Normal);
        string batSub = Join(" · ",
            h.Get("BatteryFull").Length > 0 ? $"puni {h.Get("BatteryFull")} / projekt. {h.Get("BatteryDesign")}" : "",
            h.Get("BatteryCycles").Length > 0 ? h.Get("BatteryCycles") + " ciklusa" : "",
            h.Batteries.Count > 1 ? h.Batteries.Count + " baterije" : "");
        _tiles["bat"].Set(h.Batteries.Count == 0 ? "Nema baterije" : "Zdravlje " + h.Get("BatteryHealth"), batSub, bl);

        string act = h.Get("Activation");
        _tiles["win"].Set(h.Get("WindowsShort"), Join(" · ", act, h.Get("OemKey").Length > 0 ? "OEM ključ u BIOS-u" : "", h.Get("LastUpdate").Length > 0 ? "ažurirano " + h.Get("LastUpdate") : ""),
            act == "Aktiviran" ? Lvl.Good : act == "Nepoznato" ? Lvl.Normal : Lvl.Warn);

        // Mreža
        var netSub = new List<string>();
        if (h.Get("Lan") != "Nema" && h.Get("Lan").Length > 0) netSub.Add("LAN " + h.Get("Lan").Split('+')[0].Trim());
        netSub.Add(h.Get("Bluetooth") != "Nema" ? "Bluetooth" : "bez Bluetootha");
        if (h.Get("Wwan").Length > 0) netSub.Add("LTE");
        _tiles["net"].Set(h.WifiAdapters.Count > 0 ? h.WifiAdapters[0] : "Nema WiFi adaptera", string.Join(" · ", netSub), h.WifiAdapters.Count > 0 ? Lvl.Normal : Lvl.Warn);

        // Uređaji
        var dev = new List<string>();
        dev.Add(h.Cameras.Count > 0 ? (h.Cameras.Any(c => c.ToLowerInvariant().Contains("ir")) ? "kamera + IR" : "kamera") : "bez kamere");
        if (h.Get("Fingerprint") == "Da") dev.Add("otisak prsta");
        if (h.Get("CardReader") == "Da") dev.Add("SD čitač");
        if (h.Get("Thunderbolt") == "Da") dev.Add("Thunderbolt");
        if (h.Get("SmartCard") == "Da") dev.Add("Smart card");
        if (h.Get("Touch") == "Da") dev.Add("touchscreen");
        int probs = h.ProblemDevices.Count(p => !p.EndsWith("onemogućen"));
        _tiles["dev"].Set(!h.DevicesChecked ? "Nije provjereno" : probs > 0 ? $"{probs} uređaj(a) s problemom" : "Bez prijavljenih problema", string.Join(" · ", dev), !h.DevicesChecked ? Lvl.Normal : probs > 0 ? Lvl.Warn : Lvl.Good);

        // Sigurnost
        var secIssues = new List<string>();
        if (h.Get("BiosPassword").StartsWith("Da")) secIssues.Add("BIOS lozinka");
        if (h.Get("Autopilot").StartsWith("Da")) secIssues.Add("Autopilot");
        if (h.Get("Mdm").StartsWith("Da")) secIssues.Add("MDM/Intune");
        if (h.Get("AzureAd").StartsWith("Da")) secIssues.Add("Entra ID");
        if (h.Get("Computrace").StartsWith("Aktivan")) secIssues.Add("Computrace");
        if (h.Get("BitLocker").StartsWith("Uključen")) secIssues.Add("BitLocker");
        bool secBad = h.Get("BiosPassword").StartsWith("Da") || h.Get("Autopilot").StartsWith("Da") || h.Get("Computrace").StartsWith("Aktivan");
        _tiles["sec"].Set(secIssues.Count == 0 ? (h.Get("Autopilot").Length == 0 ? "Nije provjereno" : "Nema uočenih blokada") : string.Join(", ", secIssues),
            Join(" · ", "BIOS lozinka: " + Or(h.Get("BiosPassword"), "?"), "Autopilot: " + Or(h.Get("Autopilot"), "?"), "BitLocker: " + Or(h.Get("BitLocker"), "?")),
            secIssues.Count == 0 ? Lvl.Normal : secBad ? Lvl.Bad : Lvl.Warn);

        // Stabilnost
        int.TryParse(h.Get("Bsod"), out int bsod); int.TryParse(h.Get("Whea"), out int whea);
        int.TryParse(h.Get("UnexpectedShutdowns"), out int ush); int.TryParse(h.Get("DiskErrors"), out int derr);
        bool stabKnown = h.Get("Bsod").Length > 0;
        _tiles["stab"].Set(!stabKnown ? "Nije provjereno" : bsod == 0 && whea == 0 && derr == 0 ? "Bez padova sistema" : $"{bsod} BSOD · {whea} WHEA · {derr} greš. diska",
            stabKnown ? $"zadnjih 60 dana · neočekivana gašenja: {ush}" : "",
            !stabKnown ? Lvl.Normal : bsod > 2 || whea > 0 || derr > 0 ? Lvl.Bad : bsod > 0 || ush > 3 ? Lvl.Warn : Lvl.Good);

        UpdateTestsTile();

        // Upozorenja
        _warn.BeginUpdate();
        _warn.Items.Clear();
        foreach (var (lvl, text) in h.Warnings.OrderBy(w => w.lvl == Lvl.Bad ? 0 : 1))
            _warn.Items.Add(new ListViewItem((lvl == Lvl.Bad ? "✖  " : "⚠  ") + text + (text.IndexOf("drajver", StringComparison.OrdinalIgnoreCase) >= 0 ? "   → dvoklik: Nedostajući drajveri" : "")) { ForeColor = Theme.Fore(lvl), ToolTipText = text });
        if (h.Warnings.Count == 0) _warn.Items.Add(new ListViewItem("Nema upozorenja u dostupnim podacima.") { ForeColor = Theme.Muted });
        _warn.EndUpdate();
        if (_warnTitle != null) _warnTitle.Text = h.Warnings.Count > 0 ? $"Upozorenja i napomene ({h.Warnings.Count})" : "Upozorenja i napomene";
        _body.PerformLayout();

        foreach (var kv in _tiles) _tip.SetToolTip(kv.Value, (kv.Value.Value + "\n" + kv.Value.Sub).Trim() + "\n\nKlikni za detalje");
        App.Main?.SetSubtitle(this, $"Iščitano {h.Collected:dd.MM.yyyy HH:mm:ss}" + (h.IsAdmin ? "" : "  ·  bez admin prava (dio podataka nedostupan)"));
        LayoutHero();
    }

    internal void UpdateTestsTile()
    {
        var all = App.Results.Tests.ToList();
        int done = all.Count(t => t.Status != TStatus.None), fail = all.Count(t => t.Status == TStatus.Fail);
        _tiles["tests"].Set($"{done} / {all.Count} urađeno", fail > 0 ? "Neispravno: " + string.Join(", ", all.Where(t => t.Status == TStatus.Fail).Select(t => t.Name)) : done == 0 ? "Pokrenite čarobnjak na stranici Testovi" : done < all.Count ? $"Nije testirano: {all.Count - done}" : $"Ispravno: {all.Count(t => t.Status == TStatus.Pass)} · N/A: {all.Count(t => t.Status == TStatus.Skip)}",
            fail > 0 ? Lvl.Bad : done == all.Count ? Lvl.Good : Lvl.Normal);
        if (App.Hw == null) return;
        var (score, label, color) = Score(App.Hw);
        _ring.Set(score, label, color);
        _scoreText = done < all.Count ? "Početna procjena" : "Stanje uređaja";
        int warns = App.Hw.Warnings.Count;
        _scoreSub = (warns > 0 ? warns + " upozorenja" : "bez upozorenja") + $" · testovi {done}/{all.Count}";
        _hero.Invalidate();
    }

    /// <summary>Ukupna ocjena uređaja 0–100 (baterija, disk, upozorenja, testovi).</summary>
    public static (int, string, Color) Score(HwInfo h)
    {
        double s = 100;
        if (h.Batteries.Count == 0) s -= 20;
        else if (int.TryParse(h.Get("BatteryHealthNum"), out int b) && b < 85) s -= Math.Min(30, (85 - b) * 0.6);
        foreach (var d in h.Disks.Where(d => !d.External))
        {
            if (d.Health.Verdict == Lvl.Bad) s -= 30;
            else if (d.Health.Verdict == Lvl.Warn) s -= 12;
            if (d.Health.LifeLeft != null && d.Health.LifeLeft < 80) s -= Math.Min(10, (80 - d.Health.LifeLeft.Value) / 4.0);
        }
        foreach (var (lvl, _) in h.Warnings)
            s -= lvl == Lvl.Bad ? 8 : lvl == Lvl.Warn ? 2.5 : 0;
        s -= App.Results.All.Count(r => r.Status == TStatus.Fail) * 7;
        int v = (int)Math.Round(Math.Max(0, Math.Min(100, s)));
        string label = v >= 90 ? "ODLIČNO" : v >= 75 ? "DOBRO" : v >= 55 ? "PROSJEČNO" : "LOŠE";
        var c = v >= 75 ? Color.FromArgb(134, 239, 172) : v >= 55 ? Color.FromArgb(253, 224, 71) : Color.FromArgb(252, 165, 165);
        return (v, label, c);
    }

    static string Or(string a, string b) => string.IsNullOrWhiteSpace(a) ? b : a;
    static string Join(string sep, params string[] parts) => string.Join(sep, parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()));

    /// <summary>"PC SN520 NVMe WDC 256GB" -> "WDC PC SN520" (bez kapaciteta i NVMe/SSD oznaka).</summary>
    static string ShortDiskModel(string m)
    {
        var parts = Ui.CleanName(m).Split(' ').Where(p => !System.Text.RegularExpressions.Regex.IsMatch(p, @"^(\d+(\.\d+)?(GB|TB|G|T)|NVMe|SSD|M\.2|SATA)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList();
        string[] vendors = { "WDC", "WD", "SAMSUNG", "SK", "HYNIX", "KIOXIA", "TOSHIBA", "MICRON", "INTEL", "KINGSTON", "SANDISK", "CRUCIAL", "LITEON", "LITE-ON", "SEAGATE", "HGST" };
        var v = parts.FirstOrDefault(p => vendors.Contains(p.ToUpperInvariant()));
        if (v != null && parts.IndexOf(v) > 0) { parts.Remove(v); parts.Insert(0, v); }
        var r = string.Join(" ", parts);
        return r.Length > 0 ? r : m;
    }

    static string DiskKind(DiskData d)
    {
        if (d.Bus == "NVMe") return "NVMe SSD";
        if (d.Media == "HDD") return "HDD";
        if (d.Media == "SSD") return d.Bus == "SATA" || d.Bus == "ATA" ? "SATA SSD" : "SSD";
        return d.TypeText;
    }

    static string GpuSub(HwInfo h)
    {
        var sec = h.Sections.FirstOrDefault(x => x.Title == "Grafika");
        if (sec == null) return "";
        var drv = sec.Items.FirstOrDefault(i => i.K.Trim() == "drajver")?.V ?? "";
        var res = sec.Items.FirstOrDefault(i => i.K.Trim() == "trenutni prikaz")?.V ?? "";
        return Join(" · ", drv.Length > 0 ? "drajver " + drv : "", res);
    }

    static IEnumerable<InfoSection> Sec(HwInfo h, params string[] titles)
        => h == null ? Enumerable.Empty<InfoSection>() : titles.SelectMany(t => h.Sections.Where(x => x.Title.StartsWith(t, StringComparison.OrdinalIgnoreCase)));

    void ShowIntake()
    {
        var h = App.Hw;
        if (h == null) { App.Main.Toast("Sačekajte da se konfiguracija iščita."); return; }
        var sections = Intake(h);
        Open("Brzi prijem", G.Checklist, h.DisplayName, "S/N " + Or(h.Get("Serial"), "nepoznat") + "   ·   " + AppPaths.ReportsDir,
            Lvl.Normal, sections, new (string, Action)[] {
                ("Testovi", () => App.Main.GoTo<TestsPage>()), ("Disk i SMART", () => App.Main.GoTo<DiskPage>()), ("Drajveri", DriverForm.ShowTool),
                ("Izvještaj", () => App.Main.GoTo<ReportPage>()) });
    }

    internal static List<InfoSection> Intake(HwInfo h)
    {
        var state = new InfoSection("Stanje pri prijemu");
        var disks = h.Disks.Where(d => !d.External).ToList();
        if (disks.Count == 0) state.Add("Disk", "Nema očitanja", Lvl.Warn);
        foreach (var d in disks)
            state.Add(d.Model, d.Health.HasData ? d.Health.VerdictText + (d.Health.LifeLeft.HasValue ? $" • preostalo {d.Health.LifeLeft} %" : "") : "SMART nedostupan", d.Health.Verdict);
        state.Add("Zdravlje baterije", Or(h.Get("BatteryHealth"), "Nema očitanja"));
        state.Add("Uređaji i drajveri", !h.DevicesChecked ? "Nije provjereno" : h.ProblemDevices.Count == 0 ? "Nema prijavljenih problema" : string.Join(" • ", h.ProblemDevices),
            h.ProblemDevices.Count > 0 ? Lvl.Warn : Lvl.Normal);
        foreach (var (name, key) in new[] { ("BIOS lozinka", "BiosPassword"), ("Autopilot (lokalni tragovi)", "Autopilot"),
            ("MDM", "Mdm"), ("Entra ID", "AzureAd"), ("Computrace", "Computrace"), ("BitLocker", "BitLocker") })
        {
            var v = Or(h.Get(key), "Nepoznato");
            state.Add(name, v, v.StartsWith("Da") || v.StartsWith("Aktivan") || v.StartsWith("Uključen") ? Lvl.Warn : Lvl.Normal);
        }
        var pending = new InfoSection("Testovi i ručne provjere");
        foreach (var status in new[] { TStatus.Fail, TStatus.None, TStatus.Skip, TStatus.Pass })
        {
            var list = App.Results.All.Where(x => x.Status == status).Select(x => x.Name).ToList();
            pending.Add($"{TestResults.Text(status)} ({list.Count})", string.Join(", ", list), TestResults.Level(status));
        }
        var warnings = new InfoSection("Upozorenja");
        foreach (var w in h.Warnings) warnings.Add("Provjeriti", w.text, w.lvl);
        return new List<InfoSection> { state, pending, warnings };
    }

    void ShowAll()
    {
        if (App.Hw == null) return;
        Open("Sve informacije", G.Info, App.Hw.DisplayName, "S/N " + App.Hw.Get("Serial"), Lvl.Normal, App.Hw.Sections,
            new (string, Action)[] { ("Spremi izvještaj", () => App.Main.QuickSave()) });
    }

    void ShowDetails(string key)
    {
        var h = App.Hw;
        if (key == "tests") { App.Main.GoTo<TestsPage>(); return; }
        var t = _tiles[key];
        IEnumerable<InfoSection> secs;
        (string, Action)[] acts;
        switch (key)
        {
            case "cpu":
                secs = Sec(h, "Procesor");
                acts = new (string, Action)[] { ("CPU stres test", () => App.Main.GoTo<PerfPage>()), ("Task Manager", () => App.Launch("taskmgr.exe")) };
                break;
            case "ram":
                secs = Sec(h, "Memorija");
                acts = new (string, Action)[] { ("RAM test", () => App.Main.GoTo<PerfPage>()), ("Windows test memorije", () => App.Launch("mdsched.exe")) };
                break;
            case "disk":
                secs = Sec(h, "Diskovi");
                acts = new (string, Action)[] { ("Disk i SMART (atributi, testovi)", () => App.Main.GoTo<DiskPage>()), ("Upravljanje diskovima", () => App.Launch("diskmgmt.msc")) };
                break;
            case "gpu":
                secs = Sec(h, "Grafika");
                acts = new (string, Action)[] { ("GPU stres test", () => App.Main.GoTo<PerfPage>()), ("Drajveri", DriverForm.ShowTool), ("DirectX dijagnostika", () => App.Launch("dxdiag.exe")) };
                break;
            case "screen":
                secs = Sec(h, "Ekran");
                acts = new (string, Action)[] { ("Test ekrana", () => App.Main.OpenTest("display")), ("Postavke ekrana", () => App.Launch("ms-settings:display")) };
                break;
            case "bat":
                secs = Sec(h, "Baterija");
                acts = new (string, Action)[] { ("Stranica Baterija (stanje uživo)", () => App.Main.GoTo<BatteryPage>()), ("Windows izvještaj o bateriji", BatteryPage.GenerateReport) };
                break;
            case "win":
                secs = Sec(h, "Windows", "Sistem");
                acts = new (string, Action)[] { ("Aktivacija", () => App.Launch("ms-settings:activation")), ("Windows Update", () => App.Launch("ms-settings:windowsupdate")) };
                break;
            case "net":
                secs = Sec(h, "Mreža");
                acts = new (string, Action)[] { ("Stranica Mreža", () => App.Main.GoTo<NetworkPage>()), ("Test WiFi i Bluetooth", () => App.Main.OpenTest("wireless")) };
                break;
            case "dev":
                secs = Sec(h, "Ostali uređaji", "Uređaji s problemima", "Zvuk");
                acts = new (string, Action)[] { ("Nedostajući drajveri", DriverForm.ShowTool), ("Test portova", () => App.Main.OpenTest("ports")), ("Upravitelj uređaja", () => App.Launch("devmgmt.msc")) };
                break;
            case "sec":
                secs = Sec(h, "Sigurnost");
                acts = new (string, Action)[] { ("Restart u BIOS", () => App.Main.GoTo<ToolsPage>()), ("Postavke naloga", () => App.Launch("ms-settings:workplace")) };
                break;
            default:
                secs = Sec(h, "Stabilnost");
                acts = new (string, Action)[] { ("Monitor pouzdanosti", () => App.Launch("perfmon.exe", "/rel")), ("Preglednik događaja", () => App.Launch("eventvwr.msc")) };
                break;
        }
        Open(t.Caption, t.Glyph, t.Value, t.Sub, t.Level, secs, acts);
    }

    static void Open(string title, string glyph, string value, string sub, Lvl lvl, IEnumerable<InfoSection> secs, (string, Action)[] acts)
    {
        Action next;
        using (var f = new ComponentDetailsForm(title, glyph, value, sub, lvl, secs, acts))
        {
            f.ShowDialog(App.Main);
            next = f.Pending;
        }
        next?.Invoke();
    }
}

/// <summary>Linkovi proizvođača (garancija, drajveri) po serijskom broju.</summary>
static class Vendor
{
    static string Mfg(HwInfo h) => HwInfo.ShortMfg(h?.Get("Manufacturer"));

    public static void OpenWarranty(HwInfo h)
    {
        if (h == null) return;
        string sn = Uri.EscapeDataString(h.Get("Serial"));
        switch (Mfg(h))
        {
            case "Lenovo": App.Launch($"https://pcsupport.lenovo.com/products/{sn}/warranty"); break;
            case "Dell": App.Launch($"https://www.dell.com/support/home/product-support/servicetag/{sn}/overview"); break;
            case "HP": App.Copy(h.Get("Serial")); App.Launch("https://support.hp.com/check-warranty"); App.Main?.Toast("S/N je kopiran – zalijepite ga na HP stranici (Ctrl+V)."); break;
            default: App.Launch("https://www.google.com/search?q=" + Uri.EscapeDataString(h.DisplayName + " " + h.Get("Serial") + " warranty")); break;
        }
    }

    public static void OpenDrivers(HwInfo h)
    {
        if (h == null) return;
        string sn = Uri.EscapeDataString(h.Get("Serial"));
        switch (Mfg(h))
        {
            case "Lenovo": App.Launch($"https://pcsupport.lenovo.com/products/{sn}/downloads/driver-list"); break;
            case "Dell": App.Launch($"https://www.dell.com/support/home/product-support/servicetag/{sn}/drivers"); break;
            case "HP": App.Launch("https://support.hp.com/drivers"); break;
            default: App.Launch("https://www.google.com/search?q=" + Uri.EscapeDataString(h.DisplayName + " drivers")); break;
        }
    }
}

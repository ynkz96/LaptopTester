namespace LaptopTester;

class StatTile : Control
{
    public string Caption = "", Value = "", Sub = "";
    public Lvl Level = Lvl.Normal;
    public string Glyph = "";
    readonly Font _icon = Theme.Icon(15f);
    static Font _valueSmall;
    bool _hover;

    public StatTile()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.White;
        Margin = new Padding(Theme.S(4));
        Cursor = Cursors.Hand;
        _valueSmall ??= new Font(Theme.Bold.FontFamily, 9f, FontStyle.Bold);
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

    static int LineH(Font f) => TextRenderer.MeasureText("Ag", f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height;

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
        g.Clear(_hover ? Theme.Hover : BackColor);
        using (var p = new Pen(_hover || Focused ? Theme.Accent : Theme.Border)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        if (Level != Lvl.Normal) using (var b = new SolidBrush(Theme.Fore(Level))) g.FillRectangle(b, 0, 0, Theme.S(4), Height);
        int x = Theme.S(14);
        if (Theme.HasIconFont)
        {
            TextRenderer.DrawText(g, Glyph, _icon, new Rectangle(x, Theme.S(10), Theme.S(26), Theme.S(26)), Theme.Accent, TextFormatFlags.Left | TextFormatFlags.NoPadding);
            x += Theme.S(34);
        }
        // naslov + "Detalji ›"
        string more = _hover ? "Detalji ›" : "›";
        int moreW = W(more, Theme.SmallBold);
        TextRenderer.DrawText(g, more, Theme.SmallBold, new Point(Width - moreW - Theme.S(10), Theme.S(10)), _hover ? Theme.Accent : Theme.Muted, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Fit(Caption.ToUpperInvariant(), Theme.SmallBold, Width - x - moreW - Theme.S(16)), Theme.SmallBold, new Point(x, Theme.S(10)), Theme.Muted, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        int textW = Width - x - Theme.S(10);
        if (textW < 20) return;

        // Vrijednost: normalni font -> manji font -> dva reda
        string v = string.IsNullOrEmpty(Value) ? "–" : Value;
        var vf = Theme.Bold;
        if (W(v, vf) > textW) vf = _valueSmall;
        int vlh = LineH(vf);
        int y = Theme.S(28);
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
        MinimumSize = new Size(Theme.S(520), Theme.S(360));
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
    readonly Label _name = Ui.Lbl("Iščitavam konfiguraciju…", new Font("Segoe UI", 18f, FontStyle.Bold));
    readonly Label _sub = Ui.Lbl("", Theme.Base, Theme.Muted);
    readonly Label _sub2 = Ui.Lbl("", Theme.Small, Theme.Muted);
    readonly Dictionary<string, StatTile> _tiles = new();
    readonly ListView _warn = new() { View = View.Details, HeaderStyle = ColumnHeaderStyle.None, BorderStyle = BorderStyle.None, FullRowSelect = true, Font = Theme.Base, ShowItemToolTips = true };
    readonly KvList _kv = new();
    readonly ToolTip _tip = new() { InitialDelay = 400, AutoPopDelay = 15000 };

    public OverviewPage()
    {
        // Zaglavlje
        var head = new Card { Padding = new Padding(Theme.S(18), Theme.S(10), Theme.S(14), Theme.S(10)) };
        _name.Location = new Point(Theme.S(16), Theme.S(8));
        _sub.Location = new Point(Theme.S(18), Theme.S(48));
        _sub2.Location = new Point(Theme.S(18), Theme.S(70));
        var btns = Ui.Flow(false, FlowDirection.RightToLeft);
        btns.AutoSize = true;
        btns.Controls.Add(new UiButton("Kopiraj sažetak", BtnKind.Secondary, () => App.Copy(ReportBuilder.Summary(App.Hw))));
        btns.Controls.Add(new UiButton("Kopiraj S/N", BtnKind.Secondary, () => App.Copy(App.Hw?.Get("Serial"))));
        btns.Controls.Add(new UiButton("Kopiraj red za Excel", BtnKind.Secondary, () => App.Copy(ReportBuilder.TsvRow(App.Hw))));
        head.Controls.Add(_name); head.Controls.Add(_sub); head.Controls.Add(_sub2); head.Controls.Add(btns);
        head.Resize += (s, e) => btns.Location = new Point(head.Width - btns.Width - Theme.S(12), Theme.S(12));

        // Pločice
        var grid = new TableLayoutPanel { ColumnCount = 2, RowCount = 4, BackColor = Theme.Bg, Margin = Padding.Empty, Padding = Padding.Empty };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        grid.TabStop = false;
        (string key, string cap, string glyph)[] tiles =
        {
            ("cpu", "Procesor", G.Speed), ("ram", "Memorija", G.Memory), ("disk", "Disk", G.Disk), ("gpu", "Grafika", G.Monitor),
            ("screen", "Ekran", G.Laptop), ("bat", "Baterija", G.Battery), ("win", "Windows", G.Shield), ("wifi", "Bežično i ostalo", G.Wifi)
        };
        int idx = 0;
        foreach (var (key, cap, glyph) in tiles)
        {
            var t = new StatTile { Caption = cap, Glyph = glyph, Dock = DockStyle.Fill };
            _tiles[key] = t;
            string k = key;
            t.Click += (s, e) => ShowDetails(k);
            _tip.SetToolTip(t, "Klikni za detalje");
            grid.Controls.Add(t, idx % 2, idx / 2);
            idx++;
        }

        var warnCard = new Card("Upozorenja i napomene");
        _warn.Columns.Add("", Theme.S(600));
        _warn.Resize += (s, e) => { if (_warn.Columns.Count > 0) _warn.Columns[0].Width = Math.Max(100, _warn.ClientSize.Width - 4); };
        _warn.DoubleClick += (s, e) => { if (_warn.SelectedItems.Count > 0) App.Copy(_warn.SelectedItems[0].Text); };
        Ui.AddFill(warnCard, _warn);

        var left = new Panel { BackColor = Theme.Bg };
        Ui.AddFill(left, warnCard);
        Ui.AddTop(left, grid, Theme.S(4 * 98));
        Ui.AddTop(left, Ui.Gap(10));

        var right = new Card("Sve informacije", "dvoklik = kopiraj vrijednost · desni klik = više opcija");
        Ui.AddFill(right, _kv);

        var cols = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, BackColor = Theme.Bg };
        cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        cols.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(12)));
        cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        cols.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.Dock = DockStyle.Fill; left.Margin = Padding.Empty;
        right.Dock = DockStyle.Fill; right.Margin = Padding.Empty;
        cols.Controls.Add(left, 0, 0);
        cols.Controls.Add(right, 2, 0);

        Ui.AddFill(this, cols);
        Ui.AddTop(this, head, Theme.S(98));
        Ui.AddTop(this, Ui.Gap(12));
    }

    public void ShowLoading()
    {
        if (App.Hw == null) { _name.Text = "Iščitavam konfiguraciju…"; _sub.Text = "Ovo traje 5–20 sekundi (SMART, baterija, aktivacija…)"; }
    }

    public override void OnHwLoaded()
    {
        var h = App.Hw;
        _name.Text = h.DisplayName;
        var parts = new List<string>();
        if (h.Get("ProductCode").Length > 0) parts.Add((h.Get("Manufacturer").ToUpperInvariant().Contains("LENOVO") ? "MTM " : "SKU ") + h.Get("ProductCode"));
        parts.Add("S/N " + (h.Get("Serial").Length > 0 ? h.Get("Serial") : "?"));
        parts.Add("BIOS " + h.Get("Bios") + (h.Get("BiosDate").Length > 0 ? " (" + h.Get("BiosDate") + ")" : ""));
        _sub.Text = string.Join("   ·   ", parts);
        _sub2.Text = $"{h.Get("BootMode")} · Secure Boot: {h.Get("SecureBoot")} · {h.Get("Tpm")}";

        // Procesor: "Intel Core i5-8250U" + "4C/8T · 1.60 GHz · 8. generacija"
        string cpu = h.Get("Cpu");
        string cpuName = System.Text.RegularExpressions.Regex.Replace(cpu, @"\s*@.*$", "").Trim();
        string ghz = long.TryParse(h.Get("CpuBaseMHz"), out long mhz) && mhz > 0 ? (mhz / 1000.0).ToString("0.00") + " GHz" : "";
        _tiles["cpu"].Set(cpuName, Join(" · ", h.Get("CpuCores"), ghz, h.Get("CpuGen")));
        _tiles["ram"].Set(h.Get("Ram"), Join(" · ", h.Get("RamDetail"), h.Get("RamSlots").Length > 0 ? "slotovi " + h.Get("RamSlots") : ""));

        var disks = h.Disks.Where(d => !d.External).ToList();
        var dl = disks.Count == 0 ? Lvl.Warn : disks.Any(d => d.Health.Verdict == Lvl.Bad) ? Lvl.Bad : disks.Any(d => d.Health.Verdict == Lvl.Warn) ? Lvl.Warn : disks.All(d => d.Health.Verdict == Lvl.Good) ? Lvl.Good : Lvl.Normal;
        // "2× 256 GB NVMe SSD" ili "512 GB NVMe SSD + 1 TB HDD"
        string diskVal = disks.Count == 0 ? "Nema diska" : string.Join(" + ", disks.GroupBy(d => Ui.FmtDisk(d.Size) + " " + DiskKind(d))
            .Select(g => (g.Count() > 1 ? g.Count() + "× " : "") + g.Key));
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
        _tiles["win"].Set(h.Get("WindowsShort"), Join(" · ", act, h.Get("OemKey").Length > 0 ? "OEM ključ u BIOS-u" : ""), act == "Aktiviran" ? Lvl.Good : act == "Nepoznato" ? Lvl.Normal : Lvl.Warn);

        var extras = new List<string>();
        if (h.Get("Bluetooth") != "Nema") extras.Add("Bluetooth");
        if (h.Cameras.Count > 0) extras.Add("kamera");
        if (h.Get("Fingerprint") == "Da") extras.Add("otisak prsta");
        if (h.Get("CardReader") == "Da") extras.Add("SD čitač");
        if (h.Get("Wwan").Length > 0) extras.Add("LTE");
        if (h.Get("Thunderbolt") == "Da") extras.Add("Thunderbolt");
        if (h.Get("SmartCard") == "Da") extras.Add("Smart card");
        _tiles["wifi"].Set(h.WifiAdapters.Count > 0 ? h.WifiAdapters[0] : "Nema WiFi adaptera", string.Join(" · ", extras), h.WifiAdapters.Count > 0 ? Lvl.Normal : Lvl.Warn);
        foreach (var kv in _tiles) _tip.SetToolTip(kv.Value, (kv.Value.Value + "\n" + kv.Value.Sub).Trim() + "\n\nKlikni za detalje");

        _warn.BeginUpdate();
        _warn.Items.Clear();
        foreach (var (lvl, text) in h.Warnings.OrderBy(w => w.lvl == Lvl.Bad ? 0 : 1))
            _warn.Items.Add(new ListViewItem((lvl == Lvl.Bad ? "✖  " : "⚠  ") + text) { ForeColor = Theme.Fore(lvl), ToolTipText = text });
        if (h.Warnings.Count == 0) _warn.Items.Add(new ListViewItem("✔  Nema upozorenja – sve izgleda ispravno.") { ForeColor = Theme.Ok });
        _warn.EndUpdate();

        _kv.SetSections(h.Sections);
        App.Main?.SetSubtitle(this, $"Iščitano {h.Collected:dd.MM.yyyy HH:mm:ss}" + (h.IsAdmin ? "" : "  ·  bez admin prava (dio podataka nedostupan)"));
        foreach (var t in _tiles.Values) t.Invalidate();
    }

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
        // VRAM / drajver prvog GPU-a iz sekcije "Grafika"
        var sec = h.Sections.FirstOrDefault(x => x.Title == "Grafika");
        if (sec == null) return "";
        var drv = sec.Items.FirstOrDefault(i => i.K.Trim() == "drajver")?.V ?? "";
        var res = sec.Items.FirstOrDefault(i => i.K.Trim() == "trenutni prikaz")?.V ?? "";
        return Join(" · ", drv.Length > 0 ? "drajver " + drv : "", res);
    }

    static IEnumerable<InfoSection> Sec(HwInfo h, params string[] titles)
        => h == null ? Enumerable.Empty<InfoSection>() : titles.SelectMany(t => h.Sections.Where(x => x.Title.StartsWith(t, StringComparison.OrdinalIgnoreCase)));

    void ShowDetails(string key)
    {
        var h = App.Hw;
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
                acts = new (string, Action)[] { ("Disk i SMART (atributi, test brzine)", () => App.Main.GoTo<DiskPage>()), ("Upravljanje diskovima", () => App.Launch("diskmgmt.msc")) };
                break;
            case "gpu":
                secs = Sec(h, "Grafika");
                acts = new (string, Action)[] { ("Upravitelj uređaja", () => App.Launch("devmgmt.msc")), ("DirectX dijagnostika", () => App.Launch("dxdiag.exe")) };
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
            default:
                secs = Sec(h, "Mreža", "Ostali uređaji", "Zvuk");
                acts = new (string, Action)[] { ("Stranica Mreža", () => App.Main.GoTo<NetworkPage>()), ("Test WiFi i Bluetooth", () => App.Main.OpenTest("wireless")) };
                break;
        }
        Action next;
        using (var f = new ComponentDetailsForm(t.Caption, t.Glyph, t.Value, t.Sub, t.Level, secs, acts))
        {
            f.ShowDialog(App.Main);
            next = f.Pending;
        }
        next?.Invoke();
    }
}

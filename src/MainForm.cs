namespace LaptopTester;

/// <summary>Osnova za stranice u glavnom prozoru.</summary>
class Page : Panel
{
    public string Title = "";
    public string Subtitle = "";
    public Page()
    {
        BackColor = Theme.Bg;
        Padding = new Padding(Theme.S(18), Theme.S(12), Theme.S(18), Theme.S(14));
        DoubleBuffered = true;
    }
    public virtual void OnActivated() { }
    public virtual void OnDeactivated() { }
    public virtual void OnHwLoaded() { }
}

class MainForm : Form
{
    readonly Panel _sidebar = new() { BackColor = Theme.Sidebar };
    readonly Panel _host = new() { BackColor = Theme.Bg };
    readonly Label _pageTitle = Ui.Lbl("", Theme.H1);
    readonly Label _pageSub = Ui.Lbl("", Theme.Base, Theme.Muted);
    readonly Label _status = Ui.Lbl("Spremno", Theme.Small, Theme.Muted);
    readonly ProgressBar _busy = new() { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Visible = false };
    readonly List<(NavItem nav, Page page)> _pages = new();
    readonly WinTimer _toastTimer = new() { Interval = 5000 };
    Page _current;
    bool _collecting;

    public OverviewPage Overview;
    public TestsPage Tests;
    public ReportPage Report;
    public DiskPage Disk;
    public BatteryPage Battery;

    public MainForm()
    {
        App.Main = this;
        Text = "LaptopTester " + Program.Version + " — servis i testiranje laptopa";
        Font = Theme.Base;
        BackColor = Theme.Bg;
        KeyPreview = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        var wa = Screen.PrimaryScreen.WorkingArea;
        Size = new Size(Math.Min(Theme.S(1320), wa.Width), Math.Min(Theme.S(840), wa.Height));
        MinimumSize = new Size(Math.Min(Theme.S(1000), wa.Width), Math.Min(Theme.S(600), wa.Height));
        StartPosition = FormStartPosition.CenterScreen;
        if (wa.Width < Theme.S(1200) || wa.Height < Theme.S(720)) WindowState = FormWindowState.Maximized;

        BuildSidebar();

        // Gornja traka stranice
        var top = new Panel { BackColor = Theme.Bg };
        _pageTitle.Location = new Point(Theme.S(18), Theme.S(12));
        _pageSub.Location = new Point(Theme.S(20), Theme.S(46));
        var actions = Ui.Flow(false, FlowDirection.RightToLeft);
        actions.AutoSize = true;
        actions.Controls.Add(new UiButton("Spremi izvještaj  (Ctrl+S)", BtnKind.Primary, QuickSave) { MinimumSize = new Size(Theme.S(200), Theme.S(38)) });
        actions.Controls.Add(new UiButton("↻ Osvježi (F5)", BtnKind.Secondary, () => Collect()) { MinimumSize = new Size(Theme.S(120), Theme.S(38)) });
        top.Controls.Add(_pageTitle); top.Controls.Add(_pageSub); top.Controls.Add(actions);
        top.Resize += (s, e) => actions.Location = new Point(top.Width - actions.Width - Theme.S(14), Theme.S(14));

        // Statusna traka
        var status = new Panel { BackColor = Color.White };
        status.Paint += (s, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawLine(p, 0, 0, status.Width, 0); };
        _status.Location = new Point(Theme.S(14), Theme.S(6));
        _status.AutoSize = false;
        _status.Size = new Size(Theme.S(900), Theme.S(18));
        _status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _busy.Size = new Size(Theme.S(140), Theme.S(12));
        status.Controls.Add(_status); status.Controls.Add(_busy);
        status.Resize += (s, e) => { _busy.Location = new Point(status.Width - _busy.Width - Theme.S(12), Theme.S(9)); _status.Width = _busy.Left - Theme.S(24); };

        var content = new Panel();
        Ui.AddFill(content, _host);
        Ui.AddTop(content, top, Theme.S(74));
        Ui.AddBottom(content, status, Theme.S(30));
        Ui.AddFill(this, content);
        Ui.AddLeft(this, _sidebar, Theme.S(224));

        Overview = new OverviewPage();
        Tests = new TestsPage();
        Disk = new DiskPage();
        Battery = new BatteryPage();
        Report = new ReportPage();
        AddPage("Pregled", G.Laptop, Overview);
        AddPage("Testovi", G.Checklist, Tests);
        AddPage("Disk i SMART", G.Disk, Disk);
        AddPage("Baterija", G.Battery, Battery);
        AddPage("Mreža", G.Wifi, new NetworkPage());
        AddPage("Performanse", G.Speed, new PerfPage());
        AddPage("Servisni alati", G.Tools, new ToolsPage());
        AddPage("Izvještaj", G.Doc, Report);
        LayoutNav();
        Navigate(Overview);

        _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); if (!_collecting) _status.Text = "Spremno"; };
        App.Results.Changed += UpdateBadges;
    }

    Panel _navPanel;
    Label _adminLbl;

    void BuildSidebar()
    {
        var head = new Panel { BackColor = Theme.Sidebar };
        var logo = Ui.Lbl("LaptopTester", new Font("Segoe UI", 15f, FontStyle.Bold), Color.White);
        logo.Location = new Point(Theme.S(18), Theme.S(18));
        var sub = Ui.Lbl("servis · test · inventar", Theme.Small, Color.FromArgb(140, 150, 170));
        sub.Location = new Point(Theme.S(20), Theme.S(50));
        head.Controls.Add(logo); head.Controls.Add(sub);

        _navPanel = new Panel { BackColor = Theme.Sidebar };

        var bottom = new Panel { BackColor = Theme.Sidebar };
        bool admin = App.IsAdmin;
        _adminLbl = Ui.Lbl(admin ? "● Administrator" : "● Bez admin prava", Theme.SmallBold, admin ? Color.FromArgb(74, 222, 128) : Color.FromArgb(251, 191, 36));
        _adminLbl.Location = new Point(Theme.S(18), Theme.S(10));
        bottom.Controls.Add(_adminLbl);
        int y = Theme.S(34);
        if (!admin)
        {
            var b = new UiButton("Pokreni kao admin", BtnKind.Dark, App.RestartAsAdmin) { Location = new Point(Theme.S(14), y), Width = Theme.S(190) };
            b.AutoSize = false; b.Size = new Size(Theme.S(194), Theme.S(32));
            bottom.Controls.Add(b);
            y += Theme.S(40);
        }
        var awake = new CheckBox { Text = "Spriječi spavanje", Checked = Settings.KeepAwake, ForeColor = Theme.SidebarText, Font = Theme.Small, AutoSize = true, Location = new Point(Theme.S(16), y) };
        awake.CheckedChanged += (s, e) => { Settings.KeepAwake = awake.Checked; App.SetKeepAwake(awake.Checked); Settings.Save(); };
        bottom.Controls.Add(awake);
        var ver = Ui.Lbl("v" + Program.Version + (AppPaths.PortableWritable ? "  ·  prenosivi način" : "  ·  USB zaštićen"), Theme.Small, Color.FromArgb(110, 120, 140));
        ver.Location = new Point(Theme.S(18), y + Theme.S(26));
        bottom.Controls.Add(ver);

        Ui.AddFill(_sidebar, _navPanel);
        Ui.AddTop(_sidebar, head, Theme.S(84));
        Ui.AddBottom(_sidebar, bottom, y + Theme.S(54));
    }

    void AddPage(string name, string glyph, Page page)
    {
        page.Title = name;
        var nav = new NavItem(name, glyph);
        nav.Click += (s, e) => Navigate(page);
        _navPanel.Controls.Add(nav);
        page.Visible = false;
        Ui.AddFill(_host, page);
        _pages.Add((nav, page));
    }

    void LayoutNav()
    {
        int y = Theme.S(6);
        foreach (var (nav, _) in _pages)
        {
            nav.SetBounds(0, y, Theme.S(224), Theme.S(42));
            nav.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            y += Theme.S(44);
        }
    }

    public void Navigate(Page p)
    {
        if (_current == p) return;
        _current?.OnDeactivated();
        foreach (var (nav, page) in _pages)
        {
            nav.Selected = page == p;
            page.Visible = page == p;
        }
        _current = p;
        _pageTitle.Text = p.Title;
        _pageSub.Text = p.Subtitle;
        p.OnActivated();
    }

    public void SetSubtitle(Page p, string s)
    {
        p.Subtitle = s;
        if (_current == p) _pageSub.Text = s;
    }

    public void Toast(string text)
    {
        _status.Text = text;
        _toastTimer.Stop(); _toastTimer.Start();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Collect();
    }

    public async void Collect()
    {
        if (_collecting) return;
        _collecting = true;
        _busy.Visible = true;
        _status.Text = "Iščitavam konfiguraciju…";
        Overview.ShowLoading();
        HwInfo hw = null;
        try
        {
            hw = await Task.Run(() => HwCollector.Collect(step => BeginInvoke((Action)(() => _status.Text = "Iščitavam: " + step + "…"))));
        }
        catch (Exception ex) { Log.Write("Collect: " + ex); }
        _collecting = false;
        _busy.Visible = false;
        if (hw == null) { _status.Text = "Greška pri iščitavanju (vidi Alati → Dnevnik)"; return; }
        bool first = App.Hw == null;
        App.Hw = hw;
        foreach (var (_, page) in _pages) { try { page.OnHwLoaded(); } catch (Exception ex) { Log.Write(page.Title + ".OnHwLoaded: " + ex); } }
        App.RaiseHwLoaded();
        AutoDiskResult(hw);
        UpdateBadges();
        Toast($"Konfiguracija iščitana ({hw.Collected:HH:mm:ss}). {(hw.Warnings.Count > 0 ? hw.Warnings.Count + " upozorenja." : "Bez upozorenja.")}");
        if (first) OfferSessionRestore(hw);
    }

    void AutoDiskResult(HwInfo hw)
    {
        // Ako disk još nije ocijenjen, postavi prijedlog na osnovu SMART-a
        var r = App.Results.Get("disk");
        if (r.Status != TStatus.None) return;
        var internals = hw.Disks.Where(d => !d.External && d.Health.HasData).ToList();
        if (internals.Count == 0) return;
        bool bad = internals.Any(d => d.Health.Verdict == Lvl.Bad);
        App.Results.Set("disk", bad ? TStatus.Fail : TStatus.Pass, bad ? "automatski (SMART)" : "automatski (SMART OK)",
            string.Join("; ", internals.Select(d => $"{d.Model}: {d.Health.VerdictText}" + (d.Health.LifeLeft != null ? $", vijek {d.Health.LifeLeft}%" : "") + (d.Health.PowerOnHours != null ? $", {d.Health.PowerOnHours} h" : ""))),
            persist: false);
    }

    void OfferSessionRestore(HwInfo hw)
    {
        var when = Session.Exists(hw.Get("Serial"));
        if (when == null || (DateTime.Now - when.Value).TotalDays > 14) { Session.Save(); return; }
        var res = MessageBox.Show(this,
            $"Za ovaj uređaj (S/N {hw.Get("Serial")}) postoje rezultati testova od {when:dd.MM.yyyy HH:mm}.\n\nUčitati prethodne rezultate i napomene?",
            "Prethodna sesija", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (res == DialogResult.Yes) { Session.Load(hw.Get("Serial")); Report.LoadMeta(); Toast("Prethodni rezultati učitani."); }
        else Session.Save();
    }

    void UpdateBadges()
    {
        if (InvokeRequired) { BeginInvoke((Action)UpdateBadges); return; }
        foreach (var (nav, page) in _pages)
        {
            if (page == Tests)
            {
                var all = App.Results.Tests.ToList();
                int done = all.Count(t => t.Status != TStatus.None), fail = all.Count(t => t.Status == TStatus.Fail);
                nav.Badge = $"{done}/{all.Count}";
                nav.BadgeLevel = fail > 0 ? Lvl.Bad : done == all.Count ? Lvl.Good : Lvl.Normal;
            }
            else if (page == Overview && App.Hw != null)
            {
                int n = App.Hw.Warnings.Count;
                nav.Badge = n > 0 ? n.ToString() : "";
                nav.BadgeLevel = App.Hw.Warnings.Any(w => w.lvl == Lvl.Bad) ? Lvl.Bad : Lvl.Warn;
            }
            else if (page == Disk && App.Hw != null)
            {
                var v = App.Hw.Disks.Where(d => !d.External).Select(d => d.Health.Verdict).ToList();
                nav.Badge = v.Contains(Lvl.Bad) ? "!" : v.Contains(Lvl.Warn) ? "!" : "";
                nav.BadgeLevel = v.Contains(Lvl.Bad) ? Lvl.Bad : Lvl.Warn;
            }
            else if (page == Battery && App.Hw != null)
            {
                var hs = App.Hw.Get("BatteryHealthNum");
                nav.Badge = hs.Length > 0 ? hs + "%" : "";
                nav.BadgeLevel = int.TryParse(hs, out int h) ? (h >= 80 ? Lvl.Good : h >= 60 ? Lvl.Warn : Lvl.Bad) : Lvl.Normal;
            }
            nav.Invalidate();
        }
    }

    public void QuickSave()
    {
        if (App.Hw == null) { Toast("Sačekajte da se konfiguracija iščita."); return; }
        if (string.IsNullOrWhiteSpace(Settings.Technician))
        {
            Navigate(Report);
            Report.FocusTechnician();
            Toast("Upišite ime tehničara pa kliknite Spremi.");
            return;
        }
        Report.SaveNow();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S)) { QuickSave(); return true; }
        if (keyData == Keys.F5) { Collect(); return true; }
        if ((keyData & Keys.Control) == Keys.Control)
        {
            int n = (int)(keyData & Keys.KeyCode) - (int)Keys.D1;
            if (n >= 0 && n < _pages.Count) { Navigate(_pages[n].page); return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Session.Save();
        Settings.Save();
        base.OnFormClosing(e);
    }

    public void OpenTest(string key) => Tests.Run(key);
    public void GoTo<T>() where T : Page { var p = _pages.FirstOrDefault(x => x.page is T).page; if (p != null) Navigate(p); }
}

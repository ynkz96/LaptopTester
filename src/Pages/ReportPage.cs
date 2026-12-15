namespace LaptopTester;

class ReportPage : Page
{
    readonly TextBox _tech = Ui.Text("ime i prezime tehničara");
    readonly TextBox _internal = Ui.Text("skeniraj barkod ili upiši broj");
    readonly ComboBox _status = new() { DropDownStyle = ComboBoxStyle.DropDown, Font = Theme.Base };
    readonly ComboBox _grade = new() { DropDownStyle = ComboBoxStyle.DropDown, Font = Theme.Base };
    readonly TextBox _cosmetic = Ui.Text("npr. ogrebotine na poklopcu, istrošen palmrest");
    readonly TextBox _notes = Ui.Text("napomena (vidljiva u izvještaju i CSV-u)", true);
    readonly CheckBox _fTxt = new() { Text = "TXT", AutoSize = true }, _fHtml = new() { Text = "HTML", AutoSize = true },
                      _fJson = new() { Text = "JSON", AutoSize = true }, _fCsv = new() { Text = "inventar.csv", AutoSize = true },
                      _open = new() { Text = "otvori nakon spremanja", AutoSize = true };
    readonly TextBox _preview = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = Theme.Mono, BackColor = Color.White, BorderStyle = BorderStyle.None };
    readonly Label _last = Ui.Lbl("", Theme.Small, Theme.Muted, false);
    readonly Label _testsSum = Ui.Lbl("", Theme.Base, Theme.Text, false);
    bool _loading;
    readonly WinTimer _debounce = new() { Interval = 700 };

    public ReportPage()
    {
        Subtitle = "Podaci za interni sistem — spremi izvještaj (TXT/HTML/JSON) i dodaj red u inventar.csv";

        // ---- lijeva kartica: unos
        var form = new Card("Podaci o prijemu", "popunite pa kliknite Spremi (Ctrl+S)");
        var t = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Top, AutoSize = true, BackColor = Color.White };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(110)));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(string label, Control c, int h = -1)
        {
            var l = Ui.Lbl(label, Theme.Base, Theme.Muted); l.Margin = new Padding(0, Theme.S(9), Theme.S(4), 0);
            c.Dock = DockStyle.Fill; c.Margin = new Padding(0, Theme.S(4), 0, Theme.S(4));
            if (h > 0) c.Height = h;
            t.Controls.Add(l); t.Controls.Add(c);
        }
        _status.Items.AddRange(new object[] { "Spreman za prodaju", "Potreban servis", "Čeka dijelove", "Za dijelove", "Reklamacija", "Vraćeno dobavljaču" });
        _grade.Items.AddRange(new object[] { "A+ (kao nov)", "A (odlično)", "B (vidljivi tragovi korištenja)", "C (oštećenja)", "Za dijelove" });
        Row("Tehničar:", _tech);
        Row("Interni broj:", _internal);
        Row("Status:", _status);
        Row("Ocjena:", _grade);
        Row("Kozmetika:", _cosmetic);
        Row("Napomena:", _notes, Theme.S(80));

        var fmt = Ui.Flow(true); fmt.Dock = DockStyle.Top; fmt.Height = Theme.S(60); fmt.Padding = new Padding(0, Theme.S(6), 0, 0);
        var fl = Ui.Lbl("Formati:", Theme.Base, Theme.Muted); fl.Margin = new Padding(0, Theme.S(4), Theme.S(6), 0);
        fmt.Controls.AddRange(new Control[] { fl, _fTxt, _fHtml, _fJson, _fCsv, _open });

        var btns = Ui.Flow(true); btns.Dock = DockStyle.Top; btns.Height = Theme.S(140);
        var save = new UiButton("Spremi izvještaj  (Ctrl+S)", BtnKind.Primary, () => App.Main.QuickSave()) { AutoSize = false, Size = new Size(Theme.S(380), Theme.S(44)), Font = Theme.Bold };
        btns.Controls.Add(save);
        btns.Controls.Add(new UiButton("Kopiraj red za Excel", BtnKind.Secondary, () => { if (App.Hw != null) App.Copy(ReportBuilder.TsvRow(App.Hw)); }) { AutoSize = false, Size = new Size(Theme.S(188), Theme.S(36)) });
        btns.Controls.Add(new UiButton("… s zaglavljem", BtnKind.Secondary, () => { if (App.Hw != null) App.Copy(ReportBuilder.TsvHeader(App.Hw) + Environment.NewLine + ReportBuilder.TsvRow(App.Hw)); }) { AutoSize = false, Size = new Size(Theme.S(188), Theme.S(36)) });
        btns.Controls.Add(new UiButton("Kopiraj tekst izvještaja", BtnKind.Secondary, () => App.Copy(_preview.Text)) { AutoSize = false, Size = new Size(Theme.S(188), Theme.S(36)) });
        btns.Controls.Add(new UiButton("Otvori folder", BtnKind.Secondary, () => App.OpenFolder(AppPaths.ReportsDir)) { AutoSize = false, Size = new Size(Theme.S(188), Theme.S(36)) });

        btns.Resize += (s, e) =>
        {
            int w = btns.ClientSize.Width;
            foreach (Control b in btns.Controls) b.Width = Math.Max(1, (b == save ? w : w / 2) - b.Margin.Horizontal);
        };
        _last.Dock = DockStyle.Top; _last.Height = Theme.S(54);
        _testsSum.Dock = DockStyle.Top; _testsSum.Height = Theme.S(44);

        // Redoslijed dodavanja: Top kontrole idu odozgo prema dolje
        var scroll = new Panel { AutoScroll = true, BackColor = Color.White };
        Ui.AddFill(form, scroll);
        Ui.AddTop(scroll, t);
        Ui.AddTop(scroll, fmt);
        Ui.AddTop(scroll, _testsSum);
        Ui.AddTop(scroll, btns);
        Ui.AddTop(scroll, _last);

        // ---- desna kartica: pregled
        var prev = new Card("Pregled izvještaja", "ovako izgleda TXT izvještaj koji se sprema");
        var pb = Ui.Flow(true, FlowDirection.RightToLeft); pb.AutoSize = true;
        pb.Controls.Add(new UiButton("Za kupca • HTML", BtnKind.Secondary, CustomerReport.Save));
        pb.Controls.Add(new UiButton("Osvježi", BtnKind.Ghost, RefreshPreview));
        Ui.AddFill(prev, _preview);
        Ui.AddBottom(prev, pb);

        Ui.AddFill(this, prev);
        Ui.AddLeft(this, form, Theme.S(430));
        Ui.AddLeft(this, Ui.Gap(12));

        // Događaji
        foreach (var c in new Control[] { _tech, _internal, _status, _grade, _cosmetic, _notes })
            c.TextChanged += (s, e) => { if (!_loading) { StoreMeta(); _debounce.Stop(); _debounce.Start(); } };
        foreach (var cb in new[] { _fTxt, _fHtml, _fJson, _fCsv, _open })
            cb.CheckedChanged += (s, e) => { if (!_loading) StoreFormats(); };
        _debounce.Tick += (s, e) => { _debounce.Stop(); Settings.Save(); Session.Save(); RefreshPreview(); };
        _internal.KeyDown += (s, e) =>
        {
            // Barkod skeneri obično šalju Enter na kraju
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _status.Focus(); }
        };
        App.Results.Changed += () => { if (Visible && !IsDisposed) BeginInvoke((Action)RefreshPreview); };
        LoadMeta();
    }

    public void LoadMeta()
    {
        _loading = true;
        try
        {
            _tech.Text = Settings.Technician;
            _internal.Text = App.Meta.InternalNo;
            _status.Text = App.Meta.Status;
            _grade.Text = App.Meta.Grade;
            _cosmetic.Text = App.Meta.Cosmetic;
            _notes.Text = (App.Meta.Notes ?? "").Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
            _fTxt.Checked = Settings.FmtTxt; _fHtml.Checked = Settings.FmtHtml; _fJson.Checked = Settings.FmtJson; _fCsv.Checked = Settings.FmtCsv;
            _open.Checked = Settings.OpenAfterSave;
        }
        finally { _loading = false; }
        if (Visible) RefreshPreview();
    }

    void StoreMeta()
    {
        Settings.Technician = _tech.Text.Trim();
        App.Meta.InternalNo = _internal.Text.Trim();
        App.Meta.Status = _status.Text.Trim();
        App.Meta.Grade = _grade.Text.Trim();
        App.Meta.Cosmetic = _cosmetic.Text.Trim();
        App.Meta.Notes = _notes.Text.Trim();
    }

    void StoreFormats()
    {
        Settings.FmtTxt = _fTxt.Checked; Settings.FmtHtml = _fHtml.Checked; Settings.FmtJson = _fJson.Checked; Settings.FmtCsv = _fCsv.Checked;
        Settings.OpenAfterSave = _open.Checked;
        Settings.Save();
    }

    public void FocusTechnician() { _tech.Focus(); _tech.SelectAll(); }

    public override void OnActivated() { RefreshPreview(); if (_tech.Text.Length == 0) BeginInvoke((Action)FocusTechnician); else BeginInvoke((Action)(() => _internal.Focus())); }
    public override void OnHwLoaded() { if (Visible) RefreshPreview(); }

    void RefreshPreview()
    {
        if (IsDisposed) return;
        var tests = App.Results.Tests.ToList();
        int done = tests.Count(x => x.Status != TStatus.None), fail = tests.Count(x => x.Status == TStatus.Fail);
        _testsSum.Text = $"Testovi: {done}/{tests.Count} urađeno" + (fail > 0 ? $", {fail} neispravno: " + string.Join(", ", tests.Where(x => x.Status == TStatus.Fail).Select(x => x.Name)) : "");
        _testsSum.ForeColor = fail > 0 ? Theme.Fail : done == tests.Count ? Theme.Ok : Theme.Text;
        if (App.Hw == null) { _preview.Text = "Konfiguracija se još iščitava…"; return; }
        try
        {
            int pos = _preview.SelectionStart;
            _preview.Text = ReportBuilder.Text(App.Hw);
            _preview.SelectionStart = Math.Min(pos, _preview.TextLength);
        }
        catch (Exception ex) { _preview.Text = "Greška: " + ex.Message; }
    }

    public void SaveNow()
    {
        if (App.Hw == null) return;
        StoreMeta();
        if (!Settings.FmtTxt && !Settings.FmtHtml && !Settings.FmtJson && !Settings.FmtCsv)
        {
            MessageBox.Show(App.Main, "Nije izabran nijedan format izvještaja.", "Izvještaj", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var untested = App.Results.Tests.Where(x => x.Status == TStatus.None).Select(x => x.Name).ToList();
        if (untested.Count > 0 && untested.Count < App.Results.Tests.Count())
        {
            var r = MessageBox.Show(App.Main, "Neki testovi nisu urađeni:\n• " + string.Join("\n• ", untested) + "\n\nSpremiti izvještaj svejedno?", "Izvještaj", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;
        }
        Cursor.Current = Cursors.WaitCursor;
        var files = ReportBuilder.Save(App.Hw, out string err);
        Cursor.Current = Cursors.Default;
        Settings.Save();
        Session.Save();
        if (files.Count == 0)
        {
            MessageBox.Show(App.Main, "Izvještaj nije spremljen:\n" + err, "Greška", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        _last.Text = $"Zadnje spremljeno {DateTime.Now:HH:mm:ss}:\n" + string.Join("\n", files.Select(Path.GetFileName).Distinct());
        _last.ForeColor = err == null ? Theme.Ok : Theme.Warn;
        App.Main.Toast(err ?? $"Izvještaj spremljen u {AppPaths.ReportsDir} ({files.Count} fajl(a)).");
        if (err != null) MessageBox.Show(App.Main, err, "Upozorenje", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        if (Settings.OpenAfterSave)
        {
            var html = files.FirstOrDefault(f => f.EndsWith(".html")) ?? files.FirstOrDefault(f => f.EndsWith(".txt"));
            if (html != null) App.Launch(html);
        }
    }
}

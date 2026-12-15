namespace LaptopTester;

/// <summary>Osnovni prozor testa: zaglavlje s uputom, sadržaj, traka s rezultatom na dnu.</summary>
class TestFormBase : Form
{
    public readonly string TestKey;
    public bool WizardMode;
    public bool AbortWizard;
    protected readonly Panel Body;
    protected readonly Label Instructions;
    protected readonly TextBox NoteBox;
    protected readonly UiButton PassBtn, FailBtn, SkipBtn;
    readonly Label _title;

    public TestFormBase(string key, string title, string instructions, int w = 980, int h = 680)
    {
        TestKey = key;
        Text = title + " — LaptopTester";
        Font = Theme.Base;
        BackColor = Theme.Bg;
        StartPosition = FormStartPosition.CenterParent;
        var wa = Screen.PrimaryScreen.WorkingArea;
        Size = new Size(Math.Min(Theme.S(w), wa.Width - 20), Math.Min(Theme.S(h), wa.Height - 20));
        MinimumSize = new Size(Math.Min(Theme.S(640), wa.Width), Math.Min(Theme.S(420), wa.Height));
        KeyPreview = true;
        ShowIcon = false;
        ShowInTaskbar = false;

        // Zaglavlje
        var head = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(18), Theme.S(10), Theme.S(18), Theme.S(8)) };
        _title = Ui.Lbl(title, Theme.H2);
        _title.Location = new Point(Theme.S(18), Theme.S(10));
        Instructions = Ui.Lbl(instructions, Theme.Base, Theme.Muted, false);
        head.Controls.Add(_title);
        head.Controls.Add(Instructions);
        head.Paint += (s, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawLine(p, 0, head.Height - 1, head.Width, head.Height - 1); };
        // Visina zaglavlja prati tekst upute: na uskom ekranu / većem zoomu uputa ide u više redova, ne odsijeca se.
        bool fitting = false;
        void FitHead()
        {
            if (fitting || head.Width <= 0) return;
            fitting = true;
            try
            {
                int iw = Math.Max(Theme.S(100), head.ClientSize.Width - Theme.S(36));
                int top = Math.Max(Theme.S(40), _title.Bottom + Theme.S(4));
                int th = TextRenderer.MeasureText(Instructions.Text ?? "", Instructions.Font, new Size(iw, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height + Theme.S(3);
                Instructions.Bounds = new Rectangle(Theme.S(18), top, iw, th);
                int hh = Math.Max(Theme.S(90), top + th + Theme.S(10));
                if (head.Height != hh) head.Height = hh;
            }
            catch { }
            finally { fitting = false; }
        }
        head.Resize += (s, e) => FitHead();
        Instructions.TextChanged += (s, e) => FitHead();

        // Traka s rezultatom
        var bar = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(14), Theme.S(10), Theme.S(14), Theme.S(10)) };
        bar.Paint += (s, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawLine(p, 0, 0, bar.Width, 0); };
        var noteLbl = Ui.Lbl("Napomena:", Theme.Base, Theme.Muted);
        noteLbl.Location = new Point(Theme.S(14), Theme.S(19));
        NoteBox = Ui.Text("npr. ne radi tipka F5, ogrebotina na ekranu...");
        NoteBox.Location = new Point(Theme.S(90), Theme.S(15));
        NoteBox.Width = Theme.S(320);
        NoteBox.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        var prev = App.Results.Get(key);
        NoteBox.Text = prev.Note;

        var right = Ui.Flow(false, FlowDirection.RightToLeft);
        right.AutoSize = true;
        right.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        right.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        PassBtn = new UiButton("✔  Ispravno", BtnKind.Success, () => Finish(TStatus.Pass)) { MinimumSize = new Size(Theme.S(120), Theme.S(38)) };
        FailBtn = new UiButton("✖  Neispravno", BtnKind.Danger, () => Finish(TStatus.Fail)) { MinimumSize = new Size(Theme.S(120), Theme.S(38)) };
        SkipBtn = new UiButton("Preskoči", BtnKind.Secondary, () => Finish(TStatus.None)) { MinimumSize = new Size(Theme.S(90), Theme.S(38)) };
        right.Controls.Add(PassBtn);
        right.Controls.Add(FailBtn);
        right.Controls.Add(SkipBtn);
        bar.Controls.Add(noteLbl);
        bar.Controls.Add(NoteBox);
        bar.Controls.Add(right);
        bar.Resize += (s, e) =>
        {
            right.Location = new Point(bar.ClientSize.Width - right.Width - Theme.S(10), Theme.S(8));
            NoteBox.Width = Math.Max(Theme.S(120), right.Left - NoteBox.Left - Theme.S(16));
        };

        Body = new Panel { BackColor = Theme.Bg, Padding = new Padding(Theme.S(14)) };
        Ui.AddFill(this, Body);
        Ui.AddTop(this, head, Theme.S(90));
        Ui.AddBottom(this, bar, Theme.S(64));
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (WizardMode)
        {
            SkipBtn.Text = "Preskoči →";
            var abort = new UiButton("Prekini čarobnjak", BtnKind.Ghost, () => { AbortWizard = true; Close(); });
            SkipBtn.Parent.Controls.Add(abort);
            Text += "  [čarobnjak]";
        }
    }

    public void SetTitle(string t) => _title.Text = t;

    /// <summary>Detalji koji idu u izvještaj (npr. koje tipke nisu testirane).</summary>
    protected virtual string Details() => "";

    protected virtual void Finish(TStatus st)
    {
        string det = "";
        try { det = Details(); } catch { }
        if (st == TStatus.None)
        {
            // Preskoči: ne mijenjaj postojeći rezultat, samo sačuvaj napomenu ako je unesena
            var cur = App.Results.Get(TestKey);
            if (NoteBox.Text.Trim() != cur.Note) App.Results.Set(TestKey, cur.Status, NoteBox.Text, cur.Details);
        }
        else App.Results.Set(TestKey, st, NoteBox.Text, det);
        DialogResult = st == TStatus.None ? DialogResult.Ignore : DialogResult.OK;
        Close();
    }

    protected void HighlightPass(bool on) => PassBtn.Text = on ? "✔  Ispravno (sve OK)" : "✔  Ispravno";
}

/// <summary>Traka rezultata za stranice (Disk, Performanse) – isti efekat kao traka u testovima.</summary>
class ResultStrip : Panel
{
    readonly string _key;
    readonly Chip _chip;
    readonly TextBox _note;
    public Func<string> DetailsProvider;

    public ResultStrip(string key, string label)
    {
        _key = key;
        Height = Theme.S(52);
        BackColor = Color.White;
        Padding = new Padding(Theme.S(10));
        var lbl = Ui.Lbl(label, Theme.Bold);
        lbl.Location = new Point(Theme.S(12), Theme.S(15));
        _chip = new Chip { Location = new Point(Theme.S(12) + TextRenderer.MeasureText(label, Theme.Bold).Width + Theme.S(8), Theme.S(14)), Width = Theme.S(120) };
        _note = Ui.Text("napomena");
        _note.Location = new Point(_chip.Right + Theme.S(8), Theme.S(13));
        _note.Width = Theme.S(160);
        var pass = new UiButton("✔ Ispravno", BtnKind.Success, () => Set(TStatus.Pass)) { MinimumSize = new Size(Theme.S(100), Theme.S(32)) };
        var fail = new UiButton("✖ Neispravno", BtnKind.Danger, () => Set(TStatus.Fail)) { MinimumSize = new Size(Theme.S(110), Theme.S(32)) };
        Controls.Add(lbl); Controls.Add(_chip); Controls.Add(_note); Controls.Add(pass); Controls.Add(fail);
        pass.AutoSize = false; fail.AutoSize = false;
        pass.Size = new Size(Theme.S(100), Theme.S(32)); fail.Size = new Size(Theme.S(110), Theme.S(32));
        Resize += (s, e) =>
        {
            bool compact = ClientSize.Width < _chip.Right + Theme.S(320);
            pass.Text = compact ? "✔ OK" : "✔ Ispravno"; fail.Text = compact ? "✖ NOK" : "✖ Neispravno";
            pass.MinimumSize = fail.MinimumSize = new Size(Theme.S(compact ? 64 : 100), Theme.S(32));
            pass.Size = new Size(Theme.S(compact ? 64 : 100), Theme.S(32)); fail.Size = new Size(Theme.S(compact ? 70 : 110), Theme.S(32));
            fail.Location = new Point(ClientSize.Width - fail.Width - Theme.S(10), Theme.S(9));
            pass.Location = new Point(fail.Left - pass.Width - Theme.S(4), Theme.S(9));
            int w = pass.Left - _note.Left - Theme.S(10);
            _note.Visible = w >= Theme.S(70);
            _note.Width = Math.Max(Theme.S(70), w);
        };
        Paint += (s, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); };
        App.Results.Changed += Refresh2;
        Disposed += (s, e) => App.Results.Changed -= Refresh2;
        Refresh2();
    }

    void Set(TStatus st) => App.Results.Set(_key, st, _note.Text, DetailsProvider?.Invoke());

    void Refresh2()
    {
        if (IsDisposed) return;
        var r = App.Results.Get(_key);
        _chip.Set(TestResults.Text(r.Status), TestResults.Level(r.Status));
        if (!_note.Focused) _note.Text = r.Automatic ? "" : r.Note;
    }
}

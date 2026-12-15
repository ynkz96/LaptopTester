namespace LaptopTester;

class DiskBenchResult { public double SeqWriteMBs, SeqReadMBs, Rnd4kMBs, Rnd4kIops; public string Error; public string Drive; public int SizeMB; }

/// <summary>Sekvencijalno pisanje/čitanje i 4K random čitanje bez keša (FILE_FLAG_NO_BUFFERING), kao CrystalDiskMark.</summary>
static class DiskBench
{
    public static DiskBenchResult Run(string root, int sizeMB, Action<string, double> progress, CancellationToken ct)
    {
        var res = new DiskBenchResult { Drive = root, SizeMB = sizeMB };
        const int block = 4 * 1024 * 1024;
        long total = (long)sizeMB * 1024 * 1024;
        string name = "LaptopTester_" + Guid.NewGuid().ToString("N") + ".tmp";
        string path = Path.Combine(root, name);
        IntPtr buf = IntPtr.Zero;
        try
        {
            ct.ThrowIfCancellationRequested();
            if (sizeMB <= 0 || total % block != 0) throw new ArgumentException("Neispravna veličina testa.");
            var di = new DriveInfo(root);
            if (di.AvailableFreeSpace < total + 512L * 1024 * 1024) { res.Error = "Nema dovoljno slobodnog prostora na " + root; return res; }
            buf = Native.VirtualAlloc(IntPtr.Zero, (UIntPtr)block, Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_READWRITE);
            if (buf == IntPtr.Zero) throw new OutOfMemoryException();
            var rnd = new byte[block];
            new Random().NextBytes(rnd);
            Marshal.Copy(rnd, 0, buf, block);

            var h = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, 0, IntPtr.Zero, Native.CREATE_NEW,
                Native.FILE_FLAG_NO_BUFFERING | Native.FILE_FLAG_DELETE_ON_CLOSE, IntPtr.Zero);
            if (h.IsInvalid && root.Length <= 3)
            {
                // root sistemskog diska bez admin prava -> TEMP na istom disku
                h.Dispose();
                path = Path.Combine(Path.GetTempPath(), name);
                if (!Path.GetPathRoot(path).Equals(root, StringComparison.OrdinalIgnoreCase)) { res.Error = "Nije moguće pisati na " + root + " (potrebna admin prava)"; return res; }
                h = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, 0, IntPtr.Zero, Native.CREATE_NEW,
                    Native.FILE_FLAG_NO_BUFFERING | Native.FILE_FLAG_DELETE_ON_CLOSE, IntPtr.Zero);
            }
            if (h.IsInvalid) { res.Error = "Ne mogu kreirati test fajl (greška " + Marshal.GetLastWin32Error() + ")"; return res; }
            using (h)
            {
                // Sekvencijalno pisanje
                long blocks = total / block;
                var sw = Stopwatch.StartNew();
                for (long i = 0; i < blocks; i++)
                {
                    if (ct.IsCancellationRequested) { res.Error = "Prekinuto"; return res; }
                    if (!Native.WriteFile(h, buf, block, out int w, IntPtr.Zero) || w != block) { res.Error = "Greška pisanja " + Marshal.GetLastWin32Error(); return res; }
                    if (i % 8 == 0) progress("Pisanje", (double)i / blocks / 3);
                }
                if (!Native.FlushFileBuffers(h)) throw new System.ComponentModel.Win32Exception();
                res.SeqWriteMBs = total / 1048576.0 / sw.Elapsed.TotalSeconds;

                // Sekvencijalno čitanje
                if (!Native.SetFilePointerEx(h, 0, out _, 0)) throw new System.ComponentModel.Win32Exception();
                sw.Restart();
                for (long i = 0; i < blocks; i++)
                {
                    if (ct.IsCancellationRequested) { res.Error = "Prekinuto"; return res; }
                    if (!Native.ReadFile(h, buf, block, out int r, IntPtr.Zero) || r != block) throw new IOException("Nepotpuno sekvencijalno čitanje.");
                    if (i % 8 == 0) progress("Čitanje", 1 / 3.0 + (double)i / blocks / 3);
                }
                res.SeqReadMBs = total / 1048576.0 / sw.Elapsed.TotalSeconds;

                // 4K random čitanje (QD1), 6 sekundi
                var rng = new Random(42);
                long pages = total / 4096;
                long ops = 0;
                sw.Restart();
                while (sw.Elapsed.TotalSeconds < 6)
                {
                    ct.ThrowIfCancellationRequested();
                    long off = (long)(rng.NextDouble() * (pages - 1)) * 4096;
                    if (!Native.SetFilePointerEx(h, off, out _, 0)) throw new System.ComponentModel.Win32Exception();
                    if (!Native.ReadFile(h, buf, 4096, out int r, IntPtr.Zero) || r != 4096) throw new IOException("Nepotpuno 4K čitanje.");
                    ops++;
                    if (ops % 256 == 0) progress("4K nasumično čitanje", 2 / 3.0 + sw.Elapsed.TotalSeconds / 18);
                }
                res.Rnd4kIops = ops / sw.Elapsed.TotalSeconds;
                res.Rnd4kMBs = res.Rnd4kIops * 4096 / 1048576.0;
            }
            progress("Gotovo", 1);
        }
        catch (OperationCanceledException) { res.Error = "Prekinuto"; }
        catch (Exception ex) { res.Error = ex.Message; }
        finally
        {
            if (buf != IntPtr.Zero) Native.VirtualFree(buf, UIntPtr.Zero, Native.MEM_RELEASE);
        }
        return res;
    }
}

class DiskCard : Control
{
    public DiskData Disk;
    public bool Selected;
    public DiskCard(DiskData d)
    {
        Disk = d;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(Theme.S(360), Theme.S(176));
        Margin = new Padding(0, 0, Theme.S(10), 0);
        Cursor = Cursors.Hand;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var h = Disk.Health;
        using (var p = Theme.Round(r, Theme.S(8)))
        {
            g.FillPath(Brushes.White, p);
            using var pen = new Pen(Selected ? Theme.Accent : Theme.Border, Selected ? 2f : 1f);
            g.DrawPath(pen, p);
        }
        int x = Theme.S(14), y = Theme.S(10);
        TextRenderer.DrawText(g, Disk.Model, Theme.H3, new Rectangle(x, y, Width - Theme.S(28), Theme.S(22)), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        y += Theme.S(24);
        TextRenderer.DrawText(g, $"{Ui.FmtDisk(Disk.Size)} · {Disk.TypeText}{(Disk.External ? " · vanjski" : "")} · Disk {Disk.Index}", Theme.Small, new Point(x, y), Theme.Muted);
        y += Theme.S(24);
        string verdict = Disk.External ? "Vanjski disk (SMART se ne čita)" : h.VerdictText;
        var lvl = Disk.External ? Lvl.Normal : h.Verdict;
        var sz = TextRenderer.MeasureText(verdict, Theme.SmallBold);
        var chip = new Rectangle(x, y, sz.Width + Theme.S(18), Theme.S(24));
        using (var p = Theme.Round(chip, chip.Height / 2f)) using (var b = new SolidBrush(Theme.Back(lvl))) g.FillPath(b, p);
        TextRenderer.DrawText(g, verdict, Theme.SmallBold, chip, Theme.Fore(lvl == Lvl.Normal ? Lvl.Muted : lvl), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (h.Source.Length > 0) TextRenderer.DrawText(g, h.Source, Theme.Small, new Point(chip.Right + Theme.S(8), y + Theme.S(4)), Theme.Muted);
        y += Theme.S(32);
        var lines = new List<string>();
        if (h.LifeLeft != null) lines.Add($"Preostali vijek: {h.LifeLeft} %");
        if (h.TempC != null) lines.Add($"Temperatura: {h.TempC} °C");
        if (h.PowerOnHours != null) lines.Add($"Sati rada: {h.PowerOnHours:N0} h");
        if (h.PowerCycles != null) lines.Add($"Uključivanja: {h.PowerCycles:N0}");
        if (h.TbWritten != null) lines.Add($"Upisano: {(h.TbWritten < 1 ? (h.TbWritten * 1000).Value.ToString("0") + " GB" : h.TbWritten.Value.ToString("0.0") + " TB")}");
        if (h.Reallocated != null) lines.Add($"Realocirano: {h.Reallocated}");
        if (h.MediaErrors != null) lines.Add($"Greške medija: {h.MediaErrors}");
        if (!h.HasData && h.Error.Length > 0 && !Disk.External) lines.Add(h.Error);
        int colW = (Width - Theme.S(28)) / 2;
        for (int i = 0; i < Math.Min(6, lines.Count); i++)
            TextRenderer.DrawText(g, lines[i], Theme.Small, new Rectangle(x + (i % 2) * colW, y + (i / 2) * Theme.S(19), colW, Theme.S(19)), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}

class DiskPage : Page
{
    readonly FlowLayoutPanel _cards = new() { WrapContents = false, AutoScroll = true, BackColor = Theme.Bg };
    readonly ListView _attrs = new() { View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None, Font = Theme.Base, HeaderStyle = ColumnHeaderStyle.Nonclickable };
    readonly Card _attrCard = new("SMART detalji");
    readonly ComboBox _drive = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Base };
    readonly ComboBox _size = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Base };
    readonly Meter _prog = new() { Height = 18 };
    readonly Label _stage = Ui.Lbl("", Theme.Small, Theme.Muted);
    readonly Label _rw = Ui.Lbl("", Theme.H3), _rr = Ui.Lbl("", Theme.H3), _r4 = Ui.Lbl("", Theme.H3);
    readonly UiButton _start;
    CancellationTokenSource _cts;
    DiskBenchResult _lastBench;

    public DiskPage()
    {
        Subtitle = "Zdravlje diska direktno iz SMART/NVMe loga (potrebna admin prava) i test brzine bez keša";
        _attrs.Columns.Add("ID", Theme.S(50)); _attrs.Columns.Add("Atribut", Theme.S(260)); _attrs.Columns.Add("Trenutno", Theme.S(80));
        _attrs.Columns.Add("Najgore", Theme.S(80)); _attrs.Columns.Add("Prag", Theme.S(60)); _attrs.Columns.Add("Raw", Theme.S(140));
        Ui.AddFill(_attrCard, _attrs);

        // Test brzine
        var bench = new Card("Test brzine diska", "sekvencijalno 4 MB blokovi + 4K nasumično (QD1)");
        var tl = new TableLayoutPanel { ColumnCount = 2, BackColor = Color.White, AutoSize = false };
        tl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(112)));
        tl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(string l, Control c) { var lab = Ui.Lbl(l, Theme.Base, Theme.Muted); lab.Margin = new Padding(0, Theme.S(8), 0, 0); tl.Controls.Add(lab); c.Dock = DockStyle.Fill; tl.Controls.Add(c); }
        Row("Disk:", _drive);
        Row("Veličina testa:", _size);
        _size.Items.AddRange(new object[] { "256 MB", "1 GB", "4 GB" });
        _size.SelectedIndex = 1;
        _start = new UiButton("▶  Pokreni test brzine", BtnKind.Primary, StartBench) { MinimumSize = new Size(Theme.S(180), Theme.S(40)) };
        var stop = new UiButton("■ Stop", BtnKind.Secondary, () => _cts?.Cancel());
        var bf = Ui.Flow(); bf.AutoSize = true; bf.Controls.Add(_start); bf.Controls.Add(stop);
        tl.Controls.Add(new Label()); tl.Controls.Add(bf);
        tl.Controls.Add(new Label()); _prog.Dock = DockStyle.Fill; _prog.Margin = new Padding(Theme.S(3), Theme.S(8), Theme.S(3), 0); tl.Controls.Add(_prog);
        tl.Controls.Add(new Label()); _stage.AutoSize = false; _stage.Dock = DockStyle.Fill; tl.Controls.Add(_stage);
        Row("Sek. čitanje:", _rr);
        Row("Sek. pisanje:", _rw);
        Row("4K nasumično:", _r4);
        var surf = new UiButton("Skeniranje površine (loši sektori)…", BtnKind.Secondary, () =>
        {
            using var f = new SurfaceScanForm(_selected?.Disk.Index ?? -1);
            f.ShowDialog(App.Main);
        }) { MinimumSize = new Size(Theme.S(250), Theme.S(36)) };
        tl.Controls.Add(new Label()); tl.Controls.Add(surf);
        for (int i = 0; i < 9; i++) tl.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(i == 2 ? 48 : i == 4 ? 52 : i == 8 ? 46 : 34)));
        _drive.SelectedIndexChanged += (s, e) => { if (((string)_drive.SelectedItem ?? "").Contains("[USB]")) _size.SelectedIndex = 0; };
        var scroll = new Panel { AutoScroll = true };
        Ui.AddTop(scroll, tl, Theme.S(362));
        Ui.AddFill(bench, scroll);

        var strip = new ResultStrip("disk", "Disk:") { DetailsProvider = DiskDetails };

        Ui.AddFill(this, _attrCard);
        Ui.AddTop(this, _cards, Theme.S(186));
        Ui.AddTop(this, Ui.Gap(4));
        Ui.AddBottom(this, strip);
        Ui.AddBottom(this, Ui.Gap(10));
        Ui.AddRight(this, bench, Theme.S(430));
        Ui.AddRight(this, Ui.Gap(12));
    }

    string DiskDetails()
    {
        var h = App.Hw;
        var s = h == null ? "" : string.Join("; ", h.Disks.Where(d => !d.External).Select(d => $"{d.Model}: {d.Health.VerdictText}" +
            (d.Health.LifeLeft != null ? $", vijek {d.Health.LifeLeft}%" : "") + (d.Health.PowerOnHours != null ? $", {d.Health.PowerOnHours} h" : "")));
        if (_lastBench != null && _lastBench.Error == null)
            s += $"; brzina {_lastBench.Drive}: čitanje {_lastBench.SeqReadMBs:0} MB/s, pisanje {_lastBench.SeqWriteMBs:0} MB/s, 4K {_lastBench.Rnd4kMBs:0.0} MB/s";
        if (SurfaceScanForm.LastSummary.Length > 0) s += "; " + SurfaceScanForm.LastSummary;
        return s;
    }

    public override void OnHwLoaded()
    {
        _cards.Controls.Clear();
        DiskCard first = null;
        foreach (var d in App.Hw.Disks)
        {
            var c = new DiskCard(d);
            c.Click += (s, e) => Select(c);
            _cards.Controls.Add(c);
            if (first == null && !d.External) first = c;
        }
        if (App.Hw.Disks.Count == 0) _cards.Controls.Add(Ui.Lbl("Nije pronađen nijedan disk.", Theme.H3, Theme.Muted));
        if (first != null) Select(first);
        _drive.Items.Clear();
        try
        {
            foreach (var di in DriveInfo.GetDrives().Where(x => x.IsReady && (x.DriveType == DriveType.Fixed || x.DriveType == DriveType.Removable)))
                _drive.Items.Add(di.Name + (di.DriveType == DriveType.Removable ? "  [USB]" : "") + (di.VolumeLabel.Length > 0 ? "  " + di.VolumeLabel : "") + $"  ({Ui.FmtBytes(di.AvailableFreeSpace, 0)} slobodno)");
        }
        catch { }
        if (_drive.Items.Count > 0) _drive.SelectedIndex = 0;
    }

    DiskCard _selected;

    void Select(DiskCard c)
    {
        _selected = c;
        foreach (DiskCard x in _cards.Controls.OfType<DiskCard>()) { x.Selected = x == c; x.Invalidate(); }
        var h = c.Disk.Health;
        _attrCard.TitleLabel.Text = "SMART detalji – " + c.Disk.Model;
        _attrs.BeginUpdate();
        _attrs.Items.Clear();
        if (h.Source == "NVMe")
        {
            void Add(string n, string v, Lvl l = Lvl.Normal) { var li = new ListViewItem("–"); li.SubItems.Add(n); li.SubItems.Add(v); li.SubItems.Add(""); li.SubItems.Add(""); li.SubItems.Add(""); if (l != Lvl.Normal) li.ForeColor = Theme.Fore(l); _attrs.Items.Add(li); }
            Add("Critical Warning", h.CriticalWarning?.ToString() ?? "?", h.CriticalWarning > 0 ? Lvl.Bad : Lvl.Good);
            Add("Composite Temperature", h.TempC + " °C");
            Add("Available Spare", h.AvailableSpare + " %  (prag " + h.SpareThreshold + " %)");
            Add("Percentage Used", h.PercentUsed + " %", h.PercentUsed >= 90 ? Lvl.Bad : h.PercentUsed >= 50 ? Lvl.Warn : Lvl.Good);
            Add("Data Units Read", h.TbRead?.ToString("0.00") + " TB");
            Add("Data Units Written", h.TbWritten?.ToString("0.00") + " TB");
            Add("Power Cycles", h.PowerCycles?.ToString("N0"));
            Add("Power On Hours", h.PowerOnHours?.ToString("N0"));
            Add("Unsafe Shutdowns", h.UnsafeShutdowns?.ToString("N0"));
            Add("Media and Data Integrity Errors", h.MediaErrors?.ToString(), h.MediaErrors > 0 ? Lvl.Warn : Lvl.Normal);
            Add("Error Information Log Entries", h.ErrorLogEntries?.ToString("N0"));
        }
        else
        {
            foreach (var a in h.Attrs)
            {
                var li = new ListViewItem(a.Id.ToString("X2") + " (" + a.Id + ")");
                li.SubItems.Add(a.Name); li.SubItems.Add(a.Current.ToString()); li.SubItems.Add(a.Worst.ToString());
                li.SubItems.Add(a.Threshold > 0 ? a.Threshold.ToString() : "–"); li.SubItems.Add(a.Raw.ToString("N0"));
                bool crit = (a.Id == 5 || a.Id == 196 || a.Id == 197 || a.Id == 198) && a.Raw > 0;
                if (a.Failing || crit) li.ForeColor = a.Failing || a.Id == 197 || a.Id == 198 ? Theme.Fail : Theme.Warn;
                _attrs.Items.Add(li);
            }
        }
        if (_attrs.Items.Count == 0)
        {
            var li = new ListViewItem("");
            li.SubItems.Add(c.Disk.External ? "Vanjski (USB) disk – SMART se ne čita" : h.Error.Length > 0 ? h.Error : "SMART podaci nisu dostupni");
            _attrs.Items.Add(li);
        }
        foreach (var iss in h.Issues)
        {
            var li = new ListViewItem("!"); li.SubItems.Add(iss); li.ForeColor = h.Verdict == Lvl.Bad ? Theme.Fail : Theme.Warn;
            _attrs.Items.Insert(0, li);
        }
        _attrs.EndUpdate();
    }

    /// <summary>Jednostavno objašnjenje rezultata brzine.</summary>
    static string BenchVerdict(DiskBenchResult r, bool usb)
    {
        double rd = r.SeqReadMBs;
        if (usb)
            return rd < 42 ? "USB 2.0 brzina: stick ili port je USB 2.0 (ili kabl/hub). Za test USB 3 porta koristite USB 3 stick."
                 : rd < 90 ? "USB 3 radi, ali je stick spor (jeftini stickovi ne prelaze ~100 MB/s)."
                 : "USB 3 port radi punom brzinom.";
        return rd >= 1500 ? "brzina NVMe SSD-a – odlično"
             : rd >= 380 ? "brzina SATA SSD-a (ili sporijeg NVMe) – dobro"
             : rd >= 70 ? "brzina klasičnog HDD-a ili jako sporog SSD-a"
             : "vrlo sporo – disk ili kontroler ima problem (provjeriti SMART i skenirati površinu)";
    }

    async void StartBench()
    {
        if (_drive.SelectedItem == null) return;
        string root = ((string)_drive.SelectedItem).Substring(0, 3);
        bool usb = ((string)_drive.SelectedItem).Contains("[USB]");
        int mb = _size.SelectedIndex switch { 0 => 256, 2 => 4096, _ => 1024 };
        _lastBench = null;
        _start.Enabled = _drive.Enabled = _size.Enabled = false;
        _rr.Text = _rw.Text = _r4.Text = "…";
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var res = await Task.Run(() => DiskBench.Run(root, mb, (st, p) => BeginInvoke((Action)(() => { _stage.Text = st; _prog.Value = p; })), ct));
        _cts.Dispose(); _cts = null;
        if (IsDisposed) return;
        _start.Enabled = _drive.Enabled = _size.Enabled = true;
        if (res.Error != null) { _stage.Text = "Greška: " + res.Error; _stage.ForeColor = Theme.Fail; _rr.Text = _rw.Text = _r4.Text = "–"; return; }
        _stage.ForeColor = Theme.Muted;
        _stage.Text = $"{root} · {mb} MB – " + BenchVerdict(res, usb);
        _rr.Text = $"{res.SeqReadMBs:0} MB/s";
        _rw.Text = $"{res.SeqWriteMBs:0} MB/s";
        _r4.Text = $"{res.Rnd4kMBs:0.0} MB/s  ({res.Rnd4kIops:0} IOPS)";
        _lastBench = res;
    }
}

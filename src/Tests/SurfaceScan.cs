namespace LaptopTester;

/// <summary>Mapa blokova diska – svaka ćelija je dio diska, boja = najsporije čitanje u tom dijelu.</summary>
class BlockMap : Control
{
    public byte[] Cells = new byte[0];          // 0 = nije skenirano, 1..5 kategorije brzine, 6 = greška
    public static readonly Color[] Colors =
    {
        Color.FromArgb(232, 236, 242), Color.FromArgb(34, 160, 90), Color.FromArgb(132, 204, 22), Color.FromArgb(234, 179, 8),
        Color.FromArgb(249, 115, 22), Color.FromArgb(220, 38, 38), Color.FromArgb(76, 29, 149)
    };

    public BlockMap()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Color.White;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int n = Cells.Length;
        if (n == 0) return;
        // najveća ćelija koja stane
        int s = Math.Max(3, (int)Math.Sqrt((double)Width * Height / n));
        while (s > 3 && (Width / s) * (Height / s) < n) s--;
        int cols = Math.Max(1, Width / s), gap = s >= 7 ? 1 : 0;
        var brushes = Colors.Select(c => new SolidBrush(c)).ToArray();
        for (int i = 0; i < n; i++)
        {
            int x = (i % cols) * s, y = (i / cols) * s;
            if (y > Height) break;
            e.Graphics.FillRectangle(brushes[Cells[i]], x, y, s - gap, s - gap);
        }
        foreach (var b in brushes) b.Dispose();
    }
}

/// <summary>Skeniranje površine diska – SAMO ČITANJE (ništa se ne upisuje), kao Victoria / HD Tune Error Scan.</summary>
class SurfaceScanForm : Form
{
    public static string LastSummary = "";
    static readonly int[] Limits = { 10, 50, 150, 500 };   // ms za blok od 1 MB
    static readonly string[] CatNames = { "< 10 ms", "< 50 ms", "< 150 ms", "< 500 ms", "≥ 500 ms (spor)", "nečitljiv" };
    const int Block = 1 << 20, CellCount = 2400;

    /// <summary>Za testiranje bez stvarnog diska: (offset, dužina) → ms ili -1 za grešku.</summary>
    internal static Func<long, int, double> ReaderOverride { get; set; }

    readonly ComboBox _disk = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = Theme.S(380) };
    readonly ComboBox _mode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = Theme.S(300) };
    readonly BlockMap _map = new() { Dock = DockStyle.Fill };
    readonly Meter _prog = new() { Height = 14 };
    readonly Label _speed = Ui.Lbl("", Theme.H3), _stage = Ui.Lbl("Izaberite disk i način pa kliknite Pokreni.", Theme.Small, Theme.Muted);
    readonly Label[] _counts = new Label[6];
    readonly Label _verdict = Ui.Lbl("", Theme.Bold, null, false);
    readonly UiButton _start, _stop;
    readonly List<DiskData> _disks;
    volatile bool _cancel, _running;
    readonly long[] _cnt = new long[6];

    public SurfaceScanForm(int selectIndex = -1)
    {
        Text = "Skeniranje površine diska (samo čitanje)";
        Font = Theme.Base; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; BackColor = Theme.Bg;
        Size = new Size(Theme.S(1040), Theme.S(700)); MinimizeBox = false;
        Ui.FitToScreen(this);
        _disks = App.Hw?.Disks.ToList() ?? new List<DiskData>();
        foreach (var d in _disks) _disk.Items.Add($"Disk {d.Index}: {d.Model} ({Ui.FmtDisk(d.Size)}){(d.External ? " · vanjski" : "")}");
        if (_disk.Items.Count > 0) _disk.SelectedIndex = Math.Max(0, _disks.FindIndex(d => d.Index == selectIndex));
        _mode.Items.AddRange(new object[] { "Brzi – 2400 uzoraka po cijelom disku (1–3 min)", "Kompletan – svaki blok (SSD 3–10 min, HDD 1–3 h)" });
        _mode.SelectedIndex = 0;

        var top = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(14), Theme.S(10), Theme.S(14), Theme.S(6)) };
        var f1 = Ui.Flow(); f1.Dock = DockStyle.Top; f1.Height = Theme.S(40);
        f1.Controls.Add(Ui.Lbl("Disk:", Theme.Base, Theme.Muted)); f1.Controls.Add(_disk);
        f1.Controls.Add(Ui.Lbl("   Način:", Theme.Base, Theme.Muted)); f1.Controls.Add(_mode);
        foreach (Control c in f1.Controls) c.Margin = new Padding(0, Theme.S(c is Label ? 8 : 4), Theme.S(6), 0);
        var info = new WrapLabel("Program samo ČITA disk – ništa se ne upisuje ni briše. Svaka kockica je dio diska; boja pokazuje koliko je trebalo da se taj dio pročita.", Theme.Small, Theme.Muted);
        info.Dock = DockStyle.Top;
        top.Controls.Add(info); top.Controls.Add(f1);

        // Desno: legenda, brojači, zaključak
        var side = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(14)) };
        var legend = new TableLayoutPanel { ColumnCount = 3, Dock = DockStyle.Top, Height = Theme.S(6 * 28 + 6), BackColor = Color.White };
        legend.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(24)));
        legend.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        legend.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(80)));
        for (int i = 0; i < 6; i++)
        {
            var sw = new Panel { BackColor = BlockMap.Colors[i + 1], Size = new Size(Theme.S(16), Theme.S(16)), Margin = new Padding(0, Theme.S(5), 0, 0) };
            legend.Controls.Add(sw);
            legend.Controls.Add(new Label { Text = CatNames[i], AutoSize = true, Margin = new Padding(0, Theme.S(5), 0, 0), ForeColor = Theme.Text });
            _counts[i] = new Label { Text = "0", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = Theme.Bold };
            legend.Controls.Add(_counts[i]);
            legend.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(28)));
        }
        _speed.Dock = DockStyle.Top; _speed.Height = Theme.S(34);
        _verdict.Dock = DockStyle.Fill; _verdict.Padding = new Padding(0, Theme.S(12), 0, 0);
        side.Controls.Add(_verdict);
        side.Controls.Add(legend);
        side.Controls.Add(_speed);

        var mapHost = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(12)) };
        Ui.AddFill(mapHost, _map);
        var progHost = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(12), Theme.S(4), Theme.S(12), Theme.S(4)) };
        _prog.Dock = DockStyle.Top; _stage.Dock = DockStyle.Top;
        progHost.Controls.Add(_stage); progHost.Controls.Add(_prog);
        Ui.AddBottom(mapHost, progHost, Theme.S(48));

        var bar = Ui.Flow(false, FlowDirection.RightToLeft); bar.Height = Theme.S(52); bar.Padding = new Padding(Theme.S(8));
        bar.Controls.Add(new UiButton("Zatvori", BtnKind.Secondary, Close));
        _stop = new UiButton("■ Stop", BtnKind.Secondary, () => _cancel = true) { Enabled = false };
        _start = new UiButton("▶  Pokreni skeniranje", BtnKind.Primary, Start) { MinimumSize = new Size(Theme.S(190), Theme.S(38)) };
        bar.Controls.Add(_stop); bar.Controls.Add(_start);

        Ui.AddFill(this, mapHost);
        Ui.AddTop(this, top, Theme.S(76));
        Ui.AddBottom(this, bar);
        Ui.AddRight(this, side, Theme.S(300));
        FormClosing += (s, e) =>
        {
            if (!_running) return;
            if (MessageBox.Show(this, "Skeniranje je u toku. Prekinuti?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) { e.Cancel = true; return; }
            _cancel = true;
        };
    }

    static int Cat(double ms) { for (int i = 0; i < Limits.Length; i++) if (ms < Limits[i]) return i + 1; return 5; }

    void Start()
    {
        if (_disk.SelectedIndex < 0) return;
        if (ReaderOverride == null && !App.IsAdmin)
        {
            if (MessageBox.Show(this, "Direktno čitanje diska zahtijeva administratorska prava.\n\nPokrenuti program ponovo kao administrator?", Text, MessageBoxButtons.YesNo) == DialogResult.Yes) App.RestartAsAdmin();
            return;
        }
        var d = _disks[_disk.SelectedIndex];
        bool full = _mode.SelectedIndex == 1;
        LastSummary = "";
        _cancel = false; _running = true;
        _start.Enabled = false; _stop.Enabled = true; _disk.Enabled = _mode.Enabled = false;
        Array.Clear(_cnt, 0, _cnt.Length);
        _verdict.Text = ""; _stage.ForeColor = Theme.Muted;
        var t = new Thread(() => Scan(d, full)) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
        t.Start();
    }

    void Ui_(Action a) { if (IsDisposed) return; try { BeginInvoke(a); } catch { } }

    void Scan(DiskData d, bool full)
    {
        Microsoft.Win32.SafeHandles.SafeFileHandle h = null;
        IntPtr buf = IntPtr.Zero;
        string error = null;
        long size = d.Size, readBytes = 0, blocksDone = 0;
        var sw = Stopwatch.StartNew();
        try
        {
            Func<long, int, double> read = ReaderOverride;
            if (read == null)
            {
                h = Native.CreateFile(@"\\.\PhysicalDrive" + d.Index, Native.GENERIC_READ, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero,
                    Native.OPEN_EXISTING, Native.FILE_FLAG_NO_BUFFERING, IntPtr.Zero);
                if (h.IsInvalid) throw new Exception("Ne mogu otvoriti disk (greška " + Marshal.GetLastWin32Error() + ")");
                var outb = new byte[8];
                if (Native.DeviceIoControl(h, 0x0007405C, null, 0, outb, 8, out int got, IntPtr.Zero) && got == 8) size = BitConverter.ToInt64(outb, 0);
                buf = Native.VirtualAlloc(IntPtr.Zero, (UIntPtr)Block, Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_READWRITE);
                if (buf == IntPtr.Zero) throw new OutOfMemoryException();
                var hh = h; var bb = buf; var tm = new Stopwatch();
                read = (off, len) =>
                {
                    tm.Restart();
                    bool ok = Native.SetFilePointerEx(hh, off, out _, 0) && Native.ReadFile(hh, bb, len, out int r, IntPtr.Zero) && r == len;
                    return ok ? tm.Elapsed.TotalMilliseconds : -1;
                };
            }
            if (size < 4096) throw new IOException("Nije utvrđena veličina diska.");
            size -= size % 4096;
            long blocks = (size + Block - 1) / Block;
            int cells = (int)Math.Min(CellCount, blocks);
            var map = new byte[cells];
            Ui_(() => { _map.Cells = map; _map.Invalidate(); });
            long lastUi = 0;
            var rnd = new Random(1);
            long total = full ? blocks : cells;
            for (long i = 0; i < total && !_cancel; i++)
            {
                long b = full ? i : (long)(i * (double)blocks / cells + rnd.NextDouble() * Math.Max(0, blocks / (double)cells - 1));
                long off = b * Block;
                int len = (int)Math.Min(Block, size - off);
                if (len <= 0) continue;
                double ms = read(off, len);
                int cat = ms < 0 ? 6 : Cat(ms);
                if (cat >= 4)
                {
                    // ponovi jednom: kratko zauzeće diska (Windows) ne smije dati lažni alarm
                    double ms2 = read(off, len);
                    if (ms2 >= 0) cat = ms < 0 ? 5 : Math.Min(cat, Cat(ms2));   // pročitan tek iz drugog puta = slab blok
                }
                Interlocked.Increment(ref _cnt[cat - 1]);
                int cell = full ? (int)(b * cells / blocks) : (int)i;
                if (cell >= cells) cell = cells - 1;
                if (cat > map[cell]) map[cell] = (byte)cat;
                readBytes += len; blocksDone++;
                if (sw.ElapsedMilliseconds - lastUi > 150)
                {
                    lastUi = sw.ElapsedMilliseconds;
                    double pct = (double)(i + 1) / total, sec = sw.Elapsed.TotalSeconds;
                    double mbs = readBytes / 1048576.0 / sec;
                    string eta = pct > 0.01 ? Ui.FmtSpan(TimeSpan.FromSeconds(sec / pct - sec)) : "…";
                    Ui_(() => { UpdateCounts(); _prog.Value = pct; _speed.Text = $"{mbs:0} MB/s"; _stage.Text = $"{pct:P1} · preostalo ≈ {eta}"; _map.Invalidate(); });
                }
            }
        }
        catch (Exception ex) { error = ex.Message; Log.Write("Površina diska: " + ex); }
        finally
        {
            if (buf != IntPtr.Zero) Native.VirtualFree(buf, UIntPtr.Zero, Native.MEM_RELEASE);
            h?.Dispose();
        }
        double secs = sw.Elapsed.TotalSeconds;
        Ui_(() => Finish(d, full, error, secs, readBytes, blocksDone));
    }

    void UpdateCounts() { for (int i = 0; i < 6; i++) _counts[i].Text = _cnt[i].ToString("N0"); }

    void Finish(DiskData d, bool full, string error, double secs, long bytes, long blocks)
    {
        _running = false;
        _start.Enabled = true; _stop.Enabled = false; _disk.Enabled = _mode.Enabled = true;
        UpdateCounts(); _map.Invalidate();
        if (error != null) { _stage.Text = "Greška: " + error; _stage.ForeColor = Theme.Fail; return; }
        _prog.Value = _cancel ? _prog.Value : 1;
        double mbs = secs > 0 ? bytes / 1048576.0 / secs : 0;
        _speed.Text = $"{mbs:0} MB/s prosjek";
        _stage.Text = (_cancel ? "Prekinuto" : "Završeno") + $" · pročitano {Ui.FmtBytes(bytes)} za {Ui.FmtSpan(TimeSpan.FromSeconds(secs))}";
        long err = _cnt[5], slow = _cnt[4], mid = _cnt[3];
        Lvl lv; string txt;
        if (err > 0) { lv = Lvl.Bad; txt = $"✖ {err:N0} nečitljivih blokova. Sačuvajte podatke i provjerite disk i vezu."; }
        else if (slow > 0) { lv = Lvl.Bad; txt = $"⚠ {slow:N0} vrlo sporih blokova (≥ 0,5 s). Disk se muči da pročita neka mjesta – kod HDD-a početak oštećenja površine, kod SSD-a istrošene ćelije. Za prodaju – zamijeniti."; }
        else if (blocks > 0 && mid > Math.Max(3, blocks / 200)) { lv = Lvl.Warn; txt = $"⚠ {mid:N0} sporijih blokova (150–500 ms). Nije kvar, ali disk nije u top stanju – provjeriti SMART."; }
        else { lv = Lvl.Good; txt = "✔ U očitanom dijelu nema nečitljivih ni vrlo sporih blokova."; }
        if (!full && lv == Lvl.Good) txt += "\n\nBrzi test provjerava uzorke po cijelom disku. Za potpunu sigurnost (reklamacija) pokrenite Kompletan.";
        if (_cancel && lv == Lvl.Good) { lv = Lvl.Warn; txt = "Prekinuto • skeniranje nije završeno."; }
        else if (_cancel) txt = "Prekinuto • rezultat važi samo za skenirani dio.\n\n" + txt;
        _verdict.Text = txt; _verdict.ForeColor = Theme.Fore(lv);
        LastSummary = $"Disk {d.Index} {d.Model} • površina ({(full ? "kompletno" : "uzorci")}{(_cancel ? ", prekinuto" : "")}): {_cnt[0] + _cnt[1] + _cnt[2]:N0} ok, {mid} sporijih, {slow} sporih, {err} nečitljivih";
        App.Main?.Toast("Skeniranje površine: " + (lv == Lvl.Good ? "ispravno" : lv == Lvl.Warn ? "napomena" : "PROBLEM"), lv);
    }
}

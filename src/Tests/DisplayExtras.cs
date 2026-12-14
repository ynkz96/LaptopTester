namespace LaptopTester;

/// <summary>Zajednička osnova: prozor preko cijelog izabranog ekrana, Esc zatvara.</summary>
abstract class FullscreenBase : Form
{
    protected readonly Stopwatch Clock = Stopwatch.StartNew();
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    bool _dwm = true;

    protected FullscreenBase(Screen scr)
    {
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = scr.Bounds;
        BackColor = Color.Black; KeyPreview = true; ShowInTaskbar = false; TopMost = true; Cursor = Cursors.Default;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); else OnKey(e.KeyCode); };
    }

    protected virtual void OnKey(Keys k) { }

    volatile bool _pending, _closed;

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // takt frejmova na pozadinskoj niti: čeka osvježavanje ekrana (DwmFlush) pa traži novo crtanje.
        // Red poruka UI niti se ne zatrpava, pa tastatura i tajmeri ostatka programa rade normalno.
        new Thread(() =>
        {
            while (!_closed)
            {
                if (_dwm) { try { if (DwmFlush() != 0) _dwm = false; } catch { _dwm = false; } }
                if (!_dwm) Thread.Sleep(15);
                if (_pending || _closed) continue;
                _pending = true;
                try { BeginInvoke((Action)(() => { if (!IsDisposed) Invalidate(); })); } catch { _pending = false; }
            }
        }) { IsBackground = true, Name = "frames" }.Start();
    }

    protected override void OnFormClosed(FormClosedEventArgs e) { _closed = true; base.OnFormClosed(e); }

    /// <summary>Poziva se na kraju OnPaint – dozvoljava sljedeći frejm.</summary>
    protected void NextFrame() => _pending = false;
}

/// <summary>
/// Popravak "zaglavljenih" piksela: brzo smjenjivanje boja na malom kvadratu koji se pomjera mišem preko piksela
/// (ili preko cijelog ekrana). Pomaže kod zaglavljenih (obojenih) piksela; mrtvi (crni) se ne mogu popraviti.
/// </summary>
class PixelFixerForm : FullscreenBase
{
    static readonly Color[] Seq = { Color.Red, Color.Lime, Color.Blue, Color.White, Color.Black, Color.Cyan, Color.Magenta, Color.Yellow };
    Rectangle _box;
    bool _full, _drag; Point _dragOff;
    int _frame;

    public PixelFixerForm(Screen scr) : base(scr)
    {
        int s = Theme.S(180);
        _box = new Rectangle((Width - s) / 2, (Height - s) / 2, s, s);
        MouseDown += (o, e) => { if (_box.Contains(e.Location)) { _drag = true; _dragOff = new Point(e.X - _box.X, e.Y - _box.Y); } };
        MouseMove += (o, e) => { if (_drag) { _box.Location = new Point(e.X - _dragOff.X, e.Y - _dragOff.Y); } };
        MouseUp += (o, e) => _drag = false;
        MouseWheel += (o, e) => { int d = e.Delta > 0 ? Theme.S(20) : -Theme.S(20); int n = Math.Max(Theme.S(40), Math.Min(Height, _box.Width + d)); _box = new Rectangle(_box.X - (n - _box.Width) / 2, _box.Y - (n - _box.Height) / 2, n, n); };
    }

    protected override void OnKey(Keys k) { if (k == Keys.F) _full = !_full; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        _frame++;
        var c = Seq[_frame % Seq.Length];
        if (_full) g.Clear(c);
        else
        {
            g.Clear(Color.FromArgb(18, 18, 22));
            using (var b = new SolidBrush(c)) g.FillRectangle(b, _box);
            using (var p = new Pen(Color.FromArgb(90, 90, 100))) g.DrawRectangle(p, _box.X - 1, _box.Y - 1, _box.Width + 1, _box.Height + 1);
        }
        var t = Clock.Elapsed;
        string help = $"{(int)t.TotalMinutes:00}:{t.Seconds:00}  ·  Mišem prevucite kvadrat preko zaglavljenog piksela · točkić = veličina · F = cijeli ekran · Esc = kraj  ·  preporuka 10–30 min";
        var r = new Rectangle(0, Height - Theme.S(34), Width, Theme.S(34));
        using (var bg = new SolidBrush(Color.FromArgb(_full ? 200 : 255, 10, 10, 14))) g.FillRectangle(bg, r);
        TextRenderer.DrawText(g, help, Theme.Base, r, Color.FromArgb(220, 225, 235), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        NextFrame();
    }

    public static void Run(Screen scr, IWin32Window owner)
    {
        if (MessageBox.Show(owner,
            "Ovaj alat brzo smjenjuje jarke boje (treperenje).\n\nNE koristiti ako vi ili neko u blizini ima epilepsiju ili osjetljivost na treperenje svjetla.\n\n" +
            "Pomaže kod ZAGLAVLJENIH piksela (stalno svijetle crveno/zeleno/plavo/bijelo). MRTVI pikseli (stalno crni) se ne mogu popraviti.\n" +
            "Pustite 10–30 minuta; ako ne pomogne, može se ponoviti. Nastaviti?",
            "Popravak piksela", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        using var f = new PixelFixerForm(scr);
        f.ShowDialog(owner);
    }
}

/// <summary>Test odziva panela (ghosting / razmazivanje) – kockice se kreću različitim brzinama, mjeri se stvarni broj frejmova.</summary>
class MotionTestForm : FullscreenBase
{
    int _frames; double _fps; long _fpsT;
    float _speed = 960;   // px/s

    public MotionTestForm(Screen scr) : base(scr) { }

    protected override void OnKey(Keys k)
    {
        if (k == Keys.Up) _speed = Math.Min(3840, _speed * 1.5f);
        if (k == Keys.Down) _speed = Math.Max(240, _speed / 1.5f);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.None;
        double t = Clock.Elapsed.TotalSeconds;
        _frames++;
        if (Clock.ElapsedMilliseconds - _fpsT >= 1000) { _fps = _frames * 1000.0 / (Clock.ElapsedMilliseconds - _fpsT); _frames = 0; _fpsT = Clock.ElapsedMilliseconds; }

        var lanes = new (Color bg, Color fg, string name)[]
        {
            (Color.FromArgb(40, 40, 40), Color.White, "bijelo na tamnom"),
            (Color.FromArgb(128, 128, 128), Color.FromArgb(20, 20, 20), "tamno na sivom"),
            (Color.FromArgb(200, 200, 200), Color.FromArgb(37, 99, 235), "plavo na svijetlom"),
            (Color.Black, Color.FromArgb(128, 128, 128), "sivo na crnom (najteže za panel)"),
        };
        int lh = (Height - Theme.S(40)) / lanes.Length, sz = Math.Min(Theme.S(90), lh / 2);
        for (int i = 0; i < lanes.Length; i++)
        {
            var (bg, fg, name) = lanes[i];
            int y = i * lh;
            using (var b = new SolidBrush(bg)) g.FillRectangle(b, 0, y, Width, lh);
            double x = (t * _speed) % (Width + sz) - sz;
            using (var b = new SolidBrush(fg)) g.FillRectangle(b, (float)x, y + (lh - sz) / 2f, sz, sz);
            TextRenderer.DrawText(g, name, Theme.Small, new Point(Theme.S(12), y + Theme.S(8)), bg.GetBrightness() > 0.5f ? Color.Black : Color.White);
        }
        var r = new Rectangle(0, Height - Theme.S(40), Width, Theme.S(40));
        g.FillRectangle(Brushes.Black, r);
        string help = $"{_fps:0} FPS (≈ osvježavanje ekrana) · brzina {_speed:0} px/s (↑/↓) · Esc = kraj  ·  Kratak jednak trag iza kockice je normalan za LCD. Dug, razmazan trag ili 'duh' kockice = spor panel.";
        TextRenderer.DrawText(g, help, Theme.Base, r, Color.FromArgb(220, 225, 235), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        NextFrame();
    }
}

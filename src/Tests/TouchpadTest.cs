namespace LaptopTester;

class TouchCanvas : Control
{
    public event Action<string> Detected;
    Bitmap _bmp;
    Point _last = Point.Empty;
    bool _hasLast;
    const int GX = 16, GY = 9;
    readonly bool[,] _cells = new bool[GX, GY];
    public int CellsHit;
    public int CellsTotal => GX * GY;
    Color _pen = Theme.Accent;
    bool _leftDown;
    Point _downPt;

    public TouchCanvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.White;
        Cursor = Cursors.Cross;
    }

    public void Clear()
    {
        _bmp?.Dispose(); _bmp = null; _hasLast = false;
        Array.Clear(_cells, 0, _cells.Length); CellsHit = 0;
        Invalidate();
    }

    void EnsureBmp()
    {
        if (_bmp != null && _bmp.Width == Width && _bmp.Height == Height) return;
        var nb = new Bitmap(Math.Max(1, Width), Math.Max(1, Height));
        using (var g = Graphics.FromImage(nb)) { g.Clear(Color.Transparent); if (_bmp != null) g.DrawImage(_bmp, 0, 0); }
        _bmp?.Dispose(); _bmp = nb;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Focus(); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        EnsureBmp();
        int cx = Math.Min(GX - 1, Math.Max(0, e.X * GX / Math.Max(1, Width))), cy = Math.Min(GY - 1, Math.Max(0, e.Y * GY / Math.Max(1, Height)));
        if (!_cells[cx, cy]) { _cells[cx, cy] = true; CellsHit++; if (CellsHit == CellsTotal) Detected?.Invoke("coverage"); }
        if (_hasLast)
        {
            using var g = Graphics.FromImage(_bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var p = new Pen(_leftDown ? Theme.Fail : _pen, _leftDown ? Theme.S(4) : Theme.S(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(p, _last, e.Location);
        }
        _last = e.Location; _hasLast = true;
        if (_leftDown && Math.Abs(e.X - _downPt.X) + Math.Abs(e.Y - _downPt.Y) > Theme.S(40)) Detected?.Invoke("drag");
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hasLast = false; }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        long extra = Native.GetMessageExtraInfo().ToInt64();
        if ((extra & 0xFFFFFF00) == 0xFF515700) Detected?.Invoke((extra & 0x80) != 0 ? "touch" : "pen");
        if (e.Button == MouseButtons.Left) { _leftDown = true; _downPt = e.Location; Detected?.Invoke("left"); }
        else if (e.Button == MouseButtons.Right) Detected?.Invoke("right");
        else if (e.Button == MouseButtons.Middle) Detected?.Invoke("middle");
        else if (e.Button == MouseButtons.XButton1 || e.Button == MouseButtons.XButton2) Detected?.Invoke("xbutton");
    }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (e.Button == MouseButtons.Left) _leftDown = false; }
    protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); if (e.Button == MouseButtons.Left) Detected?.Invoke("double"); }

    protected override void WndProc(ref Message m)
    {
        const int WM_MOUSEWHEEL = 0x020A, WM_MOUSEHWHEEL = 0x020E;
        if (m.Msg == WM_MOUSEWHEEL || m.Msg == WM_MOUSEHWHEEL)
        {
            long wp = m.WParam.ToInt64();
            int delta = (short)((wp >> 16) & 0xFFFF);
            int keys = (int)(wp & 0xFFFF);
            if (m.Msg == WM_MOUSEHWHEEL) Detected?.Invoke(delta > 0 ? "hright" : "hleft");
            else if ((keys & 0x0008) != 0 || (ModifierKeys & Keys.Control) != 0) Detected?.Invoke(delta > 0 ? "zoomin" : "zoomout");
            else Detected?.Invoke(delta > 0 ? "up" : "down");
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        float cw = Width / (float)GX, ch = Height / (float)GY;
        using (var hit = new SolidBrush(Color.FromArgb(230, 247, 236)))
            for (int x = 0; x < GX; x++)
                for (int y = 0; y < GY; y++)
                    if (_cells[x, y]) g.FillRectangle(hit, x * cw, y * ch, cw, ch);
        using (var gp = new Pen(Color.FromArgb(236, 239, 244)))
        {
            for (int x = 1; x < GX; x++) g.DrawLine(gp, x * cw, 0, x * cw, Height);
            for (int y = 1; y < GY; y++) g.DrawLine(gp, 0, y * ch, Width, y * ch);
        }
        if (CellsHit == 0)
            TextRenderer.DrawText(g, "Pomjerajte prst po cijelom touchpadu — prođite kroz sva polja.\nKliknite lijevo, desno, dvostruko, prevucite, skrolajte s dva prsta, napravite pinch (zoom).",
                Theme.H3, ClientRectangle, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        if (_bmp != null) g.DrawImage(_bmp, 0, 0);
    }
}

class TouchpadTestForm : TestFormBase
{
    readonly TouchCanvas _canvas = new();
    readonly Dictionary<string, Chip> _chips = new();
    readonly Label _cov = Ui.Lbl("", Theme.Bold);
    readonly (string key, string label)[] _items =
    {
        ("left", "Lijevi klik"), ("right", "Desni klik"), ("double", "Dvoklik"), ("drag", "Prevlačenje"),
        ("up", "Scroll ↑"), ("down", "Scroll ↓"), ("hleft", "Scroll ←"), ("hright", "Scroll →"),
        ("zoomin", "Pinch / zoom"), ("middle", "Srednji klik"), ("touch", "Dodir ekrana"), ("coverage", "Cijela površina")
    };
    readonly string[] _required = { "left", "right", "double", "drag", "up", "down" };

    public TouchpadTestForm() : base("touchpad", "Test touchpada",
        "Obavezno: kretanje, lijevi i desni klik (i fizičke tipke ako postoje), dvoklik, prevlačenje i scroll s dva prsta. " +
        "Opcionalno: horizontalni scroll, pinch-zoom, srednja tipka (TrackPoint) i dodir ekrana (ako je touchscreen).", 1100, 720)
    {
        var chipsFlow = Ui.Flow(true);
        chipsFlow.Padding = new Padding(0, Theme.S(4), 0, 0);
        foreach (var (key, label) in _items)
        {
            var c = new Chip(label + (_required.Contains(key) ? " *" : ""), Lvl.Normal) { Width = Theme.S(128), Height = Theme.S(26), Margin = new Padding(Theme.S(3)) };
            _chips[key] = c;
            chipsFlow.Controls.Add(c);
        }
        var clear = new UiButton("Očisti platno", BtnKind.Secondary, () => { _canvas.Clear(); UpdateCov(); });
        clear.Margin = new Padding(Theme.S(10), 0, 0, 0);
        chipsFlow.Controls.Add(clear);
        _cov.Margin = new Padding(Theme.S(10), Theme.S(6), 0, 0);
        chipsFlow.Controls.Add(_cov);

        var card = new Card { Padding = new Padding(1) };
        Ui.AddFill(card, _canvas);
        Ui.AddFill(Body, card);
        Ui.AddTop(Body, chipsFlow, Theme.S(72));
        _canvas.Detected += OnDetected;
        _canvas.MouseMove += (s, e) => { if (_canvas.CellsHit % 4 == 0) UpdateCov(); };
        UpdateCov();
    }

    void UpdateCov() => _cov.Text = $"Pokrivenost: {_canvas.CellsHit}/{_canvas.CellsTotal}";

    void OnDetected(string key)
    {
        if (key == "zoomout") key = "zoomin";
        if (key == "pen") key = "touch";
        if (!_chips.TryGetValue(key, out var c)) return;
        if (c.Level != Lvl.Good) { c.Level = Lvl.Good; c.Text = "✔ " + c.Text.TrimEnd(' ', '*'); }
        UpdateCov();
        if (_required.All(k => _chips[k].Level == Lvl.Good)) HighlightPass(true);
    }

    protected override string Details()
    {
        var ok = _items.Where(i => _chips[i.key].Level == Lvl.Good).Select(i => i.label).ToList();
        var miss = _required.Where(k => _chips[k].Level != Lvl.Good).Select(k => _items.First(i => i.key == k).label).ToList();
        return "Detektovano: " + (ok.Count > 0 ? string.Join(", ", ok) : "ništa") + (miss.Count > 0 ? "; nije detektovano: " + string.Join(", ", miss) : "") +
               $"; pokrivenost {_canvas.CellsHit}/{_canvas.CellsTotal}";
    }
}

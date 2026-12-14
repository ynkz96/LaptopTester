namespace LaptopTester;

enum Lvl { Normal, Good, Warn, Bad, Muted }

static class Theme
{
    public static float Scale = 1f;
    public static int S(int v) => (int)Math.Round(v * Scale);
    public static int S(double v) => (int)Math.Round(v * Scale);

    public static readonly Color Sidebar = Color.FromArgb(22, 27, 38);
    public static readonly Color SidebarHover = Color.FromArgb(34, 41, 56);
    public static readonly Color SidebarSel = Color.FromArgb(44, 53, 72);
    public static readonly Color SidebarText = Color.FromArgb(200, 207, 220);
    public static readonly Color Accent = Color.FromArgb(37, 99, 235);
    public static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
    public static readonly Color AccentLight = Color.FromArgb(219, 234, 254);
    public static readonly Color Bg = Color.FromArgb(242, 244, 248);
    public static readonly Color Card = Color.White;
    public static readonly Color Border = Color.FromArgb(222, 227, 235);
    public static readonly Color Text = Color.FromArgb(28, 33, 43);
    public static readonly Color Muted = Color.FromArgb(105, 114, 130);
    public static readonly Color Ok = Color.FromArgb(22, 150, 72);
    public static readonly Color OkBg = Color.FromArgb(220, 247, 230);
    public static readonly Color Fail = Color.FromArgb(214, 40, 40);
    public static readonly Color FailBg = Color.FromArgb(254, 226, 226);
    public static readonly Color Warn = Color.FromArgb(196, 110, 0);
    public static readonly Color WarnBg = Color.FromArgb(254, 243, 199);
    public static readonly Color Neutral = Color.FromArgb(100, 110, 125);
    public static readonly Color NeutralBg = Color.FromArgb(235, 238, 243);
    public static readonly Color Hover = Color.FromArgb(241, 245, 251);

    public static Font Base, Bold, Small, SmallBold, H1, H2, H3, Mono, Big, Huge;
    public static string IconFontName = "Segoe MDL2 Assets";
    public static bool HasIconFont;

    public static void Init()
    {
        try { using var g = Graphics.FromHwnd(IntPtr.Zero); Scale = Math.Max(1f, g.DpiX / 96f); } catch { Scale = 1f; }
        string ui = "Segoe UI";
        Base = new Font(ui, 9.75f);
        Bold = new Font(ui, 9.75f, FontStyle.Bold);
        Small = new Font(ui, 8.5f);
        SmallBold = new Font(ui, 8.5f, FontStyle.Bold);
        H1 = new Font(ui, 17f, FontStyle.Bold);
        H2 = new Font(ui, 12f, FontStyle.Bold);
        H3 = new Font(ui, 10.5f, FontStyle.Bold);
        Big = new Font(ui, 14f, FontStyle.Bold);
        Huge = new Font(ui, 26f, FontStyle.Bold);
        Mono = new Font("Consolas", 9.5f);
        try
        {
            using var f = new Font(IconFontName, 10f);
            HasIconFont = string.Equals(f.Name, IconFontName, StringComparison.OrdinalIgnoreCase);
        }
        catch { HasIconFont = false; }
    }

    public static Font Icon(float size) => HasIconFont ? new Font(IconFontName, size) : new Font("Segoe UI", size * 0.8f, FontStyle.Bold);

    public static Color Fore(Lvl l) => l switch
    {
        Lvl.Good => Ok, Lvl.Warn => Warn, Lvl.Bad => Fail, Lvl.Muted => Muted, _ => Text
    };
    public static Color Back(Lvl l) => l switch
    {
        Lvl.Good => OkBg, Lvl.Warn => WarnBg, Lvl.Bad => FailBg, _ => NeutralBg
    };

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d <= 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

/// <summary>Segoe MDL2 Assets glifovi (Windows 10/11).</summary>
static class G
{
    public const string Info = "", Laptop = "", Test = "", Keyboard = "", Monitor = "",
        Volume = "", Mic = "", Mouse = "", Camera = "", Usb = "", Battery = "",
        Disk = "", Speed = "", Wifi = "", Ethernet = "", Bluetooth = "", Tools = "",
        Doc = "", Save = "", Refresh = "", Copy = "", Folder = "", Settings = "",
        Shield = "", Check = "", Cancel = "", Warning = "", Play = "", Stop = "",
        Brightness = "", Memory = "", Globe = "", Power = "", Checklist = "";
}

static class Ui
{
    public static Label Lbl(string text, Font font = null, Color? color = null, bool autoSize = true)
    {
        return new Label
        {
            Text = text, Font = font ?? Theme.Base, ForeColor = color ?? Theme.Text, AutoSize = autoSize,
            BackColor = Color.Transparent, UseMnemonic = false
        };
    }

    public static Panel Gap(int h) => new Panel { Height = Theme.S(h), Width = Theme.S(h), BackColor = Color.Transparent };

    public static T AddTop<T>(Control parent, T c, int height = -1) where T : Control
    {
        c.Dock = DockStyle.Top;
        if (height >= 0) c.Height = height;
        parent.Controls.Add(c);
        c.BringToFront();
        RefrontFill(parent);
        return c;
    }
    public static T AddBottom<T>(Control parent, T c, int height = -1) where T : Control
    {
        c.Dock = DockStyle.Bottom;
        if (height >= 0) c.Height = height;
        parent.Controls.Add(c);
        c.BringToFront();
        RefrontFill(parent);
        return c;
    }
    public static T AddLeft<T>(Control parent, T c, int width = -1) where T : Control
    {
        c.Dock = DockStyle.Left;
        if (width >= 0) c.Width = width;
        parent.Controls.Add(c);
        c.BringToFront();
        RefrontFill(parent);
        return c;
    }
    public static T AddRight<T>(Control parent, T c, int width = -1) where T : Control
    {
        c.Dock = DockStyle.Right;
        if (width >= 0) c.Width = width;
        parent.Controls.Add(c);
        c.BringToFront();
        RefrontFill(parent);
        return c;
    }
    public static T AddFill<T>(Control parent, T c) where T : Control
    {
        c.Dock = DockStyle.Fill;
        parent.Controls.Add(c);
        c.BringToFront();
        return c;
    }
    static void RefrontFill(Control parent)
    {
        foreach (var x in parent.Controls.Cast<Control>().Where(x => x.Dock == DockStyle.Fill).ToList()) x.BringToFront();
    }

    public static FlowLayoutPanel Flow(bool wrap = false, FlowDirection dir = FlowDirection.LeftToRight)
        => new FlowLayoutPanel { FlowDirection = dir, WrapContents = wrap, BackColor = Color.Transparent, Margin = Padding.Empty, Padding = Padding.Empty };

    public static TextBox Text(string cue = null, bool multi = false)
    {
        var tb = new TextBox { Font = Theme.Base, BorderStyle = BorderStyle.FixedSingle, Multiline = multi };
        if (multi) { tb.ScrollBars = ScrollBars.Vertical; tb.AcceptsReturn = true; }
        if (cue != null) Native.SetCue(tb, cue);
        return tb;
    }

    public static string FmtBytes(double b, int dec = 1)
    {
        string[] u = { "B", "KB", "MB", "GB", "TB", "PB" };
        int i = 0;
        while (b >= 1024 && i < u.Length - 1) { b /= 1024; i++; }
        return b.ToString("0." + new string('#', dec)) + " " + u[i];
    }

    /// <summary>Prodajna veličina diska (decimalni GB, zaokruženo na standardne kapacitete).</summary>
    public static string FmtDisk(long bytes)
    {
        if (bytes <= 0) return "?";
        double gb = bytes / 1e9;
        int[] std = { 16, 32, 64, 120, 128, 240, 250, 256, 320, 480, 500, 512, 640, 750, 960, 1000, 1024, 2000, 2048, 3000, 4000, 8000 };
        // najbliži standardni kapacitet (npr. 256,06 GB -> 256 GB, a ne 240 GB)
        int best = std.OrderBy(s => Math.Abs(gb - s) / s).First();
        if (Math.Abs(gb - best) / best < 0.07) return best >= 1000 ? (best / 1000.0).ToString("0.#") + " TB" : best + " GB";
        return gb >= 1000 ? (gb / 1000).ToString("0.0") + " TB" : Math.Round(gb) + " GB";
    }

    /// <summary>Uklanja (R), (TM), "CPU" i višak razmaka iz naziva hardvera.</summary>
    public static string CleanName(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\((R|TM|C)\)|®|™", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\bCPU\b\s*(?=@|$)", "");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim();
        return s;
    }
}

enum BtnKind { Primary, Secondary, Success, Danger, Ghost, Dark }

class UiButton : Button
{
    public UiButton(string text, BtnKind kind = BtnKind.Secondary, Action onClick = null)
    {
        Text = text;
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        Font = Theme.Base;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowOnly;
        MinimumSize = new Size(Theme.S(76), Theme.S(34));
        Padding = new Padding(Theme.S(8), 0, Theme.S(8), 0);
        Margin = new Padding(Theme.S(3));
        UseVisualStyleBackColor = false;
        UseMnemonic = false;
        TabStop = true;
        Kind = kind;
        if (onClick != null) Click += (s, e) => onClick();
    }

    BtnKind _kind;
    public BtnKind Kind
    {
        get => _kind;
        set
        {
            _kind = value;
            FlatAppearance.BorderSize = 1;
            switch (value)
            {
                case BtnKind.Primary: Set(Theme.Accent, Color.White, Theme.Accent, Theme.AccentHover); break;
                case BtnKind.Success: Set(Theme.Ok, Color.White, Theme.Ok, Color.FromArgb(18, 125, 60)); break;
                case BtnKind.Danger: Set(Theme.Fail, Color.White, Theme.Fail, Color.FromArgb(180, 30, 30)); break;
                case BtnKind.Dark: Set(Theme.SidebarSel, Color.White, Theme.SidebarSel, Theme.SidebarHover); break;
                case BtnKind.Ghost: Set(Theme.Bg, Theme.Accent, Theme.Bg, Theme.AccentLight); break;
                default: Set(Color.White, Theme.Text, Theme.Border, Theme.Hover); break;
            }
        }
    }

    void Set(Color back, Color fore, Color border, Color hover)
    {
        BackColor = back; ForeColor = fore;
        FlatAppearance.BorderColor = border;
        FlatAppearance.MouseOverBackColor = hover;
        FlatAppearance.MouseDownBackColor = hover;
    }
}

/// <summary>Bijela kartica s tankim okvirom i opcionalnim naslovom.</summary>
class Card : Panel
{
    public Label TitleLabel;
    public Card(string title = null, string subtitle = null)
    {
        BackColor = Theme.Card;
        Padding = new Padding(Theme.S(14), Theme.S(10), Theme.S(14), Theme.S(12));
        DoubleBuffered = true;
        if (title != null)
        {
            var head = new Panel { Height = Theme.S(subtitle == null ? 30 : 46), BackColor = Color.Transparent };
            TitleLabel = Ui.Lbl(title, Theme.H3);
            TitleLabel.Location = new Point(0, Theme.S(2));
            head.Controls.Add(TitleLabel);
            if (subtitle != null)
            {
                var sub = Ui.Lbl(subtitle, Theme.Small, Theme.Muted);
                sub.Location = new Point(0, Theme.S(24));
                head.Controls.Add(sub);
            }
            Ui.AddTop(this, head);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var p = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
}

/// <summary>Obojena "pilula" za status.</summary>
class Chip : Control
{
    Lvl _lvl = Lvl.Normal;
    public Lvl Level { get => _lvl; set { _lvl = value; Invalidate(); } }
    public Chip(string text = "", Lvl lvl = Lvl.Normal)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Font = Theme.SmallBold;
        Text = text; _lvl = lvl;
        Size = new Size(Theme.S(120), Theme.S(24));
    }
    public void Set(string text, Lvl lvl) { Text = text; Level = lvl; }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var sz = TextRenderer.MeasureText(Text, Font);
        int w = Math.Min(Width - 1, sz.Width + Theme.S(16));
        var r = new RectangleF(0.5f, 0.5f, w, Height - 1);
        using (var path = Theme.Round(r, Height / 2f))
        using (var b = new SolidBrush(Theme.Back(_lvl)))
            g.FillPath(b, path);
        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), Theme.Fore(_lvl == Lvl.Normal ? Lvl.Muted : _lvl),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Stavka bočnog menija.</summary>
class NavItem : Control
{
    public string Glyph;
    bool _sel, _hover;
    public bool Selected { get => _sel; set { _sel = value; Invalidate(); } }
    public string Badge = "";
    public Lvl BadgeLevel = Lvl.Normal;
    readonly Font _icon;
    public NavItem(string text, string glyph)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Text = text; Glyph = glyph;
        Height = Theme.S(42);
        Font = Theme.Base;
        Cursor = Cursors.Hand;
        _icon = Theme.Icon(12f);
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_sel ? Theme.SidebarSel : _hover ? Theme.SidebarHover : Theme.Sidebar);
        if (_sel) using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, 0, Theme.S(8), Theme.S(4), Height - Theme.S(16));
        var fc = _sel ? Color.White : Theme.SidebarText;
        int x = Theme.S(18);
        if (Theme.HasIconFont)
        {
            TextRenderer.DrawText(g, Glyph, _icon, new Rectangle(x, 0, Theme.S(24), Height), fc, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            x += Theme.S(34);
        }
        TextRenderer.DrawText(g, Text, _sel ? Theme.Bold : Theme.Base, new Rectangle(x, 0, Width - x - Theme.S(40), Height), fc, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        if (!string.IsNullOrEmpty(Badge))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var sz = TextRenderer.MeasureText(Badge, Theme.SmallBold);
            int bw = Math.Max(Theme.S(22), sz.Width + Theme.S(8)), bh = Theme.S(20);
            var r = new Rectangle(Width - bw - Theme.S(12), (Height - bh) / 2, bw, bh);
            var col = BadgeLevel == Lvl.Bad ? Theme.Fail : BadgeLevel == Lvl.Warn ? Theme.Warn : BadgeLevel == Lvl.Good ? Theme.Ok : Theme.Neutral;
            using (var p = Theme.Round(r, bh / 2f)) using (var b = new SolidBrush(col)) g.FillPath(b, p);
            TextRenderer.DrawText(g, Badge, Theme.SmallBold, r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

/// <summary>ListView sa grupama: ključ / vrijednost.</summary>
class KvList : ListView
{
    public KvList()
    {
        View = View.Details;
        FullRowSelect = true;
        HeaderStyle = ColumnHeaderStyle.Nonclickable;
        BorderStyle = BorderStyle.None;
        Font = Theme.Base;
        ShowItemToolTips = true;
        HideSelection = false;
        Columns.Add("Stavka", Theme.S(200));
        Columns.Add("Vrijednost", Theme.S(400));
        DoubleBuffered = true;
        var cm = new ContextMenuStrip();
        cm.Items.Add("Kopiraj vrijednost", null, (s, e) => { if (SelectedItems.Count > 0) App.Copy(SelectedItems[0].SubItems[1].Text); });
        cm.Items.Add("Kopiraj red", null, (s, e) => { if (SelectedItems.Count > 0) App.Copy(SelectedItems[0].Text + ": " + SelectedItems[0].SubItems[1].Text); });
        cm.Items.Add("Kopiraj sve", null, (s, e) => App.Copy(AllText()));
        ContextMenuStrip = cm;
        DoubleClick += (s, e) => { if (SelectedItems.Count > 0) App.Copy(SelectedItems[0].SubItems[1].Text); };
    }

    public string AllText()
    {
        var sb = new StringBuilder();
        foreach (ListViewGroup g in Groups)
        {
            sb.AppendLine("[" + g.Header + "]");
            foreach (ListViewItem it in g.Items) sb.AppendLine("  " + it.Text + ": " + it.SubItems[1].Text);
        }
        return sb.ToString();
    }

    public void SetSections(IEnumerable<InfoSection> sections)
    {
        BeginUpdate();
        Items.Clear(); Groups.Clear();
        foreach (var s in sections)
        {
            var g = new ListViewGroup(s.Title, HorizontalAlignment.Left);
            Groups.Add(g);
            foreach (var it in s.Items)
            {
                var li = new ListViewItem(it.K, g) { UseItemStyleForSubItems = true, ToolTipText = it.V };
                li.SubItems.Add(it.V);
                if (it.L != Lvl.Normal) li.ForeColor = Theme.Fore(it.L);
                Items.Add(li);
            }
        }
        EndUpdate();
        FitColumns();
    }

    protected override void OnClientSizeChanged(EventArgs e) { base.OnClientSizeChanged(e); FitColumns(); }
    void FitColumns()
    {
        if (Columns.Count < 2) return;
        int w = ClientSize.Width - Columns[0].Width - 4;
        if (w > 50) Columns[1].Width = w;
    }
}

/// <summary>Vodoravna traka 0..100% (zdravlje baterije, nivo mikrofona...).</summary>
class Meter : Control
{
    double _v, _peak;
    public double Value { get => _v; set { _v = Math.Max(0, Math.Min(1, value)); Invalidate(); } }
    public double Peak { get => _peak; set { _peak = Math.Max(0, Math.Min(1, value)); Invalidate(); } }
    public bool Gradient = false;
    public Color BarColor = Theme.Accent;
    public string Caption = "";
    public Meter()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = Theme.S(22);
        Font = Theme.SmallBold;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        using (var p = Theme.Round(r, Theme.S(5))) using (var b = new SolidBrush(Theme.NeutralBg)) g.FillPath(b, p);
        float w = (float)(r.Width * _v);
        if (w > 1)
        {
            var rr = new RectangleF(r.X, r.Y, w, r.Height);
            using var p = Theme.Round(rr, Theme.S(5));
            if (Gradient && r.Width > 2)
            {
                using var lb = new LinearGradientBrush(r, Theme.Ok, Theme.Fail, 0f);
                var cb = new ColorBlend { Colors = new[] { Theme.Ok, Theme.Ok, Color.FromArgb(230, 180, 0), Theme.Fail }, Positions = new[] { 0f, 0.6f, 0.85f, 1f } };
                lb.InterpolationColors = cb;
                g.FillPath(lb, p);
            }
            else using (var b = new SolidBrush(BarColor)) g.FillPath(b, p);
        }
        if (_peak > 0)
        {
            float x = (float)(r.Width * _peak);
            using var pen = new Pen(Theme.Text, Theme.S(2));
            g.DrawLine(pen, x, 2, x, Height - 3);
        }
        if (!string.IsNullOrEmpty(Caption))
            TextRenderer.DrawText(g, Caption, Font, Rectangle.Round(r), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

/// <summary>Jednostavan linijski grafikon (vrijednosti 0..Max).</summary>
class MiniChart : Control
{
    public class Series { public string Name; public Color Color; public List<float> Data = new(); }
    public List<Series> SeriesList = new();
    public float Max = 100;
    public int Capacity = 300;
    public string Unit = "";
    public MiniChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        Font = Theme.Small;
    }
    public Series Add(string name, Color c) { var s = new Series { Name = name, Color = c }; SeriesList.Add(s); return s; }
    public void Push(Series s, float v) { s.Data.Add(v); if (s.Data.Count > Capacity) s.Data.RemoveAt(0); Invalidate(); }
    public void ClearData() { foreach (var s in SeriesList) s.Data.Clear(); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int left = Theme.S(34), top = Theme.S(22), right = Theme.S(8), bottom = Theme.S(8);
        var area = new Rectangle(left, top, Width - left - right, Height - top - bottom);
        if (area.Width < 10 || area.Height < 10) return;
        using (var gp = new Pen(Theme.Border))
        {
            for (int i = 0; i <= 4; i++)
            {
                int y = area.Bottom - area.Height * i / 4;
                g.DrawLine(gp, area.Left, y, area.Right, y);
                TextRenderer.DrawText(g, (Max * i / 4).ToString("0"), Font, new Rectangle(0, y - Theme.S(8), left - Theme.S(4), Theme.S(16)), Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
        }
        int lx = left;
        foreach (var s in SeriesList)
        {
            using (var b = new SolidBrush(s.Color)) g.FillRectangle(b, lx, Theme.S(6), Theme.S(12), Theme.S(4));
            string label = s.Name + (s.Data.Count > 0 ? ": " + s.Data[s.Data.Count - 1].ToString("0") : "");
            TextRenderer.DrawText(g, label, Font, new Point(lx + Theme.S(16), 0), Theme.Text);
            lx += Theme.S(24) + TextRenderer.MeasureText(label, Font).Width + Theme.S(10);
            if (s.Data.Count < 2) continue;
            var pts = new PointF[s.Data.Count];
            for (int i = 0; i < s.Data.Count; i++)
            {
                float x = area.Left + area.Width * (Capacity - s.Data.Count + i) / (float)(Capacity - 1);
                float y = area.Bottom - area.Height * Math.Max(0, Math.Min(Max, s.Data[i])) / Max;
                pts[i] = new PointF(x, y);
            }
            using var pen = new Pen(s.Color, Theme.S(2));
            g.DrawLines(pen, pts);
        }
    }
}

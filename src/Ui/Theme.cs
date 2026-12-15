namespace LaptopTester;

enum Lvl { Normal, Good, Warn, Bad, Muted }

static class Theme
{
    /// <summary>Piksela po "dizajn" pikselu: Windows skaliranje (DPI/96) × veličina prikaza iz Postavki.</summary>
    public static float Scale = 1f;
    /// <summary>Množilac veličine fontova. Windows sam povećava fontove prema DPI-ju, pa je ovo samo
    /// veličina prikaza iz Postavki (i simulacija skaliranja u testovima – vidi Init).</summary>
    public static float FontScale = 1f;
    public static int S(int v) => (int)Math.Round(v * Scale);
    public static int S(double v) => (int)Math.Round(v * Scale);

    /// <summary>Font u tačkama; SVI fontovi u programu se prave ovdje da bi pratili skaliranje.</summary>
    public static Font F(string family, float pt, FontStyle style = FontStyle.Regular) => new(family, Math.Max(1f, pt * FontScale), style);
    public static Font F(FontFamily family, float pt, FontStyle style = FontStyle.Regular) => new(family, Math.Max(1f, pt * FontScale), style);
    /// <summary>Visina jednog reda teksta u pikselima (za raspored koji ovisi o fontu, a ne o pretpostavci).</summary>
    public static int LineHeight(Font f) => TextRenderer.MeasureText("Ag", f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height;

    public static readonly Color Sidebar = Color.FromArgb(15, 23, 42);
    public static readonly Color SidebarTop = Color.FromArgb(30, 27, 75);
    public static readonly Color SidebarHover = Color.FromArgb(30, 41, 59);
    public static readonly Color SidebarSel = Color.FromArgb(37, 52, 88);
    public static readonly Color SidebarText = Color.FromArgb(203, 213, 225);
    public static readonly Color SidebarMuted = Color.FromArgb(100, 116, 139);
    public static readonly Color Accent = Color.FromArgb(37, 99, 235);
    public static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
    public static readonly Color AccentLight = Color.FromArgb(224, 234, 255);
    public static readonly Color Indigo = Color.FromArgb(79, 70, 229);
    public static readonly Color Violet = Color.FromArgb(124, 58, 237);
    public static readonly Color Teal = Color.FromArgb(13, 148, 136);
    public static readonly Color Cyan = Color.FromArgb(8, 145, 178);
    public static readonly Color Pink = Color.FromArgb(219, 39, 119);
    public static readonly Color Orange = Color.FromArgb(234, 88, 12);
    public static readonly Color Bg = Color.FromArgb(241, 244, 249);
    public static readonly Color Card = Color.White;
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static readonly Color Text = Color.FromArgb(15, 23, 42);
    public static readonly Color Muted = Color.FromArgb(100, 116, 139);
    public static readonly Color Ok = Color.FromArgb(22, 163, 74);
    public static readonly Color OkBg = Color.FromArgb(220, 252, 231);
    public static readonly Color Fail = Color.FromArgb(220, 38, 38);
    public static readonly Color FailBg = Color.FromArgb(254, 226, 226);
    public static readonly Color Warn = Color.FromArgb(217, 119, 6);
    public static readonly Color WarnBg = Color.FromArgb(254, 243, 199);
    public static readonly Color Neutral = Color.FromArgb(100, 116, 139);
    public static readonly Color NeutralBg = Color.FromArgb(236, 240, 245);
    public static readonly Color Hover = Color.FromArgb(244, 247, 253);

    /// <summary>Miješa dvije boje (t = 0..1).</summary>
    public static Color Mix(Color a, Color b, double t)
        => Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    /// <summary>Stvarna boja pozadine ispod kontrole (preskače prozirne roditelje).</summary>
    public static Color EffectiveBack(Control c)
    {
        for (var x = c?.Parent; x != null; x = x.Parent)
            if (x.BackColor.A == 255) return x.BackColor;
        return Bg;
    }

    public static Font Base, Bold, Small, SmallBold, H1, H2, H3, Mono, Big, Huge;
    public static string IconFontName = "Segoe MDL2 Assets";
    public static bool HasIconFont;

    /// <summary>Najmanji radni prostor (logički pikseli) za koji je raspored napravljen.</summary>
    public const float DesignW = 1180f, DesignH = 660f;
    /// <summary>Faktor automatskog smanjenja za male ekrane (1 = bez smanjenja).</summary>
    public static float AutoFit = 1f;

    public static void Init()
    {
        float dpi = 1f;
        try { using var g = Graphics.FromHwnd(IntPtr.Zero); dpi = Math.Max(1f, g.DpiX / 96f); } catch { }
        float zoom = Math.Max(0.8f, Math.Min(1.5f, Settings.UiZoom / 100f));
        // LT_SIM_DPI=120/144/192: simulira Windows skaliranje 125/150/200 % tamo gdje se DPI ne može promijeniti
        // (Mono pod Linuxom uvijek javlja 96 DPI) – povećavaju se i razmaci i fontovi, kao na Windowsu.
        float sim = 1f;
        if (float.TryParse(Environment.GetEnvironmentVariable("LT_SIM_DPI"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sd) && sd >= 72 && sd <= 480)
            sim = sd / 96f;
        Scale = dpi * zoom * sim;
        FontScale = zoom * sim;
        // Automatsko uklapanje: ako je ekran u "logičkim" pikselima (rezolucija ÷ zoom) manji od onoga za šta je
        // raspored napravljen (npr. 1366×768 na 125 %, 1920×1080 na 175 %), sve se proporcionalno smanji
        // (najviše do 80 %) da stane bez odsijecanja. Ne radi kad je veličina prikaza ručno podešena.
        AutoFit = 1f;
        if (Settings.UiZoom == 100)
        {
            try
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                float fit = Math.Min(wa.Width / Scale / DesignW, wa.Height / Scale / DesignH);
                if (fit < 0.99f) { AutoFit = Math.Max(0.8f, fit); Scale *= AutoFit; FontScale *= AutoFit; }
            }
            catch { }
        }
        string ui = "Segoe UI";
        Base = F(ui, 9.75f);
        Bold = F(ui, 9.75f, FontStyle.Bold);
        Small = F(ui, 8.5f);
        SmallBold = F(ui, 8.5f, FontStyle.Bold);
        H1 = F(ui, 17f, FontStyle.Bold);
        H2 = F(ui, 12f, FontStyle.Bold);
        H3 = F(ui, 10.5f, FontStyle.Bold);
        Big = F(ui, 14f, FontStyle.Bold);
        Huge = F(ui, 26f, FontStyle.Bold);
        Mono = F("Consolas", 9.5f);
        try
        {
            using var f = new Font(IconFontName, 10f);
            HasIconFont = string.Equals(f.Name, IconFontName, StringComparison.OrdinalIgnoreCase);
        }
        catch { HasIconFont = false; }
    }

    /// <summary>Font s ikonama; veličina u tačkama kao kod F(). raw = veličina je već skalirana (npr. Font.Size postojeće kontrole).</summary>
    public static Font Icon(float size, bool raw = false)
    {
        float k = raw ? 1f : FontScale;
        return HasIconFont ? new Font(IconFontName, Math.Max(1f, size * k)) : new Font("Segoe UI", Math.Max(1f, size * 0.8f * k), FontStyle.Bold);
    }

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
    public const string Download = "\uE896", Lock = "\uE72E", Health = "\uE95E", Devices = "\uE772", Diagnostic = "\uE9D9",
        Package = "\uE7B8", Print = "\uE749", Video = "\uE714", Key = "\uE8D7", Apps = "\uE71D", Bug = "\uEBE8",
        Clock = "\uE823", Tag = "\uE8EC", Delete = "\uE74D", Link = "\uE71B", Home = "\uE80F", Update = "\uE895",
        Star = "\uE734", Wrench = "\uE90F", Phone = "\uE717", Edit = "\uE70F", Chart = "\uE9D2", Gpu = "\uE7F4", Flash = "\uE945";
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

    /// <summary>Širina za sadržaj panela sa scrollom, bez okomite trake. Windows traku oduzima od ClientSize,
    /// Mono ne – bez ovoga bi desna ivica sadržaja otišla ispod trake (i pojavio bi se vodoravni scroll).</summary>
    public static int ContentWidth(ScrollableControl c)
    {
        int w = c.ClientSize.Width, sb = SystemInformation.VerticalScrollBarWidth;
        if (c.VerticalScroll.Visible && c.Width - w < sb) w -= sb;
        return Math.Max(0, w);
    }

    /// <summary>Prozor ne smije biti veći od radnog prostora ekrana (npr. 1180×790 na 150 % = 1770×1185 px,
    /// a Full HD ima ~1030 px visine) – inače mu vrh/dno ode van ekrana. Pozvati nakon postavljanja Size.</summary>
    public static void FitToScreen(Form f)
    {
        try
        {
            var wa = (App.Main != null && !App.Main.IsDisposed ? Screen.FromControl(App.Main) : Screen.PrimaryScreen).WorkingArea;
            int w = Math.Min(f.Width, wa.Width - Theme.S(16)), h = Math.Min(f.Height, wa.Height - Theme.S(16));
            if (f.MinimumSize.Width > w || f.MinimumSize.Height > h)
                f.MinimumSize = new Size(Math.Min(f.MinimumSize.Width, w), Math.Min(f.MinimumSize.Height, h));
            if (f.Width != w || f.Height != h) f.Size = new Size(w, h);
        }
        catch { }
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
        => new FlowLayoutPanel { AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = dir, WrapContents = wrap, BackColor = Color.Transparent, Margin = Padding.Empty, Padding = Padding.Empty };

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
    public static string FmtSpan(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes} min" : t.TotalMinutes >= 1 ? $"{(int)t.TotalMinutes} min {t.Seconds} s" : $"{Math.Max(0, t.Seconds)} s";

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

enum BtnKind { Primary, Secondary, Success, Danger, Ghost, Dark, Light }

class UiButton : Button
{
    bool _hover, _down;
    Color _hoverBack, _border;
    public int Radius = -1;
    public string Glyph = "";

    public UiButton(string text, BtnKind kind = BtnKind.Secondary, Action onClick = null)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Text = text;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = Theme.Base;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowOnly;
        MinimumSize = new Size(Theme.S(76), Theme.S(34));
        Padding = new Padding(Theme.S(10), 0, Theme.S(10), 0);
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
            switch (value)
            {
                case BtnKind.Primary: Set(Theme.Accent, Color.White, Theme.Accent, Theme.AccentHover); break;
                case BtnKind.Success: Set(Theme.Ok, Color.White, Theme.Ok, Color.FromArgb(21, 128, 61)); break;
                case BtnKind.Danger: Set(Theme.Fail, Color.White, Theme.Fail, Color.FromArgb(185, 28, 28)); break;
                case BtnKind.Dark: Set(Theme.SidebarSel, Color.White, Theme.SidebarSel, Color.FromArgb(51, 65, 105)); break;
                case BtnKind.Ghost: Set(Theme.AccentLight, Theme.Accent, Theme.AccentLight, Color.FromArgb(205, 220, 255)); break;
                case BtnKind.Light: Set(Color.FromArgb(60, 255, 255, 255), Color.White, Color.FromArgb(90, 255, 255, 255), Color.FromArgb(95, 255, 255, 255)); break;
                default: Set(Color.White, Theme.Text, Theme.Border, Theme.Hover); break;
            }
            Invalidate();
        }
    }

    void Set(Color back, Color fore, Color border, Color hover)
    {
        BackColor = back.A == 255 ? back : Color.White; // Button ne podržava providnu pozadinu; boja se crta ručno
        _base = back;
        ForeColor = fore;
        _border = border;
        _hoverBack = hover;
        FlatAppearance.MouseOverBackColor = hover.A == 255 ? hover : Color.White;
        FlatAppearance.MouseDownBackColor = hover.A == 255 ? hover : Color.White;
    }
    Color _base;

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    public override Size GetPreferredSize(Size proposed)
    {
        var t = TextRenderer.MeasureText(Text ?? "", Font);
        int gw = Glyph.Length > 0 && Theme.HasIconFont ? Theme.S(24) : 0;
        return new Size(t.Width + Padding.Horizontal + Theme.S(8) + gw, Math.Max(t.Height + Theme.S(12), MinimumSize.Height));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var parentBack = Theme.EffectiveBack(this);
        // pozadina roditelja (gradijent, kartica...) da uglovi i providna dugmad izgledaju ispravno
        if (Parent != null)
        {
            var st = g.Save();
            try
            {
                g.TranslateTransform(-Left, -Top);
                using var pe = new PaintEventArgs(g, new Rectangle(Left, Top, Width, Height));
                InvokePaintBackground(Parent, pe);
            }
            catch { g.Restore(st); st = g.Save(); g.Clear(parentBack); }
            g.Restore(st);
        }
        else g.Clear(parentBack);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var back = _base;
        if (_hover || Focused && _kind != BtnKind.Secondary) back = _hoverBack;
        if (_down) back = Theme.Mix(_hoverBack, Color.Black, 0.08);
        if (!Enabled) back = Theme.Mix(back.A == 255 ? back : parentBack, Color.White, 0.45);
        int rad = Radius >= 0 ? Radius : Theme.S(7);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Theme.Round(r, rad))
        {
            using (var b = new SolidBrush(back)) g.FillPath(b, path);
            if (_kind == BtnKind.Secondary || _kind == BtnKind.Light)
                using (var p = new Pen(_hover ? Theme.Mix(_border, Theme.Accent, _kind == BtnKind.Secondary ? 0.45 : 0) : _border)) g.DrawPath(p, path);
            if (Focused && ShowFocusCues)
                using (var p = new Pen(Color.FromArgb(120, Theme.Accent), 2f)) g.DrawPath(p, path);
        }
        var fore = Enabled ? ForeColor : Theme.Mix(ForeColor, back, 0.5);
        var rect = new Rectangle(Padding.Left, 0, Width - Padding.Horizontal, Height);
        if (Glyph.Length > 0 && Theme.HasIconFont)
        {
            using var icf = Theme.Icon(Font.Size * 1.05f, true);
            var tw = TextRenderer.MeasureText(Text, Font).Width;
            int total = Theme.S(22) + tw;
            int x0 = TextAlign == ContentAlignment.MiddleLeft ? Padding.Left : Math.Max(Padding.Left, (Width - total) / 2);
            TextRenderer.DrawText(g, Glyph, icf, new Rectangle(x0, 0, Theme.S(20), Height), fore, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            rect = new Rectangle(x0 + Theme.S(22), 0, Width - x0 - Theme.S(22) - Padding.Right + Theme.S(4), Height);
            TextRenderer.DrawText(g, Text, Font, rect, fore, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            return;
        }
        var align = TextAlign == ContentAlignment.MiddleLeft ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter;
        TextRenderer.DrawText(g, Text, Font, rect, fore, TextFormatFlags.VerticalCenter | align | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }
}

/// <summary>Bijela zaobljena kartica sa sjenkom i opcionalnim naslovom.</summary>
class Card : Panel
{
    public Label TitleLabel;
    public Color Fill = Theme.Card;
    public string HeadGlyph;
    public Color HeadColor = Theme.Accent;

    public Card(string title = null, string subtitle = null, string glyph = null)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Theme.Card;
        Padding = new Padding(Theme.S(16), Theme.S(12), Theme.S(16), Theme.S(14));
        DoubleBuffered = true;
        HeadGlyph = glyph;
        if (title != null)
        {
            var head = new Panel { Height = Theme.S(subtitle == null ? 32 : 48), BackColor = Color.Transparent };
            int x = 0;
            if (glyph != null && Theme.HasIconFont)
            {
                var ib = new IconBadge(glyph, HeadColor, 30) { Location = new Point(0, Theme.S(2)) };
                head.Controls.Add(ib);
                x = Theme.S(40);
            }
            TitleLabel = Ui.Lbl(title, Theme.H3);
            TitleLabel.Location = new Point(x, Theme.S(2));
            head.Controls.Add(TitleLabel);
            int titleBottom = Theme.S(2) + Theme.LineHeight(Theme.H3);
            head.Height = Math.Max(head.Height, titleBottom + Theme.S(10));
            if (subtitle != null)
            {
                var sub = Ui.Lbl(subtitle, Theme.Small, Theme.Muted);
                sub.Location = new Point(x, Math.Max(Theme.S(24), titleBottom + Theme.S(2)));
                head.Controls.Add(sub);
                head.Height = Math.Max(head.Height, sub.Top + Theme.LineHeight(Theme.Small) + Theme.S(9));
            }
            Ui.AddTop(this, head);
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.EffectiveBack(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int rad = Theme.S(10);
        var r = new RectangleF(1f, 0.5f, Width - 3f, Height - 3.5f);
        // meka sjenka
        for (int i = 1; i <= 3; i++)
            using (var sp = Theme.Round(new RectangleF(r.X - 0.5f + i * 0.2f, r.Y + i, r.Width + 1 - i * 0.4f, r.Height), rad + 1))
            using (var sb = new SolidBrush(Color.FromArgb(i == 1 ? 14 : 8, 15, 23, 42))) g.FillPath(sb, sp);
        using (var p = Theme.Round(r, rad))
        {
            using (var b = new SolidBrush(Fill)) g.FillPath(b, p);
            using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
        }
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
}

/// <summary>Ikona u obojenom krugu.</summary>
class IconBadge : Control
{
    public string Glyph; public Color Color;
    readonly Font _f;
    public IconBadge(string glyph, Color color, int size = 34)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Glyph = glyph; Color = color;
        Size = new Size(Theme.S(size), Theme.S(size));
        _f = Theme.Icon(size * 0.40f);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        PaintBadge(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1), Glyph, Color, _f);
    }
    public static void PaintBadge(Graphics g, Rectangle r, string glyph, Color c, Font f)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var p = Theme.Round(r, r.Height * 0.32f))
        using (var b = new SolidBrush(Theme.Mix(c, Color.White, 0.86))) g.FillPath(b, p);
        if (Theme.HasIconFont)
            TextRenderer.DrawText(g, glyph, f, r, c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

/// <summary>Panel s gradijentom (zaglavlje "hero").</summary>
class GradientPanel : Panel
{
    public Color From = Theme.Accent, To = Theme.Indigo;
    public int Radius = Theme.S(14);
    public GradientPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = From;
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.EffectiveBack(this));
        if (Width < 2 || Height < 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0, 0, Width - 1, Height - 1);
        using var path = Theme.Round(r, Radius);
        using (var lg = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), From, To, 20f)) g.FillPath(lg, path);
        // dekorativni krugovi
        g.SetClip(path);
        using (var b = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
        {
            g.FillEllipse(b, Width - Height * 1.1f, -Height * 0.55f, Height * 1.5f, Height * 1.5f);
            g.FillEllipse(b, Width - Height * 0.5f, Height * 0.35f, Height * 1.0f, Height * 1.0f);
        }
        g.ResetClip();
    }
}

/// <summary>Kružni pokazatelj ocjene 0–100.</summary>
class ScoreRing : Control
{
    int _v = -1; string _label = "", _caption = "OCJENA";
    public Color RingColor = Color.White;
    public void Set(int value, string label, Color c) { _v = value; _label = label; RingColor = c; Invalidate(); }
    public ScoreRing()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Size = new Size(Theme.S(112), Theme.S(112));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float th = Theme.S(9);
        var r = new RectangleF(th / 2 + 1, th / 2 + 1, Width - th - 2, Height - th - 2);
        using (var p = new Pen(Color.FromArgb(60, 255, 255, 255), th)) g.DrawEllipse(p, r);
        if (_v >= 0)
            using (var p = new Pen(RingColor, th) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(p, r, -90, Math.Max(1, 360f * _v / 100f));
        var big = Theme.F(Theme.Big.FontFamily, 20f, FontStyle.Bold);
        TextRenderer.DrawText(g, _v >= 0 ? _v.ToString() : "…", big, new Rectangle(0, (int)(Height * 0.20), Width, (int)(Height * 0.42)), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, _label.Length > 0 ? _label : _caption, Theme.SmallBold, new Rectangle(0, (int)(Height * 0.60), Width, (int)(Height * 0.2)), Color.FromArgb(225, 255, 255, 255), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        big.Dispose();
    }
}

/// <summary>Rotirajući indikator učitavanja.</summary>
class Spinner : Control
{
    readonly WinTimer _t = new() { Interval = 40 };
    float _a;
    public Color Color = Theme.Accent;
    public Spinner()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(Theme.S(22), Theme.S(22));
        _t.Tick += (s, e) => { _a = (_a + 12) % 360; Invalidate(); };
    }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible) _t.Start(); else _t.Stop(); }
    protected override void Dispose(bool d) { if (d) _t.Dispose(); base.Dispose(d); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        float th = Math.Max(2, Width / 8f);
        var r = new RectangleF(th, th, Width - th * 2 - 1, Height - th * 2 - 1);
        using (var p = new Pen(Color.FromArgb(50, Color), th)) g.DrawEllipse(p, r);
        using (var p = new Pen(Color, th) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(p, r, _a, 100);
    }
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
    public string Shortcut = "";
    readonly Font _icon;
    public NavItem(string text, string glyph)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Text = text; Glyph = glyph;
        Height = Theme.S(40);
        Font = Theme.Base;
        Cursor = Cursors.Hand;
        _icon = Theme.Icon(12f);
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Sidebar);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var pill = new RectangleF(Theme.S(10), Theme.S(2), Width - Theme.S(20), Height - Theme.S(4));
        if (_sel || _hover)
        {
            using var p = Theme.Round(pill, Theme.S(8));
            if (_sel)
                using (var lg = new LinearGradientBrush(Rectangle.Round(pill), Theme.Mix(Theme.Accent, Theme.Sidebar, 0.25), Theme.Mix(Theme.Indigo, Theme.Sidebar, 0.45), 0f)) g.FillPath(lg, p);
            else using (var b = new SolidBrush(Theme.SidebarHover)) g.FillPath(b, p);
        }
        var fc = _sel ? Color.White : _hover ? Color.White : Theme.SidebarText;
        int x = Theme.S(22);
        if (Theme.HasIconFont)
        {
            TextRenderer.DrawText(g, Glyph, _icon, new Rectangle(x, 0, Theme.S(24), Height), _sel ? Color.White : Color.FromArgb(148, 163, 184), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            x += Theme.S(32);
        }
        TextRenderer.DrawText(g, Text, _sel ? Theme.Bold : Theme.Base, new Rectangle(x, 0, Width - x - Theme.S(46), Height), fc, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        if (!string.IsNullOrEmpty(Badge))
        {
            var sz = TextRenderer.MeasureText(Badge, Theme.SmallBold);
            int bw = Math.Max(Theme.S(22), sz.Width + Theme.S(6)), bh = Theme.S(19);
            var r = new Rectangle(Width - bw - Theme.S(18), (Height - bh) / 2, bw, bh);
            var col = BadgeLevel == Lvl.Bad ? Theme.Fail : BadgeLevel == Lvl.Warn ? Theme.Warn : BadgeLevel == Lvl.Good ? Theme.Ok : Color.FromArgb(71, 85, 105);
            using (var p = Theme.Round(r, bh / 2f)) using (var b = new SolidBrush(col)) g.FillPath(b, p);
            TextRenderer.DrawText(g, Badge, Theme.SmallBold, r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

/// <summary>Naslov grupe u bočnom meniju.</summary>
class NavHeader : Control
{
    public NavHeader(string text)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Text = text; Height = Theme.S(30);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Sidebar);
        TextRenderer.DrawText(e.Graphics, Text.ToUpperInvariant(), Theme.SmallBold, new Rectangle(Theme.S(24), Theme.S(10), Width, Height), Theme.SidebarMuted, TextFormatFlags.Left | TextFormatFlags.NoPadding);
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
        int lh = Theme.LineHeight(Font);
        int left = Math.Max(Theme.S(34), TextRenderer.MeasureText(Max.ToString("0"), Font).Width + Theme.S(6));
        int top = Math.Max(Theme.S(22), lh + Theme.S(8)), right = Theme.S(8), bottom = Math.Max(Theme.S(8), lh / 2 + Theme.S(2));
        var area = new Rectangle(left, top, Width - left - right, Height - top - bottom);
        if (area.Width < 10 || area.Height < 10) return;
        // broj linija prema visini – na niskom grafikonu brojevi se ne preklapaju
        int steps = area.Height / 4 >= lh + Theme.S(2) ? 4 : area.Height / 2 >= lh + Theme.S(2) ? 2 : 1;
        using (var gp = new Pen(Theme.Border))
        {
            for (int i = 0; i <= steps; i++)
            {
                int y = area.Bottom - area.Height * i / steps;
                g.DrawLine(gp, area.Left, y, area.Right, y);
                TextRenderer.DrawText(g, (Max * i / steps).ToString("0"), Font, new Rectangle(0, y - lh / 2 - 1, left - Theme.S(4), lh + 2), Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
        int lx = left;
        foreach (var s in SeriesList)
        {
            using (var b = new SolidBrush(s.Color)) g.FillRectangle(b, lx, lh / 2 - Theme.S(2), Theme.S(12), Theme.S(4));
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

/// <summary>Plutajuće obavještenje (donji desni ugao) koje samo nestaje.</summary>
class ToastPanel : Control
{
    readonly WinTimer _t = new() { Interval = 3800 };
    Lvl _lvl;
    public ToastPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Visible = false;
        Cursor = Cursors.Hand;
        Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        _t.Tick += (s, e) => { _t.Stop(); Visible = false; };
        Click += (s, e) => { _t.Stop(); Visible = false; };
    }
    public void ShowText(string text, Lvl lvl)
    {
        Text = text; _lvl = lvl;
        int maxW = Theme.S(480);
        var sz = TextRenderer.MeasureText(text, Theme.Base, new Size(maxW - Theme.S(60), 1000), TextFormatFlags.WordBreak);
        Size = new Size(Math.Min(maxW, sz.Width + Theme.S(62)), Math.Max(Theme.S(48), sz.Height + Theme.S(26)));
        Visible = true;
        Invalidate();
        _t.Stop(); _t.Start();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.EffectiveBack(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var p = Theme.Round(r, Theme.S(10)))
        using (var b = new SolidBrush(Color.FromArgb(15, 23, 42))) g.FillPath(b, p);
        var c = _lvl == Lvl.Bad ? Theme.Fail : _lvl == Lvl.Warn ? Theme.Warn : _lvl == Lvl.Good ? Theme.Ok : Color.FromArgb(96, 165, 250);
        var dot = new Rectangle(Theme.S(16), Height / 2 - Theme.S(8), Theme.S(16), Theme.S(16));
        using (var b = new SolidBrush(c)) g.FillEllipse(b, dot);
        TextRenderer.DrawText(g, _lvl == Lvl.Bad ? "!" : _lvl == Lvl.Warn ? "!" : "✓", Theme.SmallBold, dot, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Text, Theme.Base, new Rectangle(Theme.S(44), Theme.S(12), Width - Theme.S(58), Height - Theme.S(22)), Color.White, TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Labela koja sama podesi visinu prema tekstu i širini (prelama riječi). Za Dock=Top:
/// na uskom prozoru ili većem zoomu tekst ide u više redova umjesto da se odsiječe.</summary>
class WrapLabel : Label
{
    public int MinLines = 1;
    bool _fitting;

    public WrapLabel(string text = "", Font font = null, Color? color = null)
    {
        AutoSize = false; UseMnemonic = false; BackColor = Color.Transparent;
        Font = font ?? Theme.Base; ForeColor = color ?? Theme.Text; Text = text;
    }

    public int HeightFor(int width)
    {
        int w = Math.Max(1, width - Padding.Horizontal);
        var t = string.IsNullOrEmpty(Text) ? "Ag" : Text;
        int h = TextRenderer.MeasureText(t, Font, new Size(w, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height;
        return Math.Max(h, Theme.LineHeight(Font) * MinLines) + Padding.Vertical + Theme.S(3);
    }

    void Fit()
    {
        if (_fitting || Width <= 0) return;
        _fitting = true;
        try { int h = HeightFor(Width); if (Height != h) Height = h; }
        catch { }
        finally { _fitting = false; }
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Fit(); }
    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Fit(); }
    protected override void OnPaddingChanged(EventArgs e) { base.OnPaddingChanged(e); Fit(); }
}

/// <summary>Panel sa scrollom čiji raspored radi Arrange (npr. Pregled). Kontrole se pozicioniraju ručno
/// (uzeti u obzir AutoScrollPosition), a AutoScrollMinSize se postavlja kad sadržaj ne stane.</summary>
class ScrollHost : Panel
{
    public Action<ScrollHost> Arrange;
    bool _busy;
    public ScrollHost() { AutoScroll = true; DoubleBuffered = true; }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_busy || Arrange == null) return;
        _busy = true;
        try { Arrange(this); }
        catch (Exception ex) { Log.Write("Raspored: " + ex.Message); }
        finally { _busy = false; }
    }
}

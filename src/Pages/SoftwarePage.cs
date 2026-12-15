using Microsoft.Win32;

namespace LaptopTester;

/// <summary>Jedna stavka kataloga programa (winget, Microsoft Store ili instalacija s USB-a).</summary>
class SwItem
{
    public string Category = "", Name = "", Id = "", Desc = "", Detect = "", Source = "winget";
    public readonly HashSet<string> Presets = new(StringComparer.OrdinalIgnoreCase);
    public string LocalFile;
    public bool Installed;
    public ListViewItem Lvi;
    public bool IsLocal => LocalFile != null;
}

static class SwCatalog
{
    static string BaseDir => Path.GetDirectoryName(AppPaths.SettingsFile) ?? AppPaths.ExeDir;
    public static string FilePath => File.Exists(Path.Combine(AppPaths.ExeDir, "programi.ini"))
        ? Path.Combine(AppPaths.ExeDir, "programi.ini") : Path.Combine(BaseDir, "programi.ini");
    public static string OfflineDir => Path.Combine(Directory.Exists(Path.Combine(AppPaths.ExeDir, "Programi")) ? AppPaths.ExeDir : BaseDir, "Programi");

    const string DefaultText =
@"# LaptopTester – katalog programa za instalaciju
# Slobodno uredite ovaj fajl (Notepad). Jedan program po liniji:
#   Kategorija | Naziv | Winget ID | Opis | preseti (zarezom) | tekst za detekciju (opcionalno)
# Winget ID pronađete komandom:  winget search naziv
# Za Microsoft Store dodajte @msstore iza ID-a (npr. 9NKSQGP7F2NH@msstore).
# Detekcija: dio naziva iz 'Programi i značajke'; više uslova spojite sa & (npr. 2015-20&(x64)).
# Preseti: osnovno, ured, servis, komunikacija, zabava, lenovo, dell, hp, intel
#
# Instalacija bez interneta: ubacite .msi / .exe / .msix fajlove u folder 'Programi' pored LaptopTester.exe.
# Za tihu instalaciju .exe fajla napravite pored njega istoimeni .args fajl s parametrima (npr. setup.exe.args → /S).

Preglednici|Google Chrome|Google.Chrome|Najpopularniji web preglednik|osnovno,ured|Google Chrome
Preglednici|Mozilla Firefox|Mozilla.Firefox|Web preglednik||Mozilla Firefox
Preglednici|Brave|Brave.Brave|Preglednik s blokadom reklama||Brave
Preglednici|Opera|Opera.Opera|Web preglednik||Opera
Alati|7-Zip|7zip.7zip|Arhive (zip, rar, 7z) – besplatno|osnovno,ured,servis|7-Zip
Alati|WinRAR|RARLab.WinRAR|Arhive (probna verzija)||WinRAR
Alati|Notepad++|Notepad++.Notepad++|Uređivač teksta|servis|Notepad++
Alati|Everything|voidtools.Everything|Trenutna pretraga fajlova|servis|Everything
Alati|Microsoft PowerToys|Microsoft.PowerToys|Microsoftovi dodaci za Windows||PowerToys
Multimedija|VLC media player|VideoLAN.VLC|Reprodukcija svih video i audio formata|osnovno,ured|VLC media player
Multimedija|K-Lite Codec Pack|CodecGuide.K-LiteCodecPack.Standard|Kodeci za sve formate||K-Lite
Multimedija|Spotify|Spotify.Spotify|Muzika|zabava|Spotify
PDF i ured|Adobe Acrobat Reader|Adobe.Acrobat.Reader.64-bit|PDF čitač|osnovno,ured|Adobe Acrobat
PDF i ured|Foxit PDF Reader|Foxit.FoxitReader|Lagani PDF čitač||Foxit
PDF i ured|SumatraPDF|SumatraPDF.SumatraPDF|Najlakši PDF čitač||SumatraPDF
PDF i ured|LibreOffice|TheDocumentFoundation.LibreOffice|Besplatni uredski paket (Word/Excel zamjena)|ured|LibreOffice
PDF i ured|ONLYOFFICE|ONLYOFFICE.DesktopEditors|Uredski paket kompatibilan s MS Office||ONLYOFFICE
Daljinska podrška|AnyDesk|AnyDesk.AnyDesk|Daljinski pristup|osnovno,servis|AnyDesk
Daljinska podrška|TeamViewer|TeamViewer.TeamViewer|Daljinski pristup||TeamViewer
Daljinska podrška|RustDesk|RustDesk.RustDesk|Besplatni daljinski pristup||RustDesk
Komunikacija|Viber|Rakuten.Viber|Poruke i pozivi|komunikacija|Viber
Komunikacija|WhatsApp|9NKSQGP7F2NH@msstore|Poruke (Microsoft Store)|komunikacija|WhatsApp
Komunikacija|Telegram|Telegram.TelegramDesktop|Poruke|komunikacija|Telegram
Komunikacija|Zoom|Zoom.Zoom|Video sastanci|komunikacija|Zoom
Komunikacija|Microsoft Teams|Microsoft.Teams|Video sastanci||Teams
Komunikacija|Discord|Discord.Discord|Chat i glas|zabava|Discord
Komunikacija|Thunderbird|Mozilla.Thunderbird|E-mail klijent||Thunderbird
Runtime|.NET Desktop Runtime 8|Microsoft.DotNet.DesktopRuntime.8|Potreban mnogim programima|osnovno|Desktop Runtime - 8
Runtime|Visual C++ 2015-2022 (x64)|Microsoft.VCRedist.2015+.x64|Potreban igrama i programima|osnovno|2015-20&(x64)
Runtime|Visual C++ 2015-2022 (x86)|Microsoft.VCRedist.2015+.x86|32-bitna verzija|osnovno|2015-20&(x86)
Runtime|Java (JRE)|Oracle.JavaRuntimeEnvironment|Za Java programe||Java
Dijagnostika|CPU-Z|CPUID.CPU-Z|Detalji procesora i RAM-a|servis|CPU-Z
Dijagnostika|HWiNFO|REALiX.HWiNFO|Svi senzori (temperature, ventilatori, naponi)|servis|HWiNFO
Dijagnostika|CrystalDiskInfo|CrystalDewWorld.CrystalDiskInfo|SMART zdravlje diska|servis|CrystalDiskInfo
Dijagnostika|CrystalDiskMark|CrystalDewWorld.CrystalDiskMark|Brzina diska||CrystalDiskMark
Dijagnostika|GPU-Z|TechPowerUp.GPU-Z|Detalji grafičke karte||GPU-Z
Dijagnostika|HWMonitor|CPUID.HWMonitor|Temperature i naponi||HWMonitor
Dijagnostika|OCCT|OCBase.OCCT.Personal|Napredni stres test (CPU, GPU, napajanje)||OCCT
Dijagnostika|FurMark|Geeks3D.FurMark|Stres test grafičke||FurMark
USB i instalacija|Rufus|Rufus.Rufus|Pravljenje bootabilnog USB-a||Rufus
USB i instalacija|Ventoy|Ventoy.Ventoy|USB s više ISO fajlova||Ventoy
Sigurnost|Malwarebytes|Malwarebytes.Malwarebytes|Skeniranje malvera||Malwarebytes
Proizvođač|Lenovo System Update|Lenovo.SystemUpdate|Drajveri i BIOS za Lenovo (ThinkPad/ThinkBook)|lenovo|System Update
Proizvođač|Lenovo Vantage|9WZDNCRFJ4MV@msstore|Lenovo postavke (baterija, tastatura, ažuriranja)|lenovo|Vantage
Proizvođač|Dell Command Update|Dell.CommandUpdate|Drajveri i BIOS za Dell|dell|Command | Update
Proizvođač|HP Support Assistant|HP.SupportAssistant|Drajveri i BIOS za HP|hp|Support Assistant
Proizvođač|Intel Driver & Support Assistant|Intel.IntelDriverAndSupportAssistant|Intel drajveri (WiFi, Bluetooth, grafika)|intel|Driver & Support Assistant
";

    public static List<SwItem> Load()
    {
        var list = new List<SwItem>();
        string text = DefaultText;
        try
        {
            if (File.Exists(FilePath)) text = File.ReadAllText(FilePath, Encoding.UTF8);
            else if (AppPaths.PortableWritable || Directory.Exists(BaseDir)) File.WriteAllText(FilePath, DefaultText.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(true));
        }
        catch (Exception ex) { Log.Write("programi.ini: " + ex.Message); }
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            var p = line.Split('|').Select(x => x.Trim()).ToArray();
            if (p.Length < 3 || p[2].Length == 0) continue;
            var it = new SwItem { Category = p[0], Name = p[1], Id = p[2], Desc = p.Length > 3 ? p[3] : "", Detect = p.Length > 5 && p[5].Length > 0 ? p[5] : p[1] };
            // Dell "Command | Update" – separator u nazivu: sve iza 5. kolone pripada detekciji
            if (p.Length > 6) it.Detect = string.Join("|", p.Skip(5));
            if (it.Id.EndsWith("@msstore", StringComparison.OrdinalIgnoreCase)) { it.Id = it.Id.Substring(0, it.Id.Length - 8); it.Source = "msstore"; }
            if (!System.Text.RegularExpressions.Regex.IsMatch(it.Id, @"^[a-zA-Z0-9][a-zA-Z0-9._+-]*$"))
            {
                Log.Write("Preskočen neispravan ID u programi.ini: " + it.Id);
                continue;
            }
            if (p.Length > 4) foreach (var pr in p[4].Split(',')) if (pr.Trim().Length > 0) it.Presets.Add(pr.Trim());
            list.Add(it);
        }
        // Offline instalacije s USB-a
        try
        {
            if (Directory.Exists(OfflineDir))
                foreach (var f in Directory.GetFiles(OfflineDir).OrderBy(x => x))
                {
                    var ext = Path.GetExtension(f).ToLowerInvariant();
                    if (!new[] { ".msi", ".exe", ".msix", ".msixbundle", ".appx", ".appxbundle" }.Contains(ext)) continue;
                    bool hasArgs = File.Exists(f + ".args");
                    list.Add(new SwItem
                    {
                        Category = "Sa USB-a (folder Programi)", Name = Path.GetFileNameWithoutExtension(f), Id = Path.GetFileName(f), LocalFile = f, Source = "usb",
                        Desc = ext == ".msi" ? "MSI – tiha instalacija" : ext == ".exe" ? (hasArgs ? "EXE – tiha instalacija (" + File.ReadAllText(f + ".args").Trim() + ")" : "EXE – otvara se čarobnjak instalacije") : "Windows paket (MSIX/APPX)",
                        Detect = ""
                    });
                }
        }
        catch (Exception ex) { Log.Write("Programi folder: " + ex.Message); }
        return list;
    }

    /// <summary>Svi instalirani programi (DisplayName) iz registra – 64/32-bit i trenutni korisnik.</summary>
    public static List<string> InstalledNames()
    {
        var names = new List<string>();
        void Scan(RegistryKey root, string path)
        {
            try
            {
                using var k = root.OpenSubKey(path);
                if (k == null) return;
                foreach (var sub in k.GetSubKeyNames())
                    try { using var s = k.OpenSubKey(sub); var n = s?.GetValue("DisplayName") as string; if (!string.IsNullOrWhiteSpace(n)) names.Add(n); } catch { }
            }
            catch { }
        }
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            try { using var hk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view); Scan(hk, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"); } catch { }
        try { Scan(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"); } catch { }
        return names;
    }

    public static bool Matches(SwItem it, List<string> installed)
    {
        if (string.IsNullOrWhiteSpace(it.Detect)) return false;
        var parts = it.Detect.Split('&').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
        return installed.Any(n => parts.All(p => n.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0));
    }

    public static string WingetPath()
    {
        try
        {
            var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");
            if (File.Exists(p)) return p;
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                try { var f = Path.Combine(dir.Trim(), "winget.exe"); if (File.Exists(f)) return f; } catch { }
        }
        catch { }
        return null;
    }

    // Ninite (rezerva kad winget ne postoji) – slugovi za poznate programe
    public static readonly Dictionary<string, string> Ninite = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Google.Chrome"] = "chrome", ["Mozilla.Firefox"] = "firefox", ["Opera.Opera"] = "opera", ["Brave.Brave"] = "brave",
        ["7zip.7zip"] = "7zip", ["RARLab.WinRAR"] = "winrar", ["VideoLAN.VLC"] = "vlc", ["CodecGuide.K-LiteCodecPack.Standard"] = "klitecodecs",
        ["Foxit.FoxitReader"] = "foxit", ["SumatraPDF.SumatraPDF"] = "sumatrapdf", ["TheDocumentFoundation.LibreOffice"] = "libreoffice",
        ["Notepad++.Notepad++"] = "notepadplusplus", ["TeamViewer.TeamViewer"] = "teamviewer15", ["Zoom.Zoom"] = "zoom",
        ["Discord.Discord"] = "discord", ["Spotify.Spotify"] = "spotify", ["voidtools.Everything"] = "everything",
        ["Malwarebytes.Malwarebytes"] = "malwarebytes", ["Mozilla.Thunderbird"] = "thunderbird",
    };
}

class SoftwarePage : Page
{
    readonly ListView _lv = new() { View = View.Details, CheckBoxes = true, FullRowSelect = true, BorderStyle = BorderStyle.None, Font = Theme.Base, HideSelection = false, ShowItemToolTips = true };
    readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = Theme.Mono, BackColor = Color.FromArgb(15, 23, 42), ForeColor = Color.FromArgb(203, 213, 225), BorderStyle = BorderStyle.None, WordWrap = true };
    readonly WrapLabel _status = new("", Theme.Bold, Theme.Text), _wingetInfo = new("", Theme.Small, Theme.Muted) { MinLines = 2, Padding = new Padding(0, 0, 0, Theme.S(6)) };
    readonly Label _selInfo = Ui.Lbl("", Theme.Small, Theme.Muted);
    readonly Meter _prog = new() { BarColor = Theme.Accent };
    readonly UiButton _install, _stop;
    List<SwItem> _items = new();
    volatile bool _running, _cancel;
    Process _proc;
    string _winget;
    bool _loaded;

    public SoftwarePage()
    {
        Subtitle = "Instalacija osnovnih programa jednim klikom (winget / Microsoft Store / instalacije s USB-a)";

        // ---- Lijevo: katalog
        var cat = new Card("Katalog programa", "označite programe ili izaberite preset – instaliraju se jedan za drugim, bez klikanja", G.Package);
        _lv.Columns.Add("Program", Theme.S(210));
        _lv.Columns.Add("Opis", Theme.S(300));
        _lv.Columns.Add("Stanje", Theme.S(110));
        _lv.Columns.Add("ID", Theme.S(200));
        _lv.ItemChecked += (s, e) => UpdateSel();
        _lv.Resize += (s, e) => FitColumns();

        var presets = Ui.Flow(true); presets.AutoSize = true; presets.MaximumSize = new Size(Theme.S(2000), 0);
        presets.Padding = new Padding(0, 0, 0, Theme.S(6));
        void P(string t, string glyph, Action a, BtnKind k = BtnKind.Secondary) => presets.Controls.Add(new UiButton(t, k, a) { Glyph = glyph, Radius = Theme.S(16), MinimumSize = new Size(0, Theme.S(32)) });
        P("Preporučeno za ovaj laptop", G.Star, Recommended, BtnKind.Primary);
        P("Osnovno", G.Package, () => Preset("osnovno"));
        P("Ured", G.Doc, () => Preset("ured"));
        P("Servis", G.Wrench, () => Preset("servis"));
        P("Komunikacija", G.Phone, () => Preset("komunikacija"));
        P("Očisti odabir", G.Delete, () => { foreach (var it in _items) if (it.Lvi != null) it.Lvi.Checked = false; }, BtnKind.Ghost);
        P("Uredi listu", G.Edit, EditCatalog, BtnKind.Ghost);
        P("Folder Programi (USB)", G.Folder, () => { try { Directory.CreateDirectory(SwCatalog.OfflineDir); } catch { } App.OpenFolder(SwCatalog.OfflineDir); }, BtnKind.Ghost);
        P("Osvježi", G.Refresh, Reload, BtnKind.Ghost);

        var sel = new Panel { BackColor = Color.White };
        _selInfo.Dock = DockStyle.Fill; _selInfo.TextAlign = ContentAlignment.MiddleLeft;
        sel.Controls.Add(_selInfo);
        Ui.AddFill(cat, _lv);
        Ui.AddTop(cat, presets);
        Ui.AddBottom(cat, sel, Theme.S(26));

        // ---- Desno: instalacija + log
        var run = new Card("Instalacija", null, G.Download) { HeadColor = Theme.Ok };
        var btns = Ui.Flow(true); btns.AutoSize = true; btns.MaximumSize = new Size(Theme.S(430), 0);
        _install = new UiButton("Instaliraj odabrano", BtnKind.Success, StartInstall) { Glyph = G.Download, MinimumSize = new Size(Theme.S(190), Theme.S(38)) };
        _stop = new UiButton("Prekini", BtnKind.Danger, () => { _cancel = true; try { if (_proc != null && !_proc.HasExited) _proc.Kill(); } catch { } }) { Enabled = false, MinimumSize = new Size(0, Theme.S(38)) };
        btns.Controls.Add(_install); btns.Controls.Add(_stop);
        btns.Controls.Add(new UiButton("Ažuriraj sve programe ↗", BtnKind.Secondary, UpgradeAll) { Glyph = G.Update });
        btns.Controls.Add(new UiButton("Windows Update ↗", BtnKind.Ghost, () => App.Launch("ms-settings:windowsupdate")) { Glyph = G.Update });
        btns.Controls.Add(new UiButton("Store ažuriranja ↗", BtnKind.Ghost, () => App.Launch("ms-windows-store://downloadsandupdates")) { Glyph = G.Apps });
        var logHost = new Panel { BackColor = _log.BackColor, Padding = new Padding(Theme.S(10), Theme.S(8), Theme.S(6), Theme.S(8)) };
        Ui.AddFill(logHost, _log);
        Ui.AddFill(run, logHost);
        Ui.AddTop(run, _wingetInfo);
        Ui.AddTop(run, btns);
        Ui.AddTop(run, Ui.Gap(6));
        Ui.AddTop(run, _status);
        Ui.AddTop(run, _prog, Theme.S(10));
        Ui.AddTop(run, Ui.Gap(8));

        Ui.AddFill(this, cat);
        Ui.AddRight(this, run, Theme.S(450));
        Ui.AddRight(this, Ui.Gap(12));
        Log("Spremno. Označite programe i kliknite \"Instaliraj odabrano\".");
    }

    public override void OnActivated()
    {
        if (!_loaded) { _loaded = true; Reload(); }
    }

    /// <summary>Kolone dijele širinu liste: na uskom prozoru / većem zoomu se sužavaju umjesto vodoravnog scrolla.</summary>
    void FitColumns()
    {
        if (_lv.Columns.Count != 4) return;
        int avail = _lv.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4;
        if (avail <= 0) return;
        int prog = Theme.S(210), stanje = Theme.S(110), id = Theme.S(200);
        if (avail - prog - stanje - id < Theme.S(300))
        {
            prog = Math.Max(Theme.S(130), (int)(avail * 0.30));
            stanje = Math.Max(Theme.S(80), Math.Min(Theme.S(110), (int)(avail * 0.14)));
            id = Math.Max(Theme.S(70), (int)(avail * 0.18));
        }
        int opis = Math.Max(Theme.S(120), avail - prog - stanje - id);
        _lv.BeginUpdate();
        try { _lv.Columns[0].Width = prog; _lv.Columns[1].Width = opis; _lv.Columns[2].Width = stanje; _lv.Columns[3].Width = id; }
        finally { _lv.EndUpdate(); }
    }

    void Log(string s)
    {
        if (IsDisposed || s == null) return;
        if (InvokeRequired) { try { BeginInvoke((Action)(() => Log(s))); } catch { } return; }
        if (_log.TextLength > 200_000) _log.Text = _log.Text.Substring(100_000);
        _log.AppendText(s + Environment.NewLine);
    }

    void UiDo(Action a) { if (IsDisposed) return; try { if (InvokeRequired) BeginInvoke(a); else a(); } catch { } }

    void Reload()
    {
        if (_running) return;
        _winget = SwCatalog.WingetPath();
        _wingetInfo.Text = _winget != null
            ? "✔ winget je dostupan – programi se preuzimaju sa zvaničnih izvora proizvođača.\nInternet je potreban; bez admin prava Windows može tražiti potvrdu (UAC) za neke programe."
            : "✖ winget nije pronađen (svježa instalacija Windowsa ga ponekad ne aktivira odmah).\nKliknite \"Instaliraj odabrano\" – ponudiće se aktivacija winget-a ili Ninite kao rezerva.";
        _wingetInfo.ForeColor = _winget != null ? Theme.Muted : Theme.Warn;
        _items = SwCatalog.Load();
        var checkedIds = new HashSet<string>(_lv.CheckedItems.Cast<ListViewItem>().Select(i => ((SwItem)i.Tag).Id));
        _lv.BeginUpdate();
        _lv.Items.Clear(); _lv.Groups.Clear();
        var groups = new Dictionary<string, ListViewGroup>();
        foreach (var it in _items)
        {
            if (!groups.TryGetValue(it.Category, out var g)) { g = new ListViewGroup(it.Category, it.Category); groups[it.Category] = g; _lv.Groups.Add(g); }
            var lvi = new ListViewItem(new[] { it.Name, it.Desc, "…", it.IsLocal ? "USB" : it.Id + (it.Source == "msstore" ? " (Store)" : "") }, g) { Tag = it, Checked = checkedIds.Contains(it.Id), ToolTipText = it.Desc };
            it.Lvi = lvi;
            _lv.Items.Add(lvi);
        }
        _lv.EndUpdate();
        UpdateSel();
        Task.Run(() =>
        {
            var names = SwCatalog.InstalledNames();
            UiDo(() =>
            {
                foreach (var it in _items)
                {
                    it.Installed = SwCatalog.Matches(it, names);
                    SetState(it, it.IsLocal ? "" : it.Installed ? "✔ instalirano" : "—", it.Installed ? Theme.Ok : Theme.Muted);
                }
            });
        });
    }

    void SetState(SwItem it, string text, Color c)
    {
        if (it.Lvi == null) return;
        it.Lvi.UseItemStyleForSubItems = false;
        it.Lvi.SubItems[2].Text = text;
        it.Lvi.SubItems[2].ForeColor = c;
    }

    void UpdateSel()
    {
        int n = _lv.CheckedItems.Count;
        _selInfo.Text = n == 0 ? "  Ništa nije označeno" : $"  Označeno: {n} program(a) · već instalirani se preskaču";
    }

    void Preset(string name)
    {
        foreach (var it in _items)
            if (it.Lvi != null && it.Presets.Contains(name) && !it.Installed) it.Lvi.Checked = true;
        App.Main?.Toast($"Preset \"{name}\" je označen.");
    }

    void Recommended()
    {
        Preset("osnovno");
        var mfg = HwInfo.ShortMfg(App.Hw?.Get("Manufacturer") ?? "").ToLowerInvariant();
        if (mfg.Length > 0) foreach (var it in _items) if (it.Presets.Contains(mfg) && !it.Installed && it.Lvi != null) it.Lvi.Checked = true;
        if ((App.Hw?.Get("Cpu") ?? "").IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0) Preset("intel");
    }

    void EditCatalog()
    {
        try { if (!File.Exists(SwCatalog.FilePath)) SwCatalog.Load(); } catch { }
        if (File.Exists(SwCatalog.FilePath)) App.Launch("notepad.exe", "\"" + SwCatalog.FilePath + "\"");
        else MessageBox.Show(this, "Fajl kataloga nije moguće napraviti (USB je zaštićen od pisanja?).", "Programi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    void SetRunning(bool on)
    {
        _running = on;
        _install.Enabled = !on; _stop.Enabled = on;
        if (!on) { _proc = null; }
    }

    void StartInstall()
    {
        var sel = _lv.CheckedItems.Cast<ListViewItem>().Select(i => (SwItem)i.Tag).ToList();
        if (sel.Count == 0) { App.Main?.Toast("Prvo označite programe (ili kliknite preset).", Lvl.Warn); return; }
        var todo = sel.Where(i => !i.Installed || i.IsLocal).ToList();
        if (todo.Count == 0) { App.Main?.Toast("Svi označeni programi su već instalirani.", Lvl.Good); return; }
        if (_winget == null && todo.Any(i => !i.IsLocal))
        {
            if (!WingetMissing(todo)) { todo = todo.Where(i => i.IsLocal).ToList(); if (todo.Count == 0) return; }
            else return;
        }
        var local = todo.Where(i => i.IsLocal).Select(i => i.LocalFile).ToList();
        if (local.Count > 0 && MessageBox.Show(this, "Pokrenuti instalacije s USB-a?\n\n" + string.Join("\n", local) +
            "\n\nProvjerite porijeklo fajlova i njihove .args parametre.", "Instalacija s USB-a",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        _cancel = false;
        SetRunning(true);
        _prog.Value = 0;
        Log("");
        Log($"===== Instalacija {todo.Count} program(a) – {DateTime.Now:HH:mm:ss} =====");
        Task.Run(() => RunQueue(todo));
    }

    /// <summary>Vraća true ako je korisnik izabrao rezervnu opciju (Ninite / aktivacija) pa ne treba nastavljati.</summary>
    bool WingetMissing(List<SwItem> todo)
    {
        var nin = todo.Where(i => !i.IsLocal && SwCatalog.Ninite.ContainsKey(i.Id)).Select(i => SwCatalog.Ninite[i.Id]).Distinct().ToList();
        var r = MessageBox.Show(this,
            "winget (Windows Package Manager) nije pronađen.\n\n" +
            "DA – pokušaj aktivirati winget (traje do minute; na svježem Windowsu obično pomogne).\n" +
            "NE – preuzmi jedan Ninite instalacijski fajl za označene programe" + (nin.Count > 0 ? $" ({nin.Count} podržano)" : " (nijedan od označenih nije podržan)") + ".\n" +
            "ODUSTANI – instaliraj samo programe sa USB-a.",
            "Programi", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Yes)
        {
            new CommandRunnerForm("Aktivacija winget-a", "powershell.exe",
                "-NoProfile -Command \"Add-AppxPackage -RegisterByFamilyName -MainPackage Microsoft.DesktopAppInstaller_8wekyb3d8bbwe; Start-Sleep 3; if (Get-Command winget -ErrorAction SilentlyContinue) { 'winget je aktiviran - zatvorite ovaj prozor i kliknite Instaliraj ponovo.' } else { 'Nije uspjelo. Otvorite Microsoft Store -> App Installer -> Ažuriraj.' }\"").ShowDialog(this);
            Reload();
            if (_winget == null) App.Launch("ms-windows-store://pdp/?productid=9NBLGGH4NNS1");
            return true;
        }
        if (r == DialogResult.No)
        {
            if (nin.Count > 0) App.Launch("https://ninite.com/" + string.Join("-", nin) + "/ninite.exe");
            else MessageBox.Show(this, "Nijedan od označenih programa nije podržan na Ninite.", "Programi");
            return true;
        }
        return false;
    }

    void RunQueue(List<SwItem> todo)
    {
        int ok = 0, fail = 0, skip = 0, i = 0;
        foreach (var it in todo)
        {
            if (_cancel) break;
            i++;
            int idx = i;
            UiDo(() => { _status.Text = $"[{idx}/{todo.Count}] {it.Name}…"; _status.ForeColor = Theme.Text; SetState(it, "⏳ instaliram…", Theme.Accent); });
            Log("");
            Log($"► [{idx}/{todo.Count}] {it.Name}");
            int code;
            if (it.IsLocal) code = RunLocal(it);
            else
            {
                string args = it.Source == "msstore"
                    ? $"install --id {it.Id} -e --source msstore --accept-package-agreements --accept-source-agreements"
                    : $"install --id {it.Id} -e --silent --accept-package-agreements --accept-source-agreements --source winget";
                code = Run(_winget, args);
            }
            string msg; Color c;
            switch (code)
            {
                case 0: msg = "✔ instalirano"; c = Theme.Ok; ok++; it.Installed = true; break;
                case -1978335189: case -1978335135: msg = "✔ već instalirano"; c = Theme.Ok; skip++; it.Installed = true; break;
                case -1978335212: msg = "✖ nije pronađen ID"; c = Theme.Fail; fail++; break;
                case 3010: case 1641: msg = "✔ (treba restart)"; c = Theme.Ok; ok++; it.Installed = true; break;
                case int.MinValue: msg = "prekinuto"; c = Theme.Warn; fail++; break;
                default: msg = $"✖ greška ({code})"; c = Theme.Fail; fail++; break;
            }
            Log("   → " + msg.TrimStart('✔', '✖', ' '));
            int done = idx;
            UiDo(() => { SetState(it, msg, c); _prog.Value = (double)done / todo.Count; if (code == 0 || it.Installed) it.Lvi.Checked = false; });
        }
        string sum = $"Gotovo: {ok} instalirano, {skip} već postojalo, {fail} neuspjelo" + (_cancel ? " (prekinuto)" : "");
        Log("");
        Log("===== " + sum + " =====");
        UiDo(() =>
        {
            _status.Text = sum;
            _status.ForeColor = fail > 0 ? Theme.Warn : Theme.Ok;
            SetRunning(false);
            App.Main?.Toast(sum, fail > 0 ? Lvl.Warn : Lvl.Good);
        });
    }

    int RunLocal(SwItem it)
    {
        string f = it.LocalFile, ext = Path.GetExtension(f).ToLowerInvariant();
        switch (ext)
        {
            case ".msi": return Run("msiexec.exe", $"/i \"{f}\" /qn /norestart");
            case ".exe":
                string args = File.Exists(f + ".args") ? File.ReadAllText(f + ".args").Trim() : "";
                if (args.Length == 0) Log("   (nema .args fajla – otvara se instalacija, završite je ručno)");
                return Run(f, args, capture: args.Length > 0);
            default:
                return Run("powershell.exe", $"-NoProfile -Command \"Add-AppxPackage -Path '{f.Replace("'", "''")}'\"");
        }
    }

    static bool IsNoise(string l)
    {
        var t = l.Trim();
        if (t.Length == 0) return true;
        if (t.Length <= 2 && "-\\|/".Contains(t[0])) return true;
        return t.IndexOf('█') >= 0 || t.IndexOf('▒') >= 0;
    }

    int Run(string file, string args, bool capture = true)
    {
        try
        {
            var psi = new ProcessStartInfo(App.SystemTool(file), args) { UseShellExecute = !capture, CreateNoWindow = capture };
            if (capture)
            {
                psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8;
            }
            using var p = new Process { StartInfo = psi };
            _proc = p;
            if (capture)
            {
                DataReceivedEventHandler h = (s, e) =>
                {
                    if (e.Data == null) return;
                    var line = e.Data; int r = line.LastIndexOf('\r'); if (r >= 0) line = line.Substring(r + 1);
                    if (!IsNoise(line)) Log("   " + line.TrimEnd());
                };
                p.OutputDataReceived += h; p.ErrorDataReceived += h;
            }
            p.Start();
            if (capture) { p.BeginOutputReadLine(); p.BeginErrorReadLine(); }
            p.WaitForExit();
            return _cancel ? int.MinValue : p.ExitCode;
        }
        catch (Exception ex) { Log("   Greška: " + ex.Message); return -1; }
    }

    void UpgradeAll()
    {
        if (_running) return;
        if (_winget == null) { WingetMissing(new List<SwItem>()); return; }
        _cancel = false;
        SetRunning(true);
        _status.Text = "Ažuriram sve programe (winget upgrade --all)…";
        Log(""); Log("===== Ažuriranje svih programa =====");
        Task.Run(() =>
        {
            int code = Run(_winget, "upgrade --all --silent --include-unknown --accept-package-agreements --accept-source-agreements");
            UiDo(() => { _status.Text = code == 0 ? "✔ Ažuriranje završeno" : $"Ažuriranje završeno (kod {code})"; _status.ForeColor = code == 0 ? Theme.Ok : Theme.Warn; SetRunning(false); Reload(); });
        });
    }
}

using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LaptopTester;

/// <summary>Prozor s listom (opciono checkbox), filterom, info linijom i dugmadima akcija.</summary>
class ListToolForm : Form
{
    public readonly ListView List;
    readonly FlowLayoutPanel _bar;
    readonly Label _status;
    readonly TextBox _filter;
    List<ListViewItem> _all = new();

    public ListToolForm(string title, string info, (string name, int width)[] cols, bool checkboxes)
    {
        Text = title; Font = Theme.Base; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
        Size = new Size(Theme.S(1000), Theme.S(640)); BackColor = Theme.Bg; MinimizeBox = false;
        Ui.FitToScreen(this);
        List = new ListView { View = View.Details, FullRowSelect = true, CheckBoxes = checkboxes, BorderStyle = BorderStyle.None, Font = Theme.Base, ShowItemToolTips = true, HideSelection = false };
        foreach (var (n, w) in cols) List.Columns.Add(n, Theme.S(w));
        List.ColumnClick += (s, e) => Sort(e.Column);

        var head = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(14), Theme.S(10), Theme.S(14), Theme.S(8)) };
        var l = Ui.Lbl(info, Theme.Base, Theme.Muted, false); l.Dock = DockStyle.Fill;
        _filter = Ui.Text("filter…"); _filter.Dock = DockStyle.Right; _filter.Width = Theme.S(220);
        _filter.TextChanged += (s, e) => ApplyFilter();
        head.Controls.Add(l); head.Controls.Add(_filter);
        head.Resize += (s, e) =>
        {
            int tw = Math.Max(Theme.S(100), head.ClientSize.Width - head.Padding.Horizontal - _filter.Width - Theme.S(8));
            int need = TextRenderer.MeasureText(info ?? "", l.Font, new Size(tw, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height
                       + head.Padding.Vertical + Theme.S(4);
            need = Math.Max(Theme.S(56), need);
            if (head.Height != need) head.Height = need;
        };

        _bar = Ui.Flow(false); _bar.Height = Theme.S(52); _bar.Padding = new Padding(Theme.S(8));
        _status = Ui.Lbl("", Theme.Small, Theme.Muted); _status.Margin = new Padding(Theme.S(8), Theme.S(12), 0, 0);
        var host = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(6)) };
        Ui.AddFill(host, List);
        Ui.AddFill(this, host);
        Ui.AddTop(this, head, Theme.S(56));
        Ui.AddBottom(this, _bar);
    }

    public void AddButton(string text, BtnKind kind, Action a) => _bar.Controls.Add(new UiButton(text, kind, () =>
    {
        try { a(); } catch (Exception ex) { Log.Write(Text + ": " + ex); MessageBox.Show(this, ex.Message, Text); }
    }));
    public void FinishBar() { _bar.Controls.Add(new UiButton("Zatvori", BtnKind.Secondary, Close)); _bar.Controls.Add(_status); }
    public void Status(string s, Lvl l = Lvl.Muted)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { try { BeginInvoke((Action)(() => Status(s, l))); } catch { } return; }
        _status.Text = s; _status.ForeColor = l == Lvl.Muted ? Theme.Muted : Theme.Fore(l);
    }

    public void SetItems(IEnumerable<ListViewItem> items) { _all = items.ToList(); ApplyFilter(); }
    public IEnumerable<ListViewItem> Checked => _all.Where(i => i.Checked);

    void ApplyFilter()
    {
        string f = _filter.Text.Trim();
        List.BeginUpdate();
        List.Items.Clear();
        foreach (var it in _all)
            if (f.Length == 0 || it.SubItems.Cast<ListViewItem.ListViewSubItem>().Any(si => si.Text.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0))
                List.Items.Add(it);
        List.EndUpdate();
    }

    int _sortCol = -1; bool _desc;
    void Sort(int col)
    {
        _desc = col == _sortCol && !_desc; _sortCol = col;
        _all = (_desc ? _all.OrderByDescending(i => Key(i, col)) : _all.OrderBy(i => Key(i, col))).ToList();
        ApplyFilter();
    }
    static string Key(ListViewItem i, int c) => c < i.SubItems.Count ? (i.SubItems[c].Tag as string ?? i.SubItems[c].Text) : "";
}

/// <summary>Servisni alati: licenca, programi, startup, bloatware, BitLocker, sat, mreža, naljepnica, oglas.</summary>
static class ServiceTools
{
    static string Slmgr => App.Sys32("slmgr.vbs");
    const string CV = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    public static bool NeedAdmin(string title)
    {
        if (App.IsAdmin) return true;
        if (MessageBox.Show(App.Main, "Ova operacija zahtijeva administratorska prava.\n\nPokrenuti program ponovo kao administrator?", title, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            App.RestartAsAdmin();
        return false;
    }

    static bool Confirm(string text, string title, bool danger = false) =>
        MessageBox.Show(App.Main, text, title, MessageBoxButtons.YesNo, danger ? MessageBoxIcon.Warning : MessageBoxIcon.Question, danger ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) == DialogResult.Yes;

    // ================================================================ WINDOWS LICENCA
    static string OemKey()
    {
        string k = App.Hw?.Get("OemKey") ?? "";
        if (Regex.IsMatch(k, @"^[A-Z0-9]{5}(-[A-Z0-9]{5}){4}$")) return k;
        var o = Wmi.First("SELECT OA3xOriginalProductKey FROM SoftwareLicensingService");
        k = Wmi.Str(o, "OA3xOriginalProductKey");
        return Regex.IsMatch(k, @"^[A-Z0-9]{5}(-[A-Z0-9]{5}){4}$") ? k : "";
    }

    /// <summary>"[4.0] Professional OEM:DM" → "Professional"</summary>
    static string OemEdition()
    {
        string d = App.Hw?.Get("OemKeyEdition") ?? "";
        if (d.Length == 0) d = Wmi.Str(Wmi.First("SELECT OA3xOriginalProductKeyDescription FROM SoftwareLicensingService"), "OA3xOriginalProductKeyDescription");
        var m = Regex.Match(d, @"\]\s*([A-Za-z]+)");
        return m.Success ? m.Groups[1].Value : "";
    }

    public static string EditionName(string id)
    {
        string b = id.EndsWith("N") && id.Length > 4 ? id.Substring(0, id.Length - 1) : id;
        string n = b switch
        {
            "Core" => "Home", "CoreSingleLanguage" => "Home Single Language", "CoreCountrySpecific" => "Home (Kina)",
            "Professional" => "Pro", "ProfessionalEducation" => "Pro Education", "ProfessionalWorkstation" => "Pro for Workstations",
            "Education" => "Education", "Enterprise" => "Enterprise", "EnterpriseS" => "Enterprise LTSC", _ => b
        };
        return b != id ? n + " N" : n;
    }

    public static void ActivateOem()
    {
        const string T = "Aktivacija OEM ključem iz BIOS-a";
        string key = OemKey();
        if (key.Length == 0)
        {
            MessageBox.Show(App.Main, "Ovaj laptop nema Windows ključ upisan u BIOS (OA3).\n\nTo je normalno za laptope koji su kupljeni bez Windowsa ili su imali volume/firmsku licencu. " +
                "Za aktivaciju treba unijeti ispravan ključ (dugme \"Unesi ključ\").", T, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        string oemEd = OemEdition(), cur = Reg.Str(CV, "EditionID");
        if (oemEd.Length > 0 && cur.Length > 0 && !oemEd.Equals(cur, StringComparison.OrdinalIgnoreCase))
        {
            string msg = $"Licenca u BIOS-u je za Windows {EditionName(oemEd)}, a instaliran je Windows {EditionName(cur)}.\n\n";
            if (oemEd == "Professional" && cur.StartsWith("Core"))
            {
                msg += "Windows se može nadograditi na Pro ovim ključem (changepk) – laptop će se restartovati, podaci ostaju.\n\nNadograditi na Pro sada?";
                if (!Confirm(msg, T)) return;
                if (!NeedAdmin(T)) return;
                App.Launch(App.Sys32("changepk.exe"), "/ProductKey " + key, true);
                return;
            }
            msg += $"Ova kombinacija se ne može aktivirati ključem iz BIOS-a. Rješenje: reinstalirati Windows {EditionName(oemEd)} " +
                   "(instalacija sama prepozna ključ iz BIOS-a), ili unijeti kupljeni ključ za instaliranu ediciju.\n\nIpak pokušati?";
            if (!Confirm(msg, T, true)) return;
        }
        else if (!Confirm($"Ključ iz BIOS-a: {App.Redact(key)}\nEdicija: Windows {EditionName(oemEd.Length > 0 ? oemEd : cur)}\n\nInstalirati ovaj ključ i aktivirati Windows (potreban internet)?", T)) return;
        if (!NeedAdmin(T)) return;
        RunSlmgr(T, key);
    }

    public static void EnterKey()
    {
        const string T = "Unos ključa proizvoda";
        string k = Prompt.Show("Ključ proizvoda (XXXXX-XXXXX-XXXXX-XXXXX-XXXXX)", "");
        if (k == null) return;
        k = k.Trim().ToUpperInvariant().Replace(" ", "");
        if (!Regex.IsMatch(k, @"^[A-Z0-9]{5}(-[A-Z0-9]{5}){4}$"))
        { MessageBox.Show(App.Main, "Neispravan format ključa. Očekuje se 5 grupa po 5 znakova, odvojenih crticom.", T); return; }
        if (!NeedAdmin(T)) return;
        RunSlmgr(T, k);
    }

    static void RunSlmgr(string title, string key)
    {
        string s = Slmgr;
        CommandRunnerForm.Run(title, "cmd.exe",
            $"/d /c echo Instaliram ključ... & cscript //nologo \"{s}\" /ipk {key} && echo. && echo Aktiviram (internet)... && cscript //nologo \"{s}\" /ato & echo. & cscript //nologo \"{s}\" /xpr");
        App.Main?.Toast("Nakon aktivacije pritisnite F5 da se ponovo iščita status.");
    }

    public static void LicenseStatus() => CommandRunnerForm.Run("Status licence", "cmd.exe", $"/d /c cscript //nologo \"{Slmgr}\" /dlv & cscript //nologo \"{Slmgr}\" /xpr");

    public static void CopyOemKey()
    {
        string k = OemKey();
        if (k.Length == 0) { MessageBox.Show(App.Main, "U BIOS-u nema OEM ključa.", "OEM ključ"); return; }
        App.Copy(k); App.Main?.Toast("OEM ključ kopiran: " + App.Redact(k));
    }

    // ================================================================ INSTALIRANI PROGRAMI
    class Prog { public string Name = "", Version = "", Publisher = "", Date = "", Uninstall = "", Quiet = ""; public long SizeKB; }

    static readonly string[] Bloat = { "McAfee", "Norton", "WildTangent", "ExpressVPN", "Booking.com", "Dropbox Promotion", "Avast Secure Browser", "Candy Crush", "Amazon Alexa" };

    static List<Prog> Programs()
    {
        var res = new Dictionary<string, Prog>(StringComparer.OrdinalIgnoreCase);
        void Scan(RegistryKey root, string path)
        {
            try
            {
                using var k = root.OpenSubKey(path);
                if (k == null) return;
                foreach (var sub in k.GetSubKeyNames())
                    try
                    {
                        using var s = k.OpenSubKey(sub);
                        string n = (s?.GetValue("DisplayName") as string ?? "").Trim();
                        if (n.Length == 0) continue;
                        if (Convert.ToInt32(s.GetValue("SystemComponent") ?? 0) == 1) continue;
                        if (s.GetValue("ParentKeyName") != null) continue;
                        string rt = s.GetValue("ReleaseType") as string ?? "";
                        if (rt.Contains("Update") || rt.Contains("Hotfix")) continue;
                        string un = s.GetValue("UninstallString") as string ?? "";
                        if (un.Length == 0) continue;
                        var p = new Prog
                        {
                            Name = n, Version = s.GetValue("DisplayVersion") as string ?? "", Publisher = s.GetValue("Publisher") as string ?? "",
                            Date = s.GetValue("InstallDate") as string ?? "", Uninstall = un, Quiet = s.GetValue("QuietUninstallString") as string ?? ""
                        };
                        try { p.SizeKB = Convert.ToInt64(s.GetValue("EstimatedSize") ?? 0); } catch { }
                        res[n + "|" + p.Version] = p;
                    }
                    catch { }
            }
            catch { }
        }
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            try { using var hk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view); Scan(hk, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"); } catch { }
        try { Scan(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"); } catch { }
        return res.Values.OrderBy(p => p.Name).ToList();
    }

    static (string file, string args) SplitCmd(string cmd)
    {
        cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
        if (cmd.StartsWith("\""))
        {
            int q = cmd.IndexOf('"', 1);
            if (q > 0) return (cmd.Substring(1, q - 1), cmd.Substring(q + 1).Trim());
        }
        int e = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (e > 0) return (cmd.Substring(0, e + 4), cmd.Substring(e + 4).Trim());
        int sp = cmd.IndexOf(' ');
        return sp > 0 ? (cmd.Substring(0, sp), cmd.Substring(sp + 1)) : (cmd, "");
    }

    public static void InstalledPrograms()
    {
        using var f = new ListToolForm("Instalirani programi",
            "Označite programe za deinstalaciju. Narandžasto = tipični dodaci proizvođača (trial antivirusi i sl.).",
            new[] { ("Naziv", 330), ("Verzija", 120), ("Izdavač", 200), ("Instalirano", 95), ("Veličina", 85) }, true);
        void Load()
        {
            var items = new List<ListViewItem>();
            foreach (var p in Programs())
            {
                string d = p.Date.Length == 8 ? $"{p.Date.Substring(6, 2)}.{p.Date.Substring(4, 2)}.{p.Date.Substring(0, 4)}" : "";
                var li = new ListViewItem(new[] { p.Name, p.Version, p.Publisher, d, p.SizeKB > 0 ? Ui.FmtBytes(p.SizeKB * 1024.0) : "" }) { Tag = p, ToolTipText = p.Uninstall };
                li.SubItems[3].Tag = p.Date; li.SubItems[4].Tag = p.SizeKB.ToString("D12");
                if (Bloat.Any(b => p.Name.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0)) li.ForeColor = Theme.Warn;
                items.Add(li);
            }
            f.SetItems(items);
            f.Status($"{items.Count} programa");
        }
        f.AddButton("Deinstaliraj označene", BtnKind.Danger, () =>
        {
            var sel = f.Checked.Select(i => (Prog)i.Tag).ToList();
            if (sel.Count == 0) { f.Status("Ništa nije označeno.", Lvl.Warn); return; }
            if (!Confirm($"Deinstalirati {sel.Count} program(a)?\n\n" + string.Join("\n", sel.Take(12).Select(p => "• " + p.Name)) + (sel.Count > 12 ? "\n…" : "") +
                "\n\nMSI programi se uklanjaju tiho; za ostale se otvara njihov deinstaler – pratite upute na ekranu.", "Deinstalacija", true)) return;
            int i = 0;
            foreach (var p in sel)
            {
                i++;
                f.Status($"Deinstaliram {i}/{sel.Count}: {p.Name}…", Lvl.Warn); Application.DoEvents();
                try
                {
                    var m = Regex.Match(p.Uninstall, @"\{[0-9A-Fa-f\-]{36}\}");
                    string file, args;
                    if (p.Uninstall.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) >= 0 && m.Success) { file = App.Sys32("msiexec.exe"); args = $"/x {m.Value} /qb- /norestart"; }
                    else (file, args) = SplitCmd(p.Quiet.Length > 0 ? p.Quiet : p.Uninstall);
                    using var pr = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true });
                    while (pr != null && !pr.WaitForExit(200)) Application.DoEvents();
                }
                catch (Exception ex) { Log.Write("Deinstalacija " + p.Name + ": " + ex.Message); }
            }
            Load();
            f.Status("Gotovo. Lista je osvježena.", Lvl.Good);
        });
        f.AddButton("Označi preporučene", BtnKind.Ghost, () => { foreach (ListViewItem li in f.List.Items) li.Checked = li.ForeColor == Theme.Warn; });
        f.AddButton("Programi i značajke", BtnKind.Ghost, () => App.Launch("appwiz.cpl"));
        f.FinishBar();
        f.Shown += (s, e) => Load();
        f.ShowDialog(App.Main);
    }

    // ================================================================ PROGRAMI PRI POKRETANJU
    class StartItem { public string Name = "", Cmd = "", Source = "", ApprovedRoot = "", ApprovedKey = ""; public bool Hkcu, Enabled = true; }

    const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    static List<StartItem> StartupItems()
    {
        var res = new List<StartItem>();
        void Run(RegistryKey root, RegistryView view, string path, string src, bool hkcu, string apKey)
        {
            try
            {
                using var bk = RegistryKey.OpenBaseKey(hkcu ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, view);
                using var k = bk.OpenSubKey(path);
                if (k == null) return;
                foreach (var n in k.GetValueNames())
                    if (n.Length > 0) res.Add(new StartItem { Name = n, Cmd = k.GetValue(n)?.ToString() ?? "", Source = src, Hkcu = hkcu, ApprovedKey = apKey });
            }
            catch { }
        }
        Run(null, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Run", "Korisnik (registar)", true, "Run");
        Run(null, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Svi korisnici (registar)", false, "Run");
        Run(null, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Svi korisnici (32-bit)", false, "Run32");
        void Folder(string dir, string src, bool hkcu)
        {
            try
            {
                if (!Directory.Exists(dir)) return;
                foreach (var f in Directory.GetFiles(dir).Where(x => !x.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
                    res.Add(new StartItem { Name = Path.GetFileName(f), Cmd = f, Source = src, Hkcu = hkcu, ApprovedKey = "StartupFolder" });
            }
            catch { }
        }
        Folder(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Startup folder (korisnik)", true);
        Folder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "Startup folder (svi)", false);
        foreach (var it in res)
            try
            {
                using var bk = RegistryKey.OpenBaseKey(it.Hkcu ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry64);
                using var k = bk.OpenSubKey(Approved + it.ApprovedKey);
                if (k?.GetValue(it.Name) is byte[] b && b.Length > 0) it.Enabled = (b[0] & 1) == 0;
            }
            catch { }
        return res;
    }

    static bool SetStartup(StartItem it, bool enable)
    {
        try
        {
            using var bk = RegistryKey.OpenBaseKey(it.Hkcu ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry64);
            using var k = bk.CreateSubKey(Approved + it.ApprovedKey);
            var v = new byte[12];
            v[0] = (byte)(enable ? 2 : 3);
            if (!enable) BitConverter.GetBytes(DateTime.Now.ToFileTimeUtc()).CopyTo(v, 4);
            k.SetValue(it.Name, v, RegistryValueKind.Binary);
            it.Enabled = enable;
            return true;
        }
        catch (Exception ex) { Log.Write("Startup " + it.Name + ": " + ex.Message); return false; }
    }

    public static void StartupPrograms()
    {
        using var f = new ListToolForm("Programi pri pokretanju",
            "Isključivanje radi isto kao u Task Manageru (program ostaje instaliran, samo se ne pokreće sam).",
            new[] { ("Naziv", 220), ("Status", 90), ("Komanda", 440), ("Izvor", 170) }, true);
        void Load()
        {
            var items = StartupItems().Select(it =>
            {
                var li = new ListViewItem(new[] { it.Name, it.Enabled ? "Uključen" : "Isključen", it.Cmd, it.Source }) { Tag = it, ToolTipText = it.Cmd };
                if (!it.Enabled) li.ForeColor = Theme.Muted;
                return li;
            }).ToList();
            f.SetItems(items);
            f.Status($"{items.Count} stavki · uključeno {items.Count(i => ((StartItem)i.Tag).Enabled)}");
        }
        void Toggle(bool en)
        {
            var sel = f.Checked.Select(i => (StartItem)i.Tag).ToList();
            if (sel.Count == 0) { f.Status("Ništa nije označeno.", Lvl.Warn); return; }
            if (sel.Any(x => !x.Hkcu) && !App.IsAdmin) { f.Status("Za stavke 'svi korisnici' treba administrator.", Lvl.Warn); }
            int ok = sel.Count(x => (x.Hkcu || App.IsAdmin) && SetStartup(x, en));
            Load();
            f.Status($"{(en ? "Uključeno" : "Isključeno")}: {ok}/{sel.Count}", ok == sel.Count ? Lvl.Good : Lvl.Warn);
        }
        f.AddButton("Isključi označene", BtnKind.Danger, () => Toggle(false));
        f.AddButton("Uključi označene", BtnKind.Secondary, () => Toggle(true));
        f.AddButton("Task Manager", BtnKind.Ghost, () => App.Launch("taskmgr.exe", "/0 /startup"));
        f.FinishBar();
        f.Shown += (s, e) => Load();
        f.ShowDialog(App.Main);
    }

    // ================================================================ BLOATWARE (Store aplikacije)
    static readonly (string pat, string name)[] AppxBloat =
    {
        ("king.com.", "Candy Crush / King igre"), ("Disney", "Disney+"), ("SpotifyAB", "Spotify (promo)"), ("Netflix", "Netflix (promo)"),
        ("TikTok", "TikTok"), ("Facebook", "Facebook"), ("Instagram", "Instagram"), ("Twitter", "Twitter/X"), ("AmazonVideo", "Prime Video"),
        ("Booking", "Booking.com"), ("ExpressVPN", "ExpressVPN"), ("McAfee", "McAfee"), ("Norton", "Norton"), ("LinkedIn", "LinkedIn"),
        ("Clipchamp", "Clipchamp"), ("Microsoft.BingNews", "Vijesti"), ("Microsoft.BingFinance", "Finansije"), ("Microsoft.BingSports", "Sport"),
        ("Microsoft.GetHelp", "Pomoć"), ("Microsoft.Getstarted", "Savjeti"), ("Microsoft.MicrosoftSolitaireCollection", "Solitaire"),
        ("Microsoft.People", "Osobe"), ("Microsoft.WindowsFeedbackHub", "Feedback Hub"), ("Microsoft.MixedReality.Portal", "Mixed Reality"),
        ("Microsoft.SkypeApp", "Skype"), ("Microsoft.MicrosoftOfficeHub", "Office (promo)"), ("MicrosoftTeams", "Teams (lični)"),
        ("Microsoft.549981C3F5F10", "Cortana"), ("Microsoft.Messaging", "Messaging"), ("Microsoft.OneConnect", "Mobile Plans"),
        ("Microsoft.Print3D", "Print 3D"), ("Microsoft.3DBuilder", "3D Builder"), ("Microsoft.Microsoft3DViewer", "3D Viewer"),
        ("Microsoft.Wallet", "Wallet"), ("Microsoft.PowerAutomateDesktop", "Power Automate"), ("Microsoft.ZuneVideo", "Filmovi i TV"),
        ("PricelinePartnerNetwork", "Booking.com"), ("5A894077", "McAfee"), ("BytedancePte", "TikTok"), ("Microsoft.BingSearch", "Bing pretraga"),
    };

    static string Ps(string script) =>
        "-NoProfile -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

    public static void RemoveBloat()
    {
        using var f = new ListToolForm("Uklanjanje bloatwarea (Store aplikacije)",
            "Označene su reklamne/probne aplikacije. Uklanjaju se i za nove korisnike (prije Sysprepa / predaje kupcu).",
            new[] { ("Aplikacija", 300), ("Opis", 200), ("Paket", 360), ("Verzija", 110) }, true);
        void Load()
        {
            f.Status("Učitavam listu aplikacija…");
            var t = new Thread(() =>
            {
                var (code, outp) = Shell.Run("powershell.exe", Ps(
                    "Get-AppxPackage | Where-Object { -not $_.IsFramework -and -not $_.NonRemovable -and $_.SignatureKind -ne 'System' } | " +
                    "ForEach-Object { $_.Name + '|' + $_.Version }"), 60000);
                var items = new List<ListViewItem>();
                foreach (var line in outp.Split('\n').Select(x => x.Trim()).Where(x => x.IndexOf('|') > 0))
                {
                    var p = line.Split('|'); string n = p[0];
                    var b = AppxBloat.FirstOrDefault(x => n.IndexOf(x.pat, StringComparison.OrdinalIgnoreCase) >= 0);
                    string friendly = b.name ?? Regex.Replace(n.IndexOf('.') > 0 ? n.Substring(n.IndexOf('.') + 1) : n, "([a-z])([A-Z])", "$1 $2");
                    var li = new ListViewItem(new[] { friendly, b.name != null ? "preporučeno ukloniti" : "", n, p.ElementAtOrDefault(1) ?? "" }) { Tag = n, Checked = b.name != null };
                    if (b.name != null) li.ForeColor = Theme.Warn;
                    items.Add(li);
                }
                try
                {
                    f.BeginInvoke((Action)(() =>
                    {
                        f.SetItems(items.OrderBy(i => i.Checked ? 0 : 1).ThenBy(i => i.Text));
                        f.Status(items.Count == 0 ? "Lista nije dostupna (PowerShell: " + code + ")" : $"{items.Count} aplikacija · {items.Count(i => i.Checked)} preporučeno za uklanjanje",
                            items.Count == 0 ? Lvl.Warn : Lvl.Muted);
                    }));
                }
                catch { }
            }) { IsBackground = true };
            t.Start();
        }
        f.AddButton("Ukloni označene", BtnKind.Danger, () =>
        {
            var sel = f.Checked.Select(i => (string)i.Tag).Distinct().ToList();
            if (sel.Count == 0) { f.Status("Ništa nije označeno.", Lvl.Warn); return; }
            if (!Confirm($"Ukloniti {sel.Count} aplikacija za sve korisnike?", "Bloatware", true)) return;
            if (!NeedAdmin("Bloatware")) return;
            string list = string.Join(",", sel.Select(x => "'" + x.Replace("'", "") + "'"));
            string script =
                "$ProgressPreference='SilentlyContinue'; foreach($n in @(" + list + ")) { Write-Output ('Uklanjam: ' + $n); " +
                "Get-AppxPackage -Name $n -AllUsers -ErrorAction SilentlyContinue | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue; " +
                "Get-AppxPackage -Name $n -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction SilentlyContinue; " +
                "Get-AppxProvisionedPackage -Online | Where-Object DisplayName -eq $n | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null }; " +
                "Write-Output ''; Write-Output 'Gotovo.'";
            CommandRunnerForm.Run("Uklanjanje aplikacija", "powershell.exe", Ps(script));
            Load();
        });
        f.AddButton("Označi preporučene", BtnKind.Ghost, () => { foreach (ListViewItem li in f.List.Items) li.Checked = li.SubItems[1].Text.Length > 0; });
        f.FinishBar();
        f.Shown += (s, e) => Load();
        f.ShowDialog(App.Main);
    }

    // ================================================================ SERVIS
    public static void BitLockerOff()
    {
        const string T = "Isključivanje BitLockera";
        if (!Confirm("Dešifrovati disk C: i trajno isključiti BitLocker?\n\nDešifrovanje radi u pozadini (5–60 min, laptop se može koristiti). Napredak: dugme \"BitLocker status\".", T)) return;
        if (!NeedAdmin(T)) return;
        CommandRunnerForm.Run(T, App.Sys32("manage-bde.exe"), "-off C:");
    }

    public static void BitLockerStatus()
    {
        if (!NeedAdmin("BitLocker status")) return;
        CommandRunnerForm.Run("BitLocker status", App.Sys32("manage-bde.exe"), "-status");
    }

    public static void SyncTime()
    {
        const string T = "Sinhronizacija sata";
        if (!NeedAdmin(T)) return;
        CommandRunnerForm.Run(T, "cmd.exe",
            "/d /c sc config w32time start= demand >nul & net start w32time 2>nul & w32tm /config /manualpeerlist:\"time.windows.com,0x9 pool.ntp.org,0x9\" /syncfromflags:manual /update " +
            "& w32tm /resync /force & echo. & echo Trenutno vrijeme: %date% %time%");
    }

    public static void TimeZoneSarajevo()
    {
        var (code, o) = Shell.Run(App.Sys32("tzutil.exe"), "/s \"Central Europe Standard Time\"", 10000);
        App.Main?.Toast(code == 0 ? "Vremenska zona: Sarajevo/Beograd/Zagreb (UTC+1)" : "Greška: " + o.Trim());
    }

    public static void NetworkReset()
    {
        const string T = "Reset mreže";
        if (!Confirm("Resetovati mrežne postavke (Winsock, TCP/IP, DNS keš)?\n\nKoristi se kad internet ne radi iako je WiFi povezan. Nakon toga treba restart.", T)) return;
        if (!NeedAdmin(T)) return;
        CommandRunnerForm.Run(T, "cmd.exe", "/d /c netsh winsock reset & netsh int ip reset & ipconfig /flushdns & echo. & echo Restartujte laptop da promjene stupe na snagu.");
    }

    public static void EnergyReport()
    {
        const string T = "Energetski izvještaj";
        if (!NeedAdmin(T)) return;
        Directory.CreateDirectory(AppPaths.ReportsDir);
        string p = Path.Combine(AppPaths.ReportsDir, $"energija_{DateTime.Now:yyyyMMdd_HHmm}.html");
        MessageBox.Show(App.Main, "Windows će 30 sekundi pratiti potrošnju i probleme sa spavanjem/napajanjem. Ne dirajte laptop za to vrijeme.", T);
        CommandRunnerForm.Run(T, App.Sys32("powercfg.exe"), $"/energy /output \"{p}\" /duration 30");
        if (File.Exists(p)) App.Launch(p);
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int mciSendString(string cmd, StringBuilder ret, int len, IntPtr cb);
    public static void EjectOptical()
    {
        int r = mciSendString("set cdaudio door open", null, 0, IntPtr.Zero);
        App.Main?.Toast(r == 0 ? "Optički uređaj otvoren." : "Optički uređaj nije pronađen.");
    }

    public static void ModelSpecs()
    {
        var h = App.Hw; if (h == null) return;
        string mfg = HwInfo.ShortMfg(h.Get("Manufacturer")), code = h.Get("ProductCode");
        string q = mfg == "Lenovo" && code.Length >= 4 ? $"psref {h.Get("ModelName")} {code.Substring(0, 4)}" : h.DisplayName + " specifications datasheet";
        App.Launch("https://www.google.com/search?q=" + Uri.EscapeDataString(q));
    }
}

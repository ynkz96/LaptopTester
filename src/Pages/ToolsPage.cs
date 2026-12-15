namespace LaptopTester;

/// <summary>Prozor koji pokreće komandu i prikazuje izlaz uživo (OEM kodna stranica).</summary>
class CommandRunnerForm : Form
{
    readonly TextBox _out = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = Theme.Mono, BackColor = Color.FromArgb(20, 24, 32), ForeColor = Color.FromArgb(220, 225, 235), BorderStyle = BorderStyle.None };
    readonly Label _state = Ui.Lbl("Pokrećem…", Theme.Bold);
    readonly UiButton _stop, _close;
    Process _p;

    public CommandRunnerForm(string title, string file, string args)
    {
        Text = title;
        Font = Theme.Base;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(Theme.S(900), Theme.S(560));
        Ui.FitToScreen(this);
        ShowInTaskbar = false;
        var bar = Ui.Flow(false, FlowDirection.RightToLeft); bar.Height = Theme.S(48); bar.Padding = new Padding(Theme.S(6));
        _close = new UiButton("Zatvori", BtnKind.Secondary, Close);
        _stop = new UiButton("Prekini", BtnKind.Danger, () => { try { if (_p != null && !_p.HasExited) _p.Kill(); } catch { } });
        bar.Controls.Add(_close); bar.Controls.Add(_stop);
        bar.Controls.Add(new UiButton("Kopiraj izlaz", BtnKind.Ghost, () => App.Copy(_out.Text)));
        var head = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(10)) };
        _state.Location = new Point(Theme.S(12), Theme.S(10));
        var cmd = Ui.Lbl("> " + file + " " + App.Redact(args), Theme.Small, Theme.Muted);
        cmd.Location = new Point(Theme.S(12), Theme.S(34));
        head.Controls.Add(_state); head.Controls.Add(cmd);
        Ui.AddFill(this, _out);
        Ui.AddTop(this, head, Theme.S(58));
        Ui.AddBottom(this, bar);
        Shown += (s, e) => Start(file, args);
        FormClosed += (s, e) => _p?.Dispose();
        FormClosing += (s, e) =>
        {
            if (_p != null && !_p.HasExited)
            {
                if (MessageBox.Show(this, "Komanda još radi. Prekinuti je?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) { e.Cancel = true; return; }
                try { _p.Kill(); } catch { }
            }
        };
    }

    void Append(string s)
    {
        if (IsDisposed || s == null) return;
        if (InvokeRequired) { try { BeginInvoke((Action)(() => Append(s))); } catch { } return; }
        _out.AppendText(App.Redact(s).Replace("\r", "") .Replace("\n", Environment.NewLine) + Environment.NewLine);
    }

    void Start(string file, string args)
    {
        try
        {
            var enc = Shell.OemEncoding();
            _p = new Process
            {
                StartInfo = new ProcessStartInfo(App.SystemTool(file), args)
                {
                    WorkingDirectory = Environment.SystemDirectory, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = enc, StandardErrorEncoding = enc
                },
                EnableRaisingEvents = true
            };
            _p.OutputDataReceived += (s, e) => Append(e.Data);
            _p.ErrorDataReceived += (s, e) => Append(e.Data);
            _p.Exited += (s, e) =>
            {
                int code = -1; try { code = _p.ExitCode; } catch { }
                if (IsDisposed) return;
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        _state.Text = code == 0 ? "✔ Završeno uspješno" : $"Završeno (kod {code})";
                        _state.ForeColor = code == 0 ? Theme.Ok : Theme.Warn;
                        _stop.Enabled = false;
                    }));
                }
                catch { }
            };
            _p.Start();
            _p.BeginOutputReadLine(); _p.BeginErrorReadLine();
            _state.Text = "Radi… (ne zatvarajte prozor)";
        }
        catch (Exception ex)
        {
            _p?.Dispose(); _p = null;
            _state.Text = "Greška: " + ex.Message; _state.ForeColor = Theme.Fail;
            _stop.Enabled = false;
        }
    }

    public static void Run(string title, string file, string args)
    {
        using var f = new CommandRunnerForm(title, file, args);
        f.ShowDialog(App.Main);
    }
}

class ToolsPage : Page
{
    readonly MasonryPanel _flow = new() { BackColor = Theme.Bg };

    readonly List<(ToolCard card, string title, ButtonGrid flow)> _groups = new();
    readonly Label _empty = Ui.Lbl("Nema odgovarajućih alata.", Theme.Base, Theme.Muted);

    public ToolsPage()
    {
        Subtitle = "Brzi pristup Windows alatima, drajverima i pripremi laptopa za prodaju";
        Ui.AddFill(this, _flow);

        var bar = Ui.Flow();
        var filter = Ui.Text("Pronađi alat ili grupu…");
        filter.Width = Theme.S(280);
        filter.Margin = new Padding(0, Theme.S(6), Theme.S(6), 0);
        filter.TextChanged += (s, e) => Filter(filter.Text.Trim());
        filter.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { filter.Clear(); e.SuppressKeyPress = true; } };
        bar.Controls.Add(filter);
        bar.Controls.Add(new UiButton("Očisti filter", BtnKind.Ghost, filter.Clear));
        var legend = Ui.Lbl("↗  potreban internet", Theme.SmallBold, Theme.Accent);
        legend.Margin = new Padding(Theme.S(12), Theme.S(10), 0, 0);
        bar.Controls.Add(legend);
        Ui.AddTop(this, bar, Theme.S(46));

        Group("Drajveri", "nedostajući drajveri • USB folder po modelu • Windows Update • alat proizvođača", new (string, Action)[]
        {
            ("Nedostajući drajveri", DriverForm.ShowTool),
            ("Alat proizvođača ↗", () => DriverTools.VendorTool(App.Main)),
            ("Izvezi drajvere na USB", ExportDrivers),
            ("Instaliraj sve s USB-a", InstallDrivers),
            ("Otvori folder Drajveri", () => { Directory.CreateDirectory(AppPaths.DriversDir); App.OpenFolder(AppPaths.DriversDir); }),
            ("Skeniraj promjene hardvera", () => RunCmd("Skeniranje hardvera", "pnputil.exe", "/scan-devices", true)),
        }, "Nedostajući drajveri");

        Group("Vanjski alati", "Massgrave i Chris Titus WinUtil • potvrda prije pokretanja", new (string, Action)[]
        {
            ("Massgrave (MAS) ↗", () => OnlineTools.Open(OnlineTools.Tool.Mas)),
            ("Chris Titus (CTT WinUtil) ↗", () => OnlineTools.Open(OnlineTools.Tool.WinUtil))
        });

        Group("Windows licenca", "legalna aktivacija – OEM ključ upisan u BIOS ili kupljeni ključ", new (string, Action)[]
        {
            ("Aktiviraj ključem iz BIOS-a ↗", ServiceTools.ActivateOem),
            ("Unesi ključ proizvoda ↗", ServiceTools.EnterKey),
            ("Status licence (slmgr)", ServiceTools.LicenseStatus),
            ("Kopiraj OEM ključ", ServiceTools.CopyOemKey),
            ("Postavke aktivacije", () => App.Launch("ms-settings:activation")),
            ("Promijeni ključ (changepk)", () => App.Launch(App.Sys32("changepk.exe"), "", true)),
        });

        Group("Programi i bloatware", "deinstalacija, programi pri pokretanju, reklamne aplikacije", new (string, Action)[]
        {
            ("Instalirani programi", ServiceTools.InstalledPrograms),
            ("Programi pri pokretanju", ServiceTools.StartupPrograms),
            ("Ukloni bloatware (Store)", ServiceTools.RemoveBloat),
            ("Instaliraj programe…", () => App.Main.GoTo<SoftwarePage>()),
        });

        Group("Prodaja i proizvođač", "naljepnica s barkodom, tekst za oglas, garancija i drajveri", new (string, Action)[]
        {
            ("Izvještaj za kupca", CustomerReport.Save),
            ("Naljepnica (barkod S/N)", LabelBuilder.OpenLabel),
            ("Tekst za oglas (OLX)", LabelBuilder.ShowAd),
            ("Garancija (po S/N) ↗", () => Vendor.OpenWarranty(App.Hw)),
            ("Drajveri proizvođača ↗", () => Vendor.OpenDrivers(App.Hw)),
            ("Specifikacija modela ↗", ServiceTools.ModelSpecs),
            ("Kopiraj sažetak", () => { if (App.Hw != null) { App.Copy(ReportBuilder.Summary(App.Hw)); App.Main.Toast("Sažetak kopiran."); } }),
        });

        Group("Windows alati", "sistemski alati za dijagnostiku", new (string, Action)[]
        {
            ("Upravitelj uređaja", () => App.Launch("devmgmt.msc")),
            ("Upravljanje diskovima", () => App.Launch("diskmgmt.msc")),
            ("Informacije o sistemu", () => App.Launch("msinfo32.exe")),
            ("DirectX dijagnostika", () => App.Launch("dxdiag.exe")),
            ("Task Manager", () => App.Launch("taskmgr.exe")),
            ("Preglednik događaja", () => App.Launch("eventvwr.msc")),
            ("Monitor pouzdanosti", () => App.Launch("perfmon.exe", "/rel")),
            ("Servisi", () => App.Launch("services.msc")),
            ("Programi i značajke", () => App.Launch("appwiz.cpl")),
            ("Kontrolna ploča", () => App.Launch("control.exe")),
            ("Komandna linija (admin)", () => App.Launch("cmd.exe", "", true)),
            ("PowerShell (admin)", () => App.Launch("powershell.exe", "", true)),
        });

        Group("Windows postavke", "direktni linkovi na postavke", new (string, Action)[]
        {
            ("Windows Update ↗", () => App.Launch("ms-settings:windowsupdate")),
            ("Aktivacija", () => App.Launch("ms-settings:activation")),
            ("Ekran", () => App.Launch("ms-settings:display")),
            ("Zvuk (klasično)", () => App.Launch("mmsys.cpl")),
            ("Bluetooth", () => App.Launch("ms-settings:bluetooth")),
            ("Opcije napajanja", () => App.Launch("powercfg.cpl")),
            ("Privatnost: kamera", () => App.Launch("ms-settings:privacy-webcam")),
            ("Privatnost: mikrofon", () => App.Launch("ms-settings:privacy-microphone")),
            ("Windows sigurnost", () => App.Launch("windowsdefender:")),
            ("Datum i vrijeme", () => App.Launch("ms-settings:dateandtime")),
            ("Jezik i tastatura", () => App.Launch("ms-settings:regionlanguage")),
            ("Mrežne konekcije", () => App.Launch("ncpa.cpl")),
        });

        Group("Priprema za prodaju", "čišćenje i provjere prije predaje kupcu", new (string, Action)[]
        {
            ("Očisti TEMP fajlove", CleanTemp),
            ("Isprazni koš za smeće", EmptyBin),
            ("Čišćenje diska (cleanmgr)", () => App.Launch("cleanmgr.exe")),
            ("Provjera sistemskih fajlova (SFC)", () => App.Launch("cmd.exe", "/d /k sfc /scannow", true)),
            ("DISM popravak slike ↗", () => App.Launch("cmd.exe", "/d /k DISM /Online /Cleanup-Image /RestoreHealth", true)),
            ("Provjera memorije (restart)", () => App.Launch("mdsched.exe")),
            ("Resetuj ovaj PC", () => App.Launch("systemreset.exe", "", true)),
            ("Sysprep → OOBE i ugasi", Sysprep),
        });

        Group("Servis i popravke", "BitLocker, sat, mreža, napajanje", new (string, Action)[]
        {
            ("Isključi BitLocker (C:)", ServiceTools.BitLockerOff),
            ("BitLocker status", ServiceTools.BitLockerStatus),
            ("Sinhronizuj sat (internet) ↗", ServiceTools.SyncTime),
            ("Vremenska zona: Sarajevo", ServiceTools.TimeZoneSarajevo),
            ("Reset mreže (Winsock/IP)", ServiceTools.NetworkReset),
            ("Energetski izvještaj (30 s)", ServiceTools.EnergyReport),
            ("Posao/škola (Entra, MDM)", () => App.Launch("ms-settings:workplace")),
            ("Izbaci optički disk", ServiceTools.EjectOptical),
        });

        Group("Pokretanje / BIOS", "restart direktno u BIOS/UEFI ili napredno pokretanje", new (string, Action)[]
        {
            ("Restart u BIOS/UEFI", () => Restart("/r /fw /t 0", "Laptop će se odmah restartovati u BIOS/UEFI postavke.")),
            ("Napredno pokretanje", () => Restart("/r /o /t 0", "Laptop će se odmah restartovati u napredne opcije pokretanja (WinRE).")),
            ("Ugasi laptop", () => Restart("/s /t 0", "Laptop će se odmah ugasiti.")),
            ("Restart", () => Restart("/r /t 0", "Laptop će se odmah restartovati.")),
        });

        Group("Program", "izvještaji, dnevnik i postavke", new (string, Action)[]
        {
            ("Otvori folder izvještaja", () => { Directory.CreateDirectory(AppPaths.ReportsDir); App.OpenFolder(AppPaths.ReportsDir); }),
            ("Otvori inventar.csv", OpenInventory),
            ("Izvještaj baterije (powercfg)", BatteryPage.GenerateReport),
            ("Dnevnik grešaka", ShowLog),
            ("Postavke programa", ShowSettings),
            ("O programu", About),
        });
        _flow.Controls.Add(_empty);
        _flow.SetShown(_empty, false);
    }

    internal void Filter(string query)
    {
        bool Match(string s) => s.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        _flow.SuspendLayout();
        try
        {
            _flow.AutoScrollPosition = Point.Empty;
            int total = 0;
            foreach (var (card, title, flow) in _groups)
            {
                int count = 0;
                foreach (Control b in flow.Controls)
                {
                    bool show = Match(title) || Match(b.Text);
                    flow.SetShown(b, show);
                    if (show) count++;
                }
                _flow.SetShown(card, count > 0);
                total += count;
            }
            _flow.SetShown(_empty, total == 0);
        }
        finally { _flow.ResumeLayout(true); }
    }

    void Group(string title, string sub, (string text, Action act)[] items, string primary = null)
    {
        var c = new ToolCard(title, sub);
        foreach (var (text, act) in items)
        {
            var b = new UiButton(text, text == primary ? BtnKind.Primary : BtnKind.Secondary, () =>
            {
                try { act(); } catch (Exception ex) { Log.Write("Alat '" + text + "': " + ex); App.Main.Toast("Greška: " + ex.Message); }
            })
            { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty, MinimumSize = Size.Empty }; // visinu određuje ButtonGrid.RowHeight
            _tip.SetToolTip(b, text);
            c.Grid.Controls.Add(b);
        }
        _groups.Add((c, title, c.Grid));
        _flow.Controls.Add(c);
    }

    readonly ToolTip _tip = new() { InitialDelay = 600 };

    static void RunCmd(string title, string file, string args, bool needAdmin)
    {
        if (needAdmin && !App.IsAdmin)
        {
            if (MessageBox.Show(App.Main, "Ova operacija zahtijeva administratorska prava.\n\nPokrenuti program ponovo kao administrator?", title, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                App.RestartAsAdmin();
            return;
        }
        CommandRunnerForm.Run(title, file, args);
    }

    static string ModelFolderName() => DriverTools.ModelFolderName();

    void ExportDrivers()
    {
        string dir = Path.Combine(AppPaths.DriversDir, ModelFolderName());
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
        {
            if (MessageBox.Show(App.Main, $"Folder već postoji:\n{dir}\n\nPrepisati/dopuniti drajvere u njemu?", "Izvoz drajvera", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        }
        else if (MessageBox.Show(App.Main, $"Svi instalirani (third-party) drajveri biće izvezeni u:\n{dir}\n\nOvo može potrajati nekoliko minuta i zauzeti 0,5–3 GB. Nastaviti?", "Izvoz drajvera", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { Directory.CreateDirectory(dir); } catch (Exception ex) { MessageBox.Show(App.Main, "Ne mogu kreirati folder: " + ex.Message); return; }
        RunCmd("Izvoz drajvera", "pnputil.exe", $"/export-driver * \"{dir}\"", true);
    }

    void InstallDrivers()
    {
        Directory.CreateDirectory(AppPaths.DriversDir);
        string suggested = Path.Combine(AppPaths.DriversDir, ModelFolderName());
        string dir = null;
        if (Directory.Exists(suggested) && Directory.EnumerateFiles(suggested, "*.inf", SearchOption.AllDirectories).Any())
        {
            var r = MessageBox.Show(App.Main, $"Pronađeni drajveri za ovaj model:\n{suggested}\n\nInstalirati ih? (Ne = izaberi drugi folder)", "Instalacija drajvera", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return;
            if (r == DialogResult.Yes) dir = suggested;
        }
        if (dir == null)
        {
            using var fb = new FolderBrowserDialog { Description = "Izaberite folder s drajverima (.inf, pretražuju se i podfolderi)", SelectedPath = AppPaths.DriversDir, ShowNewFolderButton = false };
            if (fb.ShowDialog(App.Main) != DialogResult.OK) return;
            dir = fb.SelectedPath;
        }
        RunCmd("Instalacija drajvera", "pnputil.exe", $"/add-driver \"{Path.Combine(dir, "*.inf")}\" /subdirs /install", true);
    }

    static bool ConfirmDelete(string text) => MessageBox.Show(App.Main, text, "Potvrda brisanja",
        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    async void CleanTemp()
    {
        var roots = new[] { Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp") }
            .Select(p => Path.GetFullPath(p).TrimEnd('\\')).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(p => Path.GetFileName(p).Equals("Temp", StringComparison.OrdinalIgnoreCase) ||
                        Path.GetFileName(p).Equals("Tmp", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (roots.Length == 0 || !ConfirmDelete("Trajno obrisati privremene fajlove starije od 24 sata?\n\n" + string.Join("\n", roots))) return;
        long freed = 0; int files = 0, skipped = 0;
        var cutoff = DateTime.UtcNow.AddDays(-1);
        void Clean(DirectoryInfo dir)
        {
            try
            {
                if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) { skipped++; return; }
                foreach (var item in dir.EnumerateFileSystemInfos())
                {
                    try
                    {
                        if ((item.Attributes & FileAttributes.ReparsePoint) != 0) { skipped++; continue; }
                        if (item is DirectoryInfo sub) { Clean(sub); continue; }
                        if (item.LastWriteTimeUtc >= cutoff) { skipped++; continue; }
                        long len = ((FileInfo)item).Length;
                        item.Delete(); freed += len; files++;
                    }
                    catch { skipped++; }
                }
            }
            catch { skipped++; }
        }
        await Task.Run(() => { foreach (var p in roots) Clean(new DirectoryInfo(p)); });
        if (!IsDisposed) MessageBox.Show(App.Main, $"Obrisano {files} fajlova ({Ui.FmtBytes(freed)}).\nPreskočeno: {skipped}.", "Čišćenje TEMP", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    void EmptyBin()
    {
        if (!ConfirmDelete("Trajno isprazniti koš za smeće na svim diskovima?")) return;
        int hr = Native.SHEmptyRecycleBin(App.Main.Handle, null, 0x1 | 0x2 | 0x4);
        App.Main.Toast(hr == 0 || hr == -2147418113 ? "Koš za smeće ispražnjen." : $"Koš: kod 0x{hr:X8}");
    }

    void Sysprep()
    {
        string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "Sysprep", "sysprep.exe");
        if (MessageBox.Show(App.Main,
            "Sysprep će pripremiti Windows za novog korisnika (OOBE – pri sljedećem paljenju kupac kreira svoj nalog) i UGASITI laptop.\n\n" +
            "• Prije toga spremite izvještaj!\n• Lokalni korisnički nalozi ostaju, ali se postavke resetuju.\n\nNastaviti?",
            "Sysprep → OOBE", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        if (MessageBox.Show(App.Main, "Jeste li sigurni? Laptop će se ugasiti nakon pripreme.", "Potvrda", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        Session.Save();
        if (!App.Launch(exe, "/oobe /shutdown", true)) MessageBox.Show(App.Main, "Sysprep nije pokrenut.", "Sysprep");
    }

    void Restart(string args, string msg)
    {
        if (MessageBox.Show(App.Main, msg + "\n\nNespremljeni podaci u drugim programima biće izgubljeni. Nastaviti?", "Potvrda", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        Session.Save();
        var (code, output) = Shell.Run(App.Sys32("shutdown.exe"), args, 10000);
        if (code != 0) MessageBox.Show(App.Main, "Greška (" + code + "): " + output + (args.Contains("/fw") ? "\n\nNapomena: restart u BIOS radi samo na UEFI sistemima i zahtijeva admin prava." : ""), "Restart");
    }

    void OpenInventory()
    {
        string f = Path.Combine(AppPaths.ReportsDir, "inventar.csv");
        if (File.Exists(f)) App.Launch(f);
        else MessageBox.Show(App.Main, "inventar.csv još ne postoji – kreira se pri prvom spremanju izvještaja (ako je uključen CSV format).", "Inventar");
    }

    static void ShowLog()
    {
        using var f = new Form { Text = "Dnevnik grešaka / događaja", Size = new Size(Theme.S(900), Theme.S(520)), StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, Font = Theme.Base };
        Ui.FitToScreen(f);
        var tb = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = Theme.Mono, Text = Log.All(), BackColor = Color.White };
        var bar = Ui.Flow(false, FlowDirection.RightToLeft); bar.Height = Theme.S(46); bar.Padding = new Padding(Theme.S(6));
        bar.Controls.Add(new UiButton("Zatvori", BtnKind.Secondary, f.Close));
        bar.Controls.Add(new UiButton("Kopiraj", BtnKind.Ghost, () => App.Copy(tb.Text)));
        bar.Controls.Add(new UiButton("Spremi u fajl", BtnKind.Ghost, () =>
        {
            try
            {
                Directory.CreateDirectory(AppPaths.ReportsDir);
                string p = Path.Combine(AppPaths.ReportsDir, $"dnevnik_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
                File.WriteAllText(p, tb.Text, new UTF8Encoding(true));
                App.Main.Toast("Dnevnik spremljen: " + p);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }));
        Ui.AddFill(f, tb);
        Ui.AddBottom(f, bar);
        f.ShowDialog(App.Main);
    }

    static void ShowSettings()
    {
        using var f = new Form { Text = "Postavke", StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, Font = Theme.Base, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var wa = Screen.FromControl(App.Main).WorkingArea;
        f.ClientSize = new Size(Math.Min(Theme.S(560), wa.Width - Theme.S(40)), Math.Min(Theme.S(470), wa.Height - Theme.S(60)));
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(Theme.S(14)), AutoScroll = true };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(190)));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Control Row(string label, Control c)
        {
            var l = Ui.Lbl(label, Theme.Base, Theme.Muted); l.Margin = new Padding(0, Theme.S(8), 0, Theme.S(4));
            c.Margin = new Padding(0, Theme.S(4), 0, Theme.S(4));
            t.Controls.Add(l); t.Controls.Add(c);
            return c;
        }
        var tech = Ui.Text("ime i prezime"); tech.Text = Settings.Technician; tech.Width = Theme.S(280);
        Row("Tehničar:", tech);
        Row("Profil modela:", Ui.Lbl(Settings.ProfileName, Theme.SmallBold, Theme.Accent));
        var sep = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Theme.S(280) };
        sep.Items.AddRange(new object[] { "; (tačka-zarez – Excel BiH/EU)", ", (zarez – Excel US)", "TAB" });
        sep.SelectedIndex = Settings.CsvSeparator == "," ? 1 : Settings.CsvSeparator == "\t" ? 2 : 0;
        Row("CSV separator:", sep);
        var iso = new CheckBox { Text = "ISO raspored (BiH/EU, velika Enter tipka)", Checked = Settings.KeyboardIso, AutoSize = true };
        Row("Tastatura:", iso);
        var num = new CheckBox { Text = "Prikaži numerički blok (15\"+ laptopi)", Checked = Settings.KeyboardNumpad, AutoSize = true };
        Row("", num);
        var open = new CheckBox { Text = "Otvori HTML izvještaj nakon spremanja", Checked = Settings.OpenAfterSave, AutoSize = true };
        Row("Izvještaj:", open);
        var awake = new CheckBox { Text = "Spriječi spavanje dok program radi", Checked = Settings.KeepAwake, AutoSize = true };
        Row("Napajanje:", awake);
        // Veličina prikaza (UiZoom): 100 = automatski prema ekranu (uz smanjenje na malim ekranima)
        var zooms = new List<int> { 100, 80, 90, 110, 125, 150 };
        if (!zooms.Contains(Settings.UiZoom)) zooms.Add(Settings.UiZoom);
        var zoom = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Theme.S(280) };
        foreach (var z in zooms) zoom.Items.Add(z == 100 ? "Automatski (prema ekranu)" : z + " %");
        zoom.SelectedIndex = zooms.IndexOf(Settings.UiZoom);
        Row("Veličina prikaza:", zoom);
        Row("", Ui.Lbl("manje = više stane na ekran · primjenjuje se nakon ponovnog pokretanja", Theme.Small, Theme.Muted));
        var paths = Ui.Lbl("Izvještaji: " + AppPaths.ReportsDir + "\nDrajveri: " + AppPaths.DriversDir + "\nPostavke: " + AppPaths.SettingsFile, Theme.Small, Theme.Muted);
        Row("Folderi:", paths);
        var bar = Ui.Flow(false, FlowDirection.RightToLeft); bar.Height = Theme.S(48); bar.Padding = new Padding(Theme.S(6));
        bar.Controls.Add(new UiButton("Spremi", BtnKind.Primary, () =>
        {
            Settings.Technician = tech.Text.Trim();
            Settings.CsvSeparator = sep.SelectedIndex == 1 ? "," : sep.SelectedIndex == 2 ? "\t" : ";";
            Settings.KeyboardIso = iso.Checked; Settings.KeyboardNumpad = num.Checked;
            Settings.OpenAfterSave = open.Checked;
            Settings.KeepAwake = awake.Checked; App.SetKeepAwake(awake.Checked);
            int newZoom = zooms[Math.Max(0, zoom.SelectedIndex)];
            bool zoomChanged = newZoom != Settings.UiZoom;
            Settings.UiZoom = newZoom;
            Settings.Save();
            App.Main.Report?.LoadMeta();
            f.Close();
            if (zoomChanged && MessageBox.Show(App.Main, "Nova veličina prikaza se primjenjuje nakon ponovnog pokretanja programa.\n\n" +
                    "Pokrenuti program ponovo sada? Rezultati testova i podaci o prijemu ostaju sačuvani.",
                    "Veličina prikaza", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                Program.RestartRequested = true;
                App.Main.Close();
                if (!App.Main.IsDisposed && App.Main.Visible) Program.RestartRequested = false;   // zatvaranje otkazano (npr. test u toku)
            }
        }));
        bar.Controls.Add(new UiButton("Odustani", BtnKind.Secondary, f.Close));
        Ui.AddFill(f, t);
        Ui.AddBottom(f, bar);
        f.ShowDialog(App.Main);
    }

    static void About()
    {
        MessageBox.Show(App.Main,
            "LaptopTester " + Program.Version + "\n\nPrenosivi alat za iščitavanje konfiguracije, testiranje i inventar laptopa.\n" +
            "Radi bez instalacije (.NET Framework 4.7.2+ ugrađen u Windows 10/11).\n\n" +
            "Prečice: Ctrl+S spremi izvještaj · F5 ponovo iščitaj · Ctrl+1…9 stranice\n\n" +
            "Folder programa: " + AppPaths.ExeDir,
            "O programu", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}

/// <summary>Kartica s grupom alata: dugmad u mreži čija širina ovisi o tekstu (vidi ButtonGrid).</summary>
class ToolCard : Card
{
    public readonly ButtonGrid Grid = new();
    public ToolCard(string title, string sub) : base(title, sub)
    {
        Padding = new Padding(Theme.S(14), Theme.S(10), Theme.S(14), Theme.S(12));
        Margin = Padding.Empty;
        Ui.AddFill(this, Grid);
    }
    Control Head => Controls.Cast<Control>().FirstOrDefault(c => c != Grid && c.Dock == DockStyle.Top);
    /// <summary>Visina kartice za zadanu širinu (koliko redova dugmadi treba).</summary>
    public int HeightFor(int width) => Padding.Vertical + (Head?.Height ?? 0) + Grid.HeightFor(width - Padding.Horizontal);
    /// <summary>Najmanja razumna širina: dvije kolone dugmadi.</summary>
    public int MinWidth => Padding.Horizontal + 2 * Grid.CellWidth + Grid.Gap;
}

/// <summary>Dugmad u kolonama jednake širine. Širina ćelije = najduži tekst na stranici (ograničeno),
/// visina = visina fonta + razmak – zato raspored izgleda isto na 100–200 % skaliranja.</summary>
class ButtonGrid : Panel
{
    public static int SharedCell;   // ista širina ćelije u svim karticama – kolone se poravnaju
    public int Gap => Theme.S(6);
    public int RowHeight => Math.Max(Theme.S(32), Theme.LineHeight(Theme.Base) + Theme.S(14));
    public int CellWidth
    {
        get
        {
            if (SharedCell > 0) return SharedCell;
            int w = Controls.Cast<Control>().Select(b => TextRenderer.MeasureText(b.Text, b.Font).Width).DefaultIfEmpty(0).Max();
            return Math.Max(Theme.S(150), Math.Min(Theme.S(250), w + Theme.S(28)));
        }
    }
    public ButtonGrid() { BackColor = Color.Transparent; Margin = Padding.Empty; Dock = DockStyle.Fill; }
    // Stanje filtera pamtimo sami: Control.Visible vraća false dok je stranica sakrivena,
    // pa bi raspored napravljen dok se gleda druga stranica izgubio sva dugmad.
    readonly HashSet<Control> _off = new();
    public void SetShown(Control c, bool show) { c.Visible = show; if (show) _off.Remove(c); else _off.Add(c); }
    int ShownCount => Controls.Cast<Control>().Count(c => !_off.Contains(c));
    public int Columns(int width) => Math.Max(1, Math.Min(Math.Max(1, ShownCount), (width + Gap) / (CellWidth + Gap)));
    public int HeightFor(int width)
    {
        int n = ShownCount; if (n == 0) return 0;
        int rows = (n + Columns(width) - 1) / Columns(width);
        return rows * RowHeight + (rows - 1) * Gap;
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int W = ClientSize.Width; if (W < 10) return;
        int cols = Columns(W), cw = (W - (cols - 1) * Gap) / cols, i = 0;
        foreach (Control b in Controls)
        {
            if (_off.Contains(b)) continue;
            int c = i % cols, r = i / cols;
            int x = c * (cw + Gap);
            b.SetBounds(x, r * (RowHeight + Gap), c == cols - 1 ? W - x : cw, RowHeight);
            i++;
        }
    }
}

/// <summary>Kartice u kolonama: broj kolona prema širini prozora, kartice se rastegnu na širinu kolone,
/// a svaka ide u trenutno najkraću kolonu – nema praznina ni vodoravno ni okomito.</summary>
class MasonryPanel : Panel
{
    bool _busy;
    readonly HashSet<Control> _off = new();
    public MasonryPanel() { AutoScroll = true; DoubleBuffered = true; }
    /// <summary>Prikaži/sakrij karticu (filter). Ne oslanjati se na Control.Visible – vidi ButtonGrid.SetShown.</summary>
    public void SetShown(Control c, bool show) { c.Visible = show; if (show) _off.Remove(c); else _off.Add(c); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_busy) return;
        _busy = true;
        try
        {
            var items = Controls.Cast<Control>().Where(c => !_off.Contains(c)).ToList();
            if (items.Count == 0) { AutoScrollMinSize = Size.Empty; return; }
            int gap = Theme.S(12);
            int W = Ui.ContentWidth(this) - Padding.Horizontal - 1;
            var cards = items.OfType<ToolCard>().ToList();
            if (ButtonGrid.SharedCell == 0 && cards.Count > 0)
            {
                ButtonGrid.SharedCell = 0;
                ButtonGrid.SharedCell = cards.Max(c => c.Grid.CellWidth);
            }
            int minW = cards.Count > 0 ? cards.Max(c => c.MinWidth) : items.Max(c => c.Width);
            int cols = Math.Max(1, Math.Min(items.Count, (W + gap) / (minW + gap)));
            int colW = (W - (cols - 1) * gap) / cols;
            var h = new int[cols];
            var sp = AutoScrollPosition;
            foreach (var c in items)
            {
                int col = Array.IndexOf(h, h.Min());
                int x = Padding.Left + col * (colW + gap);
                int ch = c is ToolCard tc ? tc.HeightFor(colW) : c.Height;
                c.SetBounds(x + sp.X, Padding.Top + h[col] + sp.Y, c is ToolCard ? colW : Math.Min(c.Width, colW), ch);
                h[col] += ch + gap;
            }
            int total = h.Max() - gap + Padding.Vertical;
            var min = total > ClientSize.Height ? new Size(0, total) : Size.Empty;
            if (AutoScrollMinSize != min) AutoScrollMinSize = min;
        }
        finally { _busy = false; }
    }
}

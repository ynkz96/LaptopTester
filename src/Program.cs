namespace LaptopTester;

static class Program
{
    public const string Version = "1.3.1";

    [STAThread]
    static void Main()
    {
        try { Native.SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => ShowError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowError(e.ExceptionObject as Exception);
        try { System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12; } catch { }

        AppPaths.Init();
        Settings.Load();
        Theme.Init();
        App.SetKeepAwake(Settings.KeepAwake);
        Application.Run(new MainForm());
        App.SetKeepAwake(false);
        if (RestartRequested)
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = false, WorkingDirectory = AppPaths.ExeDir }); } catch (Exception ex) { Log.Write("Ponovno pokretanje: " + ex.Message); }
    }

    /// <summary>Postavlja se kad korisnik promijeni veličinu prikaza i odabere ponovno pokretanje.</summary>
    public static bool RestartRequested;

    static int _errCount;
    public static void ShowError(Exception ex)
    {
        if (ex == null) return;
        Log.Write("GREŠKA: " + ex);
        if (Interlocked.Increment(ref _errCount) > 5) return; // ne zatrpavaj korisnika
        try
        {
            MessageBox.Show("Došlo je do neočekivane greške:\n\n" + ex.Message +
                "\n\nProgram nastavlja raditi. Detalji su u dnevniku (Alati → Dnevnik grešaka).",
                "LaptopTester", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch { }
    }
}

/// <summary>Sve putanje su relativne na folder iz kojeg je pokrenut .exe (USB), uz fallback na Dokumente.</summary>
static class AppPaths
{
    public static string ExeDir = "";
    public static string ReportsDir = "";
    public static string DriversDir = "";
    public static string SessionsDir = "";
    public static string SettingsFile = "";
    public static bool PortableWritable;

    public static void Init()
    {
        ExeDir = Path.GetDirectoryName(Application.ExecutablePath) ?? Environment.CurrentDirectory;
        PortableWritable = CanWrite(ExeDir);
        string baseDir = PortableWritable ? ExeDir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LaptopTester");
        ReportsDir = Path.Combine(baseDir, "Izvjestaji");
        DriversDir = Path.Combine(baseDir, "Drajveri");
        SessionsDir = Path.Combine(ReportsDir, ".sesije");
        SettingsFile = Path.Combine(baseDir, "LaptopTester.ini");
        try { Directory.CreateDirectory(ReportsDir); } catch { }
    }

    static bool CanWrite(string dir)
    {
        try
        {
            string f = Path.Combine(dir, ".lt_write_test_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            using var test = new FileStream(f, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            test.WriteByte(1);
            test.Flush();
            return true;
        }
        catch { return false; }
    }

    public static string Safe(string s, int max = 60)
    {
        if (string.IsNullOrWhiteSpace(s)) return "nepoznato";
        var sb = new StringBuilder();
        foreach (char c in s.Trim())
        {
            if (Path.GetInvalidFileNameChars().Contains(c) || c == ' ') sb.Append('_');
            else sb.Append(c);
        }
        string r = sb.ToString();
        while (r.Contains("__")) r = r.Replace("__", "_");
        r = r.Trim('_', '.');
        return r.Length > max ? r.Substring(0, max) : (r.Length == 0 ? "nepoznato" : r);
    }
}

/// <summary>Jednostavne postavke u INI fajlu pored .exe.</summary>
static class Settings
{
    public static string Technician = "";
    public static string CsvSeparator = ";";
    public static bool FmtTxt = true, FmtHtml = true, FmtJson = false, FmtCsv = true;
    public static bool KeepAwake = true;
    public static bool KeyboardIso = true;
    public static bool KeyboardNumpad = false;
    public static bool OpenAfterSave = false;
    /// <summary>Veličina prikaza u % (80–150) povrh Windows skaliranja. 100 = automatski: kao Windows, a na premalom ekranu
    /// se sve proporcionalno smanji da stane (Theme.AutoFit). Primjenjuje se nakon ponovnog pokretanja.</summary>
    public static int UiZoom = 100;
    public static List<string> ManualChecks = new()
    {
        "Kućište i kozmetika", "Šarke ekrana", "Pozadinsko osvjetljenje tastature", "LED indikatori",
        "Čitač otiska prsta", "Ventilator (buka)", "Fn tipke (svjetlina/zvuk)", "Originalni punjač"
    };
    /// <summary>Format: "Naziv:TIP", TIP = USB, USBC, HDMI, LAN, SD, AUDIO, PWR, OTHER</summary>
    public static List<string> Ports = new()
    {
        "USB-A lijevo:USB", "USB-A desno:USB", "USB-C / Thunderbolt:USBC", "HDMI:HDMI",
        "LAN (RJ45):LAN", "SD čitač kartica:SD", "Audio 3.5 mm:AUDIO", "Punjač / DC ulaz:PWR"
    };

    static string _profilePath, _defaults;
    public static string ProfileName { get; private set; } = "Opće postavke";
    static string Layout() => string.Join(Environment.NewLine, new[]
    {
        "TastaturaISO=" + (KeyboardIso ? 1 : 0), "TastaturaNumpad=" + (KeyboardNumpad ? 1 : 0),
        "RucneProvjere=" + string.Join("|", ManualChecks), "Portovi=" + string.Join("|", Ports)
    });

    static void ApplyLayout(string k, string v)
    {
        switch (k)
        {
            case "TastaturaISO": KeyboardIso = v == "1"; break;
            case "TastaturaNumpad": KeyboardNumpad = v == "1"; break;
            case "RucneProvjere": ManualChecks = Split(v); break;
            case "Portovi": Ports = Split(v); break;
        }
    }

    public static void SelectModel(HwInfo hw)
    {
        _defaults ??= Layout();
        _profilePath = null;
        ProfileName = "Opće postavke";
        void Apply(IEnumerable<string> lines)
        {
            foreach (var raw in lines)
            {
                int i = raw.IndexOf('=');
                if (i > 0) ApplyLayout(raw.Substring(0, i).Trim(), raw.Substring(i + 1).Trim());
            }
        }
        Apply(_defaults.Split('\n'));
        if (hw.Get("ModelName").Length == 0) return;
        try
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            string id = hw.Get("Manufacturer") + "\n" + hw.Get("ModelName");
            string hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(id)), 0, 6).Replace("-", "");
            string name = AppPaths.Safe(hw.DisplayName, 44) + "_" + hash + ".ini";
            string file = Path.Combine(Path.GetDirectoryName(AppPaths.SettingsFile), "Profili", name);
            string usb = Path.Combine(AppPaths.ExeDir, "Profili", name);
            if (File.Exists(file)) Apply(File.ReadAllLines(file));
            else if (File.Exists(usb)) Apply(File.ReadAllLines(usb));
            _profilePath = file;
            ProfileName = hw.DisplayName;
        }
        catch (Exception ex) { Log.Write("Profil modela: " + ex.Message); }
    }

    public static void Load()
    {
        try
        {
            if (!File.Exists(AppPaths.SettingsFile)) return;
            foreach (var raw in File.ReadAllLines(AppPaths.SettingsFile, Encoding.UTF8))
            {
                int i = raw.IndexOf('=');
                if (i <= 0 || raw.StartsWith("#")) continue;
                string k = raw.Substring(0, i).Trim(), v = raw.Substring(i + 1).Trim();
                switch (k)
                {
                    case "Tehnicar": Technician = v; break;
                    case "CsvSeparator": CsvSeparator = v == "TAB" || raw.EndsWith("\t") ? "\t" : v == "," ? "," : ";"; break;
                    case "FormatTxt": FmtTxt = v == "1"; break;
                    case "FormatHtml": FmtHtml = v == "1"; break;
                    case "FormatJson": FmtJson = v == "1"; break;
                    case "FormatCsv": FmtCsv = v == "1"; break;
                    case "SprijeciSpavanje": KeepAwake = v == "1"; break;
                    case "OtvoriNakonSpremanja": OpenAfterSave = v == "1"; break;
                    case "VelicinaPrikaza": if (int.TryParse(v.TrimEnd('%'), out var z)) UiZoom = Math.Max(80, Math.Min(150, z)); break;
                    default: ApplyLayout(k, v); break;
                }
            }
        }
        catch (Exception ex) { Log.Write("Postavke: " + ex.Message); }
    }

    static List<string> Split(string v) => v.Split('|').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

    public static void Save()
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("# LaptopTester postavke");
            sb.AppendLine("Tehnicar=" + Technician);
            sb.AppendLine("CsvSeparator=" + (CsvSeparator == "\t" ? "TAB" : CsvSeparator));
            sb.AppendLine("FormatTxt=" + (FmtTxt ? 1 : 0));
            sb.AppendLine("FormatHtml=" + (FmtHtml ? 1 : 0));
            sb.AppendLine("FormatJson=" + (FmtJson ? 1 : 0));
            sb.AppendLine("FormatCsv=" + (FmtCsv ? 1 : 0));
            sb.AppendLine("SprijeciSpavanje=" + (KeepAwake ? 1 : 0));
            sb.AppendLine("OtvoriNakonSpremanja=" + (OpenAfterSave ? 1 : 0));
            sb.AppendLine("VelicinaPrikaza=" + UiZoom);
            sb.AppendLine(_profilePath == null ? Layout() : _defaults);
            if (_profilePath != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_profilePath));
                File.WriteAllText(_profilePath, Layout(), new UTF8Encoding(false));
            }
            File.WriteAllText(AppPaths.SettingsFile, sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception ex) { Log.Write("Spremanje postavki: " + ex.Message); }
    }
}

static class Log
{
    public static readonly List<string> Lines = new();
    public static void Write(string s)
    {
        lock (Lines)
        {
            Lines.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + App.Redact(s));
            if (Lines.Count > 2000) Lines.RemoveAt(0);
        }
    }
    public static string All() { lock (Lines) return string.Join(Environment.NewLine, Lines); }
}

/// <summary>Globalno stanje aplikacije.</summary>
static class App
{
    public static HwInfo Hw;
    public static readonly TestResults Results = new();
    public static readonly ReportMeta Meta = new();
    public static MainForm Main;
    public static event Action HwLoaded;

    public static bool IsAdmin
    {
        get
        {
            try
            {
                using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
                return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    public static void RaiseHwLoaded() => HwLoaded?.Invoke();

    public static void SetKeepAwake(bool on)
    {
        try
        {
            Native.SetThreadExecutionState(on
                ? Native.ES_CONTINUOUS | Native.ES_SYSTEM_REQUIRED | Native.ES_DISPLAY_REQUIRED
                : Native.ES_CONTINUOUS);
        }
        catch { }
    }

    public static void RestartAsAdmin()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = true, Verb = "runas" });
            Application.Exit();
        }
        catch (Exception ex) { Log.Write("runas: " + ex.Message); }
    }

    public static string Redact(string text) => System.Text.RegularExpressions.Regex.Replace(text ?? "",
        @"(?i)\b(?:[A-Z0-9]{5}-){4}([A-Z0-9]{5})\b", "*****-*****-*****-*****-$1");

    public static string PowerShell => Sys32(@"WindowsPowerShell\v1.0\powershell.exe");

    // Sistemske alate nikad ne traži u radnom folderu na USB-u.
    public static string SystemTool(string file)
    {
        if (file.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase)) return PowerShell;
        if (file.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) return file;
        if (file.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), file);
        return Sys32(file);
    }

    /// <summary>Pokretanje programa/URI-ja (ms-settings:, .msc, .cpl...).</summary>
    public static bool Launch(string file, string args = "", bool admin = false)
    {
        try
        {
            var psi = new ProcessStartInfo(SystemTool(file), args) { UseShellExecute = true, WorkingDirectory = Environment.SystemDirectory };
            if (admin) psi.Verb = "runas";
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            Log.Write($"Pokretanje '{file} {args}': {ex.Message}");
            MessageBox.Show("Nije moguće pokrenuti:\n" + file + " " + Redact(args) + "\n\n" + ex.Message, "LaptopTester",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    public static void OpenFolder(string dir)
    {
        try { Directory.CreateDirectory(dir); Process.Start(new ProcessStartInfo(SystemTool("explorer.exe"), "\"" + dir + "\"") { UseShellExecute = true }); }
        catch (Exception ex) { Log.Write("Folder: " + ex.Message); }
    }

    public static void Copy(string text)
    {
        try { if (!string.IsNullOrEmpty(text)) Clipboard.SetText(text); Main?.Toast("Kopirano u clipboard"); }
        catch (Exception ex) { Log.Write("Clipboard: " + ex.Message); }
    }

    public static string Sys32(string exe) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), exe);
}

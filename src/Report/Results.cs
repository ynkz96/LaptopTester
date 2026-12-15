namespace LaptopTester;

enum TStatus { None, Pass, Fail, Skip }

class TestDef
{
    public string Key, Name, Glyph, Desc;
    public bool Interactive;
    public TestDef(string key, string name, string glyph, string desc, bool interactive)
    { Key = key; Name = name; Glyph = glyph; Desc = desc; Interactive = interactive; }
}

class TestResult
{
    public string Key, Name;
    public TStatus Status;
    public string Note = "", Details = "";
    public DateTime Time;
    public bool Automatic;
}

class TestResults
{
    public static readonly List<TestDef> Defs = new()
    {
        new("keyboard", "Tastatura", G.Keyboard, "Sve tipke (i Win, F1–F12, strelice) — vizuelni prikaz rasporeda", true),
        new("display", "Ekran", G.Monitor, "Mrtvi pikseli, boje, gradijenti, svjetlina", true),
        new("speakers", "Zvučnici", G.Volume, "Lijevi / desni kanal, sweep 20 Hz – 20 kHz", true),
        new("mic", "Mikrofon", G.Mic, "Nivo signala, snimanje 5 s i reprodukcija", true),
        new("touchpad", "Touchpad", G.Mouse, "Kretanje, klikovi, scroll, pinch, touchscreen", true),
        new("camera", "Kamera", G.Camera, "Web kamera i IR kamera (Windows Hello)", true),
        new("ports", "Portovi", G.Usb, "USB, USB-C, HDMI, LAN, SD — automatska detekcija", true),
        new("battery", "Baterija i punjač", G.Battery, "Istrošenost baterije, test punjača", true),
        new("wireless", "WiFi i Bluetooth", G.Wifi, "Mreže u dometu, jačina signala, BT adapter", true),
        new("disk", "Disk", G.Disk, "SMART zdravlje, sati rada, brzina čitanja/pisanja", false),
        new("cpu", "Procesor (CPU)", G.Speed, "Benchmark, stres, temperatura, greške u računanju", false),
        new("ram", "RAM memorija", G.Memory, "Brzina, latencija i provjera grešaka", false),
        new("gpu", "Grafika (GPU)", G.Gpu, "3D benchmark, VRAM, stabilnost pod opterećenjem", false),
    };

    readonly Dictionary<string, TestResult> _map = new();
    public event Action Changed;

    public TestResult Get(string key)
    {
        lock (_map)
        {
            if (!_map.TryGetValue(key, out var r))
            {
                var def = Defs.FirstOrDefault(d => d.Key == key);
                r = new TestResult { Key = key, Name = def?.Name ?? (key.StartsWith("m:") ? key.Substring(2) : key) };
                _map[key] = r;
            }
            return r;
        }
    }

    public void Set(string key, TStatus st, string note = null, string details = null, bool persist = true, bool automatic = false)
    {
        var r = Get(key);
        r.Status = st;
        r.Automatic = automatic;
        if (note != null) r.Note = note.Trim();
        if (details != null) r.Details = details.Trim();
        r.Time = DateTime.Now;
        if (persist) Session.Save();
        RaiseChanged();
    }

    public void RaiseChanged()
    {
        try { Changed?.Invoke(); } catch (Exception ex) { Log.Write("Results.Changed: " + ex.Message); }
    }

    public IEnumerable<TestResult> Tests => Defs.Select(d => Get(d.Key));
    public IEnumerable<TestResult> Manual => Settings.ManualChecks.Select(n => Get("m:" + n));
    public IEnumerable<TestResult> All => Tests.Concat(Manual);

    public void Reset()
    {
        lock (_map) _map.Clear();
        Session.Save();
        RaiseChanged();
    }

    public static string Text(TStatus s) => s switch
    {
        TStatus.Pass => "Ispravno", TStatus.Fail => "Neispravno", TStatus.Skip => "N/A", _ => "Nije testirano"
    };
    public static string Short(TStatus s) => s switch
    {
        TStatus.Pass => "OK", TStatus.Fail => "NOK", TStatus.Skip => "N/A", _ => "-"
    };
    public static Lvl Level(TStatus s) => s switch
    {
        TStatus.Pass => Lvl.Good, TStatus.Fail => Lvl.Bad, TStatus.Skip => Lvl.Muted, _ => Lvl.Normal
    };
}

class ReportMeta
{
    public string InternalNo = "", Status = "", Grade = "", Cosmetic = "", Notes = "";
}

/// <summary>Automatsko čuvanje rezultata po serijskom broju, da se ne izgube ako se program zatvori/restartuje.</summary>
static class Session
{
    public static bool Suspended;

    static string FileFor(string serial) => Path.Combine(AppPaths.SessionsDir, AppPaths.Safe(serial, 40) + ".ini");
    static string Esc(string s) => (s ?? "").Replace("\r", "").Replace("\n", "\\n").Replace("|", "¦");
    static string Unesc(string s) => (s ?? "").Replace("\\n", Environment.NewLine).Replace("¦", "|");

    public static void Save()
    {
        if (Suspended || App.Hw == null) return;
        string serial = App.Hw.Get("Serial");
        if (string.IsNullOrWhiteSpace(serial)) return;
        try
        {
            Directory.CreateDirectory(AppPaths.SessionsDir);
            try { File.SetAttributes(AppPaths.SessionsDir, FileAttributes.Hidden | FileAttributes.Directory); } catch { }
            var sb = new StringBuilder();
            sb.AppendLine("saved=" + DateTime.Now.ToString("o"));
            sb.AppendLine("meta.internal=" + Esc(App.Meta.InternalNo));
            sb.AppendLine("meta.status=" + Esc(App.Meta.Status));
            sb.AppendLine("meta.grade=" + Esc(App.Meta.Grade));
            sb.AppendLine("meta.cosmetic=" + Esc(App.Meta.Cosmetic));
            sb.AppendLine("meta.notes=" + Esc(App.Meta.Notes));
            foreach (var r in App.Results.All)
                if (r.Status != TStatus.None || r.Note.Length > 0)
                    sb.AppendLine("t." + r.Key + "=" + (int)r.Status + "|" + Esc(r.Note) + "|" + Esc(r.Details) + "|" + r.Time.ToString("o") + "|" + (r.Automatic ? "1" : "0"));
            File.WriteAllText(FileFor(serial), sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception ex) { Log.Write("Sesija: " + ex.Message); }
    }

    public static DateTime? Exists(string serial)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(serial)) return null;
            var f = FileFor(serial);
            if (!File.Exists(f)) return null;
            return File.GetLastWriteTime(f);
        }
        catch { return null; }
    }

    public static void Load(string serial)
    {
        try
        {
            Suspended = true;
            foreach (var line in File.ReadAllLines(FileFor(serial), Encoding.UTF8))
            {
                int i = line.IndexOf('=');
                if (i <= 0) continue;
                string k = line.Substring(0, i), v = line.Substring(i + 1);
                switch (k)
                {
                    case "meta.internal": App.Meta.InternalNo = Unesc(v); break;
                    case "meta.status": App.Meta.Status = Unesc(v); break;
                    case "meta.grade": App.Meta.Grade = Unesc(v); break;
                    case "meta.cosmetic": App.Meta.Cosmetic = Unesc(v); break;
                    case "meta.notes": App.Meta.Notes = Unesc(v); break;
                    default:
                        if (k.StartsWith("t."))
                        {
                            var p = v.Split('|');
                            if (!int.TryParse(p[0], out int status) || !Enum.IsDefined(typeof(TStatus), status)) continue;
                            var r = App.Results.Get(k.Substring(2));
                            r.Status = (TStatus)status;
                            if (p.Length > 1) r.Note = Unesc(p[1]);
                            r.Automatic = p.Length > 4 ? p[4] == "1" : r.Key == "disk" && r.Note.StartsWith("automatski (SMART");
                            if (p.Length > 2) r.Details = Unesc(p[2]);
                            if (p.Length > 3 && DateTime.TryParse(p[3], null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)) r.Time = t;
                        }
                        break;
                }
            }
        }
        catch (Exception ex) { Log.Write("Učitavanje sesije: " + ex.Message); }
        finally { Suspended = false; App.Results.RaiseChanged(); }
    }
}

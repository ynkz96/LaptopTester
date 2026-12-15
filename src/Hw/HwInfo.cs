namespace LaptopTester;

class InfoItem
{
    public string K, V; public Lvl L;
    public InfoItem(string k, string v, Lvl l = Lvl.Normal) { K = k; V = v; L = l; }
}

class InfoSection
{
    public string Title;
    public List<InfoItem> Items = new();
    public InfoSection(string title) { Title = title; }
    public void Add(string k, string v, Lvl l = Lvl.Normal)
    {
        if (!string.IsNullOrWhiteSpace(v)) Items.Add(new InfoItem(k, v.Trim(), l));
    }
}

class DiskData
{
    public int Index;
    public string Model = "", Serial = "", Firmware = "", Bus = "", Media = "", PnpId = "", WmiHealth = "";
    public long Size;
    public bool External;
    public DiskHealth Health = new();
    public string Title => $"{Model} ({Ui.FmtDisk(Size)})";
    public string TypeText => (Media.Length > 0 ? Media : "Disk") + (Bus.Length > 0 ? " " + Bus : "");
}

class DisplayData
{
    public string Instance = "", MfgCode = "", ProductCode = "", MonitorName = "", PanelModel = "", Connection = "";
    public List<string> EdidTexts = new();
    public bool Internal;
    public int NativeW, NativeH, NativeHz, WidthMm, HeightMm, Year;
    public double DiagIn;
    public string Vendor => PanelVendors.TryGetValue(MfgCode, out var v) ? v : MfgCode;
    public static readonly Dictionary<string, string> PanelVendors = new()
    {
        ["AUO"] = "AU Optronics", ["LGD"] = "LG Display", ["BOE"] = "BOE", ["SHP"] = "Sharp", ["SDC"] = "Samsung Display",
        ["CMN"] = "Innolux", ["CMO"] = "Chi Mei", ["IVO"] = "InfoVision", ["NCP"] = "Nanjing CEC Panda", ["CSO"] = "CSOT",
        ["SEC"] = "Samsung", ["LEN"] = "Lenovo", ["DEL"] = "Dell", ["HWP"] = "HP", ["APP"] = "Apple", ["MS_"] = "Microsoft",
        ["TMA"] = "Tianma", ["KDB"] = "KDB", ["SAM"] = "Samsung", ["GSM"] = "LG", ["ACR"] = "Acer", ["AOC"] = "AOC",
        ["PHL"] = "Philips", ["BNQ"] = "BenQ", ["HKC"] = "HKC", ["STA"] = "STA"
    };
}

class HwInfo
{
    public DateTime Collected = DateTime.Now;
    public List<InfoSection> Sections = new();
    public List<(Lvl lvl, string text)> Warnings = new();
    public Dictionary<string, string> S = new();
    public List<DiskData> Disks = new();
    public List<BatteryData> Batteries = new();
    public List<DisplayData> Displays = new();
    public List<string> ProblemDevices = new();
    public List<string> Cameras = new();
    public List<string> BluetoothRadios = new();
    public List<string> WifiAdapters = new();
    public bool IsAdmin, DevicesChecked;
    public int TouchPoints;

    public string Get(string k) => S.TryGetValue(k, out var v) ? v : "";
    public void Set(string k, string v) => S[k] = (v ?? "").Trim();

    /// <summary>Naziv za prikaz: npr. "Lenovo ThinkPad T15s Gen 1" ili "Dell Latitude 5510".</summary>
    public string DisplayName
    {
        get
        {
            string m = Get("Manufacturer"), n = Get("ModelName");
            if (n.Length == 0) return m.Length > 0 ? m : "Nepoznat uređaj";
            if (m.Length > 0 && n.StartsWith(m, StringComparison.OrdinalIgnoreCase)) return n;
            return (ShortMfg(m) + " " + n).Trim();
        }
    }

    public static string ShortMfg(string m)
    {
        var u = (m ?? "").ToUpperInvariant();
        if (u.Contains("LENOVO")) return "Lenovo";
        if (u.Contains("DELL")) return "Dell";
        if (u.Contains("HEWLETT") || u == "HP" || u.StartsWith("HP ")) return "HP";
        if (u.Contains("FUJITSU")) return "Fujitsu";
        if (u.Contains("TOSHIBA") || u.Contains("DYNABOOK")) return "Toshiba/Dynabook";
        if (u.Contains("ASUSTEK") || u.Contains("ASUS")) return "ASUS";
        if (u.Contains("ACER")) return "Acer";
        if (u.Contains("MICROSOFT")) return "Microsoft";
        if (u.Contains("SAMSUNG")) return "Samsung";
        if (u.Contains("PANASONIC")) return "Panasonic";
        if (u.Contains("MSI") || u.Contains("MICRO-STAR")) return "MSI";
        if (u.Contains("APPLE")) return "Apple";
        return m?.Trim() ?? "";
    }
}

using System.Management;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text.RegularExpressions;

namespace LaptopTester;

// =====================================================================================
//  NEDOSTAJUĆI DRAJVERI
//  1) DriverScan      – uređaji bez drajvera / s greškom / s osnovnim Windows drajverom
//  2) DriverKnowledge – šta je uređaj (iz hardverskog ID-a) i koji paket mu treba
//  3) UsbDriverIndex  – drajveri na USB-u (Drajveri\<model>\…\*.inf) upareni po HW ID-u
//  4) WuDrivers       – pretraga i instalacija drajvera s Windows Update (WUA COM)
//  5) DriverTools     – alat proizvođača (Lenovo System Update, Dell Command Update, HP IA)
//  6) DriverForm      – prozor: lista, objašnjenje, izvori, instalacija označenih
// =====================================================================================

/// <summary>Uređaj kojem nedostaje drajver (ili ima grešku), s objašnjenjem i mogućim izvorima drajvera.</summary>
sealed class DriverDevice
{
    public string Name = "", InstanceId = "", Class = "", Service = "";
    public int Code;
    public string[] HardwareIds = new string[0], CompatibleIds = new string[0];
    public string Category = "Ostalo", What = "", Package = "", Vendor = "", Title = "";
    public int Importance = 1;            // 2 bitno · 1 preporučeno · 0 opcionalno
    public bool Generic;                  // radi, ali s osnovnim Microsoftovim drajverom
    public readonly List<WuDriver> Wu = new();
    public readonly List<string> UsbInfs = new();

    public bool Disabled => Code == 22;

    static readonly Regex GenericName = new(@"^(unknown device|nepoznat[i]? ure[đd]aj|nepoznati|pci device|pci ure[đd]aj|usb device|sm ?bus controller|base system device|pci simple communications controller|" +
        @"pci data acquisition and signal processing controller|multimedia (audio )?controller|network controller|ethernet controller|video controller.*|pci serial port|pci memory controller|" +
        @"unbekanntes ger[äa]t|nepoznat|.*\\.*)$", RegexOptions.IgnoreCase);
    /// <summary>Naziv za listu: Windowsov naziv, ili prepoznati naziv kad Windows kaže samo "Unknown device" / "PCI Device".</summary>
    public string DisplayName => Title.Length > 0 && GenericName.IsMatch(Name.Trim()) ? Title : Name;
    public IEnumerable<string> AllIds => HardwareIds.Concat(CompatibleIds);
    public string Problem => Generic ? "osnovni Windows drajver" : DriverScan.CodeText(Code);
    public string ImportanceText => Disabled ? "Onemogućen" : Importance >= 2 ? "Bitno" : Importance == 1 ? "Preporučeno" : "Opcionalno";

    /// <summary>Najkorisniji kratki ID za pretragu (bez SUBSYS/REV).</summary>
    public string ShortId
    {
        get
        {
            var acpi = HardwareIds.FirstOrDefault(i => Regex.IsMatch(i, @"^ACPI\\[A-Z0-9]{4,8}$", RegexOptions.IgnoreCase));
            if (acpi != null) return acpi;
            string id = HardwareIds.FirstOrDefault() ?? InstanceId;
            var m = Regex.Match(id, @"^(PCI\\VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}|USB\\VID_[0-9A-F]{4}&PID_[0-9A-F]{4}|HDAUDIO\\FUNC_[0-9A-F]{2}&VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}|HID\\VID_[0-9A-F]{4}&PID_[0-9A-F]{4})", RegexOptions.IgnoreCase);
            return m.Success ? m.Value.ToUpperInvariant() : id;
        }
    }
}

/// <summary>Drajver ponuđen na Windows Update.</summary>
sealed class WuDriver
{
    public string Title = "", HardwareId = "", Class = "", Manufacturer = "", Model = "", UpdateId = "", Result = "";
    public DateTime? Date;
    public double SizeMB;
    public object Com;
    public DriverDevice Device;
    public string Short => (Manufacturer.Length > 0 ? Manufacturer + " – " : "") + (Model.Length > 0 ? Model : Title) + (Date.HasValue ? $" ({Date:dd.MM.yyyy})" : "");
}

// ------------------------------------------------------------------------------- SKENIRANJE
static class DriverScan
{
    /// <summary>Za testiranje bez WMI-ja (UI harness).</summary>
    internal static Func<List<DriverDevice>> Override { get; set; }

    public static string CodeText(long code) => code switch
    {
        1 => "nije ispravno konfigurisan", 3 => "drajver oštećen", 10 => "ne može se pokrenuti", 12 => "nema slobodnih resursa",
        14 => "potreban restart", 18 => "reinstalirati drajver", 19 => "registar oštećen", 21 => "uklanja se", 22 => "onemogućen",
        24 => "nije prisutan", 28 => "DRAJVER NIJE INSTALIRAN", 31 => "drajver se ne učitava", 37 => "drajver nije uspio",
        39 => "drajver nedostaje/oštećen", 43 => "uređaj prijavio grešku (kod 43)", 45 => "nije priključen", 47 => "spreman za uklanjanje",
        48 => "drajver blokiran", 52 => "potpis drajvera", _ => "kod " + code
    };

    public static List<DriverDevice> Scan(out string error)
    {
        error = null;
        if (Override != null) { var l = Override(); foreach (var d in l) DriverKnowledge.Describe(d); return Sort(l); }
        var rows = Wmi.Query("SELECT Name, PNPClass, PNPDeviceID, HardwareID, CompatibleID, ConfigManagerErrorCode, Service FROM Win32_PnPEntity", timeoutSec: 40);
        bool ids = rows.Count > 0;
        if (!ids) rows = Wmi.Query("SELECT Name, PNPClass, PNPDeviceID, ConfigManagerErrorCode, Service FROM Win32_PnPEntity", timeoutSec: 40);
        if (rows.Count == 0) { error = "Popis uređaja nije dostupan (WMI ne odgovara)."; return new List<DriverDevice>(); }
        var list = new List<DriverDevice>();
        foreach (var p in rows)
        {
            int code = (int)Wmi.Long(p, "ConfigManagerErrorCode");
            string id = Wmi.Str(p, "PNPDeviceID"), name = Wmi.Str(p, "Name"), svc = Wmi.Str(p, "Service");
            bool generic = code == 0 && IsGeneric(id, name, svc);
            if ((code == 0 && !generic) || code == 24 || code == 45) continue;
            var d = new DriverDevice
            {
                Name = name.Length > 0 ? name : id, InstanceId = id, Class = Wmi.Str(p, "PNPClass"), Service = svc, Code = code, Generic = generic,
                HardwareIds = ids ? Arr(p, "HardwareID") : new string[0], CompatibleIds = ids ? Arr(p, "CompatibleID") : new string[0]
            };
            if (d.HardwareIds.Length == 0 && id.Length > 0)
            {
                // bez HardwareID (stariji WMI) – izvedi iz instance ID-a: PCI\VEN_8086&DEV_9DE0&SUBSYS_…\3&… → PCI\VEN_8086&DEV_9DE0&SUBSYS_…
                int k = id.LastIndexOf('\\');
                d.HardwareIds = new[] { k > 0 ? id.Substring(0, k) : id };
            }
            DriverKnowledge.Describe(d);
            list.Add(d);
        }
        return Sort(list);
    }

    static string[] Arr(ManagementBaseObject p, string n) => (Wmi.Raw(p, n) as string[])?.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray() ?? new string[0];

    static bool IsGeneric(string id, string name, string svc)
    {
        if (!id.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase) && !id.StartsWith("HDAUDIO\\", StringComparison.OrdinalIgnoreCase)) return false;
        if (svc.Equals("BasicDisplay", StringComparison.OrdinalIgnoreCase) || name.IndexOf("Basic Display", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        // Realtek/Conexant audio čip s osnovnim "High Definition Audio Device" drajverom
        return svc.Equals("HdAudAddService", StringComparison.OrdinalIgnoreCase) && id.StartsWith("HDAUDIO\\FUNC_01", StringComparison.OrdinalIgnoreCase)
               && !Regex.IsMatch(id, @"VEN_(8086|10DE|1002)", RegexOptions.IgnoreCase);
    }

    static List<DriverDevice> Sort(List<DriverDevice> l) =>
        l.OrderBy(d => d.Disabled ? 1 : 0).ThenByDescending(d => d.Importance).ThenBy(d => d.Generic ? 1 : 0).ThenBy(d => d.Category).ThenBy(d => d.Name).ToList();
}

// ------------------------------------------------------------------------------- ZNANJE
/// <summary>Iz hardverskih ID-ova zaključuje šta je uređaj i koji paket drajvera mu treba – jednostavnim riječima.</summary>
static class DriverKnowledge
{
    static readonly Dictionary<string, string> PciVendors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["8086"] = "Intel", ["10DE"] = "NVIDIA", ["1002"] = "AMD", ["1022"] = "AMD", ["10EC"] = "Realtek", ["14E4"] = "Broadcom",
        ["168C"] = "Qualcomm Atheros", ["17CB"] = "Qualcomm", ["1969"] = "Qualcomm Atheros (Killer)", ["1217"] = "O2 Micro", ["1180"] = "Ricoh",
        ["17A0"] = "Genesys Logic", ["1AEA"] = "Alcor Micro", ["1B21"] = "ASMedia", ["144D"] = "Samsung", ["15B7"] = "WD/SanDisk",
        ["1C5C"] = "SK hynix", ["1987"] = "Phison", ["126F"] = "Silicon Motion", ["1179"] = "Toshiba", ["1E0F"] = "Kioxia",
        ["14C3"] = "MediaTek", ["1912"] = "Renesas", ["1B4B"] = "Marvell", ["104C"] = "Texas Instruments", ["1414"] = "Microsoft",
        ["8087"] = "Intel", ["2646"] = "Kingston", ["1CC1"] = "ADATA", ["1D79"] = "Transcend"
    };

    static readonly Dictionary<string, string> UsbVendors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["8087"] = "Intel", ["0BDA"] = "Realtek", ["0A5C"] = "Broadcom", ["0489"] = "Foxconn", ["13D3"] = "IMC Networks (AzureWave)",
        ["04CA"] = "Lite-On", ["0CF3"] = "Qualcomm Atheros", ["0E8D"] = "MediaTek", ["138A"] = "Synaptics (Validity)", ["06CB"] = "Synaptics",
        ["27C6"] = "Goodix", ["04F3"] = "Elan", ["1C7A"] = "Egis (LighTuning)", ["10A5"] = "FPC", ["147E"] = "Upek", ["08FF"] = "AuthenTec",
        ["5986"] = "Bison (kamera)", ["04F2"] = "Chicony", ["0C45"] = "Microdia", ["174F"] = "Syntek", ["30C9"] = "Luxvisions", ["1BCF"] = "Sunplus",
        ["2232"] = "Silicon Motion", ["058F"] = "Alcor Micro", ["0B97"] = "O2 Micro", ["076B"] = "OmniKey", ["1199"] = "Sierra Wireless",
        ["2C7C"] = "Quectel", ["2CB7"] = "Fibocom", ["1BC7"] = "Telit", ["17EF"] = "Lenovo", ["413C"] = "Dell", ["03F0"] = "HP",
        ["046D"] = "Logitech", ["045E"] = "Microsoft", ["0B05"] = "ASUS"
    };

    static readonly string[] FingerprintVids = { "138A", "06CB", "27C6", "1C7A", "10A5", "147E", "08FF" };
    static readonly string[] BluetoothVids = { "8087", "0A5C", "0489", "13D3", "04CA", "0CF3", "0E8D" };
    static readonly string[] WwanVids = { "1199", "2C7C", "2CB7", "1BC7" };

    static string Rx(string s, string pattern) { var m = Regex.Match(s ?? "", pattern, RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value.ToUpperInvariant() : ""; }
    static bool Has(string s, params string[] words) => words.Any(w => (s ?? "").IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);

    static void Set(DriverDevice d, string cat, int imp, string what, string pkg, string title = null)
    { d.Category = cat; d.Importance = imp; d.What = what; d.Package = pkg; d.Title = title ?? (pkg.EndsWith(" drajver") ? pkg.Substring(0, pkg.Length - 8) : ""); }

    public static void Describe(DriverDevice d)
    {
        string all = string.Join(" ", d.AllIds) + " " + d.InstanceId;
        string bus = d.InstanceId.Contains("\\") ? d.InstanceId.Substring(0, d.InstanceId.IndexOf('\\')).ToUpperInvariant() : "";
        string ven = Rx(all, @"VEN_([0-9A-F]{4})"), vid = Rx(all, @"VID_([0-9A-F]{4})"), cc = Rx(all, @"CC_([0-9A-F]{4})");
        d.Vendor = bus == "USB" || bus == "HID" ? (UsbVendors.TryGetValue(vid, out var uv) ? uv : "") : (PciVendors.TryGetValue(ven, out var pv) ? pv : "");
        string v = d.Vendor.Length > 0 ? d.Vendor + " " : "";
        string name = d.Name, cls = d.Class;

        // --- osnovni Windows drajver (uređaj radi, ali ograničeno)
        if (d.Generic)
        {
            if (Has(name, "Basic Display") || d.Service.Equals("BasicDisplay", StringComparison.OrdinalIgnoreCase))
                Set(d, "Grafika", 2, "Grafika radi samo s osnovnim Windows drajverom: nema podešavanja svjetline, prave rezolucije ni ubrzanja videa i 3D-a. Laptop je spor i troši više baterije.",
                    v + "grafički drajver");
            else
                Set(d, "Zvuk", 0, "Zvuk radi s osnovnim Windows drajverom. Drajver proizvođača dodaje mikrofon s poništavanjem buke, automatsko prebacivanje na slušalice i bolji zvuk.",
                    v + "audio drajver");
            return;
        }

        // --- po nazivu (kad ga Windows zna)
        bool bthService = bus.StartsWith("BTH");
        if (!bthService && (Has(name, "Bluetooth") || cls == "Bluetooth"))
        { Set(d, "Bluetooth", 1, "Bluetooth bez drajvera – bežične slušalice, miš i prenos fajlova ne rade.", v + "Bluetooth drajver"); return; }
        if (!bthService && (cls == "Biometric" || Has(name, "fingerprint", "otisak", "biometric") || bus == "USB" && FingerprintVids.Contains(vid)))
        { Set(d, "Otisak prsta", 1, "Čitač otiska prsta bez drajvera – prijava otiskom (Windows Hello) ne radi.", v + "fingerprint drajver", "Čitač otiska prsta" + (d.Vendor.Length > 0 ? " (" + d.Vendor + ")" : "")); return; }

        switch (bus)
        {
            case "PCI": DescribePci(d, ven, cc, v, name); return;
            case "ACPI": DescribeAcpi(d, all, name); return;
            case "USB": DescribeUsb(d, vid, v, name, cls); return;
            case "HDAUDIO":
                bool hdmi = ven == "8086" || ven == "10DE" || ven == "1002";
                if (Has(all, "FUNC_02")) { Set(d, "Modem", 0, "Ugrađeni modem (rijetko se koristi).", v + "modem drajver"); return; }
                Set(d, "Zvuk", hdmi ? 1 : 2, hdmi ? "Zvuk preko HDMI/DisplayPort izlaza – dolazi s grafičkim drajverom." : "Audio čip bez drajvera – zvučnici, slušalice ili mikrofon možda ne rade.",
                    hdmi ? v + "grafički drajver (HDMI audio)" : v + "audio drajver (" + (ven == "10EC" ? "Realtek" : ven == "14F1" ? "Conexant/Synaptics" : "codec") + ")");
                return;
            case "INTELAUDIO": case "INTCAUDIOBUS":
                Set(d, "Zvuk", 2, "Intel Smart Sound (SST) – preko njega rade zvučnici i digitalni mikrofoni na novijim laptopima.", "Intel Smart Sound Technology + Realtek audio");
                return;
            case "HID":
                if (Has(name + all, "touch screen", "touchscreen", "ekran osjetljiv", "WCOM", "Wacom")) Set(d, "Ekran na dodir", 1, "Ekran na dodir / olovka bez drajvera.", v + "touch drajver");
                else if (Has(name + all, "touchpad", "trackpad", "SYNA", "ELAN", "ALPS") || vid == "06CB" || vid == "04F3") Set(d, "Touchpad", 2, "Touchpad bez drajvera – pokazivač, klik ili pokreti s više prstiju ne rade ispravno.", v + "touchpad drajver (+ Intel Serial IO)");
                else Set(d, "Ulazni uređaj", 1, "Ulazni uređaj (tipke, senzori, dugmad) bez drajvera.", v + "HID drajver");
                return;
            case "BTHENUM": case "BTHLE": case "BTHLEDEVICE": case "BTHHFENUM":
                Set(d, "Bluetooth", 0, "Servis uparenog Bluetooth uređaja (npr. telefona). Nije bitno za laptop – uklonite uparene uređaje prije prodaje.", "nije potreban", "Servis uparenog Bluetooth uređaja");
                return;
            case "SWD": case "ROOT":
                Set(d, "Softverski uređaj", 0, "Softverski uređaj (štampač, VPN, virtuelni adapter). Nije hardverski kvar.", "program koji ga je dodao");
                return;
            case "UEFI":
                Set(d, "Firmware", 0, "Firmware uređaj (BIOS/EC). Služi za ažuriranje firmvera – laptop radi i bez njega.", "BIOS/firmware ažuriranje proizvođača");
                return;
            case "DISPLAY":
                Set(d, "Ekran", 0, "Monitor (ugrađeni ili vanjski) – Windows koristi osnovni drajver, obično nije problem.", "nije potreban");
                return;
            case "SD": case "SDIO":
                Set(d, "Čitač kartica", 1, "Uređaj na SD sabirnici (čitač kartica / SDIO).", v + "čitač kartica");
                return;
            case "THUNDERBOLT": case "TBT":
                Set(d, "Thunderbolt", 1, "Thunderbolt uređaj/dok – Thunderbolt priključci i dok možda ne rade.", "Intel Thunderbolt drajver");
                return;
        }
        if (Has(name, "camera", "kamera", "webcam")) { Set(d, "Kamera", 1, "Kamera bez drajvera.", v + "drajver kamere"); return; }
        Set(d, "Ostalo", 1, "Uređaj bez drajvera. Pogledajte hardverski ID ispod i potražite ga u katalogu ili na stranici proizvođača.", "drajveri proizvođača laptopa");
    }

    static void DescribePci(DriverDevice d, string ven, string cc, string v, string name)
    {
        bool intel = ven == "8086", amd = ven == "1022" || ven == "1002";
        string chipset = intel ? "Intel Chipset Device Software" : amd ? "AMD Chipset Software" : v + "chipset drajver";
        string sub = cc.Length >= 2 ? cc.Substring(0, 2) : "";
        if (Has(name, "Thunderbolt", "USB4")) { Set(d, "Thunderbolt", 1, "Thunderbolt / USB4 kontroler – Thunderbolt dok i brzi USB-C uređaji možda ne rade.", "Intel Thunderbolt drajver"); return; }
        switch (cc)
        {
            case "0300": case "0302": case "0380":
                Set(d, "Grafika", 2, "Grafička kartica bez drajvera – slika radi u osnovnom režimu (sporo, bez podešavanja svjetline, bez ubrzanja videa i igara).",
                    ven == "10DE" ? "NVIDIA grafički drajver" : ven == "1002" ? "AMD Radeon drajver" : intel ? "Intel Graphics drajver" : v + "grafički drajver");
                return;
            case "0280":
                Set(d, "WiFi", 2, "WiFi kartica bez drajvera – bežični internet ne radi. Bez interneta: spojite LAN kabl ili mobitel (USB tethering), ili uzmite drajver s USB-a.", v + "WiFi drajver");
                return;
            case "0200":
                Set(d, "LAN", 2, "Mrežna kartica (RJ45 kabl) bez drajvera – internet preko kabla ne radi.", ven == "10EC" ? "Realtek PCIe GbE (LAN) drajver" : v + "LAN drajver");
                return;
            case "0403": case "0401":
                Set(d, "Zvuk", ven == "10DE" ? 1 : 2, ven == "10DE" ? "NVIDIA zvuk preko HDMI-ja – dolazi s NVIDIA grafičkim drajverom." : "Audio kontroler bez drajvera – zvučnici, mikrofon ili HDMI zvuk možda ne rade.",
                    intel ? "Intel Smart Sound (SST) + Realtek audio" : ven == "10DE" ? "NVIDIA grafički drajver" : amd ? "AMD Audio CoProcessor / chipset" : v + "audio drajver");
                return;
            case "0780":
                Set(d, "Čipset", 1, "Intel Management Engine (MEI) – dio čipseta za upravljanje, sigurnost i ažuriranje BIOS-a. Bez njega mogu biti problemi sa spavanjem i BIOS ažuriranjem.", intel ? "Intel Management Engine Interface (MEI)" : chipset, intel ? "Intel Management Engine (MEI)" : "Upravljački kontroler čipseta");
                return;
            case "1080":
                Set(d, "Čipset", 1, "Sigurnosni/kriptografski procesor (npr. AMD PSP).", chipset);
                return;
            case "0C05":
                Set(d, "Čipset", 1, "SMBus kontroler – dio čipseta (senzori, memorija). Laptop radi, ali instalirajte drajvere čipseta.", chipset, v + "SMBus kontroler");
                return;
            case "0C80":
                Set(d, "Čipset", 2, "Intel Serial IO (I2C/GPIO) – preko njega rade touchpad, senzori i dugmad. Bez ovog drajvera touchpad često NE radi.", intel ? "Intel Serial IO drajver" : chipset, intel ? "Intel Serial IO (I2C)" : "Serijski kontroler (I2C)");
                return;
            case "1180":
                Set(d, "Napajanje i hlađenje", 1, "Termalni kontroler (Intel Dynamic Tuning / DPTF) – upravlja ventilatorom i snagom procesora. Bez njega laptop može biti sporiji ili glasniji.", intel ? "Intel Dynamic Tuning (DPTF)" : chipset, intel ? "Intel Dynamic Tuning (termalni)" : "Termalni kontroler");
                return;
            case "0880": case "0B40":
                if (ven == "10EC" || ven == "1217" || ven == "1180" || ven == "17A0" || ven == "1AEA")
                    Set(d, "Čitač kartica", 1, "SD čitač kartica bez drajvera – memorijske kartice se ne vide.", v + "Card Reader drajver", v + "čitač SD kartica");
                else
                    Set(d, "Čipset", 1, "Sistemski uređaj matične ploče (Base System Device) – npr. Intel GNA ili nadzor platforme.", intel ? "Intel Chipset Device Software / GNA" : chipset);
                return;
            case "0805": case "FF00":
                Set(d, "Čitač kartica", 1, "SD čitač kartica bez drajvera – memorijske kartice se ne vide.", v + "Card Reader drajver", v + "čitač SD kartica");
                return;
            case "0C03":
                Set(d, "USB", 2, "USB kontroler bez drajvera – neki USB portovi možda ne rade.", chipset + " / USB drajver");
                return;
            case "0104": case "0106": case "0108":
                Set(d, "Disk kontroler", 2, "Kontroler diska bez drajvera.", cc == "0104" ? "Intel Rapid Storage Technology (RST/VMD)" : v + "storage drajver");
                return;
            case "0480":
                Set(d, "Kamera", 1, "Intel IPU / MIPI kamera – kamera ne radi bez ovog drajvera.", "Intel MIPI kamera (IPU) drajver");
                return;
            case "0D11": case "0D80": case "0D40": case "0D10":
                Set(d, "Bežično", 1, "Bežični kontroler (LTE modem / Bluetooth).", v + "bežični drajver");
                return;
        }
        if (Has(name, "WWAN", "LTE", "Mobile Broadband", "Modem")) { Set(d, "LTE modem", 1, "LTE modem (SIM) bez drajvera – mobilni internet ne radi.", v + "WWAN drajver"); return; }
        Set(d, sub == "0C" ? "Čipset" : "PCI uređaj", 1, "PCI uređaj matične ploče bez drajvera" + (cc.Length > 0 ? $" (klasa {cc})" : "") + ".", chipset);
    }

    static void DescribeAcpi(DriverDevice d, string all, string name)
    {
        // ACPI\INT33A1, ACPI\VEN_INT&DEV_33A1, *INT33A1
        string id = Rx(all, @"ACPI\\([A-Z]{3,4}[0-9A-F]{4})\b");
        if (id.Length == 0) { var m = Regex.Match(all, @"ACPI\\VEN_([A-Z]{3,4})&DEV_([0-9A-F]{4})", RegexOptions.IgnoreCase); if (m.Success) id = (m.Groups[1].Value + m.Groups[2].Value).ToUpperInvariant(); }
        string chipset = "Intel Chipset Device Software";
        if (id == "INT33A1") { Set(d, "Napajanje i hlađenje", 1, "Intel Power Engine Plug-in – upravljanje napajanjem procesora.", chipset, "Intel Power Engine Plug-in"); return; }
        if (Regex.IsMatch(id, @"^(INT340[0-9A-F]|INTC10(4[0-9A-F]|A[0-2]))$")) { Set(d, "Napajanje i hlađenje", 1, "Intel Dynamic Tuning (DPTF) – upravlja ventilatorom, temperaturom i snagom procesora.", "Intel Dynamic Tuning (DPTF)", "Intel Dynamic Tuning (DPTF)"); return; }
        if (Regex.IsMatch(id, @"^(INT33D[2-6]|INTC1051|INTC1070)$")) { Set(d, "Tipke i dugmad", 1, "Intel HID Event Filter – posebne tipke (svjetlina, avionski način, power dugme).", "Intel HID Event Filter", "Intel HID Event Filter"); return; }
        if (Regex.IsMatch(id, @"^(INT34[0-9A-F]{2}|INTC105[5-7]|INTC1057)$")) { Set(d, "Čipset", 2, "Intel Serial IO GPIO kontroler – preko njega rade touchpad, senzori i dugmad.", "Intel Serial IO drajver", "Intel Serial IO (GPIO)"); return; }
        if (Regex.IsMatch(id, @"^(INT347[0-9]|INT33BE|OVTI[0-9A-F]{4}|HIMX[0-9A-F]{4})$")) { Set(d, "Kamera", 1, "Senzor MIPI kamere – kamera ne radi bez ovog drajvera.", "Intel MIPI kamera (IPU) drajver"); return; }
        if (id == "INT3F0D") { Set(d, "Čipset", 0, "Intel watchdog tajmer – nije bitno za rad.", chipset); return; }
        if (id == "INT33A0") { Set(d, "Čipset", 0, "Intel Smart Connect – nije bitno za rad.", "Intel Smart Connect"); return; }
        if (id == "INT3420") { Set(d, "Bluetooth", 1, "Intel Bluetooth (upravljanje radiom).", "Intel Wireless Bluetooth"); return; }
        if (id == "LEN0068" || id == "IBM0068") { Set(d, "Fn tipke i napajanje", 2, "Lenovo Power Management – Fn tipke, upravljanje baterijom i napajanjem ne rade bez njega.", "Lenovo Power Management drajver", "Lenovo Power Management"); return; }
        if (id == "VPC2004" || id == "IDEA2004") { Set(d, "Fn tipke i napajanje", 2, "Lenovo Energy Management (ThinkBook/IdeaPad) – Fn tipke, zaštita baterije i brzo punjenje.", "Lenovo Energy Management / Lenovo Utility", "Lenovo Energy Management"); return; }
        if (id.StartsWith("LEN") || id.StartsWith("IBM")) { Set(d, "Lenovo uređaj", 1, "Lenovo uređaj matične ploče (Fn tipke, senzori, napajanje).", "Lenovo drajveri (System Update / Vantage)"); return; }
        if (id.StartsWith("SMO88")) { Set(d, "Senzor pada", 0, "Dell Free Fall senzor – štiti HDD pri padu. Za SSD nije potreban.", "Dell Free Fall Data Protection"); return; }
        if (id.StartsWith("DELL") || id.StartsWith("DLL")) { Set(d, "Dell uređaj", 1, "Dell uređaj matične ploče (Fn tipke, senzori).", "Dell drajveri (Command Update)"); return; }
        if (id == "HPQ6001") { Set(d, "Tipke i dugmad", 1, "HP Wireless Button – tipka za avionski način.", "HP Wireless Button drajver"); return; }
        if (id == "HPQ6007" || id == "HPQ8001") { Set(d, "Senzor pada", 0, "HP 3D DriveGuard – štiti HDD pri padu. Za SSD nije potreban.", "HP 3D DriveGuard"); return; }
        if (id.StartsWith("HPIC")) { Set(d, "HP uređaj", 1, "HP Insights / Application Driver – HP funkcije i podešavanja.", "HP Application Driver"); return; }
        if (id.StartsWith("HPQ") || id.StartsWith("HPI")) { Set(d, "HP uređaj", 1, "HP uređaj matične ploče.", "HP drajveri (HP Image Assistant / Support Assistant)"); return; }
        if (id.StartsWith("WCOM")) { Set(d, "Ekran na dodir", 1, "Wacom olovka / ekran na dodir.", "Wacom drajver"); return; }
        if (id.StartsWith("ELAN") || id.StartsWith("SYNA") || id.StartsWith("ALPS")) { Set(d, "Touchpad", 2, "Touchpad bez drajvera.", "touchpad drajver + Intel Serial IO"); return; }
        if (id.StartsWith("NXP")) { Set(d, "NFC", 0, "NFC čitač – nije bitno za većinu kupaca.", "NFC drajver"); return; }
        if (id.StartsWith("INT") || id.StartsWith("INTC")) { Set(d, "Čipset", 1, $"Intel uređaj matične ploče ({id}).", chipset); return; }
        Set(d, "Matična ploča", 1, "ACPI uređaj matične ploče" + (id.Length > 0 ? $" ({id})" : "") + ".", "drajveri čipseta / proizvođača laptopa");
    }

    static void DescribeUsb(DriverDevice d, string vid, string v, string name, string cls)
    {
        if (BluetoothVids.Contains(vid) && (cls == "Bluetooth" || Has(name, "Bluetooth", "Wireless")))
        { Set(d, "Bluetooth", 1, "Bluetooth bez drajvera – bežične slušalice, miš i prenos fajlova ne rade.", v + "Bluetooth drajver"); return; }
        if (WwanVids.Contains(vid) || Has(name, "WWAN", "LTE", "Mobile Broadband"))
        { Set(d, "LTE modem", 1, "LTE modem (SIM) bez drajvera – mobilni internet ne radi.", v + "WWAN drajver"); return; }
        if (cls == "Camera" || cls == "Image" || Has(name, "camera", "kamera", "IR ", "webcam"))
        { Set(d, "Kamera", 1, Has(name, "IR") ? "IR kamera bez drajvera – prijava licem (Windows Hello) ne radi." : "Kamera bez drajvera.", v + "drajver kamere"); return; }
        if (cls == "SmartCardReader" || vid == "076B") { Set(d, "Čitač kartica", 0, "Čitač pametnih kartica (smart card).", v + "smart card drajver"); return; }
        if (vid == "0BDA" && Has(name, "CRW", "Card", "Reader")) { Set(d, "Čitač kartica", 1, "Realtek USB čitač kartica – SD kartice se ne vide.", "Realtek USB Card Reader"); return; }
        if (vid == "04F3") { Set(d, "Touchpad / otisak", 1, "Elan uređaj (touchpad ili čitač otiska).", "Elan drajver"); return; }
        Set(d, "USB uređaj", 1, "Ugrađeni USB uređaj bez drajvera" + (v.Length > 0 ? $" ({v.Trim()})" : "") + ".", v + "drajver");
    }
}

// ------------------------------------------------------------------------------- USB / FOLDER
/// <summary>Indeks drajvera (INF) u folderu Drajveri na USB-u: hardverski ID → INF fajlovi (najbolji prvi).</summary>
static class UsbDriverIndex
{
    static readonly Regex IdRx = new(
        @"(?<![A-Z0-9_\\])(?:(?:PCI|USB|ACPI|HID|HDAUDIO|INTELAUDIO|IntcAudioBus|BTH|BTHENUM|SD|SDIO|UEFI|SWC|THUNDERBOLT|TBT|I2C|SPI|ISH|NVME|SCSI)\\[A-Z0-9_&.\-{}]+|\*[A-Z]{3,4}[0-9A-F]{4})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static Dictionary<string, List<string>> Build(string root, string preferDir, out int infCount)
    {
        var idx = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        infCount = 0;
        List<FileInfo> files;
        try
        {
            files = new DirectoryInfo(root).EnumerateFiles("*.inf", SearchOption.AllDirectories).Take(20000).ToList();
        }
        catch (Exception ex) { Log.Write("Indeks drajvera: " + ex.Message); return idx; }
        bool Preferred(FileInfo f) => preferDir != null && f.FullName.StartsWith(preferDir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        foreach (var f in files.OrderByDescending(Preferred).ThenByDescending(x => x.LastWriteTimeUtc))
        {
            if (f.Length > 40L * 1024 * 1024) continue;
            infCount++;
            try
            {
                using var sr = new StreamReader(f.FullName, Encoding.Default, true);
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    int c = line.IndexOf(';'); if (c >= 0) line = line.Substring(0, c);
                    if (line.IndexOf('\\') < 0 && line.IndexOf('*') < 0) continue;
                    foreach (Match m in IdRx.Matches(line))
                    {
                        string id = m.Value.TrimEnd('.', ',');
                        if (!idx.TryGetValue(id, out var l)) idx[id] = l = new List<string>();
                        if (l.Count < 6 && !l.Contains(f.FullName)) l.Add(f.FullName);
                    }
                }
            }
            catch (Exception ex) { Log.Write("INF " + f.Name + ": " + ex.Message); }
        }
        return idx;
    }

    /// <summary>Class-ID-ovi (PCI\CC_…, USB\Class_…) bi upareni s pogrešnim drajverima – preskaču se.</summary>
    static bool Generic(string id) => Regex.IsMatch(id, @"\\CC_|\\Class_|^\*PNP|^ACPI\\PNP|\\SubClass_", RegexOptions.IgnoreCase);

    public static void Match(DriverDevice d, Dictionary<string, List<string>> idx)
    {
        d.UsbInfs.Clear();
        if (idx == null) return;
        foreach (var id in d.HardwareIds.Concat(d.CompatibleIds.Where(x => !Generic(x))))
            if (idx.TryGetValue(id, out var l)) { d.UsbInfs.AddRange(l.Take(3)); return; }
    }
}

// ------------------------------------------------------------------------------- WINDOWS UPDATE
/// <summary>Drajveri s Windows Update preko Windows Update Agent COM API-ja (late binding – bez dodatnih DLL-ova).</summary>
static class WuDrivers
{
    /// <summary>Za testiranje bez Windows Update-a (UI harness).</summary>
    internal static Func<List<WuDriver>> SearchOverride { get; set; }
    static object _session;

    static object P(object o, string n, params object[] a) => o.GetType().InvokeMember(n, BindingFlags.GetProperty, null, o, a.Length == 0 ? null : a);
    static object M(object o, string n, params object[] a) => o.GetType().InvokeMember(n, BindingFlags.InvokeMethod, null, o, a.Length == 0 ? null : a);
    // PROPPUT (kao u Microsoftovom VBScript primjeru: downloader.Updates = kolekcija); ako ne uspije, opće postavljanje.
    static void S(object o, string n, object v)
    {
        try { o.GetType().InvokeMember(n, BindingFlags.PutDispProperty, null, o, new[] { v }); }
        catch (Exception) { o.GetType().InvokeMember(n, BindingFlags.SetProperty, null, o, new[] { v }); }
    }
    static string Str(object o, string n) { try { return P(o, n)?.ToString() ?? ""; } catch { return ""; } }

    static object Session()
    {
        if (_session != null) return _session;
        var t = Type.GetTypeFromProgID("Microsoft.Update.Session") ?? throw new InvalidOperationException("Windows Update agent nije dostupan na ovom sistemu.");
        var s = Activator.CreateInstance(t);
        try { S(s, "ClientApplicationID", "LaptopTester"); } catch { }
        return _session = s;
    }

    public static List<WuDriver> Search()
    {
        if (SearchOverride != null) return SearchOverride();
        var searcher = M(Session(), "CreateUpdateSearcher");
        try { S(searcher, "ServerSelection", 2); } catch { }   // 2 = direktno Microsoft Windows Update (ne WSUS)
        var res = M(searcher, "Search", "IsInstalled=0 and Type='Driver' and IsHidden=0");
        var ups = P(res, "Updates");
        int n = Convert.ToInt32(P(ups, "Count"));
        var list = new List<WuDriver>();
        for (int i = 0; i < n; i++)
        {
            var u = P(ups, "Item", i);
            var d = new WuDriver
            {
                Com = u, Title = Str(u, "Title"), HardwareId = Str(u, "DriverHardwareID"), Class = Str(u, "DriverClass"),
                Manufacturer = Str(u, "DriverManufacturer"), Model = Str(u, "DriverModel")
            };
            try { if (P(u, "DriverVerDate") is DateTime dt) d.Date = dt; } catch { }
            try { d.UpdateId = Str(P(u, "Identity"), "UpdateID"); } catch { }
            try { d.SizeMB = Convert.ToDouble(P(u, "MaxDownloadSize")) / 1048576.0; } catch { }
            if (d.UpdateId.Length == 0) d.UpdateId = d.Title + "|" + d.HardwareId;
            list.Add(d);
        }
        return list;
    }

    public static void Match(List<DriverDevice> devices, List<WuDriver> wu)
    {
        foreach (var d in devices) d.Wu.Clear();
        if (wu == null) return;
        foreach (var w in wu)
        {
            w.Device = w.HardwareId.Length == 0 ? null : devices.FirstOrDefault(d => d.AllIds.Any(id => id.Equals(w.HardwareId, StringComparison.OrdinalIgnoreCase)));
            w.Device?.Wu.Add(w);
        }
        foreach (var d in devices.Where(x => x.Wu.Count > 1))
        {
            var best = d.Wu.OrderByDescending(x => x.Date ?? DateTime.MinValue).ToList();
            d.Wu.Clear(); d.Wu.AddRange(best);
        }
    }

    /// <summary>Preuzme i instalira odabrane drajvere. Vraća broj uspješnih/neuspješnih i treba li restart.</summary>
    public static (int ok, int fail, bool reboot) Install(List<WuDriver> items, Action<string> log)
    {
        if (SearchOverride != null) { foreach (var i in items) i.Result = "Instalirano (test)"; return (items.Count, 0, false); }
        var s = Session();
        var coll = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.UpdateColl"));
        foreach (var d in items)
        {
            try { if (!(bool)P(d.Com, "EulaAccepted")) M(d.Com, "AcceptEula"); } catch { }
            M(coll, "Add", d.Com);
        }
        log($"Windows Update: preuzimam {items.Count} drajver(a), ~{items.Sum(i => i.SizeMB):0} MB …");
        var dl = M(s, "CreateUpdateDownloader");
        S(dl, "Updates", coll);
        var dres = M(dl, "Download");
        int dcode = Convert.ToInt32(P(dres, "ResultCode"));
        if (dcode >= 4) log("Windows Update: preuzimanje nije uspjelo (kod " + dcode + ").");
        log("Windows Update: instaliram …");
        var inst = M(s, "CreateUpdateInstaller");
        S(inst, "Updates", coll);
        var ires = M(inst, "Install");
        bool reboot = false;
        try { reboot = (bool)P(ires, "RebootRequired"); } catch { }
        int ok = 0, fail = 0;
        for (int i = 0; i < items.Count; i++)
        {
            int code = 4; int hr = 0;
            try { var ur = M(ires, "GetUpdateResult", i); code = Convert.ToInt32(P(ur, "ResultCode")); hr = Convert.ToInt32(P(ur, "HResult")); } catch { }
            items[i].Result = code == 2 ? "Instalirano" : code == 3 ? "Instalirano uz upozorenja" : code == 5 ? "Prekinuto" : $"Greška 0x{hr:X8}";
            if (code == 2 || code == 3) ok++; else fail++;
            log($"  {(code == 2 || code == 3 ? "✔" : "✖")} {items[i].Short} – {items[i].Result}");
        }
        return (ok, fail, reboot);
    }

    public static string Explain(Exception ex)
    {
        if (ex is TargetInvocationException tie && tie.InnerException != null) ex = tie.InnerException;
        uint hr = unchecked((uint)ex.HResult);
        return hr switch
        {
            0x8024402C or 0x80072EE7 or 0x80072EFD or 0x80072EE2 or 0x8024401C => "nema veze s Windows Update serverom (provjerite internet).",
            0x80070422 => "servis Windows Update je isključen (services.msc → Windows Update → Automatski).",
            0x8024001E => "servis Windows Update se gasi – pokušajte ponovo.",
            0x80240438 or 0x8024500C => "pristup Windows Update-u je blokiran (politika/firewall).",
            0x80244022 or 0x80244019 => "Windows Update server trenutno ne odgovara – pokušajte kasnije.",
            _ => ex.Message + (hr != 0 ? $" (0x{hr:X8})" : "")
        };
    }
}

// ------------------------------------------------------------------------------- ALAT PROIZVOĐAČA
static class DriverTools
{
    public static string ModelFolderName()
    {
        var hw = App.Hw;
        if (hw == null) return "Nepoznat_model";
        string code = hw.Get("ProductCode");
        if (code.Length > 4 && HwInfo.ShortMfg(hw.Get("Manufacturer")) == "Lenovo") code = code.Substring(0, 4); // MTM prva 4 znaka = isti model
        return AppPaths.Safe((hw.DisplayName + (code.Length > 0 ? "_" + code : "")).Replace(' ', '_'), 70);
    }

    static string Pf(string rel)
    {
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                                     Environment.GetEnvironmentVariable("ProgramW6432") ?? "" })
            try { if (root.Length > 0 && File.Exists(Path.Combine(root, rel))) return Path.Combine(root, rel); } catch { }
        return null;
    }

    static string FindHpia()
    {
        try
        {
            foreach (var dir in new[] { Path.Combine(AppPaths.ExeDir, "Alati", "HPIA"), Path.Combine(AppPaths.ExeDir, "HPIA") })
                if (File.Exists(Path.Combine(dir, "HPImageAssistant.exe"))) return Path.Combine(dir, "HPImageAssistant.exe");
            if (Directory.Exists(@"C:\SWSetup"))
                foreach (var d in Directory.GetDirectories(@"C:\SWSetup", "SP*"))
                    if (File.Exists(Path.Combine(d, "HPImageAssistant.exe"))) return Path.Combine(d, "HPImageAssistant.exe");
        }
        catch { }
        return Pf(@"HP\HPIA\HPImageAssistant.exe");
    }

    /// <summary>Alat proizvođača: pokreni automatsku instalaciju (CLI), otvori program ili ga instaliraj preko winget-a.</summary>
    public static void VendorTool(IWin32Window owner)
    {
        string mfg = HwInfo.ShortMfg(App.Hw?.Get("Manufacturer"));
        string name, gui, cli, cliArgs, wingetId;
        switch (mfg)
        {
            case "Lenovo":
                name = "Lenovo System Update"; gui = cli = Pf(@"Lenovo\System Update\tvsu.exe");
                cliArgs = "/CM -search A -action INSTALL -includerebootpackages 1,3,4 -noicon -noreboot -nolicense"; wingetId = "Lenovo.SystemUpdate";
                break;
            case "Dell":
                name = "Dell Command | Update"; cli = Pf(@"Dell\CommandUpdate\dcu-cli.exe"); gui = Pf(@"Dell\CommandUpdate\DellCommandUpdate.exe") ?? cli;
                cliArgs = "/applyUpdates -updateType=driver -reboot=disable"; wingetId = "Dell.CommandUpdate";
                break;
            case "HP":
                name = "HP Image Assistant"; gui = cli = FindHpia();
                cliArgs = "/Operation:Analyze /Category:Drivers /Selection:All /Action:Install /Silent /ReportFolder:\"" + Path.Combine(Path.GetTempPath(), "HPIA_izvjestaj") + "\" /SoftpaqDownloadFolder:\"" + Path.Combine(Path.GetTempPath(), "HPIA_paketi") + "\"";
                wingetId = null;
                break;
            default:
                if (MessageBox.Show(owner, "Za proizvođača \"" + (mfg.Length > 0 ? mfg : "nepoznat") + "\" nema podržanog alata.\n\nOtvoriti Intel Driver & Support Assistant (web)?", "Alat proizvođača",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) App.Launch("https://www.intel.com/content/www/us/en/support/detect.html");
                return;
        }
        const string T = "Alat proizvođača";
        if (cli != null)
        {
            var r = MessageBox.Show(owner, $"{name} je pronađen.\n\nDa  = automatski instaliraj sve drajvere (bez pitanja, prikazuje se izlaz)\nNe  = otvori program (sami birate)\n\nRestart se NE radi automatski.",
                T, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return;
            if (r == DialogResult.No) { App.Launch(gui, "", true); return; }
            if (!ServiceTools.NeedAdmin(T)) return;
            CommandRunnerForm.Run(name + " – instalacija drajvera", cli, cliArgs);
            return;
        }
        if (mfg == "HP")
        {
            if (MessageBox.Show(owner, "HP Image Assistant nije pronađen.\n\nPreuzmite ga s HP stranice i raspakujte u folder Alati\\HPIA pored LaptopTester.exe na USB-u – tada radi na svakom HP laptopu bez instalacije.\n\nOtvoriti HP stranicu?",
                T, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes) App.Launch("https://ftp.ext.hp.com/pub/caps-softpaq/cmit/HPIA.html");
            return;
        }
        string winget = SwCatalog.WingetPath();
        if (winget == null)
        {
            MessageBox.Show(owner, $"{name} nije instaliran, a winget nije dostupan.\n\nInstalirajte ga sa stranice Programi (katalog → Proizvođač) ili sa stranice proizvođača.", T, MessageBoxButtons.OK, MessageBoxIcon.Information);
            App.Main?.GoTo<SoftwarePage>();
            return;
        }
        if (MessageBox.Show(owner, $"{name} nije instaliran.\n\nInstalirati ga sada preko winget-a (internet)? Nakon instalacije ponovo kliknite Alat proizvođača.",
            T, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        CommandRunnerForm.Run("Instalacija – " + name, winget, $"install --id {wingetId} -e --accept-package-agreements --accept-source-agreements --disable-interactivity");
    }
}

// ------------------------------------------------------------------------------- PROZOR
/// <summary>Nedostajući drajveri: odmah pronađe uređaje bez drajvera, objasni šta su i ponudi instalaciju
/// s USB-a (Drajveri\model), s Windows Update-a ili preko alata proizvođača.</summary>
class DriverForm : Form
{
    readonly VerdictBanner _banner = new() { Title = "Tražim uređaje bez drajvera…", Sub = "Popis uređaja iz Windowsa (Upravitelj uređaja)" };
    readonly ListView _list = new() { View = View.Details, FullRowSelect = true, CheckBoxes = true, BorderStyle = BorderStyle.None, ShowItemToolTips = true, HideSelection = false };
    readonly Label _whatTitle = Ui.Lbl("Odaberite uređaj u listi", Theme.Bold, Theme.Text, false);
    readonly Label _what = Ui.Lbl("Ovdje se prikazuje šta je uređaj, zašto je bitan i odakle se može instalirati drajver.", Theme.Base, Theme.Muted, false);
    readonly FlowLayoutPanel _devBtns = Ui.Flow(false);
    readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true, BorderStyle = BorderStyle.None,
                                    BackColor = Color.FromArgb(20, 24, 32), ForeColor = Color.FromArgb(220, 225, 235) };
    readonly Label _status = Ui.Lbl("", Theme.Small, Theme.Muted);
    readonly Spinner _spin = new() { Visible = false };
    readonly UiButton _install, _wuBtn, _folderBtn, _vendorBtn, _pageBtn, _rescanBtn;
    readonly ContextMenuStrip _menu = new();

    List<DriverDevice> _devices = new();
    List<WuDriver> _wu;
    Dictionary<string, List<string>> _usb;
    string _usbRoot, _scanError, _wuError;
    bool _busy, _wuSearching, _changed, _filling;
    readonly HashSet<string> _checked = new(StringComparer.OrdinalIgnoreCase), _unchecked = new(StringComparer.OrdinalIgnoreCase);

    public static void ShowTool()
    {
        using var f = new DriverForm();
        f.ShowDialog(App.Main);
    }

    public DriverForm()
    {
        Text = "Nedostajući drajveri"; Font = Theme.Base; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
        Size = new Size(Theme.S(1180), Theme.S(790)); MinimumSize = new Size(Theme.S(900), Theme.S(600)); BackColor = Theme.Bg; MinimizeBox = false; KeyPreview = true;
        Ui.FitToScreen(this);
        _log.Font = Theme.Mono;
        _list.Font = Theme.Base;

        foreach (var (n, w) in new[] { ("Uređaj", 262), ("Vrsta", 150), ("Važnost", 96), ("Problem", 176), ("Rješenje", 292), ("Hardverski ID", 200) })
            _list.Columns.Add(n, Theme.S(w));
        _list.Resize += (s, e) => FitColumns();
        _list.SelectedIndexChanged += (s, e) => ShowDetails();
        _list.ItemChecked += (s, e) => { if (_filling) return; var k = Key(e.Item.Tag); if (k == null) return; (e.Item.Checked ? _checked : _unchecked).Add(k); (e.Item.Checked ? _unchecked : _checked).Remove(k); UpdateInstallButton(); };
        _list.ContextMenuStrip = _menu;
        _menu.Opening += (s, e) => BuildMenu(e);

        // gornji banner
        var top = new Panel { BackColor = Theme.Bg, Padding = new Padding(Theme.S(14), Theme.S(12), Theme.S(14), Theme.S(8)) };
        Ui.AddFill(top, _banner);

        // lista
        var listHost = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(6)) };
        Ui.AddFill(listHost, _list);
        var mid = new Panel { BackColor = Theme.Bg, Padding = new Padding(Theme.S(14), 0, Theme.S(14), 0) };
        Ui.AddFill(mid, listHost);

        // detalji + dnevnik
        var bottom = new Panel { BackColor = Theme.Bg, Padding = new Padding(Theme.S(14), Theme.S(8), Theme.S(14), 0) };
        var detail = new Panel { BackColor = Color.White, Padding = new Padding(Theme.S(14), Theme.S(10), Theme.S(14), Theme.S(6)) };
        _devBtns.Height = Theme.S(40); _devBtns.WrapContents = false;
        Ui.AddFill(detail, _what);
        Ui.AddTop(detail, _whatTitle, Theme.S(26));
        Ui.AddBottom(detail, _devBtns);
        var logHost = new Panel { BackColor = _log.BackColor, Padding = new Padding(Theme.S(10), Theme.S(8), Theme.S(6), Theme.S(8)) };
        Ui.AddFill(logHost, _log);
        Ui.AddFill(bottom, detail);
        Ui.AddRight(bottom, logHost, Theme.S(430));
        Ui.AddRight(bottom, Ui.Gap(10), Theme.S(10));

        // dugmad
        var bar = Ui.Flow(false); bar.Padding = new Padding(Theme.S(10), Theme.S(8), Theme.S(10), Theme.S(8));
        _install = new UiButton("Instaliraj označeno", BtnKind.Success, InstallChecked) { Glyph = G.Download, Enabled = false };
        _wuBtn = new UiButton("Windows Update ↗", BtnKind.Secondary, () => _ = SearchWu(true)) { Glyph = G.Update };
        _folderBtn = new UiButton("Iz foldera…", BtnKind.Secondary, PickFolder) { Glyph = G.Folder };
        _vendorBtn = new UiButton("Alat proizvođača ↗", BtnKind.Secondary, () => Safe(() => DriverTools.VendorTool(this))) { Glyph = G.Wrench };
        _pageBtn = new UiButton("Web proizvođača ↗", BtnKind.Ghost, () => Vendor.OpenDrivers(App.Hw)) { Glyph = G.Globe };
        _rescanBtn = new UiButton("Skeniraj", BtnKind.Ghost, () => _ = Rescan(true)) { Glyph = G.Refresh };
        foreach (var b in new[] { _install, _wuBtn, _folderBtn, _vendorBtn, _pageBtn, _rescanBtn }) bar.Controls.Add(b);
        bar.Controls.Add(new UiButton("Zatvori", BtnKind.Ghost, Close));
        _spin.Margin = new Padding(Theme.S(10), Theme.S(9), 0, 0);
        _status.Margin = new Padding(Theme.S(6), Theme.S(11), 0, 0);
        bar.Controls.Add(_spin); bar.Controls.Add(_status);

        Ui.AddFill(this, mid);
        Ui.AddTop(this, top, Theme.S(118));
        Ui.AddBottom(this, bar, Theme.S(58));
        Ui.AddBottom(this, bottom, Theme.S(166));

        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape && !_busy) Close(); if (e.KeyCode == Keys.F5 && !_busy) _ = Rescan(true); };
        Shown += async (s, e) => await Start();
        FormClosing += (s, e) =>
        {
            if (_busy && MessageBox.Show(this, "Instalacija je u toku. Zatvoriti prozor? (instalacija se nastavlja u pozadini)", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
        };
        FormClosed += (s, e) => { if (_changed) try { App.Main?.Collect(); } catch { } };
    }

    // ---------------------------------------------------------------- tok
    async Task Start()
    {
        await Rescan(false);
        if (IsDisposed) return;
        var usbTask = Directory.Exists(AppPaths.DriversDir) ? IndexFolder(AppPaths.DriversDir, true) : Task.CompletedTask;
        bool need = _devices.Any(d => !d.Disabled && d.Importance > 0);
        Task wuTask = Task.CompletedTask;
        if (need && Online()) wuTask = SearchWu(false);
        else if (need) Note("Windows Update: nema interneta – koristite USB folder (Drajveri) ili spojite LAN/mobitel pa kliknite Windows Update.");
        await Task.WhenAll(usbTask, wuTask);
    }

    static bool Online() { try { return SearchOverrideActive || NetworkInterface.GetIsNetworkAvailable(); } catch { return false; } }
    static bool SearchOverrideActive => WuDrivers.SearchOverride != null;

    async Task Rescan(bool userAction)
    {
        if (_busy) return;
        SetBusy(true, "Čitam uređaje…");
        if (userAction && App.Hw?.IsAdmin == true && DriverScan.Override == null)
            await Task.Run(() => Shell.Run("pnputil.exe", "/scan-devices", 60000));
        string err = null;
        var devs = await Task.Run(() => { try { return DriverScan.Scan(out err); } catch (Exception ex) { err = ex.Message; return new List<DriverDevice>(); } });
        if (IsDisposed) return;
        _devices = devs; _scanError = err;
        foreach (var d in _devices) UsbDriverIndex.Match(d, _usb);
        WuDrivers.Match(_devices, _wu);
        SetBusy(false);
        Fill();
        if (err != null) Note("Greška: " + err);
        else Note(_devices.Count == 0 ? "Svi uređaji imaju drajvere." : $"Pronađeno {_devices.Count(d => !d.Disabled && !d.Generic)} bez drajvera / s greškom" +
            (_devices.Any(d => d.Generic) ? $", {_devices.Count(d => d.Generic)} s osnovnim drajverom" : "") + (_devices.Any(d => d.Disabled) ? $", {_devices.Count(d => d.Disabled)} onemogućenih" : "") + ".");
    }

    async Task IndexFolder(string root, bool auto)
    {
        Note((auto ? "USB: " : "Folder: ") + "tražim drajvere u " + root + " …");
        int n = 0;
        string prefer = Path.Combine(AppPaths.DriversDir, DriverTools.ModelFolderName());
        var idx = await Task.Run(() => UsbDriverIndex.Build(root, prefer, out n));
        if (IsDisposed) return;
        if (n == 0) { Note((auto ? "USB" : "Folder") + ": nema .inf drajvera." + (auto ? " (Servisni alati → Izvezi drajvere na USB, ili raspakujte paket drajvera proizvođača u Drajveri\\<model>)" : "")); return; }
        _usb = idx; _usbRoot = root;
        foreach (var d in _devices) UsbDriverIndex.Match(d, _usb);
        int hit = _devices.Count(d => d.UsbInfs.Count > 0);
        Note($"{(auto ? "USB" : "Folder")}: {n} INF fajlova · odgovara za {hit} od {_devices.Count} uređaja.");
        Fill();
    }

    async Task SearchWu(bool userAction)
    {
        if (_wuSearching) return;
        if (userAction && !Online() && MessageBox.Show(this, "Izgleda da nema interneta. Ipak pokušati Windows Update?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        _wuSearching = true; _wuError = null; _wuBtn.Enabled = false;
        UpdateBanner(); Busy();
        Note("Windows Update: tražim drajvere (obično 1–3 min, potreban internet) …");
        var sw = Stopwatch.StartNew();
        string err = null;
        var res = await Task.Run(() => { try { return WuDrivers.Search(); } catch (Exception ex) { err = WuDrivers.Explain(ex); Log.Write("WU drajveri: " + ex); return null; } });
        if (IsDisposed) return;
        _wuSearching = false; _wuBtn.Enabled = true;
        if (res == null) { _wuError = err; Note("Windows Update: " + err); }
        else
        {
            _wu = res;
            WuDrivers.Match(_devices, _wu);
            Note($"Windows Update: {res.Count} drajvera za ovaj laptop ({sw.Elapsed.TotalSeconds:0} s) · rješava {_devices.Count(d => d.Wu.Count > 0)} od {_devices.Count} uređaja.");
        }
        Busy();
        Fill();
    }

    void PickFolder()
    {
        using var fb = new FolderBrowserDialog { Description = "Folder s drajverima (.inf) – npr. raspakovan paket drajvera proizvođača (SCCM driver pack). Pretražuju se i podfolderi.",
                                                 SelectedPath = Directory.Exists(AppPaths.DriversDir) ? AppPaths.DriversDir : AppPaths.ExeDir, ShowNewFolderButton = false };
        if (fb.ShowDialog(this) != DialogResult.OK) return;
        _ = IndexFolder(fb.SelectedPath, false);
    }

    // ---------------------------------------------------------------- instalacija
    async void InstallChecked()
    {
        if (_busy) return;
        var tags = _list.CheckedItems.Cast<ListViewItem>().Select(i => i.Tag).ToList();
        var infs = new List<string>(); var wus = new List<WuDriver>(); var none = new List<DriverDevice>();
        foreach (var t in tags)
        {
            if (t is WuDriver w) { wus.Add(w); continue; }
            if (t is not DriverDevice d) continue;
            if (d.UsbInfs.Count > 0) infs.Add(d.UsbInfs[0]);
            else if (d.Wu.Count > 0) wus.Add(d.Wu[0]);
            else none.Add(d);
        }
        infs = infs.Distinct(StringComparer.OrdinalIgnoreCase).ToList(); wus = wus.Distinct().ToList();
        if (wus.Count > 0 && _wuSearching)
        {
            MessageBox.Show(this, "Pretraga Windows Update-a je još u toku. Sačekajte da se završi pa ponovo kliknite Instaliraj.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (infs.Count + wus.Count == 0)
        {
            MessageBox.Show(this, "Označeni uređaji nemaju automatski izvor drajvera.\n\nMogućnosti: Windows Update (internet), Iz foldera… (paket drajvera proizvođača), Alat proizvođača ili Stranica proizvođača.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        string msg = $"Instalirati {infs.Count + wus.Count} drajver(a)?\n\n" +
                     (infs.Count > 0 ? $"• S USB-a / iz foldera: {infs.Count}\n" : "") +
                     (wus.Count > 0 ? $"• Windows Update: {wus.Count} (preuzimanje ~{Math.Max(1, wus.Sum(x => x.SizeMB)):0} MB)\n" : "") +
                     (none.Count > 0 ? $"• Bez izvora (preskače se): {none.Count}\n" : "") +
                     "\nNe gasite laptop dok traje. Ekran može kratko zatreperiti (grafički drajver).";
        if (MessageBox.Show(this, msg, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        if (DriverScan.Override == null && !ServiceTools.NeedAdmin("Instalacija drajvera")) return;

        SetBusy(true, "Instaliram…");
        int ok = 0, fail = 0, noDev = 0; bool reboot = false;
        await Task.Run(() =>
        {
            foreach (var inf in infs)
            {
                NoteT("pnputil: " + Path.GetFileName(Path.GetDirectoryName(inf)) + "\\" + Path.GetFileName(inf) + " …");
                var (code, output) = DriverScan.Override != null ? (0, "test") : Shell.Run("pnputil.exe", $"/add-driver \"{inf}\" /install", 600000);
                if (code == 0 || code == 3010) { ok++; NoteT("  ✔ instaliran" + (code == 3010 ? " (potreban restart)" : "")); }
                else if (code == 259) { noDev++; NoteT("  • dodan u Windows, ali nije bolji od postojećeg / ne odgovara uređaju"); }
                else { fail++; NoteT("  ✖ greška " + code + ": " + LastLines(output)); }
                if (code == 3010) reboot = true;
            }
            if (wus.Count > 0)
            {
                try { var r = WuDrivers.Install(wus, NoteT); ok += r.ok; fail += r.fail; reboot |= r.reboot; }
                catch (Exception ex) { fail += wus.Count; NoteT("Windows Update: " + WuDrivers.Explain(ex)); Log.Write("WU instalacija: " + ex); }
            }
            if (DriverScan.Override == null) Shell.Run("pnputil.exe", "/scan-devices", 120000);
        });
        if (IsDisposed) return;
        _changed = ok > 0;
        SetBusy(false);
        Note($"Gotovo: uspješno {ok}" + (noDev > 0 ? $", bez promjene {noDev}" : "") + (fail > 0 ? $", greške {fail}" : "") + (reboot ? " · POTREBAN RESTART" : "") + ".");
        if (_wu != null) { _wu.RemoveAll(w => w.Result.StartsWith("Instalirano")); }
        await Rescan(false);
        App.Main?.Toast($"Drajveri: instalirano {ok}" + (fail > 0 ? $", greške {fail}" : "") + (reboot ? " – potreban restart" : ""), fail > 0 ? Lvl.Warn : Lvl.Good);
        if (reboot && MessageBox.Show(this, "Za završetak instalacije potreban je restart.\n\nRestartovati laptop sada?", Text,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
        {
            Session.Save(); Settings.Save();
            App.Launch("shutdown.exe", "/r /t 5 /c \"LaptopTester: restart nakon instalacije drajvera\"");
        }
    }

    static string LastLines(string s)
    {
        var lines = (s ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        return string.Join(" · ", lines.Skip(Math.Max(0, lines.Count - 2)));
    }

    // ---------------------------------------------------------------- prikaz
    static string Key(object tag) => tag switch { DriverDevice d => "d:" + d.InstanceId, WuDriver w => "w:" + w.UpdateId, _ => null };

    bool DefaultChecked(object tag) => tag switch
    {
        DriverDevice d => !d.Disabled && d.Importance > 0 && (d.UsbInfs.Count > 0 || d.Wu.Count > 0),
        _ => false
    };

    string SourceText(DriverDevice d)
    {
        if (d.Disabled) return "uključiti (desni klik → Omogući)";
        var parts = new List<string>();
        if (d.UsbInfs.Count > 0) parts.Add((_usbRoot != null && !_usbRoot.Equals(AppPaths.DriversDir, StringComparison.OrdinalIgnoreCase) ? "Folder: " : "USB: ") + Path.GetFileName(Path.GetDirectoryName(d.UsbInfs[0])) + "\\" + Path.GetFileName(d.UsbInfs[0]));
        if (d.Wu.Count > 0) parts.Add("Windows Update: " + d.Wu[0].Short);
        if (parts.Count > 0) return string.Join("  ·  ", parts);
        if (_wuSearching) return "tražim na Windows Update…";
        return "nema automatskog izvora – " + d.Package;
    }

    void Fill()
    {
        if (IsDisposed) return;
        _filling = true;
        string selKey = _list.SelectedItems.Count > 0 ? Key(_list.SelectedItems[0].Tag) : null;
        _list.BeginUpdate();
        _list.Items.Clear(); _list.Groups.Clear();
        var gMissing = new ListViewGroup("m", "Bez drajvera ili s greškom");
        var gGeneric = new ListViewGroup("g", "Radi s osnovnim Windows drajverom – preporučeno instalirati pravi");
        var gDisabled = new ListViewGroup("x", "Onemogućeni uređaji");
        var gUpdates = new ListViewGroup("u", "Novije verzije za ispravne uređaje (Windows Update, opcionalno)");
        foreach (var g in new[] { gMissing, gGeneric, gDisabled, gUpdates }) _list.Groups.Add(g);
        ListViewItem sel = null;
        foreach (var d in _devices)
        {
            var it = new ListViewItem(d.DisplayName) { Tag = d, UseItemStyleForSubItems = false, Group = d.Disabled ? gDisabled : d.Generic ? gGeneric : gMissing, ToolTipText = d.What };
            it.SubItems.Add(d.Category);
            var imp = it.SubItems.Add(d.ImportanceText); imp.ForeColor = d.Disabled ? Theme.Muted : d.Importance >= 2 ? Theme.Fail : d.Importance == 1 ? Theme.Warn : Theme.Muted;
            imp.Font = Theme.SmallBold;
            it.SubItems.Add(d.Problem);
            bool has = d.UsbInfs.Count > 0 || d.Wu.Count > 0;
            var src = it.SubItems.Add(SourceText(d)); src.ForeColor = has ? Theme.Ok : Theme.Muted;
            var hid = it.SubItems.Add(d.ShortId); hid.ForeColor = Theme.Muted; hid.Font = Theme.Small;
            Check(it);
            _list.Items.Add(it);
            if (Key(d) == selKey) sel = it;
        }
        if (_wu != null)
            foreach (var w in _wu.Where(x => x.Device == null))
            {
                var it = new ListViewItem(w.Model.Length > 0 ? w.Model : w.Title) { Tag = w, UseItemStyleForSubItems = false, Group = gUpdates, ToolTipText = w.Title };
                it.SubItems.Add(w.Class.Length > 0 ? w.Class : "Drajver");
                var imp = it.SubItems.Add("Opcionalno"); imp.ForeColor = Theme.Muted; imp.Font = Theme.SmallBold;
                it.SubItems.Add("radi – postoji novija verzija");
                var src = it.SubItems.Add("Windows Update: " + w.Short + (w.SizeMB > 0 ? $" · {w.SizeMB:0.#} MB" : "")); src.ForeColor = Theme.Accent;
                var hid = it.SubItems.Add(w.HardwareId); hid.ForeColor = Theme.Muted; hid.Font = Theme.Small;
                Check(it);
                _list.Items.Add(it);
                if (Key(w) == selKey) sel = it;
            }
        _list.EndUpdate();
        _filling = false;
        if (sel != null) { sel.Selected = true; sel.EnsureVisible(); }
        else if (_list.Items.Count > 0 && _list.SelectedItems.Count == 0) _list.Items[0].Selected = true;
        else ShowDetails();
        FitColumns();
        UpdateBanner();
        UpdateInstallButton();
    }

    static string Key(DriverDevice d) => Key((object)d);
    static string Key(WuDriver w) => Key((object)w);

    void Check(ListViewItem it)
    {
        string k = Key(it.Tag);
        it.Checked = _checked.Contains(k) || !_unchecked.Contains(k) && DefaultChecked(it.Tag);
    }

    void FitColumns()
    {
        if (_list.Columns.Count < 6) return;
        int fixedW = 0; for (int i = 0; i < 5; i++) fixedW += _list.Columns[i].Width;
        _list.Columns[5].Width = Math.Max(Theme.S(160), _list.ClientSize.Width - fixedW - 4);
    }

    void UpdateInstallButton()
    {
        int n = _list.CheckedItems.Count;
        _install.Text = n > 0 ? $"Instaliraj označeno ({n})" : "Instaliraj označeno";
        _install.Enabled = n > 0 && !_busy;
    }

    void UpdateBanner()
    {
        var real = _devices.Where(d => !d.Disabled).ToList();
        int missing = real.Count(d => !d.Generic), generic = real.Count(d => d.Generic), important = real.Count(d => d.Importance >= 2);
        int wu = real.Count(d => d.Wu.Count > 0), usb = real.Count(d => d.UsbInfs.Count > 0), noSrc = real.Count(d => d.Wu.Count == 0 && d.UsbInfs.Count == 0 && d.Importance > 0);
        int updates = _wu?.Count(w => w.Device == null) ?? 0;
        var areas = new List<(string, FSev)>();
        if (_scanError != null)
        {
            _banner.Sev = FSev.Warn; _banner.Title = "Popis uređaja nije dostupan"; _banner.Sub = _scanError;
        }
        else if (real.Count == 0)
        {
            _banner.Sev = FSev.Ok;
            _banner.Title = "Svi uređaji imaju drajvere";
            _banner.Sub = "Windows ne prijavljuje uređaje bez drajvera ni s greškom." + (_devices.Any(d => d.Disabled) ? $" Onemogućenih: {_devices.Count(d => d.Disabled)}." : "");
            if (updates > 0) areas.Add(($"Windows Update: {updates} novijih (opcionalno)", FSev.Info));
        }
        else
        {
            _banner.Sev = important > 0 ? FSev.Bad : FSev.Warn;
            _banner.Title = missing > 0 ? $"{missing} {Plural(missing, "uređaj", "uređaja", "uređaja")} bez drajvera" + (generic > 0 ? $" + {generic} s osnovnim drajverom" : "")
                                        : $"{generic} {Plural(generic, "uređaj radi", "uređaja rade", "uređaja radi")} s osnovnim drajverom";
            _banner.Sub = $"Bitno: {real.Count(d => d.Importance >= 2)} · Preporučeno: {real.Count(d => d.Importance == 1)} · Opcionalno: {real.Count(d => d.Importance == 0)}" +
                          (noSrc > 0 && !_wuSearching ? "   ·   za uređaje bez izvora: Iz foldera / Alat proizvođača" : "");
            if (usb > 0) areas.Add(($"USB: {usb}", FSev.Ok));
            if (wu > 0) areas.Add(($"Windows Update: {wu}", FSev.Ok));
            if (noSrc > 0 && !_wuSearching) areas.Add(($"bez izvora: {noSrc}", FSev.Warn));
        }
        if (_wuSearching) areas.Add(("Windows Update: tražim…", FSev.Info));
        else if (_wuError != null) areas.Add(("Windows Update: greška", FSev.Warn));
        _banner.Areas = areas;
        _banner.Invalidate();
    }

    static string Plural(int n, string one, string few, string many) => n % 10 == 1 && n % 100 != 11 ? one : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? few : many;

    object Selected => _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag : null;

    void ShowDetails()
    {
        while (_devBtns.Controls.Count > 0) _devBtns.Controls[0].Dispose();
        void Btn(string text, Action a) => _devBtns.Controls.Add(new UiButton(text, BtnKind.Ghost, () => Safe(a)) { Margin = new Padding(0, 0, Theme.S(6), 0) });
        switch (Selected)
        {
            case DriverDevice d:
                _whatTitle.Text = d.DisplayName + (d.DisplayName != d.Name ? "   (Windows: " + d.Name + ")" : d.Vendor.Length > 0 && d.Name.IndexOf(d.Vendor, StringComparison.OrdinalIgnoreCase) < 0 ? "  ·  " + d.Vendor : "");
                _what.Text = d.What + "\n" +
                             $"Potreban paket: {d.Package}   ·   Stanje: {d.Problem}\n" +
                             "Izvor: " + SourceText(d);
                _what.ForeColor = Theme.Text;
                Btn("Katalog po HW ID ↗", () => App.Launch("https://www.catalog.update.microsoft.com/Search.aspx?q=" + Uri.EscapeDataString(d.ShortId)));
                Btn("Kopiraj HW ID", () => { App.Copy(string.Join(Environment.NewLine, d.HardwareIds.DefaultIfEmpty(d.InstanceId))); App.Main?.Toast("Hardverski ID kopiran."); });
                if (d.Disabled) Btn("Omogući uređaj", () => Enable(d));
                Btn("Upravitelj uređaja", () => App.Launch("devmgmt.msc"));
                break;
            case WuDriver w:
                _whatTitle.Text = w.Model.Length > 0 ? w.Model : w.Title;
                _what.Text = "Uređaj ima drajver i radi – na Windows Update postoji novija verzija. Instalacija nije obavezna.\n" +
                             $"{w.Title}\nProizvođač: {w.Manufacturer} · datum: {w.Date:dd.MM.yyyy}" + (w.SizeMB > 0 ? $" · {w.SizeMB:0.#} MB" : "");
                _what.ForeColor = Theme.Text;
                Btn("Kopiraj HW ID", () => { App.Copy(w.HardwareId); App.Main?.Toast("Hardverski ID kopiran."); });
                break;
            default:
                _whatTitle.Text = _devices.Count == 0 && _scanError == null ? "Nema uređaja bez drajvera" : "Odaberite uređaj u listi";
                _what.Text = "Ovdje se prikazuje šta je uređaj, zašto je bitan i odakle se može instalirati drajver.\n" +
                             "Savjet za bulk: na prvom laptopu modela instalirajte sve drajvere pa Servisni alati → Izvezi drajvere na USB. Na ostalima ih ovaj prozor sam pronađe.";
                _what.ForeColor = Theme.Muted;
                break;
        }
    }

    void BuildMenu(System.ComponentModel.CancelEventArgs e)
    {
        _menu.Items.Clear();
        if (Selected is DriverDevice d)
        {
            _menu.Items.Add("Katalog po HW ID ↗", null, (s, a) => App.Launch("https://www.catalog.update.microsoft.com/Search.aspx?q=" + Uri.EscapeDataString(d.ShortId)));
            _menu.Items.Add("Kopiraj hardverski ID", null, (s, a) => App.Copy(string.Join(Environment.NewLine, d.HardwareIds.DefaultIfEmpty(d.InstanceId))));
            if (d.Disabled) _menu.Items.Add("Omogući uređaj", null, (s, a) => Enable(d));
        }
        _menu.Items.Add("Označi sve s izvorom", null, (s, a) => SetChecks(it => it.Tag is DriverDevice x && (x.UsbInfs.Count > 0 || x.Wu.Count > 0) && !x.Disabled));
        _menu.Items.Add("Odznači sve", null, (s, a) => SetChecks(_ => false));
        _menu.Items.Add("Upravitelj uređaja", null, (s, a) => App.Launch("devmgmt.msc"));
        e.Cancel = false;
    }

    void SetChecks(Func<ListViewItem, bool> f)
    {
        foreach (ListViewItem it in _list.Items) it.Checked = f(it);
    }

    async void Enable(DriverDevice d)
    {
        if (!ServiceTools.NeedAdmin("Omogući uređaj")) return;
        SetBusy(true, "Uključujem…");
        var (code, output) = await Task.Run(() => Shell.Run("pnputil.exe", $"/enable-device \"{d.InstanceId}\"", 60000));
        SetBusy(false);
        Note(code == 0 || code == 3010 ? "Uređaj uključen: " + d.Name : "Uključivanje nije uspjelo (" + code + "): " + LastLines(output) + "  – probajte u Upravitelju uređaja (desni klik → Omogući).");
        _changed |= code == 0 || code == 3010;
        await Rescan(false);
    }

    // ---------------------------------------------------------------- pomoćno
    void SetBusy(bool b, string text = null)
    {
        _busy = b;
        foreach (var btn in new[] { _folderBtn, _rescanBtn }) btn.Enabled = !b;
        _wuBtn.Enabled = !b && !_wuSearching;
        if (text != null) _status.Text = text;
        Busy();
        UpdateInstallButton();
    }

    void Busy()
    {
        bool any = _busy || _wuSearching;
        _spin.Visible = any;
        if (!any) _status.Text = _devices.Count > 0 || _wu != null ? "Desni klik → više opcija" : "";
        else if (!_busy && _wuSearching) _status.Text = "Windows Update…";
    }

    void Note(string s)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { try { BeginInvoke((Action)(() => Note(s))); } catch { } return; }
        _log.AppendText((_log.TextLength > 0 ? Environment.NewLine : "") + DateTime.Now.ToString("HH:mm:ss") + "  " + s);
        Log.Write("Drajveri: " + s);
    }

    void NoteT(string s) => Note(s);

    void Safe(Action a)
    {
        try { a(); } catch (Exception ex) { Log.Write("Drajveri: " + ex); MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}

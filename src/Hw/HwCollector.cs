using System.Management;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;

namespace LaptopTester;

/// <summary>Prikuplja sve informacije o laptopu. Svaki korak je izolovan – greška u jednom ne ruši ostale.</summary>
static class HwCollector
{
    public static HwInfo Collect(Action<string> progress)
    {
        var hw = new HwInfo { IsAdmin = App.IsAdmin };
        List<ManagementBaseObject> pnp = new();

        void Step(string name, Action a)
        {
            progress?.Invoke(name);
            var sw = Stopwatch.StartNew();
            try { a(); }
            catch (Exception ex) { Log.Write($"Korak '{name}': {ex}"); }
            Log.Write($"Korak '{name}': {sw.ElapsedMilliseconds} ms");
        }

        Step("Sistem i BIOS", () => CollectSystem(hw));
        Step("Procesor", () => CollectCpu(hw));
        Step("Memorija", () => CollectMemory(hw));
        Step("Popis uređaja", () => pnp = Wmi.Query("SELECT Name, PNPClass, PNPDeviceID, Status, ConfigManagerErrorCode FROM Win32_PnPEntity"));
        Step("Diskovi i SMART", () => CollectStorage(hw));
        Step("Grafika i ekran", () => CollectGpuDisplay(hw));
        Step("Baterija", () => CollectBattery(hw));
        Step("Mreža i bežično", () => CollectNetwork(hw, pnp));
        Step("Zvuk", () => CollectAudio(hw));
        Step("Ostali uređaji", () => { CollectDevices(hw, pnp); hw.DevicesChecked = pnp.Count > 0; });
        Step("Windows i aktivacija", () => CollectWindows(hw));
        Step("Sigurnost i vlasništvo", () => SecurityProbe.CollectSecurity(hw));
        Step("Stabilnost (dnevnik događaja)", () => SecurityProbe.CollectStability(hw));
        Step("Analiza", () => Analyze(hw));
        hw.Collected = DateTime.Now;
        return hw;
    }

    static readonly string[] Junk = { "", "none", "to be filled by o.e.m.", "system version", "default string", "not applicable",
        "system product name", "system serial number", "0", "o.e.m.", "not specified", "invalid", "123456789", "lenovo", "chassis serial number" };
    static bool Good(string s) => !Junk.Contains((s ?? "").Trim().ToLowerInvariant());

    // ---------------------------------------------------------------- SISTEM
    static void CollectSystem(HwInfo h)
    {
        var cs = Wmi.First("SELECT Manufacturer, Model, SystemSKUNumber, SystemFamily, TotalPhysicalMemory, Name, Domain, PartOfDomain FROM Win32_ComputerSystem");
        var pr = Wmi.First("SELECT Name, Version, IdentifyingNumber, UUID FROM Win32_ComputerSystemProduct");
        var bios = Wmi.First("SELECT SMBIOSBIOSVersion, Manufacturer, ReleaseDate, SerialNumber, EmbeddedControllerMajorVersion, EmbeddedControllerMinorVersion FROM Win32_BIOS");
        var bb = Wmi.First("SELECT Manufacturer, Product, SerialNumber FROM Win32_BaseBoard");
        var enc = Wmi.First("SELECT ChassisTypes, SMBIOSAssetTag, SerialNumber FROM Win32_SystemEnclosure");

        string mfg = Wmi.Str(cs, "Manufacturer"), model = Wmi.Str(cs, "Model"), ver = Wmi.Str(pr, "Version"),
               fam = Wmi.Str(cs, "SystemFamily"), sku = Wmi.Str(cs, "SystemSKUNumber");
        string name, code;
        if (mfg.ToUpperInvariant().Contains("LENOVO"))
        {
            name = Good(ver) ? ver : Good(fam) ? fam : model;
            code = model;                 // MTM, npr. 20T4S0B400
        }
        else
        {
            name = model;
            code = Good(sku) ? sku : "";  // Dell System SKU / HP product number
        }
        string serial = Wmi.Str(bios, "SerialNumber");
        if (!Good(serial)) serial = Wmi.Str(pr, "IdentifyingNumber");
        if (!Good(serial)) serial = Wmi.Str(enc, "SerialNumber");
        if (!Good(serial)) serial = "";

        h.Set("Manufacturer", mfg);
        h.Set("ModelName", name);
        h.Set("ProductCode", code);
        h.Set("Serial", serial);
        h.Set("Bios", Wmi.Str(bios, "SMBIOSBIOSVersion"));
        var bd = Wmi.Date(bios, "ReleaseDate");
        h.Set("BiosDate", bd?.ToString("yyyy-MM-dd") ?? "");

        string chassis = "";
        if (Wmi.Raw(enc, "ChassisTypes") is ushort[] ct && ct.Length > 0)
            chassis = ct[0] switch
            {
                3 => "Desktop", 4 => "Low profile desktop", 6 => "Mini tower", 7 => "Tower", 8 => "Prijenosni", 9 => "Laptop",
                10 => "Notebook", 13 => "All-in-one", 14 => "Sub notebook", 30 => "Tablet", 31 => "Konvertibilni (2-u-1)",
                32 => "Odvojivi (2-u-1)", 35 => "Mini PC", 36 => "Stick PC", _ => "Tip " + ct[0]
            };

        string boot = "";
        try { if (Native.GetFirmwareType(out int ft)) boot = ft == 2 ? "UEFI" : ft == 1 ? "Legacy BIOS" : "Nepoznato"; } catch { }
        long sb = Reg.Long(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled");
        string secure = sb == 1 ? "Uključen" : sb == 0 ? "Isključen" : (boot == "Legacy BIOS" ? "Nije podržan (Legacy)" : "Nepoznato");
        h.Set("BootMode", boot);
        h.Set("SecureBoot", secure);

        string tpm = "";
        var t = Wmi.First("SELECT * FROM Win32_Tpm", @"root\cimv2\Security\MicrosoftTpm");
        if (t != null)
        {
            string spec = Wmi.Str(t, "SpecVersion").Split(',')[0].Trim();
            bool? en = Wmi.Bool(t, "IsEnabled_InitialValue");
            tpm = "TPM " + spec + (en == false ? " (onemogućen)" : " (aktivan)");
            var tm = Wmi.Str(t, "ManufacturerIdTxt");
            if (tm.Length > 0) tpm += " · " + tm;
        }
        else
        {
            var dev = Wmi.First("SELECT Name FROM Win32_PnPEntity WHERE Name LIKE '%Trusted Platform%'");
            tpm = dev != null ? Wmi.Str(dev, "Name") : (h.IsAdmin ? "Nije pronađen" : "Nepoznato (potrebna admin prava)");
        }
        h.Set("Tpm", tpm);

        var s = new InfoSection("Sistem");
        s.Add("Proizvođač", mfg);
        s.Add("Model", name);
        if (code.Length > 0) s.Add(mfg.ToUpperInvariant().Contains("LENOVO") ? "Tip mašine (MTM)" : "Šifra proizvoda / SKU", code);
        if (Good(fam) && fam != name) s.Add("Porodica", fam);
        s.Add("Serijski broj / Service Tag", serial.Length > 0 ? serial : "Nije pronađen", serial.Length > 0 ? Lvl.Normal : Lvl.Warn);
        s.Add("Tip kućišta", chassis);
        s.Add("BIOS verzija", Wmi.Str(bios, "SMBIOSBIOSVersion") + (bd != null ? "  (" + bd.Value.ToString("dd.MM.yyyy") + ")" : ""));
        s.Add("BIOS proizvođač", Wmi.Str(bios, "Manufacturer"));
        long ecMaj = Wmi.Long(bios, "EmbeddedControllerMajorVersion", 255), ecMin = Wmi.Long(bios, "EmbeddedControllerMinorVersion", 255);
        if (ecMaj != 255 && ecMaj > 0) s.Add("EC firmware", ecMaj + "." + ecMin.ToString("00"));
        s.Add("Matična ploča", (Wmi.Str(bb, "Manufacturer") + " " + Wmi.Str(bb, "Product")).Trim());
        var bbSn = Wmi.Str(bb, "SerialNumber");
        if (Good(bbSn)) s.Add("Serijski broj ploče", bbSn);
        var asset = Wmi.Str(enc, "SMBIOSAssetTag");
        if (Good(asset) && asset.ToLowerInvariant() != "no asset tag" && asset.ToLowerInvariant() != "no asset information")
            s.Add("Asset tag (BIOS)", asset, Lvl.Warn);
        s.Add("UUID", Wmi.Str(pr, "UUID"));
        s.Add("Način pokretanja", boot);
        s.Add("Secure Boot", secure, sb == 1 ? Lvl.Good : sb == 0 ? Lvl.Warn : Lvl.Normal);
        s.Add("TPM", tpm, tpm.Contains("2.0") ? Lvl.Good : Lvl.Normal);
        if (Wmi.Bool(cs, "PartOfDomain") == true) s.Add("Domena", Wmi.Str(cs, "Domain"), Lvl.Warn);
        h.Sections.Add(s);
    }

    // ---------------------------------------------------------------- CPU
    static string CpuGeneration(string name)
    {
        var n = name ?? "";
        var m = Regex.Match(n, @"Core\(TM\)\s+Ultra\s+\d\s+(\d)(\d\d)", RegexOptions.IgnoreCase);
        if (m.Success) return "Core Ultra serija " + m.Groups[1].Value;
        m = Regex.Match(n, @"\bi[3579]-(\d{4,5})", RegexOptions.IgnoreCase);
        if (m.Success)
        {
            string d = m.Groups[1].Value;
            int gen = d.Length == 5 ? int.Parse(d.Substring(0, 2)) : int.Parse(d.Substring(0, 1));
            return gen + ". generacija Intel Core";
        }
        m = Regex.Match(n, @"Ryzen\s+\d\s+(?:PRO\s+)?(\d)(\d)\d\d", RegexOptions.IgnoreCase);
        if (m.Success) return "Ryzen " + m.Groups[1].Value + "000 serija";
        return "";
    }

    static void CollectCpu(HwInfo h)
    {
        var s = new InfoSection("Procesor");
        var cpus = Wmi.Query("SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, CurrentClockSpeed, L2CacheSize, L3CacheSize, VirtualizationFirmwareEnabled, SocketDesignation, Description, ProcessorId, AddressWidth FROM Win32_Processor");
        int idx = 0;
        foreach (var c in cpus)
        {
            string name = Regex.Replace(Wmi.Str(c, "Name"), @"\s+", " ");
            long cores = Wmi.Long(c, "NumberOfCores"), thr = Wmi.Long(c, "NumberOfLogicalProcessors"), mhz = Wmi.Long(c, "MaxClockSpeed");
            string pre = cpus.Count > 1 ? $"CPU {idx} – " : "";
            s.Add(pre + "Naziv", name);
            var gen = CpuGeneration(name);
            if (gen.Length > 0) s.Add(pre + "Generacija", gen);
            s.Add(pre + "Jezgre / niti", $"{cores} / {thr}");
            if (mhz > 0) s.Add(pre + "Osnovni takt", (mhz / 1000.0).ToString("0.00") + " GHz");
            long l2 = Wmi.Long(c, "L2CacheSize"), l3 = Wmi.Long(c, "L3CacheSize");
            if (l2 > 0 || l3 > 0) s.Add(pre + "Cache", (l2 > 0 ? "L2 " + Ui.FmtBytes(l2 * 1024.0, 1) : "") + (l3 > 0 ? "  L3 " + Ui.FmtBytes(l3 * 1024.0, 1) : ""));
            var virt = Wmi.Bool(c, "VirtualizationFirmwareEnabled");
            if (virt != null) s.Add(pre + "Virtualizacija (VT-x/AMD-V)", virt.Value ? "Uključena" : "Isključena u BIOS-u");
            s.Add(pre + "Socket", Wmi.Str(c, "SocketDesignation"));
            s.Add(pre + "Proizvođač", Wmi.Str(c, "Manufacturer").Replace("GenuineIntel", "Intel").Replace("AuthenticAMD", "AMD"));
            long cur = Wmi.Long(c, "CurrentClockSpeed");
            if (cur > 0) s.Add(pre + "Trenutni takt (pri iščitavanju)", (cur / 1000.0).ToString("0.00") + " GHz");
            s.Add(pre + "Arhitektura", Wmi.Long(c, "AddressWidth") == 64 ? "x64 (64-bit)" : Wmi.Long(c, "AddressWidth") > 0 ? Wmi.Long(c, "AddressWidth") + "-bit" : "");
            s.Add(pre + "Family / Model / Stepping", Wmi.Str(c, "Description"));
            s.Add(pre + "Processor ID", Wmi.Str(c, "ProcessorId"));
            if (idx == 0)
            {
                h.Set("Cpu", Ui.CleanName(name));
                h.Set("CpuCores", $"{cores}C/{thr}T");
                h.Set("CpuGen", gen);
                h.Set("CpuBaseMHz", mhz.ToString());
            }
            idx++;
        }
        h.Sections.Add(s);
    }

    // ---------------------------------------------------------------- RAM
    static string MemType(long t) => t switch
    {
        20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", 27 => "LPDDR", 28 => "LPDDR2", 29 => "LPDDR3",
        30 => "LPDDR4", 34 => "DDR5", 35 => "LPDDR5", _ => ""
    };

    public static string RamVendor(string m)
    {
        var u = (m ?? "").Trim().ToUpperInvariant();
        if (u.Length == 0 || u == "UNKNOWN" || u.StartsWith("0000")) return "";
        var map = new Dictionary<string, string>
        {
            ["80CE"] = "Samsung", ["CE00"] = "Samsung", ["80AD"] = "SK Hynix", ["AD00"] = "SK Hynix", ["802C"] = "Micron", ["2C00"] = "Micron",
            ["859B"] = "Crucial", ["9B85"] = "Crucial", ["0198"] = "Kingston", ["9801"] = "Kingston", ["04CB"] = "ADATA", ["CB04"] = "ADATA",
            ["014F"] = "Transcend", ["4F01"] = "Transcend", ["02FE"] = "Elpida", ["FE02"] = "Elpida", ["0443"] = "Ramaxel", ["4304"] = "Ramaxel",
            ["8551"] = "Qimonda", ["01BA"] = "PNY", ["0215"] = "Corsair", ["8564"] = "Corsair", ["04CD"] = "G.Skill", ["8A76"] = "Longsys",
            ["8C26"] = "CXMT", ["0613"] = "Netlist", ["0B92"] = "Lexar"
        };
        foreach (var kv in map) if (u.StartsWith(kv.Key)) return kv.Value;
        return m.Trim();
    }

    static void CollectMemory(HwInfo h)
    {
        var s = new InfoSection("Memorija (RAM)");
        var mods = Wmi.Query("SELECT Capacity, Speed, ConfiguredClockSpeed, Manufacturer, PartNumber, SerialNumber, DeviceLocator, BankLabel, SMBIOSMemoryType, FormFactor FROM Win32_PhysicalMemory");
        var arr = Wmi.Query("SELECT MemoryDevices, MaxCapacity, MaxCapacityEx, Use FROM Win32_PhysicalMemoryArray").Where(a => Wmi.Long(a, "Use", 3) == 3).ToList();
        long total = mods.Sum(m => Wmi.Long(m, "Capacity"));
        if (total == 0)
        {
            var ms = new Native.MEMORYSTATUSEX();
            try { if (Native.GlobalMemoryStatusEx(ms)) total = (long)ms.ullTotalPhys; } catch { }
        }
        long slots = arr.Sum(a => Wmi.Long(a, "MemoryDevices"));
        long maxKb = arr.Sum(a => Math.Max(Wmi.Long(a, "MaxCapacityEx"), Wmi.Long(a, "MaxCapacity")));
        string type = mods.Select(m => MemType(Wmi.Long(m, "SMBIOSMemoryType"))).FirstOrDefault(x => x.Length > 0) ?? "";
        long speed = mods.Select(m => Math.Max(Wmi.Long(m, "ConfiguredClockSpeed"), 0)).DefaultIfEmpty(0).Max();
        if (speed == 0) speed = mods.Select(m => Wmi.Long(m, "Speed")).DefaultIfEmpty(0).Max();
        int gb = (int)Math.Round(total / 1073741824.0);
        string detail = string.Join(" + ", mods.GroupBy(m => Wmi.Long(m, "Capacity"))
            .Select(g => (g.Count() > 1 ? g.Count() + "x " : "") + Math.Round(g.Key / 1073741824.0) + " GB"));
        string full = $"{gb} GB" + (type.Length > 0 ? " " + type : "") + (speed > 0 ? $" {speed} MHz" : "");
        s.Add("Ukupno", full);
        s.Add("Raspored modula", detail.Length > 0 ? detail : "");
        if (slots > 0) s.Add("Slotovi (zauzeto / ukupno)", $"{mods.Count} / {slots}" + (mods.Count < slots ? "  → slobodan slot za nadogradnju" : ""));
        if (maxKb > 0) s.Add("Maksimalno podržano (SMBIOS)", Ui.FmtBytes(maxKb * 1024.0, 0));
        foreach (var m in mods)
        {
            string loc = Wmi.Str(m, "DeviceLocator");
            if (loc.Length == 0) loc = Wmi.Str(m, "BankLabel");
            long cap = Wmi.Long(m, "Capacity");
            long sp = Math.Max(Wmi.Long(m, "ConfiguredClockSpeed"), Wmi.Long(m, "Speed"));
            string v = $"{Math.Round(cap / 1073741824.0)} GB {MemType(Wmi.Long(m, "SMBIOSMemoryType"))} {(sp > 0 ? sp + " MHz" : "")}".Replace("  ", " ").Trim();
            string vend = RamVendor(Wmi.Str(m, "Manufacturer"));
            string pn = Wmi.Str(m, "PartNumber");
            if (vend.Length > 0) v += " · " + vend;
            if (Good(pn)) v += " · " + pn;
            s.Add("Modul " + loc, v);
        }
        h.Set("RamGB", gb.ToString());
        h.Set("Ram", full);
        h.Set("RamDetail", detail);
        h.Set("RamSlots", slots > 0 ? $"{mods.Count}/{slots}" : "");
        h.Sections.Add(s);
    }

    // ---------------------------------------------------------------- DISKOVI
    static string BusName(long b) => b switch
    {
        1 => "SCSI", 2 => "ATAPI", 3 => "ATA", 4 => "1394", 6 => "Fibre", 7 => "USB", 8 => "RAID", 9 => "iSCSI", 10 => "SAS",
        11 => "SATA", 12 => "SD", 13 => "MMC", 17 => "NVMe", 19 => "UFS", _ => ""
    };

    static void CollectStorage(HwInfo h)
    {
        var s = new InfoSection("Diskovi");
        var drives = Wmi.Query("SELECT Index, Model, SerialNumber, FirmwareRevision, Size, InterfaceType, MediaType, PNPDeviceID FROM Win32_DiskDrive");
        var pds = Wmi.Query("SELECT DeviceId, FriendlyName, MediaType, BusType, HealthStatus, SpindleSpeed FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage");
        foreach (var dr in drives.OrderBy(x => Wmi.Long(x, "Index")))
        {
            var d = new DiskData
            {
                Index = (int)Wmi.Long(dr, "Index"),
                Model = Wmi.Str(dr, "Model"),
                Serial = Wmi.Str(dr, "SerialNumber").Trim('.', ' '),
                Firmware = Wmi.Str(dr, "FirmwareRevision"),
                Size = Wmi.Long(dr, "Size"),
                PnpId = Wmi.Str(dr, "PNPDeviceID")
            };
            var pd = pds.FirstOrDefault(p => Wmi.Str(p, "DeviceId") == d.Index.ToString());
            string iface = Wmi.Str(dr, "InterfaceType");
            if (pd != null)
            {
                d.Bus = BusName(Wmi.Long(pd, "BusType"));
                long mt = Wmi.Long(pd, "MediaType");
                d.Media = mt == 3 ? "HDD" : mt == 4 ? "SSD" : mt == 5 ? "SCM" : "";
                long hs = Wmi.Long(pd, "HealthStatus", 5);
                d.WmiHealth = hs == 0 ? "Zdrav" : hs == 1 ? "Upozorenje" : hs == 2 ? "Neispravan" : "";
                if (Wmi.Long(pd, "SpindleSpeed") > 0 && d.Media.Length == 0) d.Media = "HDD";
            }
            if (d.Bus.Length == 0) d.Bus = iface == "USB" ? "USB" : d.PnpId.ToUpperInvariant().Contains("NVME") ? "NVMe" : iface == "IDE" ? "SATA" : iface;
            if (d.Media.Length == 0 && (d.Bus == "NVMe" || d.Model.ToUpperInvariant().Contains("SSD"))) d.Media = "SSD";
            d.External = d.Bus == "USB" || iface == "USB" || d.PnpId.StartsWith("USBSTOR", StringComparison.OrdinalIgnoreCase);

            if (!d.External)
            {
                d.Health = Smart.Read(d.Index, d.Bus == "NVMe");
                if (!d.Health.HasData && d.WmiHealth.Length > 0)
                {
                    d.Health.VerdictText = d.WmiHealth + " (Windows)";
                    d.Health.Verdict = d.WmiHealth == "Zdrav" ? Lvl.Good : d.WmiHealth == "Upozorenje" ? Lvl.Warn : Lvl.Bad;
                }
            }
            h.Disks.Add(d);

            string p = $"Disk {d.Index}";
            s.Add(p, $"{d.Model} — {Ui.FmtDisk(d.Size)} {d.TypeText}" + (d.External ? "  (vanjski/USB)" : ""));
            if (d.External) continue;
            s.Add(p + " · serijski", d.Serial);
            s.Add(p + " · firmware", d.Firmware);
            var hh = d.Health;
            s.Add(p + " · zdravlje", hh.VerdictText + (hh.Issues.Count > 0 ? " — " + string.Join("; ", hh.Issues) : "") +
                (hh.Error.Length > 0 && !hh.HasData ? "  [" + hh.Error + "]" : ""), hh.Verdict);
            if (hh.LifeLeft != null) s.Add(p + " · preostali vijek", hh.LifeLeft + " %" + (hh.PercentUsed != null ? $"  (istrošeno {hh.PercentUsed} %)" : ""), hh.LifeLeft >= 50 ? Lvl.Good : hh.LifeLeft >= 10 ? Lvl.Warn : Lvl.Bad);
            if (hh.TempC != null) s.Add(p + " · temperatura", hh.TempC + " °C", hh.TempC > 70 ? Lvl.Warn : Lvl.Normal);
            if (hh.PowerOnHours != null) s.Add(p + " · sati rada", $"{hh.PowerOnHours:N0} h  (≈ {hh.PowerOnHours / 24.0:0} dana)");
            if (hh.PowerCycles != null) s.Add(p + " · broj uključivanja", $"{hh.PowerCycles:N0}");
            if (hh.TbWritten != null) s.Add(p + " · ukupno upisano", hh.TbWritten.Value < 1 ? $"{hh.TbWritten * 1000:0} GB" : $"{hh.TbWritten:0.00} TB");
            if (hh.TbRead != null) s.Add(p + " · ukupno pročitano", hh.TbRead.Value < 1 ? $"{hh.TbRead * 1000:0} GB" : $"{hh.TbRead:0.00} TB");
            if (hh.UnsafeShutdowns != null) s.Add(p + " · nesigurna gašenja", $"{hh.UnsafeShutdowns:N0}");
            if (hh.MediaErrors != null) s.Add(p + " · greške medija", hh.MediaErrors.ToString(), hh.MediaErrors > 0 ? Lvl.Warn : Lvl.Normal);
            if (hh.Reallocated != null) s.Add(p + " · realocirani sektori", hh.Reallocated.ToString(), hh.Reallocated > 0 ? Lvl.Warn : Lvl.Normal);
            if (hh.Pending != null) s.Add(p + " · pending sektori", hh.Pending.ToString(), hh.Pending > 0 ? Lvl.Bad : Lvl.Normal);
        }

        // Particije + BitLocker
        var bl = Wmi.Query("SELECT DriveLetter, ProtectionStatus FROM Win32_EncryptableVolume", @"root\cimv2\Security\MicrosoftVolumeEncryption");
        var blOn = new List<string>();
        int volumes = 0, unprotected = 0;
        foreach (var ld in Wmi.Query("SELECT DeviceID, Size, FreeSpace, FileSystem, VolumeName FROM Win32_LogicalDisk WHERE DriveType = 3"))
        {
            volumes++;
            string id = Wmi.Str(ld, "DeviceID");
            long size = Wmi.Long(ld, "Size"), free = Wmi.Long(ld, "FreeSpace");
            string v = $"{Ui.FmtBytes(size, 0)}, slobodno {Ui.FmtBytes(free, 0)} ({(size > 0 ? free * 100 / size : 0)} %) · {Wmi.Str(ld, "FileSystem")}";
            var b = bl.FirstOrDefault(x => Wmi.Str(x, "DriveLetter").Equals(id, StringComparison.OrdinalIgnoreCase));
            Lvl lv = Lvl.Normal;
            if (b != null)
            {
                long ps = Wmi.Long(b, "ProtectionStatus", 2);
                if (ps == 1) { v += " · BitLocker: UKLJUČEN"; lv = Lvl.Warn; blOn.Add(id); }
                else if (ps == 0) { v += " · BitLocker: zaštita isključena"; unprotected++; }
            }
            s.Add("Particija " + id, v, lv);
        }
        h.Set("BitLocker", blOn.Count > 0 ? "Uključen (" + string.Join(", ", blOn) + ")" : (volumes > 0 && unprotected == volumes ? "Isključen" : "Nepoznato"));

        var internals = h.Disks.Where(d => !d.External).ToList();
        h.Set("Storage", string.Join(" + ", internals.Select(d => $"{Ui.FmtDisk(d.Size)} {d.TypeText}".Trim())));
        h.Set("StorageModel", string.Join(" + ", internals.Select(d => d.Model)));
        h.Set("StorageSerial", string.Join(" + ", internals.Select(d => d.Serial)));
        h.Set("StorageHealth", string.Join(" + ", internals.Select(d =>
            d.Health.VerdictText + (d.Health.LifeLeft != null ? $" ({d.Health.LifeLeft}% vijeka)" : "") +
            (d.Health.PowerOnHours != null ? $", {d.Health.PowerOnHours} h" : ""))));
        h.Sections.Add(s);
    }

    // ---------------------------------------------------------------- GRAFIKA / EKRAN
    static void CollectGpuDisplay(HwInfo h)
    {
        var g = new InfoSection("Grafika");
        var gpuNames = new List<string>();
        var classKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        var vram = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var sk in Reg.SubKeys(classKey))
        {
            string path = classKey + "\\" + sk;
            string desc = Reg.Str(path, "DriverDesc");
            if (desc.Length == 0) continue;
            long q = Reg.Long(path, "HardwareInformation.qwMemorySize", -1);
            if (q <= 0)
            {
                var raw = Reg.Get(path, "HardwareInformation.MemorySize");
                if (raw is byte[] rb && rb.Length >= 4) q = BitConverter.ToUInt32(rb, 0);
                else if (raw is int ri) q = (uint)ri;
            }
            if (q > 0 && !vram.ContainsKey(desc)) vram[desc] = q;
        }
        foreach (var v in Wmi.Query("SELECT Name, DriverVersion, DriverDate, AdapterRAM, PNPDeviceID, ConfigManagerErrorCode, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate, VideoProcessor, AdapterCompatibility FROM Win32_VideoController"))
        {
            string name = Wmi.Str(v, "Name");
            if (name.Contains("Remote Display") || name.Contains("Indirect Display") || name.Contains("Virtual Display")) continue;
            bool basic = name.Contains("Basic Display") || name.Contains("Basic Render") || name.Contains("Standard VGA");
            gpuNames.Add(name);
            long mem = vram.TryGetValue(name, out var vm) ? vm : Wmi.Long(v, "AdapterRAM");
            var dd = Wmi.Date(v, "DriverDate");
            string val = name + (mem >= 256L * 1024 * 1024 ? $"  ·  {Ui.FmtBytes(mem, 0)}" : "");
            g.Add("GPU", val, basic ? Lvl.Bad : Lvl.Normal);
            g.Add("  drajver", basic ? "NIJE INSTALIRAN (Microsoft Basic Display)" : Wmi.Str(v, "DriverVersion") + (dd != null ? "  (" + dd.Value.ToString("dd.MM.yyyy") + ")" : ""), basic ? Lvl.Bad : Lvl.Normal);
            g.Add("  proizvođač", Wmi.Str(v, "AdapterCompatibility"));
            g.Add("  video procesor", Wmi.Str(v, "VideoProcessor"));
            long cw = Wmi.Long(v, "CurrentHorizontalResolution"), ch = Wmi.Long(v, "CurrentVerticalResolution"), hz = Wmi.Long(v, "CurrentRefreshRate");
            if (cw > 0 && ch > 0) g.Add("  trenutni prikaz", $"{cw}×{ch}" + (hz > 1 ? $" @ {hz} Hz" : ""));
            var hid = Regex.Match(Wmi.Str(v, "PNPDeviceID"), @"VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}", RegexOptions.IgnoreCase);
            if (hid.Success) g.Add("  hardverski ID", hid.Value.ToUpperInvariant());
        }
        h.Set("Gpu", string.Join(" + ", gpuNames.Select(Ui.CleanName)));
        h.Sections.Add(g);

        // ---- Ekrani
        var e = new InfoSection("Ekran");
        var ids = Wmi.Query("SELECT * FROM WmiMonitorID", @"root\wmi");
        var basics = Wmi.Query("SELECT * FROM WmiMonitorBasicDisplayParams", @"root\wmi");
        var conns = Wmi.Query("SELECT * FROM WmiMonitorConnectionParams", @"root\wmi");
        foreach (var id in ids)
        {
            var d = new DisplayData { Instance = Wmi.Str(id, "InstanceName") };
            d.MonitorName = Wmi.Chars(id, "UserFriendlyName");
            d.MfgCode = Wmi.Chars(id, "ManufacturerName");
            d.ProductCode = Wmi.Chars(id, "ProductCodeID");
            d.Year = (int)Wmi.Long(id, "YearOfManufacture");
            var c = conns.FirstOrDefault(x => Wmi.Str(x, "InstanceName") == d.Instance);
            long tech = c != null ? Wmi.Long(c, "VideoOutputTechnology", -2) : -2;
            d.Internal = tech == 0x80000000L || tech == 11 || tech == 13 || tech == 6 || tech == unchecked((int)0x80000000);
            d.Connection = tech switch
            {
                0 => "VGA", 4 => "DVI", 5 => "HDMI", 6 => "LVDS (unutrašnji)", 10 => "DisplayPort", 11 => "eDP (unutrašnji)",
                13 => "UDI (unutrašnji)", 15 => "Miracast", _ => d.Internal ? "Unutrašnji" : ""
            };
            var b = basics.FirstOrDefault(x => Wmi.Str(x, "InstanceName") == d.Instance);
            if (b != null) { d.WidthMm = (int)Wmi.Long(b, "MaxHorizontalImageSize") * 10; d.HeightMm = (int)Wmi.Long(b, "MaxVerticalImageSize") * 10; }
            // EDID iz registra (za tačnu veličinu u mm i model panela)
            string inst = d.Instance;
            int us = inst.LastIndexOf('_');
            if (us > 0) inst = inst.Substring(0, us);
            if (Reg.Get(@"SYSTEM\CurrentControlSet\Enum\" + inst + @"\Device Parameters", "EDID") is byte[] edid) ParseEdid(edid, d);
            if (d.WidthMm > 0 && d.HeightMm > 0)
            {
                double diag = Math.Sqrt(d.WidthMm * (double)d.WidthMm + d.HeightMm * (double)d.HeightMm) / 25.4;
                double[] std = { 10.1, 11.6, 12.0, 12.3, 12.5, 13.0, 13.3, 13.4, 13.5, 13.6, 14.0, 14.5, 15.0, 15.6, 16.0, 17.0, 17.3, 18.0, 21.5, 23.8, 24.0, 27.0, 31.5, 34.0 };
                var best = std.OrderBy(x => Math.Abs(x - diag)).First();
                d.DiagIn = Math.Abs(best - diag) < 0.35 ? best : Math.Round(diag, 1);
            }
            h.Displays.Add(d);
        }
        // sortiraj: unutrašnji prvi
        h.Displays.Sort((a, b2) => b2.Internal.CompareTo(a.Internal));
        int n = 0;
        foreach (var d in h.Displays)
        {
            string p = d.Internal ? "Ugrađeni ekran" : "Vanjski ekran " + (++n);
            e.Add(p, (d.DiagIn > 0 ? d.DiagIn.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "\"  " : "") +
                     (d.NativeW > 0 ? $"{d.NativeW}x{d.NativeH}" : "") + (d.NativeHz > 0 ? $" @ {d.NativeHz} Hz" : ""));
            string panel = (d.Vendor + " " + d.PanelModel).Trim();
            if (panel.Length > 0) e.Add("  panel", panel);
            if (d.MonitorName.Length > 0 && d.MonitorName != d.PanelModel) e.Add("  naziv", d.MonitorName);
            e.Add("  šifra (EDID)", d.MfgCode + d.ProductCode);
            if (d.WidthMm > 0) e.Add("  dimenzije", $"{d.WidthMm} x {d.HeightMm} mm");
            if (d.Year > 1990) e.Add("  godina proizvodnje", d.Year.ToString());
            e.Add("  priključak", d.Connection);
        }
        // Trenutni režimi po izlazima
        int si = 0;
        foreach (var sc in Screen.AllScreens)
        {
            si++;
            var dm = new Native.DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(Native.DEVMODE)) };
            int hz = 0, maxHz = 0;
            try
            {
                if (Native.EnumDisplaySettings(sc.DeviceName, Native.ENUM_CURRENT_SETTINGS, ref dm)) hz = dm.dmDisplayFrequency;
                int curW = dm.dmPelsWidth, curH = dm.dmPelsHeight;
                for (int i = 0; i < 2000; i++)
                {
                    var m = new Native.DEVMODE { dmSize = dm.dmSize };
                    if (!Native.EnumDisplaySettings(sc.DeviceName, i, ref m)) break;
                    if (m.dmPelsWidth == curW && m.dmPelsHeight == curH) maxHz = Math.Max(maxHz, m.dmDisplayFrequency);
                }
            }
            catch { }
            e.Add($"Izlaz {si}{(sc.Primary ? " (primarni)" : "")}",
                $"{sc.Bounds.Width}x{sc.Bounds.Height}" + (hz > 1 ? $" @ {hz} Hz" : "") + (maxHz > hz ? $" (maks. {maxHz} Hz)" : ""));
        }
        e.Add("Skaliranje (DPI)", Math.Round(Theme.Scale * 100) + " %");

        int dig = 0;
        try { dig = Native.GetSystemMetrics(Native.SM_DIGITIZER); h.TouchPoints = Native.GetSystemMetrics(Native.SM_MAXIMUMTOUCHES); } catch { }
        bool touch = (dig & 0x01) != 0 || (dig & 0x40) != 0 && h.TouchPoints > 0;
        bool pen = (dig & 0x04) != 0;
        string ts = touch ? $"Da ({h.TouchPoints} tačaka dodira)" + (pen ? " + olovka" : "") : (pen ? "Samo olovka" : "Ne");
        e.Add("Touchscreen", ts);
        h.Set("Touch", touch ? "Da" : "Ne");

        var internalD = h.Displays.FirstOrDefault(x => x.Internal) ?? h.Displays.FirstOrDefault();
        if (internalD != null)
        {
            h.Set("Screen", (internalD.DiagIn > 0 ? internalD.DiagIn.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "\" " : "") +
                (internalD.NativeW > 0 ? $"{internalD.NativeW}x{internalD.NativeH}" : $"{Screen.PrimaryScreen.Bounds.Width}x{Screen.PrimaryScreen.Bounds.Height}") +
                (internalD.NativeHz > 61 ? $" {internalD.NativeHz}Hz" : ""));
            h.Set("ScreenPanel", (internalD.Vendor + " " + internalD.PanelModel).Trim());
        }
        else h.Set("Screen", $"{Screen.PrimaryScreen.Bounds.Width}x{Screen.PrimaryScreen.Bounds.Height}");
        h.Sections.Add(e);
    }

    static void ParseEdid(byte[] e, DisplayData d)
    {
        if (e == null || e.Length < 128) return;
        int m = (e[8] << 8) | e[9];
        string code = "" + (char)(((m >> 10) & 31) + 64) + (char)(((m >> 5) & 31) + 64) + (char)((m & 31) + 64);
        if (code.All(char.IsLetter)) d.MfgCode = code;
        d.ProductCode = (e[10] | (e[11] << 8)).ToString("X4");
        if (e[17] > 0 && e[17] < 100) d.Year = e[17] + 1990;
        for (int i = 54; i <= 108; i += 18)
        {
            if (e[i] == 0 && e[i + 1] == 0)
            {
                byte tag = e[i + 3];
                string txt = Encoding.ASCII.GetString(e, i + 5, 13).Split('\n')[0].Trim('\0', ' ', '\r');
                if (tag == 0xFC && txt.Length > 0) d.MonitorName = txt;
                else if (tag == 0xFE && txt.Length > 0) d.EdidTexts.Add(txt);
            }
            else if (i == 54)
            {
                int hA = e[i + 2] | ((e[i + 4] & 0xF0) << 4), vA = e[i + 5] | ((e[i + 7] & 0xF0) << 4);
                int hB = e[i + 3] | ((e[i + 4] & 0x0F) << 8), vB = e[i + 6] | ((e[i + 7] & 0x0F) << 8);
                int hMm = e[i + 12] | ((e[i + 14] & 0xF0) << 4), vMm = e[i + 13] | ((e[i + 14] & 0x0F) << 8);
                long clk = (e[i] | (e[i + 1] << 8)) * 10000L;
                d.NativeW = hA; d.NativeH = vA;
                if (hA + hB > 0 && vA + vB > 0) d.NativeHz = (int)Math.Round(clk / (double)((hA + hB) * (vA + vB)));
                if (hMm > 50 && vMm > 30) { d.WidthMm = hMm; d.HeightMm = vMm; }
            }
        }
        // Model panela: tekst sa ciframa (npr. "B156HAN02.1", "LP140WF9-SPE2")
        d.PanelModel = d.EdidTexts.Where(t => t.Any(char.IsDigit) && t.Length >= 5).OrderByDescending(t => t.Length).FirstOrDefault()
                       ?? (d.Internal ? d.EdidTexts.LastOrDefault() ?? "" : "");
        if (d.PanelModel.Length == 0 && d.MonitorName.Length > 0 && d.MonitorName.Any(char.IsDigit)) d.PanelModel = d.MonitorName;
    }

    // ---------------------------------------------------------------- BATERIJA
    static void CollectBattery(HwInfo h)
    {
        var s = new InfoSection("Baterija");
        h.Batteries = BatteryReader.ReadStatic();
        if (h.Batteries.Count == 0)
        {
            s.Add("Baterija", "Nije detektovana", Lvl.Bad);
            h.Set("BatteryHealth", "Nema baterije");
        }
        int i = 0;
        foreach (var b in h.Batteries)
        {
            string p = h.Batteries.Count > 1 ? $"Baterija {++i} · " : "";
            s.Add(p + "Naziv / model", b.Name);
            s.Add(p + "Proizvođač", b.Manufacturer);
            s.Add(p + "Serijski broj", b.Serial);
            s.Add(p + "Hemija", b.Chemistry);
            s.Add(p + "Datum proizvodnje", b.ManufactureDate);
            if (b.DesignMWh > 0) s.Add(p + "Projektovani kapacitet", $"{b.DesignMWh / 1000.0:0.0} Wh");
            if (b.FullMWh > 0) s.Add(p + "Trenutni puni kapacitet", $"{b.FullMWh / 1000.0:0.0} Wh");
            if (b.HealthPct >= 0)
            {
                s.Add(p + "Zdravlje", $"{b.HealthPct:0} %", b.Level);
                s.Add(p + "Istrošenost", $"{b.WearPct:0} %", b.Level);
            }
            if (b.Cycles != null) s.Add(p + "Broj ciklusa", b.Cycles == 0 ? "0 (BIOS možda ne prijavljuje)" : b.Cycles.ToString(), b.Cycles > 800 ? Lvl.Warn : Lvl.Normal);
        }
        var live = BatteryReader.ReadLive();
        if (!live.NoBattery && live.Percent >= 0) s.Add("Trenutno napunjeno", live.Percent + " %");
        s.Add("Punjač", live.AcOnline ? "Priključen" + (live.Charging ? " (puni se)" : "") : "Nije priključen");
        if (h.Batteries.Count > 0)
        {
            long design = h.Batteries.Sum(b => b.DesignMWh), full = h.Batteries.Sum(b => b.FullMWh);
            if (design > 0 && full > 0)
            {
                double hp = Math.Min(100, full * 100.0 / design);
                h.Set("BatteryHealth", $"{hp:0} %");
                h.Set("BatteryHealthNum", $"{hp:0}");
            }
            else h.Set("BatteryHealth", "Nepoznato");
            h.Set("BatteryDesign", design > 0 ? $"{design / 1000.0:0.0} Wh" : "");
            h.Set("BatteryFull", full > 0 ? $"{full / 1000.0:0.0} Wh" : "");
            var cyc = h.Batteries.Where(b => b.Cycles != null).Select(b => b.Cycles.Value).ToList();
            h.Set("BatteryCycles", cyc.Count > 0 ? string.Join("+", cyc) : "");
        }
        h.Sections.Add(s);
    }

    // ---------------------------------------------------------------- MREŽA
    static void CollectNetwork(HwInfo h, List<ManagementBaseObject> pnp)
    {
        var s = new InfoSection("Mreža i bežično");
        NetworkInterface[] nis = new NetworkInterface[0];
        try { nis = NetworkInterface.GetAllNetworkInterfaces(); } catch { }
        string[] wifiWords = { "wi-fi", "wifi", "wireless", "wlan", "802.11", "centrino", "killer", "ax2", "ax4", "be2", "ac 9", "ac 3", "ac 7", "ac 8" };
        var lans = new List<string>();
        foreach (var a in Wmi.Query("SELECT Name, MACAddress, NetConnectionID, NetEnabled, Speed, PNPDeviceID, NetConnectionStatus FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE"))
        {
            string pid = Wmi.Str(a, "PNPDeviceID").ToUpperInvariant();
            if (pid.StartsWith("ROOT\\") || pid.StartsWith("SWD\\") || pid.StartsWith("BTH") || pid.StartsWith("{")) continue;
            string name = Wmi.Str(a, "Name");
            string lname = name.ToLowerInvariant();
            if (lname.Contains("virtual") || lname.Contains("vpn") || lname.Contains("tap-") || lname.Contains("bluetooth")) continue;
            var ni = nis.FirstOrDefault(x => x.Description == name);
            bool wifi = ni != null ? ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 : wifiWords.Any(w => lname.Contains(w));
            bool wwan = lname.Contains("mobile broadband") || lname.Contains("wwan") || lname.Contains("lte") || lname.Contains("snapdragon");
            string mac = Wmi.Str(a, "MACAddress");
            long status = Wmi.Long(a, "NetConnectionStatus", -1);
            string st = status == 2 ? "povezan" : status == 7 ? "kabl isključen" : status == 0 ? "isključen" : status == 4 ? "hardver onemogućen" : "";
            string extra = (pid.StartsWith("USB\\") ? " · USB adapter" : "") + (mac.Length > 0 ? " · MAC " + mac : "") + (st.Length > 0 ? " · " + st : "");
            if (wifi) { h.WifiAdapters.Add(Ui.CleanName(name)); s.Add("WiFi", name + extra); h.Set("MacWifi", mac); }
            else if (wwan) { s.Add("WWAN / LTE modem", name + extra); h.Set("Wwan", name); }
            else { lans.Add(Ui.CleanName(name)); s.Add("Ethernet (LAN)", name + extra); h.Set("MacLan", mac); }
        }
        foreach (var p in pnp.Where(p => Wmi.Str(p, "PNPClass") == "Bluetooth"))
        {
            string pid = Wmi.Str(p, "PNPDeviceID").ToUpperInvariant();
            if (!(pid.StartsWith("USB\\") || pid.StartsWith("PCI\\"))) continue;
            string n = Wmi.Str(p, "Name");
            if (!h.BluetoothRadios.Contains(n)) h.BluetoothRadios.Add(n);
        }
        foreach (var bt in h.BluetoothRadios) s.Add("Bluetooth", bt);
        if (h.WifiAdapters.Count == 0) s.Add("WiFi", "Nije pronađen", Lvl.Warn);
        if (h.BluetoothRadios.Count == 0) s.Add("Bluetooth", "Nije pronađen");
        h.Set("Wifi", h.WifiAdapters.Count > 0 ? string.Join(" + ", h.WifiAdapters) : "Nema");
        h.Set("Lan", lans.Count > 0 ? string.Join(" + ", lans) : "Nema");
        h.Set("Bluetooth", h.BluetoothRadios.Count > 0 ? string.Join(" + ", h.BluetoothRadios.Select(Ui.CleanName)) : "Nema");
        h.Sections.Add(s);
    }

    // ---------------------------------------------------------------- ZVUK
    static void CollectAudio(HwInfo h)
    {
        var s = new InfoSection("Zvuk");
        foreach (var a in Wmi.Query("SELECT Name, Status FROM Win32_SoundDevice"))
            s.Add("Audio uređaj", Wmi.Str(a, "Name") + (Wmi.Str(a, "Status") is var st && st != "OK" && st.Length > 0 ? " (" + st + ")" : ""));
        var outN = CoreAudio.DefaultName(CoreAudio.Render);
        var inN = CoreAudio.DefaultName(CoreAudio.Capture);
        s.Add("Zadani izlaz", outN.Length > 0 ? outN : "Nema aktivnog izlaza", outN.Length > 0 ? Lvl.Normal : Lvl.Warn);
        s.Add("Zadani ulaz (mikrofon)", inN.Length > 0 ? inN : "Nema aktivnog mikrofona", inN.Length > 0 ? Lvl.Normal : Lvl.Warn);
        int vol = CoreAudio.GetVolume();
        if (vol >= 0) s.Add("Glasnoća", vol + " %" + (CoreAudio.GetMute() == true ? " (ISKLJUČEN ZVUK)" : ""));
        h.Set("AudioOut", outN);
        h.Sections.Add(s);
    }

    // ---------------------------------------------------------------- OSTALI UREĐAJI + PROBLEMI
    static void CollectDevices(HwInfo h, List<ManagementBaseObject> pnp)
    {
        var s = new InfoSection("Ostali uređaji");
        string Cls(ManagementBaseObject p) => Wmi.Str(p, "PNPClass");
        string Nm(ManagementBaseObject p) => Wmi.Str(p, "Name");
        bool Real(ManagementBaseObject p) { var id = Wmi.Str(p, "PNPDeviceID").ToUpperInvariant(); return !id.StartsWith("ROOT\\") && !id.StartsWith("SWD\\"); }
        bool Has(ManagementBaseObject p, params string[] w) { var n = Nm(p).ToLowerInvariant(); return w.Any(x => n.Contains(x)); }

        var cams = pnp.Where(p => (Cls(p) == "Camera" || Cls(p) == "Image") && Real(p)).Select(Nm).Distinct().ToList();
        h.Cameras = cams;
        foreach (var c in cams) s.Add("Kamera", c + (c.ToLowerInvariant().Contains("ir ") || c.ToLowerInvariant().Contains("infrared") ? "  (IR – Windows Hello)" : ""));
        if (cams.Count == 0) s.Add("Kamera", "Nije pronađena", Lvl.Warn);
        h.Set("Camera", cams.Count > 0 ? string.Join(" + ", cams) : "Nema");

        var fp = pnp.Where(p => Cls(p) == "Biometric" && Real(p)).Select(Nm).Distinct().ToList();
        s.Add("Čitač otiska prsta", fp.Count > 0 ? string.Join(", ", fp) : "Nema");
        h.Set("Fingerprint", fp.Count > 0 ? "Da" : "Ne");

        var cr = pnp.Where(p => Has(p, "card reader", "cardreader", "sd host", "sdhc", "sd/mmc", "memory card", "sdxc") && Real(p)).Select(Nm).Distinct().ToList();
        s.Add("Čitač kartica", cr.Count > 0 ? string.Join(", ", cr) : "Nije pronađen");
        h.Set("CardReader", cr.Count > 0 ? "Da" : "Ne");

        var sc = pnp.Where(p => Cls(p) == "SmartCardReader").Select(Nm).Distinct().ToList();
        if (sc.Count > 0) s.Add("Smart card čitač", string.Join(", ", sc));
        h.Set("SmartCard", sc.Count > 0 ? "Da" : "Ne");

        var nfc = pnp.Where(p => Cls(p) == "Proximity" || Has(p, "nfc")).Select(Nm).Distinct().ToList();
        if (nfc.Count > 0) s.Add("NFC", string.Join(", ", nfc));

        var wwan = pnp.Where(p => Has(p, "mobile broadband", "wwan", "snapdragon x", "fibocom", "quectel", "sierra wireless", "telit", "dw58") && Real(p)).Select(Nm).Distinct().ToList();
        if (wwan.Count > 0) { s.Add("WWAN / LTE", string.Join(", ", wwan)); h.Set("Wwan", wwan[0]); }

        var tb = pnp.Where(p => Has(p, "thunderbolt", "usb4") && Real(p)).Select(Nm).Distinct().ToList();
        if (tb.Count > 0) s.Add("Thunderbolt / USB4", string.Join(", ", tb.Take(3)));
        h.Set("Thunderbolt", tb.Count > 0 ? "Da" : "Ne");

        var usb = pnp.Where(p => Cls(p) == "USB" && Wmi.Str(p, "PNPDeviceID").ToUpperInvariant().StartsWith("PCI\\")).Select(Nm).Distinct().ToList();
        foreach (var u in usb) s.Add("USB kontroler", u);

        var pointing = pnp.Where(p => (Cls(p) == "Mouse" || Cls(p) == "HIDClass") && Has(p, "touchpad", "trackpad", "synaptics", "elan", "trackpoint", "alps", "precision", "ultranav")).Select(Nm).Distinct().ToList();
        foreach (var t in pointing.Take(3)) s.Add("Touchpad / pokazivač", t);
        h.Sections.Add(s);

        // Problemi s drajverima
        var pr = new InfoSection("Uređaji s problemima (Device Manager)");
        foreach (var p in pnp)
        {
            long code = Wmi.Long(p, "ConfigManagerErrorCode");
            if (code == 0) continue;
            string why = code switch
            {
                1 => "nije ispravno konfigurisan", 3 => "drajver oštećen", 10 => "ne može se pokrenuti", 12 => "nema slobodnih resursa",
                14 => "potreban restart", 18 => "reinstalirati drajver", 19 => "registar oštećen", 21 => "uklanja se", 22 => "onemogućen",
                24 => "nije prisutan", 28 => "DRAJVER NIJE INSTALIRAN", 31 => "drajver se ne učitava", 37 => "drajver nije uspio",
                39 => "drajver nedostaje/oštećen", 43 => "uređaj prijavio grešku (kod 43)", 45 => "nije priključen", 47 => "spreman za uklanjanje",
                48 => "drajver blokiran", 52 => "potpis drajvera", _ => "kod " + code
            };
            if (code == 45 || code == 24) continue;
            string name = Nm(p);
            if (name.Length == 0) name = Wmi.Str(p, "PNPDeviceID");
            h.ProblemDevices.Add($"{name} — {why}");
            pr.Add(name, why + (Cls(p).Length > 0 ? $"  [{Cls(p)}]" : ""), code == 22 ? Lvl.Warn : Lvl.Bad);
        }
        if (pr.Items.Count == 0) pr.Add("Status", "Svi uređaji rade ispravno (nema grešaka)", Lvl.Good);
        h.Sections.Add(pr);
    }

    // ---------------------------------------------------------------- WINDOWS
    static void CollectWindows(HwInfo h)
    {
        var s = new InfoSection("Windows");
        var os = Wmi.First("SELECT Caption, Version, BuildNumber, OSArchitecture, InstallDate, LastBootUpTime, CSName, OSLanguage FROM Win32_OperatingSystem");
        const string cv = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        string caption = Wmi.Str(os, "Caption").Replace("Microsoft ", "").Trim();
        string build = Reg.Str(cv, "CurrentBuild");
        long ubr = Reg.Long(cv, "UBR");
        if (caption.Length == 0)
        {
            caption = Reg.Str(cv, "ProductName");
            if (int.TryParse(build, out int b) && b >= 22000) caption = caption.Replace("Windows 10", "Windows 11");
        }
        string disp = Reg.Str(cv, "DisplayVersion");
        if (disp.Length == 0) disp = Reg.Str(cv, "ReleaseId");
        string full = $"{caption} {disp}".Trim() + (build.Length > 0 ? $" (build {build}{(ubr > 0 ? "." + ubr : "")})" : "");
        s.Add("Verzija", full);
        s.Add("Arhitektura", Wmi.Str(os, "OSArchitecture"));
        var inst = Wmi.Date(os, "InstallDate");
        if (inst != null) s.Add("Instaliran", inst.Value.ToString("dd.MM.yyyy HH:mm"));
        var boot = Wmi.Date(os, "LastBootUpTime");
        if (boot != null) { var up = DateTime.Now - boot.Value; s.Add("Vrijeme rada (uptime)", $"{(int)up.TotalDays} d {up.Hours} h {up.Minutes} min"); }
        s.Add("Naziv računara", Environment.MachineName);
        s.Add("Korisnik", Environment.UserName + (h.IsAdmin ? "  (administrator)" : ""));
        s.Add("Edicija (EditionID)", Reg.Str(cv, "EditionID"));
        h.Set("Windows", full);
        h.Set("WindowsShort", $"{caption} {disp}".Trim());

        // Aktivacija
        var lic = Wmi.Query("SELECT Name, Description, LicenseStatus, PartialProductKey, ProductKeyChannel FROM SoftwareLicensingProduct WHERE ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL", @"root\cimv2", 40);
        var lp = lic.OrderBy(l => Wmi.Long(l, "LicenseStatus") == 1 ? 0 : 1).FirstOrDefault();
        if (lp != null)
        {
            long st = Wmi.Long(lp, "LicenseStatus");
            string ss = st switch { 1 => "Aktiviran", 0 => "Nije licenciran", 2 => "OOB grace", 3 => "OOT grace", 4 => "Non-genuine grace", 5 => "Obavještenje (nije aktiviran)", 6 => "Produženi grace", _ => "Nepoznato" };
            s.Add("Aktivacija", ss, st == 1 ? Lvl.Good : Lvl.Bad);
            string ch = Wmi.Str(lp, "ProductKeyChannel");
            if (ch.Length == 0) ch = Wmi.Str(lp, "Description");
            s.Add("Kanal licence", ch);
            s.Add("Ključ (zadnjih 5)", Wmi.Str(lp, "PartialProductKey"));
            h.Set("Activation", ss);
            h.Set("LicenseChannel", ch);
        }
        else { s.Add("Aktivacija", "Nepoznato", Lvl.Warn); h.Set("Activation", "Nepoznato"); }

        var sls = Wmi.First("SELECT OA3xOriginalProductKey, OA3xOriginalProductKeyDescription FROM SoftwareLicensingService");
        string oem = Wmi.Str(sls, "OA3xOriginalProductKey");
        string oemDesc = Wmi.Str(sls, "OA3xOriginalProductKeyDescription");
        s.Add("OEM ključ u BIOS-u", oem.Length > 0 ? App.Redact(oem) : "Nema (nema ugrađene licence)", oem.Length > 0 ? Lvl.Good : Lvl.Normal);
        if (oemDesc.Length > 0) s.Add("OEM licenca – edicija", oemDesc);
        h.Set("OemKey", oem);
        h.Set("OemKeyEdition", oemDesc);
        h.Sections.Add(s);
    }

    // ---------------------------------------------------------------- ANALIZA / UPOZORENJA
    static void Analyze(HwInfo h)
    {
        var w = h.Warnings;
        if (!h.IsAdmin) w.Add((Lvl.Warn, "Program nije pokrenut kao administrator – SMART, TPM i BitLocker podaci nisu dostupni."));
        foreach (var b in h.Batteries)
            if (b.HealthPct >= 0 && b.HealthPct < 80)
                w.Add((b.HealthPct < 60 ? Lvl.Bad : Lvl.Warn, $"Baterija istrošena: zdravlje {b.HealthPct:0} % (puni {b.FullMWh / 1000.0:0.0} / {b.DesignMWh / 1000.0:0.0} Wh)"));
        if (h.Batteries.Count == 0) w.Add((Lvl.Bad, "Baterija nije detektovana."));
        foreach (var d in h.Disks.Where(d => !d.External))
        {
            if (d.Health.Verdict == Lvl.Bad) w.Add((Lvl.Bad, $"Disk {d.Model}: {string.Join("; ", d.Health.Issues.DefaultIfEmpty(d.Health.VerdictText))}"));
            else if (d.Health.Verdict == Lvl.Warn) w.Add((Lvl.Warn, $"Disk {d.Model}: {string.Join("; ", d.Health.Issues.DefaultIfEmpty(d.Health.VerdictText))}"));
        }
        var probs = h.ProblemDevices.Where(p => !p.EndsWith("onemogućen")).ToList();
        if (probs.Count > 0) w.Add((Lvl.Warn, $"Uređaji bez drajvera / s greškom ({probs.Count}): " + string.Join(", ", probs.Take(3).Select(p => p.Split('—')[0].Trim())) + (probs.Count > 3 ? "…" : "")));
        if (h.Get("Gpu").Contains("Basic Display")) w.Add((Lvl.Bad, "Grafički drajver nije instaliran (Microsoft Basic Display Adapter)."));
        string act = h.Get("Activation");
        if (act.Length > 0 && act != "Aktiviran" && act != "Nepoznato") w.Add((Lvl.Warn, "Windows nije aktiviran" + (h.Get("OemKey").Length > 0 ? " – u BIOS-u postoji OEM ključ." : ".")));
        if (h.Get("BitLocker").StartsWith("Uključen")) w.Add((Lvl.Warn, "BitLocker je uključen (" + h.Get("BitLocker") + ") – isključiti prije prodaje."));
        if (h.Get("SecureBoot") == "Isključen") w.Add((Lvl.Warn, "Secure Boot je isključen."));
        if (h.WifiAdapters.Count == 0) w.Add((Lvl.Warn, "WiFi adapter nije pronađen (isključen, nedostaje drajver ili kartica)."));
        if (h.Cameras.Count == 0) w.Add((Lvl.Warn, "Kamera nije pronađena (provjeriti privacy prekidač / drajver)."));
        foreach (var sec in h.Sections.Where(x => x.Title == "Diskovi"))
            foreach (var it in sec.Items.Where(i => i.K.StartsWith("Particija C:")))
            {
                var m = Regex.Match(it.V, @"\((\d+) %\)");
                if (m.Success && int.Parse(m.Groups[1].Value) < 10) w.Add((Lvl.Warn, "Malo slobodnog prostora na C: (" + m.Groups[1].Value + " %)."));
            }
        if (h.Sections.FirstOrDefault(x => x.Title == "Sistem")?.Items.Any(i => i.K == "Asset tag (BIOS)") == true)
            w.Add((Lvl.Warn, "U BIOS-u je upisan Asset tag prethodne firme."));
        if (h.Sections.FirstOrDefault(x => x.Title == "Sistem")?.Items.Any(i => i.K == "Domena") == true)
            w.Add((Lvl.Warn, "Računar je u domeni – ukloniti iz domene prije prodaje."));
        h.Set("Warnings", string.Join(" | ", w.Where(x => x.lvl != Lvl.Muted).Select(x => x.text)));
    }
}

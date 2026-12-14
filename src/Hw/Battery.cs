using System.Xml.Linq;

namespace LaptopTester;

class BatteryData
{
    public string Name = "", Manufacturer = "", Serial = "", Chemistry = "", ManufactureDate = "", Source = "";
    public long DesignMWh, FullMWh;
    public int? Cycles;
    public double HealthPct => DesignMWh > 0 && FullMWh > 0 ? Math.Min(100.0, FullMWh * 100.0 / DesignMWh) : -1;
    public double WearPct => HealthPct >= 0 ? Math.Max(0, 100 - HealthPct) : -1;
    public Lvl Level => HealthPct < 0 ? Lvl.Normal : HealthPct >= 80 ? Lvl.Good : HealthPct >= 60 ? Lvl.Warn : Lvl.Bad;
}

class BatteryLive
{
    public int Percent = -1;
    public bool AcOnline, Charging, Discharging, NoBattery;
    public long RemainingMWh = -1;
    public int RateMW;          // + puni, - prazni
    public double VoltageV;
    public int SecondsLeft = -1;
}

static class BatteryReader
{
    static string Chem(long code)
    {
        if (code <= 0) return "";
        var b = BitConverter.GetBytes((uint)code);
        var s = new string(b.Select(x => x >= 32 && x < 127 ? (char)x : ' ').ToArray()).Trim();
        return s.ToUpperInvariant() switch
        {
            "LION" or "LI-I" or "LI" => "Li-ion", "LIP" or "LIPO" => "Li-polimer", "NIMH" => "NiMH", "PBAC" => "Olovna", _ => s
        };
    }

    public static List<BatteryData> ReadStatic()
    {
        var list = new List<BatteryData>();
        var stat = Wmi.Query("SELECT * FROM BatteryStaticData", @"root\wmi");
        var full = Wmi.Query("SELECT * FROM BatteryFullChargedCapacity", @"root\wmi");
        var cyc = Wmi.Query("SELECT * FROM BatteryCycleCount", @"root\wmi");
        foreach (var s in stat)
        {
            string inst = Wmi.Str(s, "InstanceName");
            var b = new BatteryData
            {
                Source = "WMI",
                Name = Wmi.Str(s, "DeviceName"),
                Manufacturer = Wmi.Str(s, "ManufactureName"),
                Serial = Wmi.Str(s, "SerialNumber"),
                Chemistry = Chem(Wmi.Long(s, "Chemistry")),
                DesignMWh = Wmi.Long(s, "DesignedCapacity"),
            };
            var md = Wmi.Date(s, "ManufactureDate");
            if (md != null && md.Value.Year > 2000) b.ManufactureDate = md.Value.ToString("yyyy-MM-dd");
            var f = full.FirstOrDefault(x => Wmi.Str(x, "InstanceName") == inst) ?? (full.Count == stat.Count ? full[stat.IndexOf(s)] : null);
            if (f != null) b.FullMWh = Wmi.Long(f, "FullChargedCapacity");
            var c = cyc.FirstOrDefault(x => Wmi.Str(x, "InstanceName") == inst);
            if (c != null) { long cc = Wmi.Long(c, "CycleCount", -1); if (cc >= 0) b.Cycles = (int)cc; }
            list.Add(b);
        }
        // Ako WMI nije dao kapacitete -> powercfg /batteryreport /xml (radi i bez admin prava)
        if (list.Count == 0 || list.All(x => x.DesignMWh <= 0 || x.FullMWh <= 0))
        {
            var pc = FromPowercfg();
            if (pc.Count > 0)
            {
                for (int i = 0; i < pc.Count; i++)
                {
                    if (i < list.Count)
                    {
                        var b = list[i];
                        if (b.DesignMWh <= 0) b.DesignMWh = pc[i].DesignMWh;
                        if (b.FullMWh <= 0) b.FullMWh = pc[i].FullMWh;
                        if (b.Cycles == null) b.Cycles = pc[i].Cycles;
                        if (b.Manufacturer == "") b.Manufacturer = pc[i].Manufacturer;
                        if (b.Serial == "") b.Serial = pc[i].Serial;
                        if (b.Chemistry == "") b.Chemistry = pc[i].Chemistry;
                        if (b.Name == "") b.Name = pc[i].Name;
                        b.Source += "+powercfg";
                    }
                    else list.Add(pc[i]);
                }
            }
        }
        // Zadnji fallback: Win32_Battery (barem prisutnost)
        if (list.Count == 0)
        {
            foreach (var w in Wmi.Query("SELECT * FROM Win32_Battery"))
            {
                list.Add(new BatteryData
                {
                    Source = "Win32_Battery",
                    Name = Wmi.Str(w, "Name"),
                    DesignMWh = Wmi.Long(w, "DesignCapacity"),
                    FullMWh = Wmi.Long(w, "FullChargeCapacity"),
                    Chemistry = Wmi.Long(w, "Chemistry") == 6 ? "Li-ion" : ""
                });
            }
        }
        return list;
    }

    public static List<BatteryData> FromPowercfg()
    {
        var list = new List<BatteryData>();
        string tmp = Path.Combine(Path.GetTempPath(), "lt_battery_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xml");
        try
        {
            var r = Shell.Run(App.Sys32("powercfg.exe"), $"/batteryreport /xml /output \"{tmp}\"", 25000);
            if (!File.Exists(tmp)) return list;
            var doc = XDocument.Load(tmp);
            foreach (var bat in doc.Descendants().Where(e => e.Name.LocalName == "Battery"))
            {
                string V(string n) => bat.Elements().FirstOrDefault(e => e.Name.LocalName == n)?.Value?.Trim() ?? "";
                long L(string n) => long.TryParse(V(n), out var x) ? x : 0;
                var b = new BatteryData
                {
                    Source = "powercfg",
                    Name = V("Id"), Manufacturer = V("Manufacturer"), Serial = V("SerialNumber"), Chemistry = V("Chemistry"),
                    DesignMWh = L("DesignCapacity"), FullMWh = L("FullChargeCapacity"), ManufactureDate = V("ManufactureDate")
                };
                if (int.TryParse(V("CycleCount"), out int cc)) b.Cycles = cc;
                if (b.Chemistry.ToUpperInvariant() == "LION") b.Chemistry = "Li-ion";
                list.Add(b);
            }
        }
        catch (Exception ex) { Log.Write("powercfg xml: " + ex.Message); }
        finally { try { File.Delete(tmp); } catch { } }
        return list;
    }

    public static BatteryLive ReadLive()
    {
        var l = new BatteryLive();
        try
        {
            var ps = SystemInformation.PowerStatus;
            l.AcOnline = ps.PowerLineStatus == PowerLineStatus.Online;
            l.NoBattery = (ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0;
            l.Percent = ps.BatteryLifePercent >= 0 && ps.BatteryLifePercent <= 1 ? (int)Math.Round(ps.BatteryLifePercent * 100) : -1;
            l.Charging = (ps.BatteryChargeStatus & BatteryChargeStatus.Charging) != 0;
            l.SecondsLeft = ps.BatteryLifeRemaining;
        }
        catch { }
        var st = Wmi.Query("SELECT * FROM BatteryStatus", @"root\wmi", 5);
        if (st.Count > 0)
        {
            long rem = 0; int rate = 0; double volt = 0; bool chg = false, dis = false;
            foreach (var s in st)
            {
                rem += Wmi.Long(s, "RemainingCapacity");
                long cr = Wmi.Long(s, "ChargeRate"), dr = Wmi.Long(s, "DischargeRate");
                if (Wmi.Bool(s, "Charging") == true) { chg = true; rate += (int)cr; }
                if (Wmi.Bool(s, "Discharging") == true) { dis = true; rate -= (int)Math.Abs(dr); }
                volt = Math.Max(volt, Wmi.Long(s, "Voltage") / 1000.0);
                if (Wmi.Bool(s, "PowerOnline") == true) l.AcOnline = true;
            }
            l.RemainingMWh = rem; l.RateMW = rate; l.VoltageV = volt; l.Charging |= chg; l.Discharging = dis;
        }
        return l;
    }
}

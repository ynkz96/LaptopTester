using System.Diagnostics.Eventing.Reader;
using System.Management;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LaptopTester;

/// <summary>
/// Sigurnost i vlasništvo (BIOS lozinke, Autopilot, Intune/MDM, Entra ID, Computrace)
/// i stabilnost sistema (plavi ekrani, WHEA hardverske greške, neočekivana gašenja, greške diska) iz Windows dnevnika.
/// </summary>
static class SecurityProbe
{
    public const int Days = 60;

    // ================================================================ SIGURNOST I VLASNIŠTVO
    public static void CollectSecurity(HwInfo h)
    {
        var s = new InfoSection("Sigurnost i vlasništvo");
        string mfg = HwInfo.ShortMfg(h.Get("Manufacturer"));

        // --- BIOS lozinke
        var pw = BiosPasswords(mfg);
        string pwText = pw == null ? "Nepoznato" : pw.Count == 0 ? "Ne" : "Da – " + string.Join(", ", pw);
        s.Add("BIOS lozinka", pw == null ? $"Nepoznato ({(mfg.Length > 0 ? mfg : "proizvođač")} ne daje podatak kroz WMI)" : pwText,
            pw == null ? Lvl.Muted : pw.Count == 0 ? Lvl.Good : Lvl.Bad);
        h.Set("BiosPassword", pwText);
        if (pw != null && pw.Count > 0)
            h.Warnings.Add((Lvl.Bad, $"BIOS lozinka je postavljena ({string.Join(", ", pw)}) – bez nje se ne može ući u BIOS / pokrenuti sa USB-a. Tražiti od prethodnog vlasnika."));

        // --- Computrace / Absolute
        var (ct, ctLvl) = Computrace(mfg);
        if (ct.Length > 0) s.Add("Computrace / Absolute", ct, ctLvl);
        h.Set("Computrace", ct);
        if (ct.StartsWith("Aktivan"))
            h.Warnings.Add((Lvl.Bad, "Computrace/Absolute je aktivan – laptop se može daljinski zaključati. Prethodni vlasnik ga mora odjaviti kod Absolute-a."));

        // --- Autopilot
        const string apk = @"SOFTWARE\Microsoft\Provisioning\Diagnostics\Autopilot";
        string tenant = Reg.Str(apk, "CloudAssignedTenantDomain");
        if (tenant.Length == 0) tenant = Reg.Str(apk, "CloudAssignedTenantId");
        string ap = tenant.Length > 0 ? "Da – " + tenant : "Nije pronađen";
        s.Add("Windows Autopilot", ap, tenant.Length > 0 ? Lvl.Bad : Lvl.Good);
        h.Set("Autopilot", ap);
        if (tenant.Length > 0)
            h.Warnings.Add((Lvl.Bad, $"Laptop je registrovan u Autopilot firme ({tenant}) – nakon reinstalacije tražit će prijavu firme. Prethodni vlasnik ga mora izbrisati iz Intune/Autopilot."));

        // --- MDM (Intune i sl.)
        var mdm = MdmEnrollments();
        string mdmText = mdm.Count > 0 ? "Da – " + string.Join("; ", mdm) : "Ne";
        s.Add("MDM upravljanje (Intune…)", mdmText, mdm.Count > 0 ? Lvl.Warn : Lvl.Good);
        h.Set("Mdm", mdmText);
        if (mdm.Count > 0) h.Warnings.Add((Lvl.Warn, "Windows je upisan u MDM (" + mdm[0] + ") – reinstalirati Windows prije prodaje."));

        // --- Entra ID (Azure AD)
        var aad = AzureAdJoin();
        string aadText = aad.Length > 0 ? "Da – " + aad : "Ne";
        s.Add("Entra ID (Azure AD)", aadText, aad.Length > 0 ? Lvl.Warn : Lvl.Good);
        h.Set("AzureAd", aadText);
        if (aad.Length > 0) h.Warnings.Add((Lvl.Warn, "Windows je pridružen Entra ID (Azure AD) firme: " + aad + "."));

        // --- ostalo sa drugih mjesta (da sve bude na jednom mjestu)
        string sb = h.Get("SecureBoot"), tpm = h.Get("Tpm"), bl = h.Get("BitLocker");
        if (sb.Length > 0) s.Add("Secure Boot", sb, sb == "Uključen" ? Lvl.Good : sb == "Isključen" ? Lvl.Warn : Lvl.Normal);
        if (tpm.Length > 0) s.Add("TPM", tpm);
        if (bl.Length > 0) s.Add("BitLocker", bl, bl.StartsWith("Uključen") ? Lvl.Warn : bl == "Isključen" ? Lvl.Good : Lvl.Normal);

        var users = LocalUsers();
        if (users.Count > 0) s.Add("Lokalni nalozi", string.Join(", ", users));

        if (tenant.Length == 0)
            s.Add("Napomena", "Autopilot se sigurno vidi tek uz internet u instalaciji (ekran firme = zaključan)", Lvl.Muted);
        h.Sections.Add(s);
    }

    static List<string> BiosPasswords(string mfg)
    {
        try
        {
            if (mfg == "Lenovo")
            {
                var o = Wmi.First("SELECT PasswordState FROM Lenovo_BiosPasswordSettings", @"root\wmi");
                if (o == null) return null;
                long st = Wmi.Long(o, "PasswordState", -1);
                if (st < 0) return null;
                var l = new List<string>();
                if ((st & 2) != 0) l.Add("Supervisor (BIOS)");
                if ((st & 1) != 0) l.Add("pri uključenju");
                if ((st & 4) != 0) l.Add("hard disk");
                if ((st & 64) != 0) l.Add("System Management");
                if ((st & 128) != 0) l.Add("NVMe");
                return l;
            }
            if (mfg == "Dell")
            {
                var q = Wmi.Query("SELECT NameId, IsPasswordSet FROM PasswordObject", @"root\dcim\sysman\wmisecurity");
                if (q.Count == 0) return null;
                return q.Where(o => Wmi.Long(o, "IsPasswordSet") == 1).Select(o => Wmi.Str(o, "NameId") switch
                {
                    "Admin" => "Admin (BIOS)", "System" => "pri uključenju", var n => n
                }).ToList();
            }
            if (mfg == "HP")
            {
                var q = Wmi.Query("SELECT Name, IsSet FROM HP_BIOSPassword", @"root\HP\InstrumentedBIOS");
                if (q.Count == 0) return null;
                return q.Where(o => Wmi.Long(o, "IsSet") == 1).Select(o => Wmi.Str(o, "Name")).ToList();
            }
        }
        catch (Exception ex) { Log.Write("BIOS lozinke: " + ex.Message); }
        return null;
    }

    static string FirstStr(object v) => v is string[] a ? (a.Length > 0 ? a[0] : "") : v?.ToString() ?? "";

    static (string, Lvl) Computrace(string mfg)
    {
        // Agent u Windowsu = modul je aktiviran i "javlja se kući"
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        foreach (var f in new[] { @"System32\rpcnet.exe", @"System32\rpcnetp.exe", @"SysWOW64\rpcnet.exe", @"SysWOW64\rpcnetp.exe" })
            try { if (File.Exists(Path.Combine(win, f))) return ("Aktivan (agent u Windowsu: " + Path.GetFileName(f) + ")", Lvl.Bad); } catch { }

        string val = "";
        try
        {
            if (mfg == "Lenovo")
            {
                foreach (var o in Wmi.Query("SELECT CurrentSetting FROM Lenovo_BiosSetting", @"root\wmi"))
                {
                    string cs = Wmi.Str(o, "CurrentSetting");
                    if (cs.StartsWith("Computrace", StringComparison.OrdinalIgnoreCase) || cs.StartsWith("Absolute", StringComparison.OrdinalIgnoreCase))
                    { val = cs.Split(',').ElementAtOrDefault(1)?.Split(';')[0] ?? ""; break; }
                }
            }
            else if (mfg == "Dell")
            {
                var o = Wmi.First("SELECT AttributeName, CurrentValue FROM EnumerationAttribute WHERE AttributeName='Absolute'", @"root\dcim\sysman\biosattributes");
                val = FirstStr(Wmi.Raw(o, "CurrentValue"));
            }
            else if (mfg == "HP")
            {
                foreach (var o in Wmi.Query("SELECT Name, CurrentValue FROM HP_BIOSEnumeration", @"root\HP\InstrumentedBIOS"))
                {
                    string n = Wmi.Str(o, "Name");
                    if (n.IndexOf("Absolute Persistence Module Current State", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        string c = FirstStr(Wmi.Raw(o, "CurrentValue"));
                        return c.StartsWith("Active", StringComparison.OrdinalIgnoreCase) ? ("Aktivan (BIOS: Active)", Lvl.Bad) : ("Neaktivan", Lvl.Good);
                    }
                }
            }
        }
        catch (Exception ex) { Log.Write("Computrace: " + ex.Message); }

        string v = val.Replace(" ", "").ToLowerInvariant();
        if (v.Length == 0) return ("", Lvl.Normal);
        if (v.Contains("permanent")) return ("Trajno isključen", Lvl.Good);
        if (v.StartsWith("disable")) return ("Isključen", Lvl.Good);
        if (v.StartsWith("enable") || v.StartsWith("activat")) return ("Omogućen u BIOS-u (može se aktivirati)", Lvl.Warn);
        return (val, Lvl.Normal);
    }

    static List<string> MdmEnrollments()
    {
        var res = new List<string>();
        try
        {
            using var bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var en = bk.OpenSubKey(@"SOFTWARE\Microsoft\Enrollments", false);
            if (en == null) return res;
            foreach (var id in en.GetSubKeyNames())
            {
                if (!Guid.TryParse(id, out _)) continue;
                using var k = en.OpenSubKey(id, false);
                string prov = k?.GetValue("ProviderID")?.ToString() ?? "";
                if (prov.Length == 0) continue;
                string upn = k.GetValue("UPN")?.ToString() ?? "";
                string txt = prov == "MS DM Server" ? "Intune" : prov;
                if (upn.Length > 0) txt += " (" + upn + ")";
                if (!res.Contains(txt)) res.Add(txt);
            }
        }
        catch (Exception ex) { Log.Write("MDM: " + ex.Message); }
        return res;
    }

    static string AzureAdJoin()
    {
        try
        {
            using var bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var ji = bk.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CloudDomainJoin\JoinInfo", false);
            if (ji == null || ji.SubKeyCount == 0) return "";
            string email = "";
            foreach (var n in ji.GetSubKeyNames())
            {
                using var k = ji.OpenSubKey(n, false);
                email = k?.GetValue("UserEmail")?.ToString() ?? "";
                if (email.Length > 0) break;
            }
            string tenant = "";
            using (var ti = bk.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CloudDomainJoin\TenantInfo", false))
                if (ti != null)
                    foreach (var n in ti.GetSubKeyNames())
                    {
                        using var k = ti.OpenSubKey(n, false);
                        tenant = k?.GetValue("DisplayName")?.ToString() ?? "";
                        if (tenant.Length > 0) break;
                    }
            return (tenant.Length > 0 ? tenant : "firma") + (email.Length > 0 ? " (" + email + ")" : "");
        }
        catch { return ""; }
    }

    static readonly string[] BuiltIn = { "administrator", "guest", "defaultaccount", "wdagutilityaccount", "defaultuser0", "gost" };
    static List<string> LocalUsers()
    {
        var q = Wmi.Query("SELECT Name, Disabled FROM Win32_UserAccount WHERE LocalAccount=True");
        return q.Where(o => Wmi.Bool(o, "Disabled") != true).Select(o => Wmi.Str(o, "Name"))
                .Where(n => n.Length > 0 && !BuiltIn.Contains(n.ToLowerInvariant())).ToList();
    }

    // ================================================================ STABILNOST
    sealed class Ev
    {
        public readonly DateTime Time; public readonly int Id, Level; public readonly string Provider, P0;
        public Ev(DateTime t, int id, string prov, int lvl, string p0) { Time = t; Id = id; Provider = prov; Level = lvl; P0 = p0; }
    }

    public static void CollectStability(HwInfo h)
    {
        var s = new InfoSection("Stabilnost sistema");
        s.Add("Period", $"zadnjih {Days} dana (Windows dnevnik događaja)", Lvl.Muted);
        string since = $"TimeCreated[timediff(@SystemTime) <= {Days * 86400000L}]";
        bool any = false;

        // --- plavi ekrani (BSOD)
        var bsod = Read("System", $"*[System[Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and EventID=1001 and {since}]]");
        if (bsod != null)
        {
            any = true;
            h.Set("Bsod", bsod.Count.ToString());
            if (bsod.Count == 0) s.Add("Plavi ekrani (BSOD)", "Nema", Lvl.Good);
            else
            {
                s.Add("Plavi ekrani (BSOD)", $"{bsod.Count} × · zadnji {bsod[0].Time:dd.MM.yyyy HH:mm}", bsod.Count > 2 ? Lvl.Bad : Lvl.Warn);
                foreach (var g in bsod.GroupBy(e => BugCode(e.P0)).OrderByDescending(g => g.Count()).Take(4))
                {
                    var (name, why) = BugCheck(g.Key);
                    s.Add(g.Key == 0 ? "  kod nepoznat" : $"  0x{g.Key:X} {name}".TrimEnd(), $"{g.Count()} × – {why}", Lvl.Warn);
                }
                var top = BugCheck(BugCode(bsod[0].P0));
                uint lc = BugCode(bsod[0].P0);
                string tn = top.name.Length > 0 ? top.name : lc != 0 ? "0x" + lc.ToString("X") : "nepoznat kod";
                h.Set("LastBsod", $"{bsod[0].Time:dd.MM.yyyy} {tn}");
                h.Warnings.Add((bsod.Count > 2 ? Lvl.Bad : Lvl.Warn, $"Plavi ekran {bsod.Count}× u zadnjih {Days} dana (zadnji: {tn} – {top.why})."));
            }
        }
        int dumps = CountDumps(out DateTime lastDump);
        if (dumps > 0) s.Add("Memory dump fajlovi", $"{dumps} (zadnji {lastDump:dd.MM.yyyy})", Lvl.Warn);

        // --- WHEA (hardverske greške koje prijavljuje sam procesor/čipset)
        var whea = Read("System", $"*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] and {since}]]");
        if (whea != null)
        {
            any = true;
            int fatal = whea.Count(e => e.Level is 1 or 2);
            int corrMem = whea.Count(e => e.Level == 3 && e.Id == 47);
            int corr = whea.Count(e => e.Level == 3) - corrMem;
            h.Set("Whea", fatal.ToString());
            s.Add("Hardverske greške (WHEA)", fatal == 0 ? "Nema" : $"{fatal} – procesor/RAM/čipset je prijavio grešku koju nije mogao ispraviti",
                fatal == 0 ? Lvl.Good : Lvl.Bad);
            if (corrMem > 0) s.Add("Ispravljene greške RAM-a", $"{corrMem} – memorija pravi greške (ispravljene), uraditi RAM test", Lvl.Warn);
            if (corr > 0) s.Add("Ispravljene greške (PCIe i sl.)", $"{corr} – obično bezopasno (štednja energije PCIe uređaja)", corr > 50 ? Lvl.Warn : Lvl.Muted);
            if (fatal > 0) h.Warnings.Add((Lvl.Bad, $"WHEA hardverske greške: {fatal} u zadnjih {Days} dana – moguć kvar procesora, RAM-a ili matične ploče (ili pregrijavanje)."));
            if (corrMem > 0) h.Warnings.Add((Lvl.Warn, $"Windows je zabilježio {corrMem} ispravljenih grešaka RAM-a – uraditi RAM test."));
        }

        // --- neočekivana gašenja
        var kp = Read("System", $"*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41 and {since}]]");
        if (kp != null)
        {
            any = true;
            h.Set("UnexpectedShutdowns", kp.Count.ToString());
            s.Add("Neočekivana gašenja", kp.Count == 0 ? "Nema" :
                $"{kp.Count} × · zadnje {kp[0].Time:dd.MM.yyyy HH:mm} – nestanak struje/baterije, držanje power tipke ili zamrzavanje",
                kp.Count == 0 ? Lvl.Good : kp.Count > 3 ? Lvl.Warn : Lvl.Normal);
            if (kp.Count > 3) h.Warnings.Add((Lvl.Warn, $"Laptop se {kp.Count}× neočekivano ugasio u zadnjih {Days} dana (baterija, napajanje, pregrijavanje ili zamrzavanje)."));
        }

        // --- greške diska
        var dk = Read("System", $"*[System[Provider[@Name='disk' or @Name='Ntfs' or @Name='Microsoft-Windows-Ntfs' or @Name='stornvme' or @Name='storahci' or @Name='iaStorAC' or @Name='iaStorA' or @Name='iaStorAVC'] and (EventID=7 or EventID=51 or EventID=55 or EventID=129 or EventID=153) and {since}]]");
        if (dk != null)
        {
            any = true;
            var internalIdx = new HashSet<int>(h.Disks.Where(d => !d.External).Select(d => d.Index));
            bool Internal(Ev e)
            {
                if (h.Disks.Count == 0) return true;
                var m = Regex.Match(e.P0, @"Harddisk(\d+)", RegexOptions.IgnoreCase);
                return !m.Success || internalIdx.Contains(int.Parse(m.Groups[1].Value));
            }
            var mine = dk.Where(e => e.Provider != "disk" || Internal(e)).ToList();
            int bad = mine.Count(e => e.Provider == "disk" && e.Id == 7);
            int paging = mine.Count(e => e.Provider == "disk" && e.Id == 51);
            int ntfs = mine.Count(e => e.Id == 55);
            int retry = mine.Count(e => e.Id is 153 or 129);
            int ext = dk.Count - mine.Count;
            int errs = bad + paging + ntfs;
            h.Set("DiskErrors", errs.ToString());
            if (errs == 0 && retry == 0) s.Add("Greške diska", "Nema", Lvl.Good);
            if (bad > 0) s.Add("Loši sektori (disk 7)", $"{bad} × – disk ima oštećene blokove", Lvl.Bad);
            if (paging > 0) s.Add("Greške čitanja (disk 51)", $"{paging} × – greška pri čitanju/pisanju", Lvl.Bad);
            if (ntfs > 0) s.Add("Oštećen fajl sistem (NTFS 55)", $"{ntfs} × – pokrenuti chkdsk; ako se ponavlja – disk", Lvl.Warn);
            if (retry > 0) s.Add("Ponovljeni zahtjevi / reset", $"{retry} × – disk ili kontroler ne odgovara na vrijeme", retry > 5 ? Lvl.Warn : Lvl.Normal);
            if (ext > 0) s.Add("Greške na vanjskim diskovima/USB", $"{ext} × (ne računaju se)", Lvl.Muted);
            if (bad + paging > 0) h.Warnings.Add((Lvl.Bad, $"Windows je zabilježio greške diska ({bad + paging}×: loši sektori/greške čitanja) – provjeriti SMART i zamijeniti disk."));
            else if (ntfs > 0) h.Warnings.Add((Lvl.Warn, $"Oštećenje fajl sistema zabilježeno {ntfs}× – pokrenuti chkdsk."));
        }
        if (!any) s.Add("Dnevnik događaja", "Nije dostupan", Lvl.Muted);

        // --- čeka restart
        var pend = new List<string>();
        if (KeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")) pend.Add("Windows komponente");
        if (KeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")) pend.Add("Windows Update");
        if (Reg.Get(@"SYSTEM\CurrentControlSet\Control\Session Manager", "PendingFileRenameOperations") is string[] pf && pf.Length > 0) pend.Add("zamjena fajlova");
        s.Add("Čeka restart", pend.Count > 0 ? "Da – " + string.Join(", ", pend) : "Ne", pend.Count > 0 ? Lvl.Warn : Lvl.Good);
        h.Set("PendingReboot", pend.Count > 0 ? "Da" : "Ne");

        // --- sat (CMOS baterija)
        if (DateTime.TryParse(h.Get("BiosDate"), out var bd) && DateTime.Now < bd.AddDays(-1))
        {
            s.Add("Sat sistema", $"{DateTime.Now:dd.MM.yyyy} – raniji od datuma BIOS-a ({bd:dd.MM.yyyy})! Vjerovatno prazna CMOS baterija", Lvl.Bad);
            h.Warnings.Add((Lvl.Warn, "Datum na računaru je pogrešan (raniji od BIOS-a) – CMOS baterija je vjerovatno prazna."));
        }
        h.Sections.Add(s);
    }

    /// <summary>Čita događaje iz dnevnika (najnoviji prvi). Null = dnevnik nije dostupan.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static List<Ev> Read(string log, string xpath, int max = 500)
    {
        try { return ReadCore(log, xpath, max); }
        catch (Exception ex) { Log.Write("EventLog " + log + ": " + ex.Message); return null; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static List<Ev> ReadCore(string log, string xpath, int max)
    {
        var r = new List<Ev>();
        var q = new EventLogQuery(log, PathType.LogName, xpath) { ReverseDirection = true };
        using var rd = new EventLogReader(q);
        for (int i = 0; i < max; i++)
        {
            using var e = rd.ReadEvent();
            if (e == null) break;
            string p0 = "";
            try { if (e.Properties.Count > 0) p0 = e.Properties[0].Value?.ToString() ?? ""; } catch { }
            r.Add(new Ev(e.TimeCreated ?? DateTime.MinValue, e.Id, e.ProviderName ?? "", e.Level ?? 0, p0));
        }
        return r;
    }

    static bool KeyExists(string path)
    {
        try
        {
            using var bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var k = bk.OpenSubKey(path, false);
            return k != null;
        }
        catch { return false; }
    }

    static int CountDumps(out DateTime last)
    {
        last = DateTime.MinValue;
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump");
            if (!Directory.Exists(dir)) return 0;
            var f = new DirectoryInfo(dir).GetFiles("*.dmp").Where(x => x.LastWriteTime > DateTime.Now.AddDays(-Days)).ToList();
            if (f.Count > 0) last = f.Max(x => x.LastWriteTime);
            return f.Count;
        }
        catch { return 0; }
    }

    static uint BugCode(string p0)
    {
        var m = Regex.Match(p0 ?? "", @"0x([0-9a-fA-F]{1,8})");
        if (!m.Success) return 0;
        uint c = Convert.ToUInt32(m.Groups[1].Value, 16);
        return c & 0x0FFFFFFF;   // 0x1000007E → 0x7E
    }

    /// <summary>Najčešći kodovi plavog ekrana – naziv i jednostavno objašnjenje.</summary>
    public static (string name, string why) BugCheck(uint c) => c switch
    {
        0x0A => ("IRQL_NOT_LESS_OR_EQUAL", "drajver (najčešće WiFi/mreža) ili RAM"),
        0x19 => ("BAD_POOL_HEADER", "drajver ili RAM"),
        0x1A => ("MEMORY_MANAGEMENT", "RAM – uraditi RAM test"),
        0x1E => ("KMODE_EXCEPTION_NOT_HANDLED", "drajver"),
        0x3B => ("SYSTEM_SERVICE_EXCEPTION", "drajver ili oštećen Windows"),
        0x4E => ("PFN_LIST_CORRUPT", "RAM – uraditi RAM test"),
        0x50 => ("PAGE_FAULT_IN_NONPAGED_AREA", "RAM ili drajver"),
        0x7A => ("KERNEL_DATA_INPAGE_ERROR", "disk ne može pročitati podatke – provjeriti SMART"),
        0x7E => ("SYSTEM_THREAD_EXCEPTION_NOT_HANDLED", "drajver"),
        0x7F => ("UNEXPECTED_KERNEL_MODE_TRAP", "hardver (RAM/procesor) ili pregrijavanje"),
        0x9C => ("MACHINE_CHECK_EXCEPTION", "hardverska greška procesora/matične"),
        0x9F => ("DRIVER_POWER_STATE_FAILURE", "drajver pri spavanju/buđenju"),
        0xC2 => ("BAD_POOL_CALLER", "drajver"),
        0xD1 => ("DRIVER_IRQL_NOT_LESS_OR_EQUAL", "drajver (najčešće mreža)"),
        0xEF => ("CRITICAL_PROCESS_DIED", "oštećen Windows ili disk"),
        0xF4 => ("CRITICAL_OBJECT_TERMINATION", "disk ili kabl diska"),
        0x101 => ("CLOCK_WATCHDOG_TIMEOUT", "procesor ne odgovara – hardver ili BIOS"),
        0x116 => ("VIDEO_TDR_FAILURE", "grafika – drajver ili kvar GPU-a"),
        0x117 => ("VIDEO_TDR_TIMEOUT", "grafika – drajver ili kvar GPU-a"),
        0x119 => ("VIDEO_SCHEDULER_INTERNAL_ERROR", "grafički drajver"),
        0x124 => ("WHEA_UNCORRECTABLE_ERROR", "hardverska greška (procesor/RAM/napajanje/pregrijavanje)"),
        0x133 => ("DPC_WATCHDOG_VIOLATION", "drajver ili firmware SSD-a"),
        0x139 => ("KERNEL_SECURITY_CHECK_FAILURE", "drajver ili RAM"),
        0x13A => ("KERNEL_MODE_HEAP_CORRUPTION", "drajver"),
        0x154 => ("UNEXPECTED_STORE_EXCEPTION", "disk – provjeriti SMART"),
        0x1D2 => ("WORKER_THREAD_INVALID_STATE", "drajver"),
        _ => ("", "detalji u Monitoru pouzdanosti"),
    };
}

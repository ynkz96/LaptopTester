using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

static class H
{
    static Assembly A; static Form _open; static readonly string[] Keys = { "keyboard", "display", "speakers", "mic", "touchpad", "camera", "ports", "battery", "wireless" };
    static Type T(string n) => A.GetType("LaptopTester." + n, true);
    static object SF(Type t, string f) => (object)t.GetField(f, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) ?? t.GetProperty(f, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
    static object Call(object o, string m, params object[] a) { var t = o as Type ?? o.GetType(); var mi = t.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).First(x => x.Name == m && x.GetParameters().Length == a.Length); return mi.Invoke(o is Type ? null : o, a); }
    static object F(object o, string f) => o.GetType().GetField(f, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(o);
    static void SetF(object o, string f, object v) => o.GetType().GetField(f, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(o, v);

    [STAThread]
    static void Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        A = Assembly.LoadFrom(Environment.GetEnvironmentVariable("LT_EXE") ?? System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LaptopTester.exe")));
        Application.EnableVisualStyles();
        Application.ThreadException += (s, e) => Console.WriteLine("THREADEX: " + e.Exception);
        Call(T("AppPaths"), "Init");
        Call(T("Settings"), "Load");
        Call(T("Theme"), "Init");
        if (args.Length > 1 && args[1] == "report")
        {
            Inject(null, new ArrayList());
            var meta = SF(T("App"), "Meta");
            SetF(meta, "InternalNo", "DT-2026-0142"); SetF(meta, "Status", "Spreman za prodaju"); SetF(meta, "Grade", "A (odlično)");
            SetF(meta, "Cosmetic", "sitne ogrebotine; \"poklopac\""); SetF(meta, "Notes", "Linija 1\nLinija 2; test");
            T("Settings").GetField("Technician").SetValue(null, "Test Tehničar");
            T("Settings").GetField("FmtJson").SetValue(null, true);
            var res = SF(T("App"), "Results");
            var st = T("TStatus");
            Call(res, "Set", "keyboard", Enum.Parse(st, "Pass"), "", "sve tipke", true);
            Call(res, "Set", "display", Enum.Parse(st, "Fail"), "mrtav piksel gore lijevo", "", true);
            Call(res, "Set", "m:Šarke ekrana", Enum.Parse(st, "Pass"), "", "", true);
            object[] pa = { SF(T("App"), "Hw"), null };
            var mi = T("ReportBuilder").GetMethod("Save", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            var files = (System.Collections.Generic.List<string>)mi.Invoke(null, pa);
            Console.WriteLine("ERR=" + pa[1]);
            foreach (var f in files) Console.WriteLine("FILE " + f);
            mi.Invoke(null, pa);
            Console.WriteLine("LOG:\n" + Call(T("Log"), "All"));
            return;
        }
        if (args.Length > 1 && args[1] == "gpu")
        {
            var gb = Activator.CreateInstance(T("GpuBench"), true);
            Call(gb, "Start");
            string url = (string)Call(gb, "Url", 12, 64, "Test grafike");
            Console.WriteLine("URL " + url); Console.Out.Flush();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < 170)
            {
                var fin = F(gb, "_final") as System.Collections.IDictionary;
                if (fin != null) { foreach (System.Collections.DictionaryEntry kv in fin) Console.WriteLine("R " + kv.Key + " = " + (kv.Value?.ToString().Length > 200 ? kv.Value.ToString().Substring(0, 200) + "…" : kv.Value)); break; }
                System.Threading.Thread.Sleep(500);
            }
            Console.WriteLine("GPU DONE"); Console.Out.Flush();
            return;
        }
        var form = (Form)Activator.CreateInstance(T("MainForm"), true);
        form.StartPosition = FormStartPosition.Manual; form.Location = new Point(0, 0); form.Size = new Size(1320, 840);
        var pages = (IList)F(form, "_pages");
        int step = 0;
        var timer = new Timer { Interval = 1500 };
        timer.Tick += (s, e) =>
        {
            try
            {
                if (step == 0)
                {
                    if ((bool)F(form, "_collecting")) return;
                    Inject(form, pages);
                }
                int pi = step - 1;
                if (pi >= 0 && pi < pages.Count) Snap(form, outDir, $"page{pi + 1}");
                step++;
                if (step - 1 < pages.Count) { var tup = pages[step - 1]; var page = tup.GetType().GetField("Item2").GetValue(tup); Call(form, "Navigate", page); }
                else if (step - 1 - pages.Count < Keys.Length + 1)
                {
                    int ki = step - 1 - pages.Count;
                    if (_open != null) { Snap(_open, outDir, "test_" + Keys[ki - 1]); _open.Close(); _open.Dispose(); _open = null; }
                    if (ki < Keys.Length)
                    {
                        try { _open = (Form)Call(T("TestsPage"), "CreateForm", Keys[ki]); _open.StartPosition = FormStartPosition.Manual; _open.Location = new Point(0, 0); _open.Show(form); }
                        catch (Exception ex) { Console.WriteLine("FORM " + Keys[ki] + ": " + (ex.InnerException ?? ex)); _open = null; }
                    }
                }
                else
                {
                    Console.WriteLine("LOG:\n" + Call(T("Log"), "All"));
                    timer.Stop(); form.Close(); Application.Exit();
                }
            }
            catch (Exception ex) { Console.WriteLine("HARNESS: " + ex); timer.Stop(); Application.Exit(); }
        };
        if (args.Length > 1 && args[1] == "perf")
        {
            int ph = 0; object pp = null; var swp = System.Diagnostics.Stopwatch.StartNew();
            var t3 = new Timer { Interval = 1000 };
            t3.Tick += (s, e) =>
            {
                try
                {
                    if (ph == 0) { if ((bool)F(form, "_collecting")) return; Inject(form, pages); ph = 1; return; }
                    if (ph == 1)
                    {
                        foreach (var tup in pages) { var page = tup.GetType().GetField("Item2").GetValue(tup); if (page.GetType().Name == "PerfPage") pp = page; }
                        Call(form, "Navigate", pp); ph = 2; return;
                    }
                    if (ph == 2) { Snap(form, outDir, "perf_intro"); 
                        var prof = F(pp, "_prof"); prof.GetType().GetField("Selected").SetValue(prof, 0);
                        ((CheckBox)F(pp, "_cGpu")).Checked = false;
                        ((ComboBox)F(pp, "_stressDur")).SelectedIndex = 1;
                        Call(pp, "UpdateEstimate");
                        Call(pp, "Toggle"); swp.Restart(); ph = 3; return; }
                    if (ph == 3) { if (swp.Elapsed.TotalSeconds > 45) { Snap(form, outDir, "perf_running"); ph = 4; } return; }
                    if (ph == 4) { if (F(pp, "_suite") != null) return; Snap(form, outDir, "perf_done"); Console.WriteLine("HTML " + F(pp, "_lastFile")); ph = 5; return; }
                    if (ph == 5) { Call(pp, "ShowTab", false); ph = 6; return; }
                    if (ph == 6) { Snap(form, outDir, "perf_details"); var last = F(pp, "_last"); Console.WriteLine(Call(T("PerfAnalyzer"), "ToText", last)); Console.WriteLine("LOG:\n" + Call(T("Log"), "All")); t3.Stop(); form.Close(); return; }
                }
                catch (Exception ex) { Console.WriteLine("H: " + ex); t3.Stop(); Application.Exit(); }
            };
            form.Shown += (s, e) => t3.Start();
            Application.Run(form);
            return;
        }
        if (args.Length > 1 && args[1] == "disp")
        {
            int ph = 0; Form ff = null;
            var t5 = new Timer { Interval = 1500 };
            t5.Tick += (s, e) =>
            {
                try
                {
                    if (ph == 0) { ff = (Form)Activator.CreateInstance(T("MotionTestForm"), new object[] { Screen.PrimaryScreen }); ff.Show(); ph = 1; return; }
                    if (ph == 1) { Snap(ff, outDir, "motion"); ff.Close(); ff = (Form)Activator.CreateInstance(T("PixelFixerForm"), new object[] { Screen.PrimaryScreen }); ff.Show(); ph = 2; return; }
                    if (ph == 2) { Snap(ff, outDir, "pixfix"); ff.Close(); ff = (Form)Activator.CreateInstance(T("DisplayTestForm"), true); ff.Show(); ph = 3; return; }
                    if (ph == 3) { Snap(ff, outDir, "disptest"); ff.Close(); t5.Stop(); form.Close(); }
                }
                catch (Exception ex) { Console.WriteLine("H: " + ex); t5.Stop(); Application.Exit(); }
            };
            form.Shown += (s, e) => t5.Start();
            Application.Run(form);
            return;
        }
        if (args.Length > 1 && args[1] == "surface")
        {
            int ph = 0; Form sf = null;
            var rnd = new Random(5);
            Func<long, int, double> fake = (off, len) => { double pos = off / 256060514304.0; System.Threading.Thread.SpinWait(2000);
                if (pos > 0.62 && pos < 0.625) return rnd.Next(4) == 0 ? -1 : 800; if (rnd.Next(400) == 0) return 220; if (rnd.Next(60) == 0) return 30; return 2 + rnd.NextDouble() * 5; };
            T("SurfaceScanForm").GetField("ReaderOverride").SetValue(null, fake);
            var t4 = new Timer { Interval = 1500 };
            t4.Tick += (s, e) =>
            {
                try
                {
                    if (ph == 0) { if ((bool)F(form, "_collecting")) return; Inject(form, pages); ph = 1; return; }
                    if (ph == 1) { ph = 2; form.BeginInvoke((Action)(() => { sf = (Form)Activator.CreateInstance(T("SurfaceScanForm"), new object[] { 0 }); sf.Show(form); })); return; }
                    if (ph == 2) { if (Environment.GetEnvironmentVariable("H_FULL") == "1") ((ComboBox)F(sf, "_mode")).SelectedIndex = 1; Call(sf, "Start"); ph = 3; return; }
                    if (ph == 3) { if ((bool)F(sf, "_running")) { Snap(sf, outDir, "surface_running"); return; } Snap(sf, outDir, "surface_done"); Console.WriteLine("SUM: " + T("SurfaceScanForm").GetField("LastSummary").GetValue(null)); t4.Stop(); form.Close(); }
                }
                catch (Exception ex) { Console.WriteLine("H: " + ex); t4.Stop(); Application.Exit(); }
            };
            form.Shown += (s, e) => t4.Start();
            Application.Run(form);
            return;
        }
        if (args.Length > 1 && args[1] == "label")
        {
            Inject(null, pages);
            var hw = T("App").GetField("Hw").GetValue(null);
            var res = T("App").GetField("Results").GetValue(null);
            foreach (var k in new[] { "keyboard", "display", "speakers", "touchpad", "ports" }) try { Call(res, "Set", k, Enum.ToObject(T("TStatus"), 1), "", null, false); } catch (Exception ex) { Console.WriteLine("set " + k + ": " + ex.InnerException?.Message); }
            var meta = T("App").GetField("Meta").GetValue(null); SetF(meta, "Grade", "A"); SetF(meta, "InternalNo", "DT-2026-0142");
            System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "label.html"), (string)Call(T("LabelBuilder"), "Html", hw));
            Console.WriteLine("AD:\n" + Call(T("LabelBuilder"), "AdText", hw));
            Console.WriteLine("CPU: " + Call(T("LabelBuilder"), "CpuShort", "11th Gen Intel(R) Core(TM) i5-1135G7 @ 2.40GHz") + " | " + Call(T("LabelBuilder"), "CpuShort", "AMD Ryzen 5 PRO 4650U with Radeon Graphics"));
            return;
        }
        if (args.Length > 1 && args[1] == "details")
        {
            string[] keys = (Environment.GetEnvironmentVariable("H_KEYS") ?? "disk,cpu,bat,wifi,gpu").Split(',');
            int phase = 0, ki = 0; bool dlg = false;
            var t2 = new Timer { Interval = 1500 };
            t2.Tick += (s, e) =>
            {
                try
                {
                    if (phase == 0) { if ((bool)F(form, "_collecting")) return; Inject(form, pages); phase = 1; return; }
                    if (phase == 1) { var ovv = F(form, "Overview"); var hb = (Control)F(ovv, "_heroBtns"); var he = (Control)F(ovv, "_hero"); Console.WriteLine($"HERO {he.Bounds} BTNS {hb.Bounds} pref {hb.PreferredSize} max {hb.MaximumSize} ctrls {hb.Controls.Count} first {hb.Controls[0].Bounds}"); Snap(form, outDir, "overview"); phase = 2; return; }
                    if (dlg)
                    {
                        var open = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f != form && f.Visible);
                        if (open != null) { Snap(open, outDir, "details_" + keys[ki]); open.Close(); }
                        ki++; dlg = false; return;
                    }
                    if (ki >= keys.Length) { t2.Stop(); form.Close(); return; }
                    var ov = F(form, "Overview"); string k = keys[ki];
                    form.BeginInvoke((Action)(() => Call(ov, "ShowDetails", k)));
                    dlg = true;
                }
                catch (Exception ex) { Console.WriteLine("H: " + ex); t2.Stop(); Application.Exit(); }
            };
            form.Shown += (s, e) => t2.Start();
            Application.Run(form);
            return;
        }
        form.Shown += (s, e) => timer.Start();
        Application.Run(form);
    }

    static void Snap(Form f, string dir, string name)
    {
        Application.DoEvents();
        using var bmp = new Bitmap(f.Width, f.Height);
        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.Location, Point.Empty, f.Size);
        bmp.Save(System.IO.Path.Combine(dir, name + ".png"));
        Console.WriteLine("snap " + name);
    }

    static void Inject(Form form, IList pages)
    {
        var hwT = T("HwInfo");
        var hw = Activator.CreateInstance(hwT, true);
        var d = new Dictionary<string, string>
        {
            ["Manufacturer"] = "LENOVO", ["ModelName"] = "ThinkPad T15s Gen 1", ["ProductCode"] = "20T6S0AB00", ["Serial"] = "PF2ABCDE",
            ["Bios"] = "N30ET45W (1.28)", ["BiosDate"] = "2023-05-10", ["BootMode"] = "UEFI", ["SecureBoot"] = "Uključen", ["Tpm"] = "2.0",
            ["Cpu"] = "Intel Core i5-8250U @ 1.60GHz", ["CpuCores"] = "4C/8T", ["CpuGen"] = "8. generacija Intel Core", ["CpuBaseMHz"] = "1600",
            ["RamGB"] = "32", ["Ram"] = "32 GB DDR4 2400 MHz", ["RamDetail"] = "2x 16 GB", ["RamSlots"] = "2/2",
            ["Storage"] = "256 GB SSD NVMe + 256 GB SSD NVMe", ["StorageModel"] = "PC SN520 NVMe WDC 256GB + SAMSUNG MZVLB256HAHQ-000L7", ["StorageHealth"] = "Dobro (97 %)",
            ["Gpu"] = "Intel UHD Graphics 620", ["Screen"] = "14.0\" 1920x1080", ["ScreenPanel"] = "Lenovo NV140FHM-N46", ["Touch"] = "Ne",
            ["BatteryHealth"] = "100 %", ["BatteryHealthNum"] = "100", ["BatteryDesign"] = "21.0 Wh", ["BatteryFull"] = "23.4 Wh", ["BatteryCycles"] = "28",
            ["Wifi"] = "Intel Dual Band Wireless-AC 8265", ["CardReader"] = "Da", ["Thunderbolt"] = "Da", ["Lan"] = "Intel Ethernet I219-V", ["Bluetooth"] = "Da", ["Camera"] = "Integrated Camera + IR", ["Fingerprint"] = "Da",
            ["Windows"] = "Windows 11 Home 26H2 (build 28000.1)", ["WindowsShort"] = "Windows 11 Home 26H2", ["Activation"] = "Aktiviran", ["OemKey"] = "Da (Win 10 Pro)", ["BitLocker"] = "Isključen",
            ["Warnings"] = "Baterija 84 %"
        };
        foreach (var kv in d) Call(hw, "Set", kv.Key, kv.Value);
        var secT = T("InfoSection"); var sections = (IList)F(hw, "Sections");
        foreach (var title in new[] { "Sistem", "Procesor", "Memorija" })
        {
            var sec = Activator.CreateInstance(secT, title);
            Call(sec, "Add", "Proizvođač", "LENOVO", Enum.ToObject(T("Lvl"), 0));
            Call(sec, "Add", "Model", "ThinkPad T15s Gen 1", Enum.ToObject(T("Lvl"), 0));
            Call(sec, "Add", "Status", "Upozorenje primjer", Enum.ToObject(T("Lvl"), 2));
            sections.Add(sec);
        }
        // diskovi, baterija, wifi, kamera
        var disks = (IList)F(hw, "Disks");
        foreach (var (model, size, life, hrs) in new[] { ("PC SN520 NVMe WDC 256GB", 256060514304L, 98, 1234L), ("SAMSUNG MZVLB256HAHQ-000L7", 256060514304L, 91, 5678L) })
        {
            var dd = Activator.CreateInstance(T("DiskData"), true);
            SetF(dd, "Model", model); SetF(dd, "Size", size); SetF(dd, "Bus", "NVMe"); SetF(dd, "Media", "SSD");
            var hh = F(dd, "Health");
            SetF(hh, "VerdictText", "Dobro"); SetF(hh, "Verdict", Enum.ToObject(T("Lvl"), 1)); SetF(hh, "LifeLeft", (int?)life); SetF(hh, "PowerOnHours", (long?)hrs);
            disks.Add(dd);
        }
        ((IList)F(hw, "Batteries")).Add(Activator.CreateInstance(T("BatteryData"), true));
        ((List<string>)F(hw, "WifiAdapters")).Add("Intel Dual Band Wireless-AC 8265");
        ((List<string>)F(hw, "Cameras")).Add("Integrated Camera");
        var gsec = Activator.CreateInstance(secT, "Grafika");
        Call(gsec, "Add", "GPU", "Intel(R) UHD Graphics 620  ·  1 GB", Enum.ToObject(T("Lvl"), 0));
        Call(gsec, "Add", "  drajver", "31.0.101.2111  (10.08.2022)", Enum.ToObject(T("Lvl"), 0));
        Call(gsec, "Add", "  trenutni prikaz", "1920×1080 @ 60 Hz", Enum.ToObject(T("Lvl"), 0));
        Call(gsec, "Add", "  hardverski ID", "VEN_8086&DEV_5917", Enum.ToObject(T("Lvl"), 0));
        sections.Add(gsec);
        var dsec = Activator.CreateInstance(secT, "Diskovi");
        Call(dsec, "Add", "Disk 0", "PC SN520 NVMe WDC 256GB — 256 GB SSD NVMe", Enum.ToObject(T("Lvl"), 0));
        Call(dsec, "Add", "Disk 0 · zdravlje", "Dobro", Enum.ToObject(T("Lvl"), 1));
        Call(dsec, "Add", "Disk 0 · preostali vijek", "98 %  (istrošeno 2 %)", Enum.ToObject(T("Lvl"), 1));
        Call(dsec, "Add", "Disk 0 · sati rada", "1.234 h  (≈ 51 dana)", Enum.ToObject(T("Lvl"), 0));
        Call(dsec, "Add", "Disk 1", "SAMSUNG MZVLB256HAHQ-000L7 — 256 GB SSD NVMe", Enum.ToObject(T("Lvl"), 0));
        Call(dsec, "Add", "Particija C:", "237 GB, slobodno 180 GB (76 %) · NTFS · BitLocker: isključen", Enum.ToObject(T("Lvl"), 0));
        sections.Add(dsec);
        var warns = F(hw, "Warnings");
        var wt = warns.GetType().GetGenericArguments()[0];
        warns.GetType().GetMethod("Add").Invoke(warns, new[] { Activator.CreateInstance(wt, Enum.ToObject(T("Lvl"), 2), "Baterija: zdravlje 84 % (istrošenost 16 %)") });
        try { Call(T("SecurityProbe"), "CollectSecurity", hw); } catch (Exception ex) { Console.WriteLine("SEC: " + ex); }
        try { Call(T("SecurityProbe"), "CollectStability", hw); } catch (Exception ex) { Console.WriteLine("STAB: " + ex); }
        if (Environment.GetEnvironmentVariable("H_BAD") == "1")
        {
            foreach (var kv in new Dictionary<string, string> { ["Bsod"] = "3", ["Whea"] = "0", ["UnexpectedShutdowns"] = "5", ["DiskErrors"] = "0", ["Autopilot"] = "Da – contoso.onmicrosoft.com", ["BiosPassword"] = "Ne" })
                Call(hw, "Set", kv.Key, kv.Value);
        }
        var appT = T("App");
        appT.GetField("Hw").SetValue(null, hw);
        if (form == null) return;
        foreach (var tup in pages) { var page = tup.GetType().GetField("Item2").GetValue(tup); try { Call(page, "OnHwLoaded"); } catch (Exception ex) { Console.WriteLine("OnHwLoaded " + page + ": " + ex.InnerException?.Message); } }
        Call(appT, "RaiseHwLoaded");
    }
}

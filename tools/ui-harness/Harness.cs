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
    static object Call(object o, string m, params object[] a)
    {
        var t = o as Type ?? o.GetType();
        var all = t.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Where(x => x.Name == m).ToList();
        var mi = all.FirstOrDefault(x => x.GetParameters().Length == a.Length)
              ?? all.First(x => x.GetParameters().Length > a.Length && x.GetParameters().Skip(a.Length).All(p => p.IsOptional));
        var args = a.Concat(mi.GetParameters().Skip(a.Length).Select(p => p.DefaultValue)).ToArray();
        return mi.Invoke(o is Type ? null : o, args);
    }
    static void SetS(Type t, string f, object v)
    {
        var fi = t.GetField(f, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (fi != null) fi.SetValue(null, v); else t.GetProperty(f, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).SetValue(null, v);
    }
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
        form.StartPosition = FormStartPosition.Manual; form.Location = new Point(0, 0);
        // H_W/H_H = veličina prozora (podrazumijevano 1320x840); uz Xvfb -dpi 120/144/192 simulira Windows skaliranje 125/150/200 %
        int ww = int.TryParse(Environment.GetEnvironmentVariable("H_W"), out var w0) ? w0 : 1320, wh = int.TryParse(Environment.GetEnvironmentVariable("H_H"), out var h0) ? h0 : 840;
        form.WindowState = FormWindowState.Normal; form.MinimumSize = Size.Empty; form.Size = new Size(ww, wh);
        Console.WriteLine("SCALE " + SF(T("Theme"), "Scale") + "  FONT " + ((Font)SF(T("Theme"), "Base")).Height + "px  WINDOW " + form.Size);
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
                // H_PAGES=1,8 → slika samo te stranice; H_NOFORMS=1 → preskoči test prozore
                var only = (Environment.GetEnvironmentVariable("H_PAGES") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                if (pi >= 0 && pi < pages.Count && (only.Length == 0 || only.Contains((pi + 1).ToString()))) Snap(form, outDir, $"page{pi + 1}");
                step++;
                if (step - 1 == pages.Count && Environment.GetEnvironmentVariable("H_NOFORMS") == "1") step += Keys.Length + 1;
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
            SetS(T("SurfaceScanForm"), "ReaderOverride", fake);
            var t4 = new Timer { Interval = 1500 };
            t4.Tick += (s, e) =>
            {
                try
                {
                    if (ph == 0) { if ((bool)F(form, "_collecting")) return; Inject(form, pages); ph = 1; return; }
                    if (ph == 1) { ph = 2; form.BeginInvoke((Action)(() => { sf = (Form)Activator.CreateInstance(T("SurfaceScanForm"), new object[] { 0 }); sf.Show(form); })); return; }
                    if (ph == 2) { if (Environment.GetEnvironmentVariable("H_FULL") == "1") ((ComboBox)F(sf, "_mode")).SelectedIndex = 1; Call(sf, "Start"); ph = 3; return; }
                    if (ph == 3) { if ((bool)F(sf, "_running")) { Snap(sf, outDir, "surface_running"); return; } Snap(sf, outDir, "surface_done"); Console.WriteLine("SUM: " + SF(T("SurfaceScanForm"), "LastSummary")); t4.Stop(); form.Close(); }
                }
                catch (Exception ex) { Console.WriteLine("H: " + ex); t4.Stop(); Application.Exit(); }
            };
            form.Shown += (s, e) => t4.Start();
            Application.Run(form);
            return;
        }
        if (args.Length > 1 && args[1] == "drivers")
        {
            int ph = 0, wait = 0; Form df = null;
            var t6 = new Timer { Interval = 1200 };
            t6.Tick += (s, e) =>
            {
                try
                {
                    if (ph == 0) { if ((bool)F(form, "_collecting")) return; Inject(form, pages); ph = 1; return; }
                    if (ph == 1)
                    {
                        SetupDrivers();
                        ph = 2;
                        form.BeginInvoke((Action)(() => { df = (Form)Activator.CreateInstance(T("DriverForm")); df.Show(form); }));
                        return;
                    }
                    if (ph == 2) { Snap(df, outDir, "drivers_searching"); ph = 3; return; }
                    if (ph == 3) { if ((bool)F(df, "_wuSearching") || (bool)F(df, "_busy")) { if (++wait < 20) return; } ph = 4; return; }
                    if (ph == 4) { Snap(df, outDir, "drivers"); var lv = (ListView)F(df, "_list"); if (lv.Items.Count > 2) { lv.SelectedItems.Clear(); lv.Items[2].Selected = true; } ph = 5; return; }
                    if (ph == 5) { Snap(df, outDir, "drivers_sel"); Console.WriteLine("LOG:\n" + ((TextBox)F(df, "_log")).Text); t6.Stop(); df.Close(); form.Close(); }
                }
                catch (Exception ex) { Console.WriteLine("H: " + ex); t6.Stop(); Application.Exit(); }
            };
            form.Shown += (s, e) => t6.Start();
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
        if (args.Length > 1 && args[1] == "settings")
        {
            // dijalog Postavke (veličina prikaza itd.)
            int sp = 0;
            var ts = new Timer { Interval = 1500 };
            ts.Tick += (s, e) =>
            {
                try
                {
                    if (sp == 0) { if ((bool)F(form, "_collecting")) return; Inject(form, pages); sp = 1; form.BeginInvoke((Action)(() => T("ToolsPage").GetMethod("ShowSettings", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null))); return; }
                    var open = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f != form && f.Visible);
                    if (open != null) { Snap(open, outDir, "settings"); open.Close(); }
                    ts.Stop(); Application.Exit();
                }
                catch (Exception ex) { Console.WriteLine("H: " + ex); ts.Stop(); Application.Exit(); }
            };
            form.Shown += (s, e) => ts.Start();
            Application.Run(form);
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

    public static Func<TV> Const<TV>(TV v) => () => v;
    public static Func<TV> Slow<TV>(TV v) => () => { System.Threading.Thread.Sleep(2500); return v; };

    static object NewDev(string name, string cls, int code, string svc, string inst, string[] hw, string[] compat)
    {
        var d = Activator.CreateInstance(T("DriverDevice"));
        SetF(d, "Name", name); SetF(d, "Class", cls); SetF(d, "Code", code); SetF(d, "Service", svc); SetF(d, "InstanceId", inst);
        SetF(d, "HardwareIds", hw); SetF(d, "CompatibleIds", compat);
        SetF(d, "Generic", code == 0);
        return d;
    }

    static object NewWu(string title, string hwid, string cls, string mfg, string model, int y, int m, double mb)
    {
        var w = Activator.CreateInstance(T("WuDriver"));
        SetF(w, "Title", title); SetF(w, "HardwareId", hwid); SetF(w, "Class", cls); SetF(w, "Manufacturer", mfg); SetF(w, "Model", model);
        SetF(w, "Date", (DateTime?)new DateTime(y, m, 10)); SetF(w, "SizeMB", mb); SetF(w, "UpdateId", Guid.NewGuid().ToString());
        return w;
    }

    static void SetupDrivers()
    {
        var devT = T("DriverDevice"); var wuT = T("WuDriver");
        var devs = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(devT));
        devs.Add(NewDev("PCI Simple Communications Controller", "", 28, "", @"PCI\VEN_8086&DEV_A0E0&SUBSYS_380117AA&REV_20\3&11583659&0&B0",
            new[] { @"PCI\VEN_8086&DEV_A0E0&SUBSYS_380117AA&REV_20", @"PCI\VEN_8086&DEV_A0E0&SUBSYS_380117AA", @"PCI\VEN_8086&DEV_A0E0" }, new[] { @"PCI\VEN_8086&CC_078000", @"PCI\CC_0780" }));
        devs.Add(NewDev("SM Bus Controller", "", 28, "", @"PCI\VEN_8086&DEV_A0A3&SUBSYS_380117AA&REV_20\3&11583659&0&FC",
            new[] { @"PCI\VEN_8086&DEV_A0A3&SUBSYS_380117AA&REV_20", @"PCI\VEN_8086&DEV_A0A3" }, new[] { @"PCI\CC_0C0500", @"PCI\CC_0C05" }));
        devs.Add(NewDev("PCI Data Acquisition and Signal Processing Controller", "", 28, "", @"PCI\VEN_8086&DEV_A0E8&SUBSYS_380117AA&REV_20\3&11583659&0&A8",
            new[] { @"PCI\VEN_8086&DEV_A0E8&SUBSYS_380117AA&REV_20", @"PCI\VEN_8086&DEV_A0E8" }, new[] { @"PCI\CC_0C8000", @"PCI\CC_0C80" }));
        devs.Add(NewDev("PCI Device", "", 28, "", @"PCI\VEN_8086&DEV_9A03&SUBSYS_380117AA&REV_01\3&11583659&0&20",
            new[] { @"PCI\VEN_8086&DEV_9A03&SUBSYS_380117AA&REV_01", @"PCI\VEN_8086&DEV_9A03" }, new[] { @"PCI\CC_118000", @"PCI\CC_1180" }));
        devs.Add(NewDev("Unknown device", "", 28, "", @"ACPI\INT33A1\0", new[] { @"ACPI\VEN_INT&DEV_33A1", @"ACPI\INT33A1", "*INT33A1" }, new string[0]));
        devs.Add(NewDev("Unknown device", "", 28, "", @"ACPI\VPC2004\0", new[] { @"ACPI\VPC2004", "*VPC2004" }, new string[0]));
        devs.Add(NewDev("Unknown device", "", 28, "", @"USB\VID_06CB&PID_00BD\a1b2c3", new[] { @"USB\VID_06CB&PID_00BD&REV_0000", @"USB\VID_06CB&PID_00BD" }, new[] { @"USB\Class_FF&SubClass_10", @"USB\Class_FF" }));
        devs.Add(NewDev("PCI Device", "", 28, "", @"PCI\VEN_10EC&DEV_525A&SUBSYS_380117AA&REV_01\4&2a5c1f&0&00E8",
            new[] { @"PCI\VEN_10EC&DEV_525A&SUBSYS_380117AA&REV_01", @"PCI\VEN_10EC&DEV_525A" }, new[] { @"PCI\CC_FF0000", @"PCI\CC_FF00" }));
        devs.Add(NewDev("Microsoft Basic Display Adapter", "Display", 0, "BasicDisplay", @"PCI\VEN_8086&DEV_9A49&SUBSYS_380117AA&REV_01\3&11583659&0&10",
            new[] { @"PCI\VEN_8086&DEV_9A49&SUBSYS_380117AA&REV_01", @"PCI\VEN_8086&DEV_9A49" }, new[] { @"PCI\CC_030000", @"PCI\CC_0300" }));
        devs.Add(NewDev("High Definition Audio Device", "MEDIA", 0, "HdAudAddService", @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0257&SUBSYS_17AA380E&REV_1000\4&1",
            new[] { @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0257&SUBSYS_17AA380E&REV_1000", @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0257" }, new string[0]));
        devs.Add(NewDev("Bluetooth Peripheral Device", "", 28, "", @"BTHENUM\{0000110A-0000-1000-8000-00805F9B34FB}_VID&0001004C\8&1", new[] { @"BTHENUM\{0000110A-0000-1000-8000-00805F9B34FB}_VID&0001004C" }, new string[0]));
        devs.Add(NewDev("Integrated Camera", "Camera", 22, "usbvideo", @"USB\VID_5986&PID_2113&MI_00\6&1", new[] { @"USB\VID_5986&PID_2113&MI_00" }, new string[0]));
        var wus = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(wuT));
        wus.Add(NewWu("Intel - System - 2406.5.5.0", @"PCI\VEN_8086&DEV_A0E0", "System", "Intel", "Intel(R) Management Engine Interface #1", 2024, 3, 2.9));
        wus.Add(NewWu("Intel - Display - 31.0.101.2128", @"PCI\VEN_8086&DEV_9A49", "Display", "Intel Corporation", "Intel(R) Iris(R) Xe Graphics", 2024, 6, 412));
        wus.Add(NewWu("Intel - System - 8.7.10600.20700", @"PCI\VEN_8086&DEV_9A03", "System", "Intel", "Intel(R) Dynamic Tuning Processor Participant", 2022, 9, 1.2));
        wus.Add(NewWu("Synaptics - Biometric - 5.5.3601.1026", @"USB\VID_06CB&PID_00BD", "Biometric", "Synaptics", "Synaptics FP Sensors (WBF) (PID=00bd)", 2021, 11, 3.4));
        wus.Add(NewWu("Intel - SoftwareComponent - 23.40.0.4", @"PCI\VEN_8086&DEV_A0F0", "Net", "Intel", "Intel(R) Wi-Fi 6 AX201 160MHz", 2024, 2, 33));
        wus.Add(NewWu("Realtek - Bluetooth - 1.9.1051.3000", @"USB\VID_0BDA&PID_B00A", "Bluetooth", "Realtek", "Realtek Bluetooth Adapter", 2023, 5, 7));
        SetS(T("DriverScan"), "Override", typeof(H).GetMethod("Const").MakeGenericMethod(devs.GetType()).Invoke(null, new object[] { devs }));
        SetS(T("WuDrivers"), "SearchOverride", typeof(H).GetMethod("Slow").MakeGenericMethod(wus.GetType()).Invoke(null, new object[] { wus }));
        // lažni USB folder s drajverima za ovaj model
        string root = (string)SF(T("AppPaths"), "DriversDir");
        string model = (string)Call(T("DriverTools"), "ModelFolderName");
        void Inf(string sub, string file, params string[] ids)
        {
            var dir = System.IO.Path.Combine(root, model, sub); System.IO.Directory.CreateDirectory(dir);
            var sb = new System.Text.StringBuilder("[Version]\r\nSignature=\"$WINDOWS NT$\"\r\n[Manufacturer]\r\n%MFG%=Models,NTamd64\r\n[Models.NTamd64]\r\n");
            foreach (var id in ids) sb.Append("%Dev% = Inst, " + id + " ; PCI\\VEN_FFFF&DEV_0000\r\n");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, file), sb.ToString(), System.Text.Encoding.Unicode);
        }
        Inf("serialio", "iaLPSS2_I2C_TGL.inf", @"PCI\VEN_8086&DEV_A0E8", @"PCI\VEN_8086&DEV_A0E9");
        Inf("energy", "LenovoEnergyMgmt.inf", @"ACPI\VPC2004");
        Inf("cardreader", "RtsPer.inf", @"PCI\VEN_10EC&DEV_525A&SUBSYS_380117AA", @"PCI\VEN_10EC&DEV_525A");
        Inf("chipset", "SmbusTGL.inf", @"PCI\VEN_8086&DEV_A0A3");
        Console.WriteLine("DRAJVERI: " + System.IO.Path.Combine(root, model));
    }

    static void Snap(Form f, string dir, string name)
    {
        Application.DoEvents();
        // Windows drži centrirani prozor unutar ekrana, Mono ne – slika se samo vidljivi dio
        var r = Rectangle.Intersect(f.Bounds, Screen.PrimaryScreen.Bounds);
        if (r.Width < 1 || r.Height < 1) { Console.WriteLine("snap " + name + " (van ekrana)"); return; }
        using var bmp = new Bitmap(r.Width, r.Height);
        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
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

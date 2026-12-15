using System.Management;
using Microsoft.Win32;

namespace LaptopTester;

static class Wmi
{
    public static List<ManagementBaseObject> Query(string wql, string ns = @"root\cimv2", int timeoutSec = 20)
    {
        var list = new List<ManagementBaseObject>();
        try
        {
            var scope = new ManagementScope(ns);
            var opts = new EnumerationOptions { Timeout = TimeSpan.FromSeconds(timeoutSec), ReturnImmediately = true, Rewindable = false };
            using var s = new ManagementObjectSearcher(scope, new ObjectQuery(wql), opts);
            foreach (var o in s.Get()) list.Add(o);
        }
        catch (Exception ex) { Log.Write($"WMI [{ns}] {Trunc(wql)}: {ex.Message}"); }
        return list;
    }

    static string Trunc(string s) => s.Length > 90 ? s.Substring(0, 90) + "…" : s;

    public static ManagementBaseObject First(string wql, string ns = @"root\cimv2") => Query(wql, ns).FirstOrDefault();

    public static object Raw(ManagementBaseObject o, string p)
    {
        if (o == null) return null;
        try { return o[p]; } catch { return null; }
    }

    public static string Str(ManagementBaseObject o, string p)
    {
        var v = Raw(o, p);
        if (v == null) return "";
        if (v is string s) return s.Trim();
        if (v is string[] arr) return string.Join(", ", arr.Where(x => !string.IsNullOrWhiteSpace(x)));
        return v.ToString().Trim();
    }

    public static long Long(ManagementBaseObject o, string p, long def = 0)
    {
        var v = Raw(o, p);
        if (v == null) return def;
        try { return Convert.ToInt64(v); } catch { return def; }
    }

    public static bool? Bool(ManagementBaseObject o, string p)
    {
        var v = Raw(o, p);
        if (v == null) return null;
        try { return Convert.ToBoolean(v); } catch { return null; }
    }

    public static DateTime? Date(ManagementBaseObject o, string p)
    {
        var s = Str(o, p);
        if (s.Length < 8) return null;
        try { return ManagementDateTimeConverter.ToDateTime(s); } catch { return null; }
    }

    /// <summary>WmiMonitorID vraća nizove uint16 sa ASCII kodovima.</summary>
    public static string Chars(ManagementBaseObject o, string p)
    {
        var v = Raw(o, p);
        if (v is ushort[] u) return new string(u.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim();
        if (v is byte[] b) return new string(b.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim();
        return "";
    }
}

static class Reg
{
    public static object Get(string path, string name, RegistryHive hive = RegistryHive.LocalMachine)
    {
        try
        {
            using var bk = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var k = bk.OpenSubKey(path, false);
            return k?.GetValue(name);
        }
        catch { return null; }
    }
    public static string Str(string path, string name) => Get(path, name)?.ToString() ?? "";
    public static long Long(string path, string name, long def = -1)
    {
        var v = Get(path, name);
        if (v == null) return def;
        try { return Convert.ToInt64(v); } catch { return def; }
    }
    public static string[] SubKeys(string path)
    {
        try
        {
            using var bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var k = bk.OpenSubKey(path, false);
            return k?.GetSubKeyNames() ?? new string[0];
        }
        catch { return new string[0]; }
    }
}

/// <summary>Pokretanje komandnih alata (powercfg, pnputil...) sa hvatanjem izlaza.</summary>
static class Shell
{
    public static Encoding OemEncoding()
    {
        try { return Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
        catch { return Encoding.Default; }
    }

    public static (int code, string output) Run(string file, string args, int timeoutMs = 30000)
    {
        try
        {
            var psi = new ProcessStartInfo(App.SystemTool(file), args)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = OemEncoding(), StandardErrorEncoding = OemEncoding()
            };
            using var p = Process.Start(psi);
            var so = p.StandardOutput.ReadToEndAsync();
            var se = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return (-1, "Isteklo vrijeme."); }
            return (p.ExitCode, so.Result + se.Result);
        }
        catch (Exception ex) { return (-1, ex.Message); }
    }
}

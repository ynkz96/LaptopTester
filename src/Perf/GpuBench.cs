using System.Net;
using System.Net.Sockets;
using Microsoft.Win32;

namespace LaptopTester;

/// <summary>
/// Test grafike: mali HTTP server samo na 127.0.0.1 servira WebGL stranicu (gpu.html), Edge/Chrome je otvara
/// s hardverskim ubrzanjem, a stranica šalje napredak i rezultate nazad programu. Ništa se ne instalira.
/// </summary>
sealed class GpuBench : IDisposable
{
    TcpListener _l;
    volatile bool _running;
    volatile string _token = Guid.NewGuid().ToString("N");
    readonly ManualResetEventSlim _done = new(false);
    Dictionary<string, string> _final;
    Action<double, string> _progress;
    volatile string _renderer = "";
    static byte[] _html;

    public int Port { get; private set; }

    static byte[] Html()
    {
        if (_html != null) return _html;
        using var s = typeof(GpuBench).Assembly.GetManifestResourceStream("gpu.html");
        using var ms = new MemoryStream();
        s?.CopyTo(ms);
        return _html = ms.ToArray();
    }

    public void Start()
    {
        _l = new TcpListener(IPAddress.Loopback, 0);
        _l.Start();
        Port = ((IPEndPoint)_l.LocalEndpoint).Port;
        _running = true;
        new Thread(Serve) { IsBackground = true, Name = "gpu-http" }.Start();
    }

    public string Url(int dur, int vramMB, string title) =>
        $"http://127.0.0.1:{Port}/gpu?t={_token}&dur={dur}&vram={vramMB}&title={Uri.EscapeDataString(title)}";

    void Serve()
    {
        while (_running)
        {
            TcpClient c;
            try { c = _l.AcceptTcpClient(); } catch { break; }
            ThreadPool.QueueUserWorkItem(_ => Handle(c));
        }
    }

    static int IndexOf(byte[] a, int len, byte[] pat)
    {
        for (int i = 0; i + pat.Length <= len; i++)
        {
            int j = 0; while (j < pat.Length && a[i + j] == pat[j]) j++;
            if (j == pat.Length) return i;
        }
        return -1;
    }

    public static Dictionary<string, string> ParseForm(string s)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in (s ?? "").Split('&'))
        {
            if (part.Length == 0) continue;
            int i = part.IndexOf('=');
            string k = i < 0 ? part : part.Substring(0, i), v = i < 0 ? "" : part.Substring(i + 1);
            try { d[Uri.UnescapeDataString(k.Replace('+', ' '))] = Uri.UnescapeDataString(v.Replace('+', ' ')); } catch { }
        }
        return d;
    }

    void Handle(TcpClient c)
    {
        try
        {
            using (c)
            {
                c.ReceiveTimeout = 8000; c.SendTimeout = 8000;
                var s = c.GetStream();
                var buf = new byte[256 * 1024];
                int len = 0, hdrEnd = -1;
                var sep = new byte[] { 13, 10, 13, 10 };
                while (hdrEnd < 0)
                {
                    int n = s.Read(buf, len, buf.Length - len);
                    if (n <= 0) return;
                    len += n;
                    hdrEnd = IndexOf(buf, len, sep);
                    if (len >= buf.Length) return;
                }
                var head = Encoding.ASCII.GetString(buf, 0, hdrEnd).Split(new[] { "\r\n" }, StringSplitOptions.None);
                var req = head[0].Split(' ');
                if (req.Length < 2) return;
                string method = req[0], target = req[1];
                int clen = 0;
                foreach (var h in head.Skip(1))
                    if (h.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(h.Substring(15).Trim(), out clen);
                int bodyStart = hdrEnd + 4;
                clen = Math.Min(clen, buf.Length - bodyStart);
                while (len - bodyStart < clen)
                {
                    int n = s.Read(buf, len, Math.Min(buf.Length - len, clen - (len - bodyStart)));
                    if (n <= 0) break;
                    len += n;
                }
                string body = Encoding.UTF8.GetString(buf, bodyStart, Math.Max(0, Math.Min(clen, len - bodyStart)));
                string path = target, query = "";
                int q = target.IndexOf('?');
                if (q >= 0) { path = target.Substring(0, q); query = target.Substring(q + 1); }
                var qs = ParseForm(query);

                if (method == "GET" && path == "/gpu" && qs.TryGetValue("t", out var key) && key == _token)
                {
                    Respond(s, "200 OK", "text/html; charset=utf-8", Html());
                    return;
                }
                if (method == "POST" && (path == "/p" || path == "/done"))
                {
                    if (!qs.TryGetValue("t", out var tok) || tok != _token) { Respond(s, "403 Forbidden", "text/plain", new byte[0]); return; }
                    var f = ParseForm(body);
                    Respond(s, "204 No Content", "text/plain", new byte[0]);
                    if (path == "/done") { _final = f; _done.Set(); }
                    else
                    {
                        if (f.TryGetValue("renderer", out var r) && r.Length > 0) _renderer = r;
                        double.TryParse(f.TryGetValue("frac", out var fr) ? fr : "0", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double frac);
                        _progress?.Invoke(frac, (f.TryGetValue("phase", out var ph) && ph != "start" ? ph + " · " : "") + (f.TryGetValue("text", out var t) ? t : ""));
                    }
                    return;
                }
                Respond(s, "404 Not Found", "text/plain", Encoding.ASCII.GetBytes("404"));
            }
        }
        catch { }
    }

    static void Respond(Stream s, string status, string ctype, byte[] body)
    {
        var h = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: {ctype}\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
        s.Write(h, 0, h.Length);
        if (body.Length > 0) s.Write(body, 0, body.Length);
        s.Flush();
    }

    // ------------------------------------------------------------------ preglednik
    public static string FindBrowser(out string name)
    {
        string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string pf = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var c = new (string path, string name)[]
        {
            (Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"), "Microsoft Edge"),
            (Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"), "Microsoft Edge"),
            (Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"), "Google Chrome"),
            (Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe"), "Google Chrome"),
            (Path.Combine(la, @"Google\Chrome\Application\chrome.exe"), "Google Chrome"),
            (Path.Combine(pf, @"BraveSoftware\Brave-Browser\Application\brave.exe"), "Brave"),
        };
        foreach (var x in c)
            try { if (File.Exists(x.path)) { name = x.name; return x.path; } } catch { }
        name = "zadani preglednik";
        return null;
    }

    const string GpuPrefKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

    /// <summary>Windows postavka "Grafika → Visoke performanse" za preglednik (vraća se na staro poslije testa).</summary>
    static object SetGpuPref(string exe, bool high)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(GpuPrefKey);
            var old = k.GetValue(exe);
            k.SetValue(exe, high ? "GpuPreference=2;" : "GpuPreference=1;");
            return old ?? DBNull.Value;
        }
        catch { return null; }
    }

    static void RestoreGpuPref(string exe, object old)
    {
        if (old == null) return;
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(GpuPrefKey);
            if (old is DBNull) k.DeleteValue(exe, false); else k.SetValue(exe, old);
        }
        catch { }
    }

    /// <summary>Pokreće jedan test grafike i čeka rezultat. gpuPref: 0 = zadano, 1 = štedljiva (integrisana), 2 = visoke performanse (diskretna).</summary>
    public GpuResult Run(string mode, string title, int durSec, int vramMB, int gpuPref, Func<bool> cancel, Action<double, string> progress)
    {
        var r = new GpuResult { Mode = mode };
        _progress = progress;
        _token = Guid.NewGuid().ToString("N");
        _renderer = "";
        _done.Reset(); _final = null;
        string exe = FindBrowser(out string bname);
        r.Browser = bname;
        object oldPref = null;
        Process p = null;
        string profile = Path.Combine(Path.GetTempPath(), "LaptopTester_gpu_" + Guid.NewGuid().ToString("N"));
        try
        {
            string url = Url(durSec, vramMB, title);
            if (exe != null)
            {
                Directory.CreateDirectory(profile);
                if (gpuPref > 0) oldPref = SetGpuPref(exe, gpuPref == 2);
                string args = $"--user-data-dir=\"{profile}\" --no-first-run --no-default-browser-check --disable-sync --disable-extensions " +
                              "--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows " +
                              "--disable-features=CalculateNativeWinOcclusion,msEdgeSidebarV2 --ignore-gpu-blocklist " +
                              (gpuPref == 2 ? "--force_high_performance_gpu " : "") +
                              $"--window-size=1040,660 --app=\"{url}\"";
                p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false });
            }
            else Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

            progress?.Invoke(0, $"Otvaram {bname}…");
            var sw = Stopwatch.StartNew();
            int timeout = (durSec + 30 + vramMB / 8 + 60) * 1000;
            bool startedOk = false;
            while (!_done.Wait(500))
            {
                if (cancel()) { r.Aborted = true; r.Error = "Prekinuto"; break; }
                if (p != null && p.HasExited && sw.ElapsedMilliseconds > 4000)
                {
                    // ako se preglednik zatvorio bez rezultata – korisnik je zatvorio prozor
                    if (!_done.Wait(1500)) { r.Aborted = true; r.Error = "Prozor testa je zatvoren prije kraja"; }
                    break;
                }
                if (!startedOk && _renderer.Length > 0) startedOk = true;
                if (!startedOk && sw.ElapsedMilliseconds > 45000) { r.Error = "Preglednik nije pokrenuo test (WebGL stranica se nije javila)"; break; }
                if (sw.ElapsedMilliseconds > timeout) { r.Error = "Isteklo vrijeme"; break; }
            }
            var f = _final;
            if (f != null)
            {
                r.Ran = true;
                string G(string k) => f.TryGetValue(k, out var v) ? v : "";
                double D(string k) => double.TryParse(G(k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : -1;
                r.Renderer = G("renderer"); r.Vendor = G("vendor"); r.Api = G("api");
                r.Software = G("software") == "1";
                r.Score = D("score"); r.ScoreStart = D("scoreStart"); r.ScoreEnd = D("scoreEnd"); r.Sustained = D("sustained"); r.PassMs = D("passMs");
                r.K = (int)D("k"); r.W = (int)D("w"); r.H = (int)D("h"); r.Seconds = (int)D("seconds");
                r.HashChecks = (int)D("hashChecks"); r.HashErrors = (int)D("hashErrors");
                r.VramTestedMB = (long)D("vramMB"); r.VramErrors = (long)D("vramErrors");
                r.ContextLost = G("lost") == "1";
                if (r.ContextLost) r.Error = G("lostIn") == "vram" ? "lost-vram" : "lost";
                if (G("error").Length > 0) r.Error = G("error");
                foreach (var x in G("series").Split(','))
                    if (float.TryParse(x, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) r.Series.Add(v);
            }
            else if (r.Renderer.Length == 0) r.Renderer = _renderer;
        }
        catch (Exception ex) { r.Error = ex.Message; Log.Write("GPU test: " + ex); }
        finally
        {
            try
            {
                if (p != null && !p.HasExited)
                {
                    if (!p.WaitForExit(2500)) { p.Kill(); p.WaitForExit(3000); }
                }
            }
            catch { }
            if (exe != null) RestoreGpuPref(exe, oldPref);
            Thread.Sleep(600);
            p?.Dispose();
            if (exe != null) try { Directory.Delete(profile, true); } catch { }
        }
        return r;
    }

    public void Dispose()
    {
        _running = false;
        try { _l?.Stop(); } catch { }
    }
}

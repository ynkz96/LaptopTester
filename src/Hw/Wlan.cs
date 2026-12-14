namespace LaptopTester;

class WlanNetwork
{
    public string Ssid = "";
    public int Signal;
    public bool Secured, Connected;
    public int Bssids;
}

class WlanStatus
{
    public string Error = "";
    public string Interface = "";
    public string State = "";
    public string ConnectedSsid = "";
    public int ConnectedSignal = -1;
    public int RxMbps, TxMbps;
    public string Phy = "";
    public List<WlanNetwork> Networks = new();
    public bool HasInterface => Interface.Length > 0;
}

/// <summary>Native WiFi API (wlanapi.dll) – bez parsiranja lokalizovanog netsh izlaza.</summary>
static class Wlan
{
    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(uint ver, IntPtr res, out uint negVer, out IntPtr h);
    [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h, IntPtr res);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr res, out IntPtr list);
    [DllImport("wlanapi.dll")] static extern int WlanGetAvailableNetworkList(IntPtr h, ref Guid g, uint flags, IntPtr res, out IntPtr list);
    [DllImport("wlanapi.dll")] static extern int WlanScan(IntPtr h, ref Guid g, IntPtr ssid, IntPtr ie, IntPtr res);
    [DllImport("wlanapi.dll")] static extern int WlanQueryInterface(IntPtr h, ref Guid g, int opcode, IntPtr res, out int size, out IntPtr data, IntPtr type);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);

    static string StateName(int s) => s switch
    {
        0 => "Nije spreman", 1 => "Povezan", 2 => "Ad-hoc", 3 => "Prekida vezu", 4 => "Nije povezan",
        5 => "Povezuje se", 6 => "Otkrivanje", 7 => "Autentifikacija", _ => "?"
    };
    static string PhyName(int p) => p switch
    {
        4 => "802.11a", 5 => "802.11b", 6 => "802.11g", 7 => "802.11n (WiFi 4)", 8 => "802.11ac (WiFi 5)",
        10 => "802.11ax (WiFi 6/6E)", 11 => "802.11be (WiFi 7)", _ => ""
    };

    public static void Scan()
    {
        try
        {
            if (WlanOpenHandle(2, IntPtr.Zero, out _, out var h) != 0) return;
            try
            {
                if (WlanEnumInterfaces(h, IntPtr.Zero, out var list) != 0) return;
                int n = Marshal.ReadInt32(list, 0);
                for (int i = 0; i < n; i++)
                {
                    var g = ReadGuid(list, 8 + i * 532);
                    WlanScan(h, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                }
                WlanFreeMemory(list);
            }
            finally { WlanCloseHandle(h, IntPtr.Zero); }
        }
        catch (Exception ex) { Log.Write("WlanScan: " + ex.Message); }
    }

    static Guid ReadGuid(IntPtr p, int off)
    {
        var b = new byte[16];
        Marshal.Copy(p + off, b, 0, 16);
        return new Guid(b);
    }

    public static WlanStatus Read()
    {
        var st = new WlanStatus();
        IntPtr h = IntPtr.Zero;
        try
        {
            int r = WlanOpenHandle(2, IntPtr.Zero, out _, out h);
            if (r != 0) { st.Error = r == 1062 ? "WLAN servis (WLAN AutoConfig) nije pokrenut" : "WLAN API greška " + r; return st; }
            if (WlanEnumInterfaces(h, IntPtr.Zero, out var list) != 0) { st.Error = "Nema WiFi adaptera"; return st; }
            int n = Marshal.ReadInt32(list, 0);
            if (n == 0) { st.Error = "WiFi adapter nije pronađen ili je isključen"; WlanFreeMemory(list); return st; }
            int baseOff = 8;
            var guid = ReadGuid(list, baseOff);
            st.Interface = (Marshal.PtrToStringUni(list + baseOff + 16) ?? "").Trim();
            int state = Marshal.ReadInt32(list, baseOff + 16 + 512);
            st.State = StateName(state);
            WlanFreeMemory(list);

            if (state == 1 && WlanQueryInterface(h, ref guid, 7, IntPtr.Zero, out int sz, out var conn, IntPtr.Zero) == 0)
            {
                int ssidLen = Marshal.ReadInt32(conn, 520);
                var ssid = new byte[Math.Min(32, Math.Max(0, ssidLen))];
                Marshal.Copy(conn + 524, ssid, 0, ssid.Length);
                st.ConnectedSsid = Encoding.UTF8.GetString(ssid);
                st.Phy = PhyName(Marshal.ReadInt32(conn, 568));
                st.ConnectedSignal = Marshal.ReadInt32(conn, 576);
                st.RxMbps = Marshal.ReadInt32(conn, 580) / 1000;
                st.TxMbps = Marshal.ReadInt32(conn, 584) / 1000;
                WlanFreeMemory(conn);
            }

            r = WlanGetAvailableNetworkList(h, ref guid, 0, IntPtr.Zero, out var nets);
            if (r == 5) st.Error = "Pristup mrežama odbijen — uključite Lokaciju za desktop aplikacije (Windows 11 24H2+)";
            else if (r == 0)
            {
                int cnt = Marshal.ReadInt32(nets, 0);
                var dict = new Dictionary<string, WlanNetwork>();
                for (int i = 0; i < cnt; i++)
                {
                    IntPtr p = nets + 8 + i * 628;
                    int len = Math.Min(32, Math.Max(0, Marshal.ReadInt32(p, 512)));
                    var b = new byte[len];
                    Marshal.Copy(p + 516, b, 0, len);
                    string ssid = Encoding.UTF8.GetString(b);
                    if (string.IsNullOrWhiteSpace(ssid)) ssid = "(skrivena mreža)";
                    var net = new WlanNetwork
                    {
                        Ssid = ssid,
                        Bssids = Marshal.ReadInt32(p, 552),
                        Signal = Marshal.ReadInt32(p, 604),
                        Secured = Marshal.ReadInt32(p, 608) != 0,
                        Connected = (Marshal.ReadInt32(p, 620) & 1) != 0
                    };
                    if (!dict.TryGetValue(ssid, out var ex) || ex.Signal < net.Signal || net.Connected) dict[ssid] = net;
                }
                st.Networks = dict.Values.OrderByDescending(x => x.Connected).ThenByDescending(x => x.Signal).ToList();
                WlanFreeMemory(nets);
            }
        }
        catch (DllNotFoundException) { st.Error = "WLAN API nije dostupan na ovom sistemu"; }
        catch (Exception ex) { st.Error = ex.Message; }
        finally { if (h != IntPtr.Zero) try { WlanCloseHandle(h, IntPtr.Zero); } catch { } }
        return st;
    }
}

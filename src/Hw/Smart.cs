namespace LaptopTester;

class SmartAttr
{
    public int Id, Current, Worst, Threshold;
    public ulong Raw;
    public string Name => Smart.AttrName(Id);
    public bool Failing => Threshold > 0 && Current > 0 && Current <= Threshold;
}

class DiskHealth
{
    public string Source = "";       // NVMe / ATA SMART
    public string Error = "";
    public int? TempC, PercentUsed, AvailableSpare, SpareThreshold, LifeLeft;
    public long? PowerOnHours, PowerCycles, UnsafeShutdowns, MediaErrors, ErrorLogEntries, Reallocated, Pending, Uncorrectable, CrcErrors;
    public double? TbWritten, TbRead;
    public byte? CriticalWarning;
    public List<SmartAttr> Attrs = new();
    public Lvl Verdict = Lvl.Normal;
    public string VerdictText = "Nepoznato";
    public List<string> Issues = new();
    public bool HasData => Source.Length > 0;
}

/// <summary>Čitanje zdravlja diska direktno preko IOCTL-a (NVMe health log / ATA SMART). Zahtijeva admin prava.</summary>
static class Smart
{
    const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
    const uint SMART_RCV_DRIVE_DATA = 0x0007C088;

    public static DiskHealth Read(int index, bool isNvmeHint)
    {
        var h = new DiskHealth();
        try
        {
            using var handle = Native.CreateFile(@"\\.\PhysicalDrive" + index, Native.GENERIC_READ | Native.GENERIC_WRITE,
                Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                int err = Marshal.GetLastWin32Error();
                h.Error = err == 5 ? "Potrebna admin prava" : "Disk nije dostupan (greška " + err + ")";
                return h;
            }
            if (TryNvme(handle, h)) { Evaluate(h); return h; }
            if (TryAta(handle, h)) { Evaluate(h); return h; }
            h.Error = isNvmeHint ? "NVMe log nije dostupan (drajver?)" : "SMART nije dostupan (RAID/USB/drajver)";
        }
        catch (Exception ex) { h.Error = ex.Message; }
        return h;
    }

    static ulong U64(byte[] b, int off) => BitConverter.ToUInt64(b, off);

    static bool TryNvme(Microsoft.Win32.SafeHandles.SafeFileHandle handle, DiskHealth h)
    {
        foreach (int propId in new[] { 50, 49 }) // StorageDeviceProtocolSpecificProperty, StorageAdapterProtocolSpecificProperty
        {
            var buf = new byte[8 + 40 + 512];
            BitConverter.GetBytes(propId).CopyTo(buf, 0);
            BitConverter.GetBytes(0).CopyTo(buf, 4);    // PropertyStandardQuery
            BitConverter.GetBytes(3).CopyTo(buf, 8);    // ProtocolTypeNvme
            BitConverter.GetBytes(2).CopyTo(buf, 12);   // NVMeDataTypeLogPage
            BitConverter.GetBytes(2).CopyTo(buf, 16);   // NVME_LOG_PAGE_HEALTH_INFO
            BitConverter.GetBytes(0).CopyTo(buf, 20);
            BitConverter.GetBytes(40).CopyTo(buf, 24);  // ProtocolDataOffset
            BitConverter.GetBytes(512).CopyTo(buf, 28); // ProtocolDataLength
            if (!Native.DeviceIoControl(handle, IOCTL_STORAGE_QUERY_PROPERTY, buf, buf.Length, buf, buf.Length, out int ret, IntPtr.Zero)) continue;
            if (ret < 48) continue;
            int dataOff = 8 + BitConverter.ToInt32(buf, 8 + 16);
            int dataLen = BitConverter.ToInt32(buf, 8 + 20);
            if (dataOff < 8 || dataOff + 200 > buf.Length || dataLen < 200) continue;
            var d = new byte[512];
            Array.Copy(buf, dataOff, d, 0, Math.Min(512, buf.Length - dataOff));

            h.Source = "NVMe";
            h.CriticalWarning = d[0];
            int k = d[1] | (d[2] << 8);
            if (k > 200) h.TempC = k - 273;
            h.AvailableSpare = d[3];
            h.SpareThreshold = d[4];
            h.PercentUsed = d[5];
            h.LifeLeft = Math.Max(0, 100 - d[5]);
            h.TbRead = U64(d, 32) * 512000.0 / 1e12;
            h.TbWritten = U64(d, 48) * 512000.0 / 1e12;
            h.PowerCycles = (long)U64(d, 112);
            h.PowerOnHours = (long)U64(d, 128);
            h.UnsafeShutdowns = (long)U64(d, 144);
            h.MediaErrors = (long)U64(d, 160);
            h.ErrorLogEntries = (long)U64(d, 176);
            return true;
        }
        return false;
    }

    static byte[] AtaCmd(Microsoft.Win32.SafeHandles.SafeFileHandle handle, byte feature)
    {
        var input = new byte[32];
        BitConverter.GetBytes(512).CopyTo(input, 0); // cBufferSize
        input[4] = feature;     // bFeaturesReg
        input[5] = 1;           // bSectorCountReg
        input[6] = 1;           // bSectorNumberReg
        input[7] = 0x4F;        // bCylLowReg
        input[8] = 0xC2;        // bCylHighReg
        input[9] = 0xA0;        // bDriveHeadReg
        input[10] = 0xB0;       // bCommandReg = SMART
        var output = new byte[16 + 512];
        if (!Native.DeviceIoControl(handle, SMART_RCV_DRIVE_DATA, input, input.Length, output, output.Length, out int ret, IntPtr.Zero)) return null;
        if (ret < 16 + 362) return null;
        var data = new byte[512];
        Array.Copy(output, 16, data, 0, 512);
        return data;
    }

    static bool TryAta(Microsoft.Win32.SafeHandles.SafeFileHandle handle, DiskHealth h)
    {
        var data = AtaCmd(handle, 0xD0);
        if (data == null) return false;
        var thr = AtaCmd(handle, 0xD1);
        for (int i = 0; i < 30; i++)
        {
            int off = 2 + i * 12;
            int id = data[off];
            if (id == 0) continue;
            ulong raw = 0;
            for (int b = 5; b >= 0; b--) raw = (raw << 8) | data[off + 5 + b];
            var a = new SmartAttr { Id = id, Current = data[off + 3], Worst = data[off + 4], Raw = raw };
            if (thr != null)
                for (int j = 0; j < 30; j++)
                    if (thr[2 + j * 12] == id) { a.Threshold = thr[2 + j * 12 + 1]; break; }
            h.Attrs.Add(a);
        }
        if (h.Attrs.Count == 0) return false;
        h.Source = "ATA SMART";
        SmartAttr A(int id) => h.Attrs.FirstOrDefault(x => x.Id == id);
        var t = A(194) ?? A(190);
        if (t != null && (t.Raw & 0xFF) > 0 && (t.Raw & 0xFF) < 120) h.TempC = (int)(t.Raw & 0xFF);
        if (A(9) is { } poh) h.PowerOnHours = (long)(poh.Raw & 0xFFFFFFFF);
        if (A(12) is { } pc) h.PowerCycles = (long)(pc.Raw & 0xFFFFFFFF);
        if (A(5) is { } rs) h.Reallocated = (long)(rs.Raw & 0xFFFFFFFF);
        if (A(197) is { } ps) h.Pending = (long)(ps.Raw & 0xFFFFFFFF);
        if (A(198) is { } un) h.Uncorrectable = (long)(un.Raw & 0xFFFFFFFF);
        if (A(199) is { } crc) h.CrcErrors = (long)(crc.Raw & 0xFFFFFFFF);
        if ((A(192) ?? A(174)) is { } us) h.UnsafeShutdowns = (long)(us.Raw & 0xFFFFFFFF);
        // Preostali vijek SSD-a: normalizovane vrijednosti (100 = novo)
        int? life = null;
        foreach (int id in new[] { 231, 233, 177, 202, 169, 173 })
        {
            var a = A(id);
            if (a != null && a.Current > 0 && a.Current <= 100) { life = life == null ? a.Current : Math.Min(life.Value, a.Current); }
        }
        h.LifeLeft = life;
        if (life != null) h.PercentUsed = 100 - life.Value;
        if (A(241) is { } w && w.Raw > 0)
        {
            double tb = w.Raw * 512.0 / 1e12;
            if (tb < 3000) h.TbWritten = tb; // pretpostavka: jedinica = LBA (512 B)
        }
        return true;
    }

    static void Evaluate(DiskHealth h)
    {
        var lvl = Lvl.Good;
        void Bad(string s) { h.Issues.Add(s); lvl = Lvl.Bad; }
        void Warn(string s) { h.Issues.Add(s); if (lvl != Lvl.Bad) lvl = Lvl.Warn; }

        if (h.Source == "NVMe")
        {
            if (h.CriticalWarning is byte cw && cw != 0)
            {
                var parts = new List<string>();
                if ((cw & 1) != 0) parts.Add("rezervni prostor ispod praga");
                if ((cw & 2) != 0) parts.Add("temperatura");
                if ((cw & 4) != 0) parts.Add("pouzdanost smanjena");
                if ((cw & 8) != 0) parts.Add("samo za čitanje");
                if ((cw & 16) != 0) parts.Add("backup memorija");
                Bad("NVMe kritično upozorenje: " + string.Join(", ", parts));
            }
            if (h.AvailableSpare < h.SpareThreshold) Bad($"Rezervni prostor {h.AvailableSpare}% < prag {h.SpareThreshold}%");
            if (h.MediaErrors > 0) Warn($"Greške medija: {h.MediaErrors}");
        }
        else
        {
            foreach (var a in h.Attrs.Where(a => a.Failing)) Bad($"Atribut {a.Id} ({a.Name}) ispod praga");
            if (h.Reallocated > 100) Bad($"Realocirani sektori: {h.Reallocated}");
            else if (h.Reallocated > 0) Warn($"Realocirani sektori: {h.Reallocated}");
            if (h.Pending > 0) Bad($"Sektori na čekanju (pending): {h.Pending}");
            if (h.Uncorrectable > 0) Bad($"Nepopravljivi sektori: {h.Uncorrectable}");
            if (h.CrcErrors > 50) Warn($"CRC greške (kabl/konektor): {h.CrcErrors}");
        }
        if (h.LifeLeft is int left)
        {
            if (left < 10) Bad($"Preostali vijek SSD-a samo {left}%");
            else if (left < 50) Warn($"Preostali vijek SSD-a {left}%");
        }
        if (h.TempC > 70) Warn($"Visoka temperatura: {h.TempC} °C");
        h.Verdict = lvl;
        h.VerdictText = lvl == Lvl.Good ? "Dobro" : lvl == Lvl.Warn ? "Upozorenje" : "Loše";
    }

    public static string AttrName(int id) => id switch
    {
        1 => "Raw Read Error Rate", 2 => "Throughput Performance", 3 => "Spin-Up Time", 4 => "Start/Stop Count",
        5 => "Reallocated Sectors Count", 7 => "Seek Error Rate", 8 => "Seek Time Performance", 9 => "Power-On Hours",
        10 => "Spin Retry Count", 11 => "Recalibration Retries", 12 => "Power Cycle Count", 13 => "Soft Read Error Rate",
        160 => "Uncorrectable Sector Count", 161 => "Valid Spare Blocks", 163 => "Initial Invalid Blocks",
        164 => "Total Erase Count", 165 => "Max Erase Count", 166 => "Min Erase Count", 167 => "Average Erase Count",
        168 => "SATA PHY Error Count", 169 => "Remaining Life", 170 => "Available Reserved Space", 171 => "Program Fail Count",
        172 => "Erase Fail Count", 173 => "Wear Leveling Count", 174 => "Unexpected Power Loss", 175 => "Power Loss Protection Failure",
        176 => "Erase Fail Count (chip)", 177 => "Wear Leveling Count", 178 => "Used Reserved Block Count (chip)",
        179 => "Used Reserved Block Count", 180 => "Unused Reserved Block Count", 181 => "Program Fail Count",
        182 => "Erase Fail Count", 183 => "Runtime Bad Block / SATA Downshift", 184 => "End-to-End Error",
        187 => "Reported Uncorrectable Errors", 188 => "Command Timeout", 189 => "High Fly Writes", 190 => "Airflow Temperature",
        191 => "G-Sense Error Rate", 192 => "Unsafe Shutdown Count", 193 => "Load Cycle Count", 194 => "Temperature",
        195 => "Hardware ECC Recovered", 196 => "Reallocation Event Count", 197 => "Current Pending Sector Count",
        198 => "Uncorrectable Sector Count", 199 => "UltraDMA CRC Error Count", 200 => "Write Error Rate",
        202 => "Percent Lifetime Remaining", 204 => "Soft ECC Correction", 206 => "Flying Height", 210 => "RAIN Successful Recovery",
        220 => "Disk Shift", 222 => "Loaded Hours", 223 => "Load Retry Count", 224 => "Load Friction", 225 => "Load Cycle Count",
        226 => "Load-in Time", 230 => "Drive Life Protection Status", 231 => "SSD Life Left", 232 => "Endurance Remaining",
        233 => "Media Wearout Indicator", 234 => "Average/Max Erase Count", 235 => "Good Block / POR Recovery Count",
        240 => "Head Flying Hours", 241 => "Total LBAs Written", 242 => "Total LBAs Read", 243 => "Total LBAs Written Expanded",
        244 => "Total LBAs Read Expanded", 246 => "Total Host Sector Writes", 247 => "Host Program Page Count",
        248 => "Background Program Page Count", 249 => "NAND Writes (1 GiB)", 250 => "Read Error Retry Rate",
        251 => "Minimum Spares Remaining", 252 => "Newly Added Bad Flash Block", 254 => "Free Fall Protection",
        _ => "Vendor specific"
    };
}

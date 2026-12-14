using System.Media;

namespace LaptopTester;

#region Core Audio (glasnoća, nazivi uređaja)

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCo { }

[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
    [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
}

[Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceCollection
{
    [PreserveSig] int GetCount(out int count);
    [PreserveSig] int Item(int index, out IMMDevice device);
}

[Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
    [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    [PreserveSig] int GetState(out int state);
}

[Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPropertyStore
{
    [PreserveSig] int GetCount(out int count);
    [PreserveSig] int GetAt(int index, out PropertyKey key);
    [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
}

[StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid fmtid; public int pid; }

[StructLayout(LayoutKind.Explicit, Size = 24)]
struct PropVariant { [FieldOffset(0)] public short vt; [FieldOffset(8)] public IntPtr ptr; }

[Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
    [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
    [PreserveSig] int GetChannelCount(out int count);
    [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid ctx);
    [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
    [PreserveSig] int GetMasterVolumeLevel(out float db);
    [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
    [PreserveSig] int SetChannelVolumeLevel(uint ch, float db, ref Guid ctx);
    [PreserveSig] int SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
    [PreserveSig] int GetChannelVolumeLevel(uint ch, out float db);
    [PreserveSig] int GetChannelVolumeLevelScalar(uint ch, out float level);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
}

static class CoreAudio
{
    public const int Render = 0, Capture = 1;
    static readonly PropertyKey FriendlyName = new() { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant pv);

    static IMMDeviceEnumerator Enumerator() => (IMMDeviceEnumerator)new MMDeviceEnumeratorCo();

    static string NameOf(IMMDevice d)
    {
        try
        {
            if (d.OpenPropertyStore(0, out var ps) != 0 || ps == null) return "";
            var key = FriendlyName;
            if (ps.GetValue(ref key, out var pv) != 0) return "";
            string s = pv.vt == 31 ? Marshal.PtrToStringUni(pv.ptr) : "";
            PropVariantClear(ref pv);
            Marshal.ReleaseComObject(ps);
            return s ?? "";
        }
        catch { return ""; }
    }

    public static string DefaultName(int flow)
    {
        try
        {
            var en = Enumerator();
            if (en.GetDefaultAudioEndpoint(flow, 1, out var dev) != 0 || dev == null) return "";
            var n = NameOf(dev);
            Marshal.ReleaseComObject(dev); Marshal.ReleaseComObject(en);
            return n;
        }
        catch { return ""; }
    }

    public static List<string> ActiveNames(int flow)
    {
        var list = new List<string>();
        try
        {
            var en = Enumerator();
            if (en.EnumAudioEndpoints(flow, 1, out var col) == 0 && col != null)
            {
                col.GetCount(out int n);
                for (int i = 0; i < n; i++)
                    if (col.Item(i, out var d) == 0 && d != null) { list.Add(NameOf(d)); Marshal.ReleaseComObject(d); }
                Marshal.ReleaseComObject(col);
            }
            Marshal.ReleaseComObject(en);
        }
        catch { }
        return list;
    }

    static IAudioEndpointVolume Volume(int flow)
    {
        var en = Enumerator();
        if (en.GetDefaultAudioEndpoint(flow, 1, out var dev) != 0 || dev == null) return null;
        var iid = typeof(IAudioEndpointVolume).GUID;
        dev.Activate(ref iid, 23, IntPtr.Zero, out object o);
        return o as IAudioEndpointVolume;
    }

    public static int GetVolume(int flow = Render)
    {
        try { var v = Volume(flow); if (v == null) return -1; v.GetMasterVolumeLevelScalar(out float f); return (int)Math.Round(f * 100); }
        catch { return -1; }
    }
    public static bool? GetMute(int flow = Render)
    {
        try { var v = Volume(flow); if (v == null) return null; v.GetMute(out bool m); return m; }
        catch { return null; }
    }
    public static void SetVolume(int pct, int flow = Render)
    {
        try { var v = Volume(flow); if (v == null) return; var g = Guid.Empty; v.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, pct)) / 100f, ref g); }
        catch (Exception ex) { Log.Write("SetVolume: " + ex.Message); }
    }
    public static void SetMute(bool mute, int flow = Render)
    {
        try { var v = Volume(flow); if (v == null) return; var g = Guid.Empty; v.SetMute(mute, ref g); }
        catch (Exception ex) { Log.Write("SetMute: " + ex.Message); }
    }
}
#endregion

#region Generisanje tonova
static class Tone
{
    static SoundPlayer _player;
    static MemoryStream _stream;

    /// <summary>Stereo 16-bit WAV. Ako je sweepTo > 0, frekvencija raste logaritamski od freq do sweepTo.</summary>
    public static MemoryStream MakeWav(double freq, double seconds, bool left, bool right, double sweepTo = 0, double amp = 0.55, bool alternate = false)
    {
        const int rate = 44100;
        int n = (int)(rate * seconds);
        var ms = new MemoryStream(44 + n * 4);
        var w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 4); w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)2);
        w.Write(rate); w.Write(rate * 4); w.Write((short)4); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 4);
        double phase = 0;
        int fade = rate / 50;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / n;
            double f = sweepTo > 0 ? freq * Math.Pow(sweepTo / freq, t) : freq;
            phase += 2 * Math.PI * f / rate;
            if (phase > 2 * Math.PI) phase -= 2 * Math.PI;
            double env = Math.Min(1.0, Math.Min(i, n - 1 - i) / (double)fade);
            short s = (short)(Math.Sin(phase) * amp * env * short.MaxValue);
            bool l = left, r = right;
            if (alternate) { bool firstHalf = (i / (rate / 2)) % 2 == 0; l = firstHalf; r = !firstHalf; }
            w.Write(l ? s : (short)0);
            w.Write(r ? s : (short)0);
        }
        w.Flush();
        ms.Position = 0;
        return ms;
    }

    public static void Play(MemoryStream wav, bool loop = false)
    {
        Stop();
        try
        {
            _stream = wav;
            _player = new SoundPlayer(_stream);
            _player.Load();
            if (loop) _player.PlayLooping(); else _player.Play();
        }
        catch (Exception ex) { Log.Write("Tone.Play: " + ex.Message); MessageBox.Show("Reprodukcija nije uspjela: " + ex.Message, "Zvuk"); }
    }

    public static void Stop()
    {
        try { _player?.Stop(); _player?.Dispose(); } catch { }
        _player = null;
        _stream = null;
    }

    public static MemoryStream PcmToWav(byte[] pcm, int rate, short channels, short bits)
    {
        var ms = new MemoryStream(44 + pcm.Length);
        var w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + pcm.Length); w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write(channels);
        w.Write(rate); w.Write(rate * channels * bits / 8); w.Write((short)(channels * bits / 8)); w.Write(bits);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(pcm.Length); w.Write(pcm);
        w.Flush(); ms.Position = 0;
        return ms;
    }
}
#endregion

#region Snimanje mikrofona (waveIn, bez callback-a – polling)
sealed class MicRecorder : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct WAVEFORMATEX { public short wFormatTag, nChannels; public int nSamplesPerSec, nAvgBytesPerSec; public short nBlockAlign, wBitsPerSample, cbSize; }
    [StructLayout(LayoutKind.Sequential)]
    struct WAVEHDR { public IntPtr lpData; public int dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public int dwFlags, dwLoops; public IntPtr lpNext, reserved; }

    [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int dev, ref WAVEFORMATEX fmt, IntPtr cb, IntPtr inst, int flags);
    [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInStop(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInGetNumDevs();

    public const int Rate = 44100;
    const int BufBytes = Rate * 2 / 20; // 50 ms mono 16-bit
    const int NBuf = 6;
    const int WHDR_DONE = 1;

    IntPtr _h;
    readonly IntPtr[] _hdrs = new IntPtr[NBuf];
    readonly IntPtr[] _data = new IntPtr[NBuf];
    readonly int _hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
    readonly int _flagsOff = (int)Marshal.OffsetOf(typeof(WAVEHDR), "dwFlags");
    readonly int _recOff = (int)Marshal.OffsetOf(typeof(WAVEHDR), "dwBytesRecorded");
    public bool Running { get; private set; }
    public double Level;      // 0..1 (zadnji blok)
    public double PeakHold;   // najveći nivo od starta
    public bool Recording;
    public MemoryStream Recorded = new();

    public static int DeviceCount { get { try { return waveInGetNumDevs(); } catch { return 0; } } }

    public string Start()
    {
        if (Running) return null;
        var fmt = new WAVEFORMATEX { wFormatTag = 1, nChannels = 1, nSamplesPerSec = Rate, nAvgBytesPerSec = Rate * 2, nBlockAlign = 2, wBitsPerSample = 16 };
        int r;
        try { r = waveInOpen(out _h, -1, ref fmt, IntPtr.Zero, IntPtr.Zero, 0); }
        catch (Exception ex) { return ex.Message; }
        if (r != 0) return r == 2 ? "Mikrofon nije pronađen" : "waveInOpen greška " + r;
        for (int i = 0; i < NBuf; i++)
        {
            _data[i] = Marshal.AllocHGlobal(BufBytes);
            _hdrs[i] = Marshal.AllocHGlobal(_hdrSize);
            var hdr = new WAVEHDR { lpData = _data[i], dwBufferLength = BufBytes };
            Marshal.StructureToPtr(hdr, _hdrs[i], false);
            waveInPrepareHeader(_h, _hdrs[i], _hdrSize);
            waveInAddBuffer(_h, _hdrs[i], _hdrSize);
        }
        waveInStart(_h);
        Running = true;
        return null;
    }

    /// <summary>Pozvati redovno (npr. timer 30 ms) sa UI niti.</summary>
    public void Poll()
    {
        if (!Running) return;
        for (int i = 0; i < NBuf; i++)
        {
            int flags = Marshal.ReadInt32(_hdrs[i], _flagsOff);
            if ((flags & WHDR_DONE) == 0) continue;
            int rec = Marshal.ReadInt32(_hdrs[i], _recOff);
            if (rec > 0)
            {
                var buf = new byte[rec];
                Marshal.Copy(_data[i], buf, 0, rec);
                int peak = 0;
                for (int k = 0; k + 1 < rec; k += 2) { int s = Math.Abs((int)BitConverter.ToInt16(buf, k)); if (s > peak) peak = s; }
                Level = peak / 32768.0;
                if (Level > PeakHold) PeakHold = Level;
                if (Recording) Recorded.Write(buf, 0, rec);
            }
            Marshal.WriteInt32(_hdrs[i], _flagsOff, flags & ~WHDR_DONE);
            Marshal.WriteInt32(_hdrs[i], _recOff, 0);
            waveInAddBuffer(_h, _hdrs[i], _hdrSize);
        }
    }

    public void Stop()
    {
        if (!Running) return;
        Running = false;
        try
        {
            waveInStop(_h);
            waveInReset(_h);
            for (int i = 0; i < NBuf; i++) waveInUnprepareHeader(_h, _hdrs[i], _hdrSize);
            waveInClose(_h);
        }
        catch { }
        for (int i = 0; i < NBuf; i++)
        {
            if (_hdrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(_hdrs[i]);
            if (_data[i] != IntPtr.Zero) Marshal.FreeHGlobal(_data[i]);
            _hdrs[i] = _data[i] = IntPtr.Zero;
        }
    }

    public void Dispose() => Stop();

    public static double ToDb(double level) => level <= 0.00001 ? -100 : 20 * Math.Log10(level);
}
#endregion

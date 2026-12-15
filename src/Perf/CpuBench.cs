using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace LaptopTester;

/// <summary>Jedan CPU benchmark: Factory pravi funkciju (po niti) koja odradi komad posla i vrati količinu u jedinici testa.</summary>
class BenchDef
{
    public string Name = "", Unit = "", Explain = "";
    public double Ref = 1;
    public Func<Func<double>> Factory;
}

static class CpuBench
{
    // ------------------------------------------------------------------ stvarni takt jezgre
    [MethodImpl(MethodImplOptions.NoInlining)]
    static long Chain(long n, long a, long b)
    {
        long x = a;
        for (long i = 0; i < n; i++)
        {
            x += a; x ^= b; x += a; x ^= b; x += a; x ^= b; x += a; x ^= b;
            x += a; x ^= b; x += a; x ^= b; x += a; x ^= b; x += a; x ^= b;
        }
        return x;
    }

    static long _sink;

    /// <summary>
    /// Mjeri stvarni takt jezgre na kojoj se nit izvršava (GHz): lanac zavisnih ADD/XOR instrukcija
    /// traje tačno 1 takt po instrukciji na svim x86 procesorima. Ne zavisi od WMI-ja ni drajvera. Traje ~3 ms.
    /// </summary>
    public static double MeasureGHz()
    {
        double best = 0;
        for (int r = 0; r < 3; r++)
        {
            const long n = 120_000;
            var sw = Stopwatch.StartNew();
            _sink += Chain(n, 3 + r, 5);
            sw.Stop();
            double ghz = 16.0 * n / sw.Elapsed.TotalSeconds / 1e9;
            if (ghz > best) best = ghz;
        }
        return best > 0.2 && best < 8 ? best : -1;
    }

    // ------------------------------------------------------------------ stres jedinica s provjerom rezultata
    static readonly ulong[] _expected = new ulong[8];
    static bool _verifyReady;
    public static ulong SeedOf(int i) => 0x9E3779B97F4A7C15UL * (ulong)(i + 1) + 0x632BE59BD9B4E019UL;

    /// <summary>Izračuna očekivane rezultate (dvaput, moraju se poklapati). Poslije toga svaka greška u računanju = hardverska nestabilnost.</summary>
    public static bool InitVerify()
    {
        if (_verifyReady) return true;
        for (int i = 0; i < _expected.Length; i++)
        {
            ulong a = StressUnit(SeedOf(i)), b = StressUnit(SeedOf(i));
            if (a != b) return false;
            _expected[i] = a;
        }
        _verifyReady = true;
        return true;
    }

    public static bool Check(int idx, ulong r) => r == _expected[idx & 7];

    /// <summary>Mješavina cjelobrojnih i SIMD (SSE) operacija – grije procesor kao realan teški posao, rezultat je deterministički.</summary>
    public static ulong StressUnit(ulong seed)
    {
        ulong a = seed | 1, b = seed ^ 0xD1B54A32D192ED03UL, c = seed + 0x632BE59BD9B4E019UL, d = ~seed;
        for (int i = 0; i < 12000; i++)
        {
            a ^= a << 13; a ^= a >> 7; a ^= a << 17;
            b = b * 6364136223846793005UL + 1442695040888963407UL;
            c += a ^ (b >> 3);
            d = (d ^ c) * 0x9E3779B97F4A7C15UL;
        }
        var m = new Vector4(0.99991f);
        var k = new Vector4(0.00013f);
        var v0 = new Vector4((seed & 0xFF) * 0.001f + 0.5f);
        Vector4 v1 = v0 + k, v2 = v1 + k, v3 = v2 + k, v4 = v3 + k, v5 = v4 + k, v6 = v5 + k, v7 = v6 + k;
        for (int i = 0; i < 8000; i++)
        {
            v0 = v0 * m + k; v1 = v1 * m + k; v2 = v2 * m + k; v3 = v3 * m + k;
            v4 = v4 * m + k; v5 = v5 * m + k; v6 = v6 * m + k; v7 = v7 * m + k;
        }
        float f = Vector4.Dot(v0 + v1 + v2 + v3 + v4 + v5 + v6 + v7, Vector4.One);
        return a ^ b ^ c ^ d ^ (ulong)BitConverter.DoubleToInt64Bits(f);
    }

    // ------------------------------------------------------------------ benchmark testovi
    public static List<BenchDef> Defs() => new()
    {
        new BenchDef
        {
            Name = "Cijeli brojevi", Unit = "M op/s", Ref = 1300,
            Explain = "osnovne operacije (logika, brojači) – većina svakodnevnih programa",
            Factory = () => { ulong s = 12345; return () => IntChunk(ref s); }
        },
        new BenchDef
        {
            Name = "Decimalni brojevi (SSE)", Unit = "GFLOPS", Ref = 20,
            Explain = "SSE vektorske operacije – foto/video obrada, igre, nauka",
            Factory = () => () => FpChunk()
        },
        new BenchDef
        {
            Name = "Kompresija (ZIP)", Unit = "MB/s", Ref = 22,
            Explain = "pakovanje podataka – realan miješani posao",
            Factory = () =>
            {
                var data = CompressibleData(2 << 20, Environment.TickCount);
                var ms = new MemoryStream(data.Length);
                return () =>
                {
                    ms.SetLength(0);
                    using (var z = new DeflateStream(ms, CompressionMode.Compress, true)) z.Write(data, 0, data.Length);
                    return data.Length / 1048576.0;
                };
            }
        },
        new BenchDef
        {
            Name = "Šifriranje (AES)", Unit = "MB/s", Ref = 700,
            Explain = "BitLocker, VPN, HTTPS – koristi AES-NI instrukcije procesora",
            Factory = () =>
            {
                var aes = Aes.Create();
                aes.Key = new byte[32]; aes.IV = new byte[16]; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.None;
                var enc = aes.CreateEncryptor();
                var buf = new byte[1 << 20]; var outb = new byte[buf.Length];
                new Random(7).NextBytes(buf);
                return () => { enc.TransformBlock(buf, 0, buf.Length, outb, 0); return buf.Length / 1048576.0; };
            }
        },
        new BenchDef
        {
            Name = "Sortiranje", Unit = "M elem/s", Ref = 11,
            Explain = "grananje i keš memorija – baze podataka, pretrage",
            Factory = () =>
            {
                var rnd = new Random(42);
                var src = new int[100_000]; for (int i = 0; i < src.Length; i++) src[i] = rnd.Next();
                var work = new int[src.Length];
                return () => { Array.Copy(src, work, src.Length); Array.Sort(work); return src.Length / 1e6; };
            }
        },
    };

    [MethodImpl(MethodImplOptions.NoInlining)]
    static double IntChunk(ref ulong seed)
    {
        ulong a = seed | 1, b = seed + 7, c = seed * 3, d = ~seed;
        const int n = 200_000;
        for (int i = 0; i < n; i++)
        {
            a ^= a << 13; a ^= a >> 7; a ^= a << 17;
            b = b * 6364136223846793005UL + 1442695040888963407UL;
            c += a ^ (b >> 3);
            d = (d ^ c) * 0x9E3779B97F4A7C15UL;
        }
        seed = a ^ b ^ c ^ d;
        return n * 4 / 1e6;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static double FpChunk()
    {
        var m = new Vector4(0.99991f);
        var k = new Vector4(0.00013f);
        var v0 = new Vector4(0.5f);
        Vector4 v1 = v0 + k, v2 = v1 + k, v3 = v2 + k, v4 = v3 + k, v5 = v4 + k, v6 = v5 + k, v7 = v6 + k;
        const int n = 60_000;
        for (int i = 0; i < n; i++)
        {
            v0 = v0 * m + k; v1 = v1 * m + k; v2 = v2 * m + k; v3 = v3 * m + k;
            v4 = v4 * m + k; v5 = v5 * m + k; v6 = v6 * m + k; v7 = v7 * m + k;
        }
        _fsink += Vector4.Dot(v0 + v1 + v2 + v3 + v4 + v5 + v6 + v7, Vector4.One);
        return n * 8.0 * 4 * 2 / 1e9;
    }
    static float _fsink;

    static byte[] CompressibleData(int len, int seed)
    {
        string[] words = { "laptop", "servis", "baterija", "tastatura", "procesor", "memorija", "disk", "ekran", "test", "ispravno", "garancija", "punjač", "ventilator", "Sarajevo", "2024", "model", "serijski", "broj" };
        var rnd = new Random(seed);
        var sb = new StringBuilder(len + 64);
        while (sb.Length < len)
        {
            sb.Append(words[rnd.Next(words.Length)]);
            sb.Append(rnd.Next(10) == 0 ? ", " + rnd.Next(100000) + "\n" : " ");
        }
        return Encoding.ASCII.GetBytes(sb.ToString(0, len));
    }

    /// <summary>Pokreće test na zadanom broju niti; vraća ostvarenu brzinu (jedinica testa po sekundi).</summary>
    public static double Run(BenchDef d, int threads, int ms, List<double> ghzLog = null, Func<bool> cancel = null)
    {
        var fns = new Func<double>[threads];
        var amount = new double[threads];
        var secs = new double[threads];
        var ready = new CountdownEvent(threads);
        var go = new ManualResetEventSlim(false);
        var ths = new Thread[threads];
        for (int t = 0; t < threads; t++)
        {
            int ti = t;
            ths[t] = new Thread(() =>
            {
                try
                {
                    fns[ti] = d.Factory();
                    fns[ti](); // zagrijavanje (JIT, keš)
                }
                catch { fns[ti] = null; }
                ready.Signal();
                go.Wait();
                if (fns[ti] == null) return;
                var sw = Stopwatch.StartNew();
                long lastG = 0;
                double a = 0;
                while (sw.ElapsedMilliseconds < ms)
                {
                    a += fns[ti]();
                    if (ti == 0 && ghzLog != null && sw.ElapsedMilliseconds - lastG > 250)
                    {
                        lastG = sw.ElapsedMilliseconds;
                        double g = MeasureGHz();
                        if (g > 0) lock (ghzLog) ghzLog.Add(g);
                    }
                    if (cancel != null && cancel()) break;
                }
                amount[ti] = a; secs[ti] = sw.Elapsed.TotalSeconds;
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            ths[t].Start();
        }
        ready.Wait();
        go.Set();
        foreach (var th in ths) th.Join();
        if (secs.Any(x => x <= 0)) return -1;
        double maxS = secs.Max();
        return maxS > 0 ? amount.Sum() / maxS : -1;
    }

    public static double Score(IEnumerable<(double rate, double refv)> items)
    {
        var l = items.Where(x => x.rate > 0 && x.refv > 0).ToList();
        if (l.Count == 0) return -1;
        return 1000 * Math.Exp(l.Average(x => Math.Log(x.rate / x.refv)));
    }
}

/// <summary>Dugotrajno opterećenje svih jezgri sa provjerom svakog rezultata i mjerenjem stvarnog takta.</summary>
sealed class CpuLoad
{
    readonly int _n;
    readonly long[] _cnt;
    readonly double[] _ghz;
    volatile bool _run;
    long _errors;
    public long Errors => Interlocked.Read(ref _errors);

    public CpuLoad(int threads)
    {
        _n = Math.Max(1, threads);
        _cnt = new long[_n * 16];
        _ghz = new double[_n * 8];
        if (!CpuBench.InitVerify()) throw new InvalidOperationException("Rezultati kontrolnog proračuna se razlikuju.");
    }

    public void Start(ThreadPriority pr = ThreadPriority.BelowNormal)
    {
        _run = true;
        for (int t = 0; t < _n; t++)
        {
            int ti = t;
            new Thread(() => Worker(ti)) { IsBackground = true, Priority = pr, Name = "stres" + ti }.Start();
        }
    }

    void Worker(int t)
    {
        int idx = t & 7;
        var last = Stopwatch.StartNew();
        while (_run)
        {
            ulong r = CpuBench.StressUnit(CpuBench.SeedOf(idx));
            if (!CpuBench.Check(idx, r)) Interlocked.Increment(ref _errors);
            idx = (idx + 1) & 7;
            _cnt[t * 16]++;
            if (last.ElapsedMilliseconds >= 1500) { _ghz[t * 8] = CpuBench.MeasureGHz(); last.Restart(); }
        }
    }

    public long Total()
    {
        long s = 0;
        for (int i = 0; i < _n; i++) s += Volatile.Read(ref _cnt[i * 16]);
        return s;
    }

    public double AvgGHz()
    {
        double s = 0; int c = 0;
        for (int i = 0; i < _n; i++) { double g = Volatile.Read(ref _ghz[i * 8]); if (g > 0) { s += g; c++; } }
        return c > 0 ? s / c : -1;
    }

    public void Stop() => _run = false;
}

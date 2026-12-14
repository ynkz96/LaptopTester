namespace LaptopTester;

class SpeakerTestForm : TestFormBase
{
    readonly Label _now = Ui.Lbl("", Theme.Big, Theme.Accent);
    readonly TrackBar _vol = new() { Minimum = 0, Maximum = 100, TickFrequency = 10, LargeChange = 10 };
    readonly Label _volLbl = Ui.Lbl("Glasnoća: ?");
    readonly ComboBox _freq = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Base, Width = 120 };
    readonly HashSet<string> _played = new();
    readonly WinTimer _clear = new();

    public SpeakerTestForm() : base("speakers", "Test zvučnika",
        "Pustite ton na lijevom pa na desnom kanalu i provjerite da zvuk dolazi s prave strane. Sweep (20 Hz → 20 kHz) otkriva pucketanje, zujanje i oštećene membrane. " +
        "Za audio priključak (3.5 mm) uključite slušalice i ponovite.", 900, 600)
    {
        var dev = new Card("Izlazni uređaj");
        string outName = CoreAudio.DefaultName(CoreAudio.Render);
        var devLbl = Ui.Lbl(outName.Length > 0 ? outName : "Nema aktivnog izlaznog uređaja!", Theme.Bold, outName.Length > 0 ? Theme.Text : Theme.Fail);
        devLbl.Location = new Point(Theme.S(14), Theme.S(40));
        int v = CoreAudio.GetVolume();
        bool muted = CoreAudio.GetMute() == true;
        _vol.Value = v >= 0 ? v : 50;
        _vol.Enabled = v >= 0;
        _vol.Width = Theme.S(300);
        _vol.Location = new Point(Theme.S(10), Theme.S(92));
        _volLbl.Location = new Point(Theme.S(14), Theme.S(70));
        _volLbl.Text = v >= 0 ? $"Glasnoća: {v} %" + (muted ? "  (ZVUK JE ISKLJUČEN)" : "") : "Glasnoća: nepoznata";
        if (muted) _volLbl.ForeColor = Theme.Fail;
        _vol.Scroll += (s, e) => { CoreAudio.SetVolume(_vol.Value); CoreAudio.SetMute(false); _volLbl.Text = $"Glasnoća: {_vol.Value} %"; _volLbl.ForeColor = Theme.Text; };
        var unmute = new UiButton("Uključi zvuk + 70 %", BtnKind.Secondary, () => { CoreAudio.SetMute(false); CoreAudio.SetVolume(70); _vol.Value = 70; _volLbl.Text = "Glasnoća: 70 %"; _volLbl.ForeColor = Theme.Text; });
        unmute.Location = new Point(Theme.S(320), Theme.S(88));
        var sndSettings = new UiButton("Postavke zvuka", BtnKind.Ghost, () => App.Launch("mmsys.cpl"));
        sndSettings.Location = new Point(Theme.S(490), Theme.S(88));
        dev.Controls.Add(devLbl); dev.Controls.Add(_volLbl); dev.Controls.Add(_vol); dev.Controls.Add(unmute); dev.Controls.Add(sndSettings);

        var play = new Card("Reprodukcija");
        var flow = Ui.Flow(true);
        flow.Padding = new Padding(0, Theme.S(4), 0, 0);
        var sz = new Size(Theme.S(170), Theme.S(54));
        flow.Controls.Add(new UiButton("◀  Lijevi kanal", BtnKind.Primary, () => PlayTone("L")) { MinimumSize = sz, Font = Theme.H3 });
        flow.Controls.Add(new UiButton("Desni kanal  ▶", BtnKind.Primary, () => PlayTone("R")) { MinimumSize = sz, Font = Theme.H3 });
        flow.Controls.Add(new UiButton("◀ ▶  Oba kanala", BtnKind.Primary, () => PlayTone("LR")) { MinimumSize = sz, Font = Theme.H3 });
        flow.Controls.Add(new UiButton("L ↔ D naizmjenično", BtnKind.Secondary, () => PlayTone("ALT")) { MinimumSize = sz });
        flow.Controls.Add(new UiButton("Sweep 20 Hz → 20 kHz (10 s)", BtnKind.Secondary, () => PlayTone("SWEEP")) { MinimumSize = new Size(Theme.S(240), sz.Height) });
        flow.Controls.Add(new UiButton("Bas test 40–200 Hz", BtnKind.Secondary, () => PlayTone("BASS")) { MinimumSize = sz });
        flow.Controls.Add(new UiButton("■  Stop", BtnKind.Danger, () => { Tone.Stop(); _now.Text = ""; }) { MinimumSize = new Size(Theme.S(110), sz.Height) });
        var fr = Ui.Flow(); fr.AutoSize = true;
        var fl = Ui.Lbl("Frekvencija tona:", Theme.Base, Theme.Muted); fl.Margin = new Padding(0, Theme.S(6), Theme.S(6), 0);
        fr.Controls.Add(fl); fr.Controls.Add(_freq);
        _freq.Items.AddRange(new object[] { "440 Hz", "1000 Hz", "250 Hz", "3000 Hz" });
        _freq.SelectedIndex = 0;
        fr.Margin = new Padding(Theme.S(3), Theme.S(12), 0, 0);
        flow.Controls.Add(fr);
        flow.SetFlowBreak(fr, true);
        _now.Margin = new Padding(Theme.S(3), Theme.S(10), 0, 0);
        _now.AutoSize = true;
        flow.Controls.Add(_now);
        Ui.AddFill(play, flow);

        Ui.AddFill(Body, play);
        Ui.AddTop(Body, dev, Theme.S(140));
        Ui.AddTop(Body, Ui.Gap(10));
        _clear.Tick += (s, e) => { _now.Text = ""; _clear.Stop(); };
        FormClosed += (s, e) => { Tone.Stop(); _clear.Stop(); };
    }

    void PlayTone(string mode)
    {
        double f = double.Parse(((string)_freq.SelectedItem).Split(' ')[0]);
        MemoryStream wav; string msg; double dur;
        switch (mode)
        {
            case "L": wav = Tone.MakeWav(f, 2, true, false); msg = "♪ Svira LIJEVI kanal"; dur = 2; break;
            case "R": wav = Tone.MakeWav(f, 2, false, true); msg = "♪ Svira DESNI kanal"; dur = 2; break;
            case "LR": wav = Tone.MakeWav(f, 2, true, true); msg = "♪ Sviraju OBA kanala"; dur = 2; break;
            case "ALT": wav = Tone.MakeWav(f, 4, true, true, alternate: true); msg = "♪ Lijevo / desno naizmjenično (po 0,5 s)"; dur = 4; break;
            case "BASS": wav = Tone.MakeWav(40, 6, true, true, sweepTo: 200, amp: 0.7); msg = "♪ Bas sweep 40 → 200 Hz – slušajte zujanje/pucketanje"; dur = 6; break;
            default: wav = Tone.MakeWav(20, 10, true, true, sweepTo: 20000, amp: 0.45); msg = "♪ Sweep 20 Hz → 20 kHz – slušajte pucketanje i zujanje"; dur = 10; break;
        }
        _played.Add(mode);
        _now.Text = msg;
        Tone.Play(wav);
        _clear.Stop(); _clear.Interval = (int)(dur * 1000) + 200; _clear.Start();
    }

    protected override string Details() =>
        "Reprodukovano: " + (_played.Count == 0 ? "ništa" : string.Join(", ", _played.Select(p => p switch
        { "L" => "lijevi", "R" => "desni", "LR" => "oba", "ALT" => "naizmjenično", "BASS" => "bas", _ => "sweep" })));
}

class MicTestForm : TestFormBase
{
    readonly MicRecorder _mic = new();
    readonly Meter _meter = new() { Gradient = true };
    readonly Label _db = Ui.Lbl("", Theme.H2);
    readonly Label _status = Ui.Lbl("", Theme.Base, Theme.Muted);
    readonly WinTimer _poll = new() { Interval = 30 };
    readonly UiButton _rec, _play;
    DateTime _recStart;
    const int RecSeconds = 5;
    double _bestPeak;
    bool _recorded;

    public MicTestForm() : base("mic", "Test mikrofona",
        "Govorite ili pucnite prstima blizu laptopa – traka treba reagovati. Zatim snimite 5 sekundi i poslušajte snimak (provjerava i šum/krčanje). " +
        "Ako je traka stalno na nuli, provjerite privatnost mikrofona i da li postoji hardverski prekidač.", 860, 560)
    {
        var dev = new Card("Ulazni uređaj");
        string inName = CoreAudio.DefaultName(CoreAudio.Capture);
        var lbl = Ui.Lbl(inName.Length > 0 ? inName : "Nema aktivnog mikrofona!", Theme.Bold, inName.Length > 0 ? Theme.Text : Theme.Fail);
        lbl.Location = new Point(Theme.S(14), Theme.S(42));
        var priv = new UiButton("Privatnost mikrofona", BtnKind.Ghost, () => App.Launch("ms-settings:privacy-microphone"));
        priv.Location = new Point(Theme.S(14), Theme.S(70));
        var snd = new UiButton("Postavke snimanja", BtnKind.Ghost, () => App.Launch("control.exe", "mmsys.cpl,,1"));
        snd.Location = new Point(Theme.S(200), Theme.S(70));
        dev.Controls.Add(lbl); dev.Controls.Add(priv); dev.Controls.Add(snd);

        var lv = new Card("Nivo signala");
        _meter.Height = Theme.S(34);
        _meter.Dock = DockStyle.Top;
        var info = new Panel { Height = Theme.S(70) };
        _db.Location = new Point(0, Theme.S(10));
        _status.Location = new Point(0, Theme.S(44));
        info.Controls.Add(_db); info.Controls.Add(_status);
        var btns = Ui.Flow();
        btns.Height = Theme.S(60);
        _rec = new UiButton($"●  Snimi {RecSeconds} s", BtnKind.Danger, StartRec) { MinimumSize = new Size(Theme.S(160), Theme.S(46)), Font = Theme.H3 };
        _play = new UiButton("▶  Reprodukuj snimak", BtnKind.Primary, PlayRec) { MinimumSize = new Size(Theme.S(200), Theme.S(46)), Font = Theme.H3, Enabled = false };
        btns.Controls.Add(_rec); btns.Controls.Add(_play);
        Ui.AddTop(lv, _meter, Theme.S(34));
        Ui.AddTop(lv, info);
        Ui.AddTop(lv, btns);

        Ui.AddFill(Body, lv);
        Ui.AddTop(Body, dev, Theme.S(120));
        Ui.AddTop(Body, Ui.Gap(10));

        _poll.Tick += (s, e) => Tick();
        FormClosed += (s, e) => { _poll.Stop(); _mic.Stop(); Tone.Stop(); };
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        string err = _mic.Start();
        if (err != null) { _status.Text = "Greška: " + err; _status.ForeColor = Theme.Fail; _rec.Enabled = false; }
        else { _status.Text = "Slušam… govorite u mikrofon."; _poll.Start(); }
    }

    void Tick()
    {
        _mic.Poll();
        _meter.Value = Math.Max(_meter.Value * 0.85, _mic.Level);
        _meter.Peak = _mic.PeakHold;
        _bestPeak = Math.Max(_bestPeak, _mic.PeakHold);
        double db = MicRecorder.ToDb(_mic.Level);
        _db.Text = db <= -99 ? "Tišina (-∞ dB)" : $"{db:0} dBFS   (vrh {MicRecorder.ToDb(_mic.PeakHold):0} dB)";
        if (_mic.Recording)
        {
            double el = (DateTime.Now - _recStart).TotalSeconds;
            _status.Text = $"Snimam… {Math.Max(0, RecSeconds - el):0.0} s";
            if (el >= RecSeconds)
            {
                _mic.Recording = false;
                _recorded = _mic.Recorded.Length > 0;
                _status.Text = $"Snimljeno {(_mic.Recorded.Length / (double)(MicRecorder.Rate * 2)):0.0} s. Kliknite Reprodukuj.";
                _rec.Enabled = true; _play.Enabled = _recorded;
            }
        }
    }

    void StartRec()
    {
        Tone.Stop();
        _mic.Recorded = new MemoryStream();
        _mic.Recording = true;
        _recStart = DateTime.Now;
        _rec.Enabled = false; _play.Enabled = false;
    }

    void PlayRec()
    {
        var pcm = _mic.Recorded.ToArray();
        if (pcm.Length == 0) return;
        // Normalizacija da se tihi snimak bolje čuje (max x8)
        int peak = 1;
        for (int i = 0; i + 1 < pcm.Length; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(pcm, i)));
        double gain = Math.Min(8.0, 26000.0 / peak);
        if (gain > 1.2)
            for (int i = 0; i + 1 < pcm.Length; i += 2)
            {
                int s = (int)(BitConverter.ToInt16(pcm, i) * gain);
                s = Math.Max(short.MinValue, Math.Min(short.MaxValue, s));
                pcm[i] = (byte)(s & 0xFF); pcm[i + 1] = (byte)((s >> 8) & 0xFF);
            }
        Tone.Play(Tone.PcmToWav(pcm, MicRecorder.Rate, 1, 16));
        _status.Text = "Reprodukcija snimka…" + (gain > 1.2 ? $" (pojačano x{gain:0.0})" : "");
    }

    protected override string Details() =>
        $"Maks. nivo {MicRecorder.ToDb(_bestPeak):0} dBFS" + (_recorded ? "; snimanje i reprodukcija OK" : "; snimanje nije rađeno");
}

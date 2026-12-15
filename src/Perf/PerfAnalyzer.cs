using System.Globalization;

namespace LaptopTester;

/// <summary>Pretvara mjerenja u nalaze s jednostavnim objašnjenjem ("šta to znači" i "šta uraditi").</summary>
static class PerfAnalyzer
{
    const string APwr = "Napajanje", ASys = "Sistem", ACpu = "Procesor", ACool = "Hlađenje", ARam = "RAM", AGpu = "Grafika", ACmp = "Poređenje";

    static string F0(double v) => v.ToString("0", CultureInfo.CurrentCulture);
    static string F1(double v) => v.ToString("0.0", CultureInfo.CurrentCulture);
    static string F2(double v) => v.ToString("0.00", CultureInfo.CurrentCulture);

    public static void Analyze(PerfResult r)
    {
        var L = r.Findings;
        L.Clear();
        void Add(FSev s, string area, string title, string what = "", string fix = "") => L.Add(new Finding(s, area, title, what, fix));
        if (r.Stopped) Add(FSev.Warn, ASys, "Test je prekinut", "Rezultati su djelimični.");
        string cpuL = r.CpuName.ToLowerInvariant();
        bool turboCpu = System.Text.RegularExpressions.Regex.IsMatch(cpuL, @"\b(i5|i7|i9|core\(?tm\)? ultra|ultra \d|ryzen)\b|i[3579]-\d{4,5}[a-z]*") && !cpuL.Contains("celeron") && !cpuL.Contains("pentium");

        // ------------------------------------------------------------ NAPAJANJE
        if (!r.AcOnline && r.HasBattery)
            Add(FSev.Warn, APwr, "Laptop je radio na bateriji",
                "Većina laptopa na bateriji namjerno smanjuje snagu procesora i grafike, pa su rezultati niži nego što laptop stvarno može.",
                "Priključite punjač i ponovite test.");
        if (r.BatterySaver)
            Add(FSev.Warn, APwr, "Uključena je ušteda baterije",
                "Windows u tom režimu ograničava procesor da bi baterija duže trajala.",
                "Isključite uštedu baterije (ikona baterije na traci) i ponovite test.");
        if (r.PowerMode == "Najbolja energetska efikasnost")
            Add(FSev.Warn, APwr, "Režim napajanja: najbolja energetska efikasnost",
                "Windows je podešen da štedi energiju umjesto da daje punu snagu.",
                "Postavke → Sistem → Napajanje → Režim napajanja: \"Uravnoteženo\" ili \"Najbolje performanse\".");
        if (r.MaxProcAc > 0 && r.MaxProcAc < 100)
            Add(FSev.Warn, APwr, $"Procesor je u planu napajanja ograničen na {r.MaxProcAc} %",
                "U opcijama napajanja je \"Maksimalno stanje procesora\" postavljeno ispod 100 %, pa procesor nikad ne radi punom brzinom (Turbo se gasi).",
                "Alati → Opcije napajanja → Promjena postavki plana → Napredno → Upravljanje napajanjem procesora → Maksimalno stanje: 100 %. Ili: powercfg -restoredefaultschemes.");
        if (r.StressRan && r.AcLost)
            Add(FSev.Bad, APwr, "Punjač se isključivao tokom testa",
                "Dok je laptop bio pod opterećenjem, napajanje sa punjača je prekidalo. To se dešava kod oštećenog konektora punjača na laptopu (DC jack / USB-C), lošeg kabla ili punjača koji se pregrijava.",
                "Provjerite punjač drugim, ispravnim punjačem. Ako se ponavlja sa ispravnim punjačem – kvar konektora ili matične ploče.");
        if (r.StressRan && r.DrainOnAc)
            Add(FSev.Warn, APwr, "Punjač ne daje dovoljno snage",
                $"Iako je punjač priključen, baterija se pod opterećenjem praznila (do {F1(-r.WorstDrainMW / 1000.0)} W). Punjač je preslab za ovaj laptop, nije originalan ili ga laptop ne prepoznaje.",
                "Koristite originalni punjač odgovarajuće snage (W) za ovaj model.");

        // ------------------------------------------------------------ SISTEM
        if (r.LogicalWmi > 0 && r.LogicalOs > 0 && r.LogicalOs < r.LogicalWmi)
            Add(FSev.Warn, ASys, $"Windows koristi samo {r.LogicalOs} od {r.LogicalWmi} niti procesora",
                "Dio procesora je isključen u postavkama pokretanja Windowsa, pa je laptop sporiji nego što bi trebao biti.",
                "Win+R → msconfig → Pokretanje → Napredne opcije → isključite \"Broj procesora\" i restartujte.");
        if (r.IdleLoad >= 15)
        {
            var top = r.TopProcs.Take(3).Select(p => $"{p.name} ({F0(p.pct)} %{(SysProbe.ExplainProcess(p.name) is var e && e.Length > 0 ? " – " + e : "")})");
            Add(FSev.Warn, ASys, $"Procesor je bio zauzet i u mirovanju ({F0(r.IdleLoad)} %)",
                "Nešto u pozadini troši procesor, pa su rezultati testa mogli biti niži. Najviše troše: " + string.Join(", ", top) + ".",
                "Sačekajte da Windows završi ažuriranja/skeniranje (ili restartujte) i ponovite test.");
        }
        if (r.IdleTemp >= 65 && r.IdleLoad >= 0 && r.IdleLoad < 15)
            Add(FSev.Warn, ACool, $"Procesor je vruć i u mirovanju ({F0(r.IdleTemp)} °C)",
                "Bez opterećenja procesor bi trebao biti na 35–55 °C. Previsoka temperatura u mirovanju znači da hlađenje ne radi dobro.",
                "Očistite ventilator i rebra hladnjaka od prašine, provjerite da li se ventilator vrti i zamijenite termalnu pastu.");

        // ------------------------------------------------------------ PROCESOR
        if (r.SingleScore > 0)
        {
            bool okAll = true;
            if (r.SingleGHz > 0 && r.BaseGHz > 0 && r.SingleGHz < r.BaseGHz * 0.85)
            {
                okAll = false;
                Add(FSev.Bad, ACpu, $"Procesor ne dostiže ni osnovnu brzinu ({F2(r.SingleGHz)} GHz od {F2(r.BaseGHz)} GHz)",
                    "Procesor je \"zakočen\" – radi sporije nego što je fabrički predviđeno. Najčešći uzroci: neoriginalan ili preslab punjač (Dell i HP tada ograniče procesor na ~0,8 GHz), istrošena ili neispravna baterija, ušteda energije, ili kvar senzora na matičnoj (BD PROCHOT).",
                    "1) Probajte originalni punjač odgovarajuće snage. 2) Testirajte bez baterije (ako se može izvaditi) ili sa drugom baterijom. 3) Resetujte BIOS na zadane postavke. Ako ništa ne pomogne – servis matične ploče.");
            }
            else if (turboCpu && r.SingleGHz > 0 && r.BaseGHz > 0 && r.SingleGHz <= r.BaseGHz * 1.04 && r.AcOnline)
            {
                okAll = false;
                Add(FSev.Warn, ACpu, $"Turbo Boost ne radi (najviše {F2(r.SingleGHz)} GHz)",
                    "Ovaj procesor bi pod opterećenjem trebao ići znatno iznad osnovne brzine (" + F2(r.BaseGHz) + " GHz). Bez turba je primjetno sporiji u svakodnevnom radu.",
                    "Provjerite: Maksimalno stanje procesora 100 % u opcijama napajanja, režim napajanja, Turbo Boost u BIOS-u, originalni punjač.");
            }
            if (r.MultiGHz > 0 && r.SingleGHz > 0 && r.MultiGHz < r.SingleGHz * 0.5)
            {
                okAll = false;
                Add(FSev.Warn, ACpu, $"Kad rade sve jezgre, brzina pada na {F2(r.MultiGHz)} GHz",
                    $"Sa jednom jezgrom procesor ide {F2(r.SingleGHz)} GHz, a sa svim jezgrama samo {F2(r.MultiGHz)} GHz. Laptop ograničava snagu procesora više nego što je uobičajeno – najčešće zbog slabog/neoriginalnog punjača ili pregrijavanja.",
                    "Provjerite punjač i hlađenje; uporedite s drugim komadom istog modela.");
            }
            double scaling = r.MultiScore / Math.Max(1, r.SingleScore);
            int cores = Math.Max(1, r.Cores);
            if (cores >= 2 && scaling < cores * 0.45)
            {
                okAll = false;
                Add(FSev.Warn, ACpu, $"Jezgre ne rade punom snagom zajedno (sve jezgre = {F1(scaling)}× jedna jezgra)",
                    $"Procesor ima {cores} jezgri, ali kada rade sve zajedno daju samo {F1(scaling)}× više od jedne. Očekivano je bar {F1(cores * 0.6)}×. Uzrok može biti program u pozadini, ograničenje napajanja ili pregrijavanje.",
                    "Zatvorite programe, priključite originalni punjač i ponovite test.");
            }
            if (okAll)
                Add(FSev.Ok, ACpu, $"Procesor radi punom brzinom – {F0(r.SingleScore)} bodova (1 jezgra), {F0(r.MultiScore)} bodova (sve jezgre)",
                    r.SingleGHz > 0 ? $"Izmjereni takt: do {F2(r.SingleGHz)} GHz na jednoj jezgri" + (r.MultiGHz > 0 ? $", ≈{F2(r.MultiGHz)} GHz sa svim jezgrama." : ".") : "");
            if (!r.Simd)
                Add(FSev.Info, ACpu, "SIMD ubrzanje nije aktivno", "Vektorske instrukcije (SSE/AVX) nisu korištene – rezultat testa \"Decimalni brojevi\" je niži od stvarne mogućnosti procesora.");
        }

        // ------------------------------------------------------------ DUGOTRAJNO OPTEREĆENJE / HLAĐENJE
        if (r.StressRan)
        {
            int min = Math.Max(1, (int)Math.Round(r.StressSec / 60.0));
            if (r.CpuErrors > 0)
                Add(FSev.Bad, ACpu, $"Procesor je napravio {r.CpuErrors} grešaka u računanju!",
                    $"Isti proračun je davao različite rezultate pod opterećenjem ({r.CpuErrors} od {r.CpuUnitsChecked:N0} provjera). Ispravan procesor NIKAD ne griješi. To uzrokuje plave ekrane, rušenje programa i oštećene fajlove.",
                    "Najčešće: pregrijavanje, nestabilan napon (matična/VRM), neispravan RAM ili procesor. Očistite hlađenje, testirajte RAM; ako se ponavlja – kvar hardvera.");
            else if (r.CpuUnitsChecked > 0)
                Add(FSev.Ok, ACpu, "Bez grešaka u računanju", $"Provjereno {r.CpuUnitsChecked:N0} proračuna pod punim opterećenjem – svi tačni.");

            bool hot = r.MaxTemp >= 90;
            if (r.Sustained > 0)
            {
                double drop = (1 - r.Sustained) * 100;
                if (r.Sustained < 0.7)
                {
                    string why = hot
                        ? $"Temperatura je dostigla {F0(r.MaxTemp)} °C, pa procesor usporava da se ne bi pregrijao (thermal throttling). Hlađenje ne može odvesti toplotu."
                        : r.MaxTemp > 0
                            ? $"Temperatura nije kritična ({F0(r.MaxTemp)} °C), pa usporavanje dolazi od ograničenja napajanja – laptop ne dobija ili ne smije trošiti dovoljno struje."
                            : "Najčešće zbog pregrijavanja ili ograničenja napajanja.";
                    string fix = hot
                        ? "Očistite ventilator i hladnjak od prašine, zamijenite termalnu pastu (i termalne jastučiće), provjerite da li ventilator radi punom brzinom. Laptop testirajte na tvrdoj podlozi."
                        : "Probajte originalni punjač odgovarajuće snage, provjerite bateriju i režim napajanja; uporedite s drugim komadom istog modela.";
                    Add(r.Sustained < 0.5 ? FSev.Bad : FSev.Warn, ACool, $"Nakon zagrijavanja procesor radi {F0(drop)} % sporije",
                        $"Na početku testa procesor je davao punu snagu, ali nakon {min} min opterećenja pao je na {F0(r.Sustained * 100)} % početne brzine" +
                        (r.GHzStart > 0 && r.GHzEnd > 0 ? $" (takt {F2(r.GHzStart)} → {F2(r.GHzEnd)} GHz)" : "") + ". " + why, fix);
                }
                else if (r.Sustained < 0.85)
                    Add(FSev.Info, ACool, $"Umjereno usporavanje pod dugim opterećenjem ({F0(drop)} %)",
                        "Kod tankih laptopa je uobičajeno da nakon par minuta punog opterećenja brzina padne 10–30 %. Ovo je u granicama normale" + (hot ? ", ali temperatura je visoka – čišćenje hlađenja bi pomoglo." : "."));
                else
                    Add(FSev.Ok, ACool, $"Hlađenje drži performanse ({F0(r.Sustained * 100)} % nakon {min} min)",
                        "Procesor ne usporava značajno ni nakon dužeg punog opterećenja – hlađenje i napajanje rade ispravno.");
            }
            if (r.MaxTemp >= 97)
                Add(FSev.Bad, ACool, $"Procesor dostiže kritičnu temperaturu ({F0(r.MaxTemp)} °C)",
                    "Na 95–100 °C procesor se štiti usporavanjem, a laptop se može i ugasiti. Dugoročno to skraćuje vijek matične ploče.",
                    "Obavezno: čišćenje ventilatora i hladnjaka, nova termalna pasta. Provjerite da ventilator nije oštećen.");
            else if (r.MaxTemp >= 90 && r.Sustained >= 0.85)
                Add(FSev.Info, ACool, $"Visoka, ali podnošljiva temperatura ({F0(r.MaxTemp)} °C)",
                    "Pod punim opterećenjem tanki laptopi često idu do 90–95 °C. Performanse se drže, ali čišćenje i nova pasta bi spustili temperaturu.");
            else if (r.MaxTemp > 0 && !r.TempStuck)
                Add(FSev.Ok, ACool, $"Temperatura u redu (maks. {F0(r.MaxTemp)} °C)");
            if (r.TempStuck)
                Add(FSev.Info, ACool, "Senzor temperature ne prati procesor",
                    $"Senzor koji Windows nudi (ACPI) pokazuje skoro istu vrijednost u mirovanju i pod opterećenjem ({F0(r.MaxTemp)} °C) – to nije pravi senzor procesora. Ocjena hlađenja se zato zasniva na brzini (da li procesor usporava), što je pouzdano.",
                    "Za tačnu temperaturu jezgri koristite HWiNFO (stranica Programi).");
            if (!r.HasTempSensor)
                Add(FSev.Info, ACool, "Temperatura nije dostupna", "Windows na ovom laptopu ne daje očitanje temperature. Ocjena hlađenja se zasniva na tome da li procesor usporava pod opterećenjem.", "Pokretanje kao administrator ponekad otključa senzor; za tačne vrijednosti koristite HWiNFO.");
        }

        // ------------------------------------------------------------ RAM
        if (r.RamRan)
        {
            if (r.RamErrors > 0)
                Add(FSev.Bad, ARam, $"RAM memorija je NEISPRAVNA – {r.RamErrors:N0} grešaka",
                    "Memorija vraća drugačije podatke od upisanih. To izaziva plave ekrane, rušenje programa i oštećene fajlove. Prva greška: " + r.RamFirstErr,
                    r.RamModules >= 2 ? "Testirajte module jedan po jedan (izvadite jedan, ponovite test) da nađete neispravan; zamijenite ga. Očistite kontakte gumicom." : "Zamijenite RAM modul. Ako je memorija zalemljena na matičnu – servis matične ploče.");
            else if (r.RamTestedBytes > 0 && r.RamPassesDone > 0)
                Add(FSev.Ok, ARam, $"RAM bez grešaka ({Ui.FmtBytes(r.RamTestedBytes)} × {r.RamPassesDone} prolaza)",
                    "Provjeren je najveći dio slobodne memorije različitim uzorcima – sve se vratilo tačno.",
                    "Napomena: dio memorije koji koristi Windows nije mogao biti testiran; za 100 % provjeru koristite Windows test memorije (restart).");

            if (r.RamInstalled > 0 && r.RamVisible > 0)
            {
                double missing = (r.RamInstalled - r.RamVisible) / 1073741824.0;
                if (missing > 2.2 && missing > r.RamInstalled / 1073741824.0 * 0.12)
                    Add(FSev.Warn, ARam, $"Windows ne vidi svu memoriju ({Ui.FmtBytes(r.RamVisible)} od {Ui.FmtBytes(r.RamInstalled)})",
                        $"Ugrađeno je {Ui.FmtBytes(r.RamInstalled)}, a Windows koristi {Ui.FmtBytes(r.RamVisible)}. Dio rezerviše integrisana grafika (obično do 1–2 GB), ali ovoliko nedostaje previše.",
                        "Provjerite: msconfig → Pokretanje → Napredne opcije → \"Maksimalna memorija\" isključeno; postavku grafičke memorije u BIOS-u; da li su moduli dobro ugrađeni.");
            }
            bool single = !r.RamLp && r.RamModules == 1;
            if (single && r.RamSlots >= 2)
                Add(FSev.Warn, ARam, "RAM radi u jednom kanalu (single-channel)",
                    "Ugrađen je samo jedan modul, a postoji slobodan slot. Memorija je tada upola sporija, što najviše usporava integrisanu grafiku (igre, video – do 30–40 % sporije) i dijelom procesor.",
                    "Dodajte drugi modul iste veličine i brzine (npr. još 8 GB) – laptop prelazi u dual-channel i postaje primjetno brži.");
            else if (single && r.RamSlots == 1)
                Add(FSev.Info, ARam, "RAM radi u jednom kanalu (jedan slot)", "Laptop ima samo jedan slot za RAM (ili jedan slot + zalemljenu memoriju), pa je ovo očekivano.");
            if (r.RamMixed && r.RamModules >= 2)
                Add(FSev.Info, ARam, "Moduli RAM-a nisu isti", "Ugrađeni su moduli različite veličine ili proizvođača (" + r.RamModulesText + "). Radi, ali dio memorije može raditi sporije (flex mode), a rijetko izaziva nestabilnost.");
            if (r.RamRatedMTs > 0 && r.RamMTs > 0 && r.RamMTs < r.RamRatedMTs * 0.93)
                Add(FSev.Info, ARam, $"RAM radi na {r.RamMTs} MT/s (moduli podržavaju {r.RamRatedMTs})",
                    "Brzinu RAM-a ograničava procesor/matična ploča – to je normalno ako je ugrađen brži modul nego što platforma podržava. Nema kvara.");
            if (r.RamRead > 0 && r.RamTheory > 0)
            {
                double eff = r.RamRead / r.RamTheory;
                if (eff < 0.35)
                    Add(FSev.Warn, ARam, $"Memorija je sporija od očekivanog ({F1(r.RamRead)} GB/s, očekivano do ~{F1(r.RamTheory * 0.8)})",
                        "Izmjerena brzina čitanja je ispod trećine teoretske. Moguće: rad u single-channel modu iako su 2 modula (loš kontakt, nekompatibilni moduli), ili jako opterećen sistem.",
                        "Izvadite i vratite module, očistite kontakte, probajte iste module. Ponovite test bez programa u pozadini.");
                else if (r.RamErrors == 0)
                    Add(FSev.Ok, ARam, $"Brzina memorije: {F1(r.RamRead)} GB/s čitanje, latencija {(r.RamLatency > 0 ? F0(r.RamLatency) + " ns" : "n/d")}",
                        $"{r.RamType} {r.RamMTs} MT/s, {(r.RamLp ? "zalemljena (LPDDR)" : r.RamChannels + "-kanalni rad")}" + (r.RamTheory > 0 ? $", teoretski maksimum {F1(r.RamTheory)} GB/s ({F0(eff * 100)} % iskorišteno)." : "."));
            }
            else if (r.RamRead > 0)
                Add(FSev.Ok, ARam, $"Brzina memorije: {F1(r.RamRead)} GB/s čitanje" + (r.RamLatency > 0 ? $", latencija {F0(r.RamLatency)} ns" : ""));
        }

        // ------------------------------------------------------------ GRAFIKA
        foreach (var g in r.Gpu) AnalyzeGpu(r, g, Add);
        if (r.Gpu.Count > 0 && r.DiscreteGpu.Length > 0)
        {
            var hi = r.Gpu.FirstOrDefault(x => x.Mode == "diskretna") ?? r.Gpu.Last();
            if (hi.Ran && hi.Renderer.Length > 0 && !RendererMatches(hi.Renderer, r.DiscreteGpu))
                Add(FSev.Warn, AGpu, $"Diskretna grafika ({Ui.CleanName(r.DiscreteGpu)}) nije preuzela 3D posao",
                    "Laptop ima dvije grafike, ali je i test na \"visokim performansama\" radio na: " + Ui.CleanName(hi.Renderer) + ". Diskretna grafika je možda isključena u Upravitelju uređaja ili BIOS-u, nema drajver ili je neispravna.",
                    "Instalirajte NVIDIA/AMD drajver, provjerite Upravitelj uređaja (da li je grafika uključena i bez žutog znaka) i ponovite test.");
        }

        // ------------------------------------------------------------ CPU + GPU ZAJEDNO
        if (r.ComboRan)
        {
            if (r.ComboErrors > 0)
                Add(FSev.Bad, ACpu, $"Greške u računanju kad rade procesor i grafika zajedno ({r.ComboErrors})",
                    "Pod maksimalnim opterećenjem cijelog laptopa procesor griješi. Najčešće: napajanje matične ploče ne može izdržati punu potrošnju ili pregrijavanje.",
                    "Očistite hlađenje i probajte originalni punjač; ako se ponavlja – kvar matične/napajanja.");
            if (r.ComboMaxTemp >= 97)
                Add(FSev.Bad, ACool, $"Pri punom opterećenju (CPU + GPU) temperatura ide do {F0(r.ComboMaxTemp)} °C",
                    "Kada procesor i grafika rade zajedno (kao u igrama), hlađenje ne stiže.", "Čišćenje hladnjaka i ventilatora, nova termalna pasta i jastučići.");
            if (r.ComboCpuVsAlone > 0)
            {
                if (r.ComboCpuVsAlone < 0.5)
                    Add(FSev.Warn, ACool, $"Uz grafiku, procesor pada na {F0(r.ComboCpuVsAlone * 100)} % svoje brzine",
                        "Procesor i grafika dijele hlađenje i napajanje. Kada rade zajedno, laptop ih jako ograničava – više nego što je uobičajeno (normalno je pad do ~30–40 %).",
                        "Provjerite punjač (snaga u W) i očistite hlađenje.");
                else if (r.ComboErrors == 0 && r.ComboMaxTemp < 97)
                    Add(FSev.Ok, ACool, "Stabilno pod punim opterećenjem (procesor + grafika zajedno)",
                        $"Laptop je izdržao istovremeno opterećenje procesora i grafike bez grešaka; procesor je zadržao {F0(r.ComboCpuVsAlone * 100)} % svoje brzine.");
            }
        }

        // ------------------------------------------------------------ POREĐENJE S ISTIM MODELOM
        if (r.SameModelCount >= 2 && r.MultiScore > 0 && r.SameModelMulti > 0)
        {
            double mine = r.MultiScore * (r.Sustained > 0 ? r.Sustained : 1);
            double others = r.SameModelSustainedScore > 0 ? r.SameModelSustainedScore : r.SameModelMulti;
            double rel = mine / others;
            if (rel < 0.85)
                Add(FSev.Warn, ACmp, $"{F0((1 - rel) * 100)} % sporiji od ostalih istih laptopa ({r.SameModelCount} testiranih)",
                    "Drugi laptopi istog modela i procesora testirani ovim programom su brži. Ovaj komad vjerovatno ima problem s hlađenjem (prašina, osušena pasta), napajanjem ili postavkama.",
                    "Očistite hlađenje, zamijenite pastu, provjerite punjač i postavke napajanja, pa ponovite test.");
            else
                Add(FSev.Ok, ACmp, $"U rangu s ostalim istim laptopima ({F0(rel * 100)} % prosjeka, {r.SameModelCount} testiranih)");
        }
        else if (r.MultiScore > 0)
            Add(FSev.Info, ACmp, "Poređenje s istim modelom: još nema dovoljno podataka",
                "Kada testirate još 2+ komada istog modela, program će automatski reći da li je neki komad slabiji od ostalih (npr. zbog hlađenja).");
    }

    static bool RendererMatches(string renderer, string gpuName)
    {
        string a = renderer.ToLowerInvariant(), b = gpuName.ToLowerInvariant();
        if (b.Contains("nvidia") || b.Contains("geforce") || b.Contains("quadro") || b.Contains("rtx")) return a.Contains("nvidia") || a.Contains("geforce") || a.Contains("quadro") || a.Contains("rtx");
        if (b.Contains("radeon") || b.Contains("amd")) return a.Contains("radeon") || a.Contains("amd");
        if (b.Contains("arc")) return a.Contains("arc");
        return true;
    }

    delegate void AddF(FSev s, string area, string title, string what = "", string fix = "");

    static void AnalyzeGpu(PerfResult r, GpuResult g, AddF Add)
    {
        string label = g.Mode == "integrisana" ? "Integrisana grafika" : g.Mode == "diskretna" ? "Diskretna grafika" : "Grafika";
        string name = Ui.CleanName(g.Renderer.Length > 0 ? g.Renderer : "nepoznata");
        if (!g.Ran)
        {
            if (g.Aborted) Add(FSev.Info, AGpu, $"{label}: test prekinut", g.Error, "Pokrenite test ponovo i ne zatvarajte prozor testa.");
            else Add(FSev.Warn, AGpu, $"{label}: test se nije mogao izvršiti", (g.Error.Length > 0 ? g.Error + ". " : "") + "Test grafike koristi Microsoft Edge (ili Chrome) za 3D ubrzanje.", "Provjerite da je Edge instaliran i da grafički drajver radi, pa ponovite.");
            return;
        }
        if (g.Error.Length > 0 && !g.ContextLost && g.Score <= 0)
        {
            Add(FSev.Bad, AGpu, $"{label}: 3D ubrzanje ne radi", g.Error,
                "Instalirajte grafički drajver (Intel/AMD/NVIDIA – stranica Programi ili drajveri proizvođača) i ponovite test.");
            return;
        }
        if (g.Software)
            Add(FSev.Bad, AGpu, $"{label}: radi bez hardverskog ubrzanja ({name})",
                "Grafika se iscrtava softverski (procesorom), što znači da grafički drajver ne radi ili nije instaliran. Slika radi, ali video, igre i čak preglednik su spori.",
                "Instalirajte drajver za grafiku i ponovite test.");
        if (g.ContextLost)
        {
            if (g.Error == "lost-vram")
                Add(FSev.Warn, AGpu, $"{label}: drajver se resetovao tokom testa grafičke memorije",
                    "Grafički drajver se srušio i ponovo pokrenuo dok je test zauzimao memoriju grafike. Može biti da je test zauzeo previše memorije, ali može biti i kvar VRAM-a.",
                    "Ponovite s profilom \"Brzo\". Ako se ponovi i na manjoj količini – sumnja na grafičku memoriju.");
            else
                Add(FSev.Bad, AGpu, $"{label}: grafički drajver se srušio pod opterećenjem",
                    "Tokom testa grafika je prestala odgovarati i Windows ju je resetovao (TDR). Kod ispravne grafike to se ne dešava. Uzroci: pregrijavanje grafičkog čipa, kvar čipa ili VRAM-a, loš drajver. Simptomi kod kupca: crn ekran, \"Display driver stopped responding\", artefakti.",
                    "Instalirajte najnoviji drajver i ponovite. Ako se ponovi – grafika (matična) je sumnjiva; ne prodavati bez provjere.");
        }
        if (g.HashErrors > 0)
            Add(FSev.Bad, AGpu, $"{label}: grafički čip griješi u računanju ({g.HashErrors} od {g.HashChecks} provjera)",
                "Isti kadar je iscrtan drugačije nego na početku. To je znak nestabilne grafike – kod korisnika se vidi kao šarene tačke, linije i artefakti u igrama, ili rušenje.",
                "Očistite hlađenje grafike i ponovite. Ako se ponavlja – kvar grafičkog čipa ili memorije.");
        if (g.VramErrors > 0)
            Add(FSev.Bad, AGpu, $"{label}: memorija grafike vraća pogrešne podatke ({g.VramErrors:N0} grešaka)",
                "Upisani podaci u memoriju grafike nisu vraćeni isti. " + (g.Mode == "integrisana" || r.DiscreteGpu.Length == 0 ? "Integrisana grafika koristi RAM, pa je moguć i kvar RAM-a." : "Kvar VRAM čipova na matičnoj ili grafičkoj karti."),
                "Ponovite test; ako se ponavlja – kvar memorije.");
        if (g.Sustained > 0 && g.Sustained < 0.75 && g.Seconds >= 30)
            Add(g.Sustained < 0.55 ? FSev.Bad : FSev.Warn, ACool, $"{label}: nakon zagrijavanja radi {F0((1 - g.Sustained) * 100)} % sporije",
                "Grafika na početku radi punom snagom, ali kad se zagrije usporava. U igrama se to vidi kao pad FPS-a nakon par minuta. Uzrok je najčešće prašina u hladnjaku ili osušena termalna pasta.",
                "Očistite hladnjak i ventilator, zamijenite pastu i termalne jastučiće.");
        bool clean = !g.Software && !g.ContextLost && g.HashErrors == 0 && g.VramErrors == 0;
        if (clean && g.Score > 0)
            Add(FSev.Ok, AGpu, $"{label}: {name} – {F0(g.Score)} bodova, stabilno",
                $"Bez grešaka u {g.HashChecks} provjera iscrtavanja" + (g.VramTestedMB > 0 ? $", grafička memorija provjerena ({g.VramTestedMB} MB)" : "") +
                (g.Sustained > 0 ? $", zadržava {F0(Math.Min(100, g.Sustained * 100))} % performansi pod opterećenjem." : "."));
    }

    // ------------------------------------------------------------------ ISTORIJA (poređenje s istim modelom)
    public static string HistoryFile => Path.Combine(AppPaths.ReportsDir, "performanse.csv");
    const string Header = "Datum;Proizvođač;Model;MTM;Serijski;CPU;Profil;CPU 1 jezgra;CPU sve jezgre;Održivost CPU %;CPU takt GHz;Maks temp °C;RAM GB/s;RAM latencija ns;GPU;GPU bodovi;GPU održivost %;Greške CPU;Greške RAM;Greške GPU;Ocjena";

    static string N(double v, string fmt = "0") => v < 0 ? "" : v.ToString(fmt, CultureInfo.InvariantCulture).Replace('.', ',');
    static double P(string s) => double.TryParse((s ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : -1;

    public static void CompareHistory(PerfResult r)
    {
        try
        {
            if (!File.Exists(HistoryFile)) return;
            string model = App.Hw?.DisplayName ?? "", serial = App.Hw?.Get("Serial") ?? "";
            var rows = File.ReadAllLines(HistoryFile, Encoding.UTF8).Skip(1).Select(l => l.Split(';')).Where(c => c.Length >= 21).ToList();
            // najnoviji rezultat po serijskom broju, bez trenutnog laptopa
            var latest = rows.Where(c => c[4] != serial || serial.Length == 0).GroupBy(c => c[4] + "|" + c[2]).Select(g => g.Last()).ToList();
            var same = latest.Where(c => c[2] == model && c[5] == r.CpuName).ToList();
            double Med(IEnumerable<double> v) { var l = v.Where(x => x > 0).OrderBy(x => x).ToList(); return l.Count == 0 ? -1 : l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2; }
            r.SameModelCount = same.Count(c => P(c[8]) > 0);
            r.SameModelMulti = Med(same.Select(c => P(c[8])));
            r.SameModelSustainedScore = Med(same.Select(c => P(c[8]) * (P(c[9]) > 0 ? P(c[9]) / 100 : 1)));
            r.SameModelGpu = Med(same.Select(c => P(c[15])));
            var all = latest.Select(c => P(c[8])).Where(v => v > 0).ToList();
            r.AllCount = all.Count;
            if (all.Count >= 3 && r.MultiScore > 0) r.PercentileMulti = all.Count(v => v < r.MultiScore) * 100.0 / all.Count;
        }
        catch (Exception ex) { Log.Write("Istorija performansi: " + ex.Message); }
    }

    public static void SaveHistory(PerfResult r)
    {
        if (r.Stopped || r.Incomplete || App.Hw == null) return;
        try
        {
            bool exists = File.Exists(HistoryFile);
            var gpu = r.Gpu.LastOrDefault(g => g.Ran && g.Score > 0);
            string Clean(string s) => ReportBuilder.ExcelCell(s).Replace(";", ",");
            var line = string.Join(";", new[]
            {
                r.Start.ToString("yyyy-MM-dd HH:mm"), Clean(HwInfo.ShortMfg(App.Hw.Get("Manufacturer"))), Clean(App.Hw.DisplayName), Clean(App.Hw.Get("ProductCode")), Clean(App.Hw.Get("Serial")),
                Clean(r.CpuName), Clean(r.Profile), N(r.SingleScore), N(r.MultiScore), N(r.Sustained > 0 ? r.Sustained * 100 : -1), N(r.SingleGHz, "0.00"),
                N(r.MaxTemp), N(r.RamRead, "0.0"), N(r.RamLatency), Clean(gpu?.Renderer), N(gpu?.Score ?? -1), N(gpu != null && gpu.Sustained > 0 ? gpu.Sustained * 100 : -1),
                r.StressRan ? r.CpuErrors.ToString() : "", r.RamRan ? r.RamErrors.ToString() : "", gpu != null ? (gpu.HashErrors + gpu.VramErrors).ToString() : "",
                Verdict(r.Verdict)
            });
            Directory.CreateDirectory(AppPaths.ReportsDir);
            using var w = new StreamWriter(HistoryFile, true, new UTF8Encoding(!exists));
            if (!exists) w.WriteLine(Header);
            w.WriteLine(line);
        }
        catch (Exception ex) { Log.Write("Spremanje istorije performansi: " + ex.Message); }
    }

    public static string Verdict(FSev s) => s switch { FSev.Bad => "Problem", FSev.Warn => "Napomene", _ => "Ispravno" };

    // ------------------------------------------------------------------ IZVJEŠTAJ
    public static List<InfoSection> Sections(PerfResult r)
    {
        var list = new List<InfoSection>();
        var s = new InfoSection("Sistem i napajanje");
        s.Add("Procesor", r.CpuName);
        s.Add("Jezgre / niti", r.Cores > 0 ? $"{r.Cores} / {r.LogicalWmi}" + (r.LogicalOs != r.LogicalWmi && r.LogicalOs > 0 ? $" (Windows koristi {r.LogicalOs})" : "") : "");
        s.Add("Osnovni takt", r.BaseGHz > 0 ? F2(r.BaseGHz) + " GHz" : "");
        s.Add("Napajanje", r.AcOnline ? "punjač priključen" : "baterija" + (r.BatteryPct >= 0 ? $" ({r.BatteryPct} %)" : ""), r.AcOnline ? Lvl.Normal : Lvl.Warn);
        s.Add("Plan napajanja", r.PowerPlan + (r.PowerMode.Length > 0 ? " · " + r.PowerMode : ""));
        s.Add("Maks. stanje procesora", r.MaxProcAc >= 0 ? $"{r.MaxProcAc} % (punjač) / {r.MaxProcDc} % (baterija)" : "", r.MaxProcAc >= 0 && r.MaxProcAc < 100 ? Lvl.Warn : Lvl.Normal);
        s.Add("Ušteda baterije", r.BatterySaver ? "uključena" : "isključena", r.BatterySaver ? Lvl.Warn : Lvl.Normal);
        s.Add("SIMD (vektorske instrukcije)", r.Simd ? $"da, {r.SimdBits}-bit" + " (SSE)" : "ne");
        s.Add("Opterećenje u mirovanju", r.IdleLoad >= 0 ? F0(r.IdleLoad) + " %" : "", r.IdleLoad >= 15 ? Lvl.Warn : Lvl.Normal);
        if (r.TopProcs.Count > 0) s.Add("Najzahtjevniji procesi", string.Join(", ", r.TopProcs.Select(p => $"{p.name} {F0(p.pct)} %")));
        s.Add("Temperatura u mirovanju", r.IdleTemp > 0 ? F0(r.IdleTemp) + " °C" : "");
        list.Add(s);

        if (r.Bench.Count > 0)
        {
            var b = new InfoSection("Procesor – benchmark");
            b.Add("Ukupno (1 jezgra)", r.SingleScore > 0 ? F0(r.SingleScore) + " bodova" : "");
            b.Add("Ukupno (sve jezgre)", r.MultiScore > 0 ? F0(r.MultiScore) + " bodova" + (r.SingleScore > 0 ? $" ({F1(r.MultiScore / r.SingleScore)}× jedna jezgra)" : "") : "");
            b.Add("Izmjereni takt (1 jezgra)", r.SingleGHz > 0 ? "do " + F2(r.SingleGHz) + " GHz" : "");
            b.Add("Izmjereni takt (sve jezgre)", r.MultiGHz > 0 ? "≈ " + F2(r.MultiGHz) + " GHz" : "");
            foreach (var x in r.Bench)
                b.Add("  " + x.Name, $"{FmtRate(x.Single)} → {FmtRate(x.Multi)} {x.Unit}  ·  {x.Explain}");
            if (r.PercentileMulti >= 0) b.Add("U odnosu na sve testirane", $"brži od {F0(r.PercentileMulti)} % ({r.AllCount} laptopa u istoriji)");
            if (r.SameModelCount > 0) b.Add("Isti model (medijan)", $"{F0(r.SameModelMulti)} bodova ({r.SameModelCount} kom.)");
            list.Add(b);
        }
        if (r.StressRan)
        {
            var st = new InfoSection("Dugotrajno opterećenje procesora");
            st.Add("Trajanje", $"{r.StressSec / 60} min {r.StressSec % 60} s");
            st.Add("Održivost performansi", r.Sustained > 0 ? F0(r.Sustained * 100) + " % (kraj / početak)" : "", r.Sustained > 0 && r.Sustained < 0.7 ? Lvl.Warn : Lvl.Normal);
            st.Add("Takt početak → kraj", r.GHzStart > 0 ? $"{F2(r.GHzStart)} → {F2(r.GHzEnd)} GHz (min {F2(r.GHzMin)})" : "");
            st.Add("Maks. temperatura", r.MaxTemp > 0 ? F0(r.MaxTemp) + " °C" + (r.TempStuck ? " (ACPI senzor – nije pravi senzor CPU-a)" : "") : "nije dostupna", r.MaxTemp >= 95 ? Lvl.Bad : r.MaxTemp >= 90 ? Lvl.Warn : Lvl.Normal);
            st.Add("Provjereni proračuni", $"{r.CpuUnitsChecked:N0} · greške: {r.CpuErrors}", r.CpuErrors > 0 ? Lvl.Bad : Lvl.Good);
            st.Add("Punjač pod opterećenjem", r.AcLost ? "prekidao!" : r.DrainOnAc ? $"preslab (baterija se praznila {F1(-r.WorstDrainMW / 1000.0)} W)" : r.AcOnline ? "u redu" : "nije priključen",
                r.AcLost ? Lvl.Bad : r.DrainOnAc ? Lvl.Warn : Lvl.Normal);
            list.Add(st);
        }
        if (r.RamRan)
        {
            var m = new InfoSection("RAM memorija");
            if (r.RamInstalled > 0)
            {
                m.Add("Konfiguracija", $"{Ui.FmtBytes(r.RamInstalled)} {r.RamType} {(r.RamMTs > 0 ? r.RamMTs + " MT/s" : "")}".Trim());
                m.Add("Moduli", r.RamModulesText + (r.RamSlots > 0 ? $" · slotova: {r.RamSlots}" : ""));
                m.Add("Kanali", r.RamLp ? "LPDDR (zalemljena, širok kanal)" : r.RamChannels == 2 ? "dual-channel" : "single-channel", !r.RamLp && r.RamChannels < 2 && r.RamSlots >= 2 ? Lvl.Warn : Lvl.Normal);
            }
            m.Add("Vidljivo u Windowsu", r.RamVisible > 0 ? Ui.FmtBytes(r.RamVisible) : "");
            m.Add("Čitanje / pisanje / kopiranje", r.RamRead > 0 ? $"{F1(r.RamRead)} / {F1(r.RamWrite)} / {F1(r.RamCopy)} GB/s" : "");
            m.Add("Teoretski maksimum", r.RamTheory > 0 ? F1(r.RamTheory) + " GB/s" : "");
            m.Add("Latencija", r.RamLatency > 0 ? F0(r.RamLatency) + " ns" : "");
            m.Add("Provjera grešaka", r.RamTestedBytes > 0 ? $"{Ui.FmtBytes(r.RamTestedBytes)} × {r.RamPassesDone} prolaza · greške: {r.RamErrors:N0}" : "", r.RamErrors > 0 ? Lvl.Bad : Lvl.Good);
            list.Add(m);
        }
        foreach (var g in r.Gpu.Concat(r.ComboGpu != null ? new[] { r.ComboGpu } : new GpuResult[0]))
        {
            var gs = new InfoSection("Grafika – " + (g.Mode.Length > 0 ? g.Mode : "test"));
            gs.Add("Renderer", g.Renderer.Length > 0 ? g.Renderer : "n/d");
            gs.Add("API / preglednik", (g.Api + " · " + g.Browser).Trim(' ', '·'));
            gs.Add("Bodovi (hladno)", g.Score > 0 ? F0(g.Score) : "");
            gs.Add("Bodovi (na kraju)", g.ScoreEnd > 0 ? F0(g.ScoreEnd) : "");
            gs.Add("Održivost", g.Sustained > 0 ? F0(Math.Min(100, g.Sustained * 100)) + " %" : "");
            gs.Add("Rezolucija / prolazi", g.W > 0 ? $"{g.W}×{g.H}, {g.K} prolaz(a) po kadru, {F1(g.PassMs)} ms po prolazu" : "");
            gs.Add("Provjera iscrtavanja", g.HashChecks > 0 ? $"{g.HashChecks} provjera · greške: {g.HashErrors}" : "", g.HashErrors > 0 ? Lvl.Bad : Lvl.Normal);
            gs.Add("Grafička memorija", g.VramTestedMB > 0 ? $"{g.VramTestedMB} MB · greške: {g.VramErrors:N0}" : "", g.VramErrors > 0 ? Lvl.Bad : Lvl.Normal);
            if (g.ContextLost) gs.Add("Drajver", "resetovan tokom testa (TDR)", Lvl.Bad);
            if (g.Error.Length > 0 && !g.ContextLost) gs.Add("Napomena", g.Error, Lvl.Warn);
            list.Add(gs);
        }
        if (r.ComboRan)
        {
            var c = new InfoSection("Procesor + grafika zajedno");
            c.Add("Brzina procesora uz grafiku", r.ComboCpuVsAlone > 0 ? F0(r.ComboCpuVsAlone * 100) + " % brzine bez grafike" : "");
            c.Add("Maks. temperatura", r.ComboMaxTemp > 0 ? F0(r.ComboMaxTemp) + " °C" : "");
            c.Add("Greške u računanju", r.ComboErrors.ToString(), r.ComboErrors > 0 ? Lvl.Bad : Lvl.Good);
            list.Add(c);
        }
        return list;
    }

    public static string FmtRate(double v) => v < 0 ? "–" : v >= 100 ? v.ToString("N0", CultureInfo.CurrentCulture) : v.ToString("0.0", CultureInfo.CurrentCulture);

    public static string Summary(PerfResult r)
    {
        var p = new List<string>();
        if (r.SingleScore > 0) p.Add($"CPU {F0(r.SingleScore)}/{F0(r.MultiScore)} bod.");
        if (r.Sustained > 0) p.Add($"održivost {F0(r.Sustained * 100)} %");
        if (r.MaxTemp > 0) p.Add($"maks. {F0(r.MaxTemp)} °C");
        if (r.RamRead > 0) p.Add($"RAM {F1(r.RamRead)} GB/s");
        var g = r.Gpu.LastOrDefault(x => x.Score > 0);
        if (g != null) p.Add($"GPU {F0(g.Score)} bod.");
        return string.Join(", ", p);
    }

    public static string ToText(PerfResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("ANALIZA PERFORMANSI – " + (App.Hw?.DisplayName ?? "") + "  S/N " + (App.Hw?.Get("Serial") ?? ""));
        sb.AppendLine($"Datum: {r.Start:dd.MM.yyyy HH:mm} · profil: {r.Profile} · trajanje: {(int)(r.End - r.Start).TotalMinutes} min" + (r.Stopped ? " (PREKINUTO)" : ""));
        sb.AppendLine("Zaključak: " + Verdict(r.Verdict).ToUpperInvariant());
        sb.AppendLine();
        foreach (var f in r.Findings.OrderBy(f => Finding.Order(f.Sev)))
        {
            sb.AppendLine($"{Finding.Icon(f.Sev)} [{f.Area}] {f.Title}");
            if (f.What.Length > 0) sb.AppendLine("    " + f.What);
            if (f.Fix.Length > 0 && f.Sev >= FSev.Warn) sb.AppendLine("    → Šta uraditi: " + f.Fix);
        }
        sb.AppendLine();
        foreach (var s in Sections(r))
        {
            sb.AppendLine("== " + s.Title);
            foreach (var i in s.Items) sb.AppendLine($"   {i.K,-32} {i.V}");
        }
        return sb.ToString();
    }

    public static string ToHtml(PerfResult r)
    {
        string E(string s) => System.Net.WebUtility.HtmlEncode(s ?? "");
        string col(FSev s) => s switch { FSev.Bad => "#dc2626", FSev.Warn => "#d97706", FSev.Ok => "#16a34a", _ => "#64748b" };
        string bg(FSev s) => s switch { FSev.Bad => "#fef2f2", FSev.Warn => "#fffbeb", FSev.Ok => "#f0fdf4", _ => "#f8fafc" };
        string Svg(List<float> a, List<float> b, string ca, string cb, string la, string lb)
        {
            if (a.Count < 2) return "";
            int w = 760, h = 150; float maxA = Math.Max(110, a.Max() * 1.1f), maxB = b.Count > 0 ? Math.Max(100, b.Max() * 1.1f) : 1;
            string Path(List<float> v, float max) => string.Join(" ", v.Select((x, i) => FormattableString.Invariant($"{(i * (w - 20.0) / Math.Max(1, v.Count - 1) + 10):0.#},{(h - 15 - x / max * (h - 30)):0.#}")));
            return $"<svg width='{w}' height='{h}' style='background:#f8fafc;border-radius:8px;border:1px solid #e2e8f0'><polyline fill='none' stroke='{ca}' stroke-width='2' points='{Path(a, maxA)}'/>" +
                   (b.Count > 1 ? $"<polyline fill='none' stroke='{cb}' stroke-width='2' points='{Path(b, maxB)}'/>" : "") +
                   $"<text x='12' y='14' font-size='11' fill='{ca}'>{E(la)}</text>" + (b.Count > 1 ? $"<text x='200' y='14' font-size='11' fill='{cb}'>{E(lb)}</text>" : "") + "</svg>";
        }
        var sb = new StringBuilder();
        var v = r.Verdict;
        sb.Append("<!doctype html><html lang='bs'><head><meta charset='utf-8'><title>Analiza performansi – ").Append(E(App.Hw?.DisplayName)).Append("</title><style>")
          .Append("body{font:14px 'Segoe UI',Arial,sans-serif;color:#0f172a;max-width:900px;margin:24px auto;padding:0 16px}h1{font-size:22px;margin:0}h2{font-size:16px;margin:22px 0 8px}")
          .Append(".v{padding:16px 20px;border-radius:12px;color:#fff;margin:14px 0}.f{border-left:4px solid;border-radius:8px;padding:10px 14px;margin:8px 0}.f b{display:block}.f .w{color:#334155;margin-top:3px}.f .x{color:#0f172a;margin-top:4px}")
          .Append("table{border-collapse:collapse;width:100%}td{padding:4px 8px;border-bottom:1px solid #e2e8f0;vertical-align:top}td:first-child{color:#64748b;width:34%}.m{color:#64748b;font-size:12px}</style></head><body>");
        sb.Append($"<h1>Analiza performansi</h1><div class='m'>{E(App.Hw?.DisplayName)} · S/N {E(App.Hw?.Get("Serial"))} · {r.Start:dd.MM.yyyy HH:mm} · profil {E(r.Profile)} · LaptopTester {Program.Version}</div>");
        sb.Append($"<div class='v' style='background:{col(v)}'><div style='font-size:20px;font-weight:600'>{(r.Stopped ? "Test prekinut" : r.Incomplete ? "Analiza nije potpuna" : v == FSev.Bad ? "✖ Pronađeni su problemi" : v == FSev.Warn ? "⚠ Ispravno, uz napomene" : "✔ Sve ispravno")}</div><div>{E(Summary(r))}</div></div>");
        sb.Append("<h2>Nalazi</h2>");
        foreach (var f in r.Findings.OrderBy(f => Finding.Order(f.Sev)))
        {
            sb.Append($"<div class='f' style='border-color:{col(f.Sev)};background:{bg(f.Sev)}'><b style='color:{col(f.Sev)}'>{Finding.Icon(f.Sev)} {E(f.Title)}</b>");
            if (f.What.Length > 0) sb.Append($"<div class='w'>{E(f.What)}</div>");
            if (f.Fix.Length > 0 && f.Sev >= FSev.Warn) sb.Append($"<div class='x'><b style='display:inline'>Šta uraditi:</b> {E(f.Fix)}</div>");
            sb.Append($"<div class='m'>{E(f.Area)}</div></div>");
        }
        if (r.SerThroughput.Count > 1)
        {
            sb.Append("<h2>Procesor pod opterećenjem</h2>");
            sb.Append(Svg(r.SerThroughput, r.SerTemp, "#2563eb", "#dc2626", "brzina (% od početne)", "temperatura °C"));
        }
        foreach (var g in r.Gpu.Where(x => x.Series.Count > 1))
        {
            sb.Append($"<h2>Grafika ({E(g.Mode)}) pod opterećenjem</h2>");
            sb.Append(Svg(g.Series, new List<float>(), "#7c3aed", "", "bodovi po sekundi", ""));
        }
        foreach (var s in Sections(r))
        {
            sb.Append($"<h2>{E(s.Title)}</h2><table>");
            foreach (var i in s.Items) sb.Append($"<tr><td>{E(i.K.Trim())}</td><td>{E(i.V)}</td></tr>");
            sb.Append("</table>");
        }
        sb.Append("<p class='m'>Bodovi su LaptopTester bodovi (tipičan laptop i5-8250U ≈ 1000 po jezgri) – služe za poređenje laptopa testiranih ovim programom.</p></body></html>");
        return sb.ToString();
    }
}

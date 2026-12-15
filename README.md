# LaptopTester

[![Build](https://github.com/ynkz96/LaptopTester/actions/workflows/build.yml/badge.svg)](https://github.com/ynkz96/LaptopTester/actions/workflows/build.yml)
![Verzija](https://img.shields.io/badge/verzija-1.3.1-2563eb)
![Platforma](https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4)
![.NET](https://img.shields.io/badge/.NET%20Framework-4.7.2-512bd4)

**Prenosivi alat (jedan `.exe`) za servis, testiranje i inventar polovnih laptopa.**
Pokreće se direktno s USB-a i ništa se ne instalira. Program iščita kompletnu konfiguraciju laptopa, vodi tehničara kroz testove hardvera i radi analizu performansi. Uz to sređuje drajvere i programe, priprema laptop za prodaju i pravi izvještaj s redom za interni inventar (`inventar.csv`).

Napravljen za bulk obradu poslovnih laptopa (npr. 20× Dell Precision 5510, 50× Lenovo ThinkPad T15s, 100× ThinkBook 14 G2). Radi sa svim Windows 10/11 laptopima.

![Pregled](docs/slike/pregled.png)

---

## Sadržaj

- [Šta program radi](#šta-program-radi)
- [Slike](#slike)
- [Preuzimanje i pokretanje](#preuzimanje-i-pokretanje)
- [Šta se sprema na USB](#šta-se-sprema-na-usb)
- [Preporučeni radni tok](#preporučeni-radni-tok)
- [Za programere](#za-programere)
- [Struktura repozitorija](#struktura-repozitorija)
- [Izdavanje nove verzije](#izdavanje-nove-verzije)
- [Rad s AI agentima (Codex, Claude)](#rad-s-ai-agentima-codex-claude)
- [Historija verzija](#historija-verzija)
- [Privatnost](#privatnost)

---

## Šta program radi

| Oblast | Šta dobijete |
|---|---|
| **Pregled** | Model, MTM/SKU, S/N, BIOS, UEFI/Secure Boot/TPM, ocjena stanja 0–100, 12 pločica (procesor, RAM, disk, grafika, ekran, baterija, Windows, mreža, uređaji, sigurnost, stabilnost, testovi). Klik na pločicu otvara sve detalje. Tu je i **Brzi prijem**. |
| **Sigurnost i vlasništvo** | BIOS lozinka (Lenovo/Dell/HP), Windows Autopilot, Intune/MDM, Entra ID, Computrace/Absolute, BitLocker, lokalni nalozi. Odmah vidite da li je laptop zaključan na firmu. |
| **Stabilnost sistema** | Plavi ekrani (BSOD) s objašnjenjem koda, WHEA greške, neočekivana gašenja, greške diska i prazna CMOS baterija, sve za zadnjih 60 dana. |
| **13 testova** | Tastatura (vizuelni raspored, ISO/ANSI), ekran (boje, mrtvi pikseli, ghosting, popravak piksela), zvučnici, mikrofon, touchpad, kamera, portovi (automatska detekcija), baterija, WiFi/Bluetooth, disk, procesor, RAM i grafika. Uz to ide čarobnjak koji vodi kroz sve testove redom, plus ručne provjere. |
| **Performanse i stres** | Benchmark procesora (5 zadataka), dugotrajno opterećenje s provjerom grešaka u računanju, RAM (propusnost, latencija, kanali, greške), WebGL test grafike, hlađenje i napajanje. Svaki nalaz kaže **šta znači i šta uraditi**. Dobijete HTML izvještaj i poređenje s ostalim komadima istog modela. |
| **Disk i SMART** | Zdravlje iz SMART/NVMe loga, test brzine (i USB 2/3 verdikt za stickove), skeniranje površine (**samo čitanje**). |
| **Nedostajući drajveri** | Pronalazi uređaje bez drajvera, s osnovnim Windows drajverom ili onemogućene. Objasni šta je koji uređaj i nudi instalaciju s USB-a, Windows Update-a, iz foldera ili alatom proizvođača (Lenovo System Update, Dell Command Update, HP Image Assistant). |
| **Programi** | ~45 programa preko winget-a, preseti (Osnovno, Ured, Servis…), instalacija s USB-a bez interneta, Ninite kao rezerva. |
| **Servisni alati** | Aktivacija Windowsa ključem iz BIOS-a, bloatware, programi pri pokretanju, BitLocker, sat, mreža, priprema za prodaju (SFC/DISM/Sysprep), naljepnica s barkodom S/N, tekst za oglas, Chris Titus WinUtil. |
| **Izvještaj** | TXT/HTML/JSON + red u `inventar.csv` za interni sistem, sažetak za kupca (A4), automatsko spremanje sesije po serijskom broju. |

Program prilagođava izgled ekranu: Windows zoom 100–200 % i rezolucije od 1366×768 do 4K. Na premalom ekranu se sam smanji, a veličina prikaza se može podesiti i ručno.

Detaljno uputstvo za korisnika je u [`PROCITAJ.txt`](PROCITAJ.txt), a isti fajl ide uz `.exe`.

## Slike

| | |
|---|---|
| ![Testovi](docs/slike/testovi.png) **Testovi** sa čarobnjakom i ručnim provjerama | ![Test tastature](docs/slike/test-tastature.png) **Test tastature** (ISO raspored, numerički blok po izboru) |
| ![Disk i SMART](docs/slike/disk-smart.png) **Disk i SMART** | ![Performanse](docs/slike/performanse.png) **Performanse i stres** |
| ![Nedostajući drajveri](docs/slike/nedostajuci-drajveri.png) **Nedostajući drajveri** | ![Servisni alati](docs/slike/servisni-alati.png) **Servisni alati** |
| ![Programi](docs/slike/programi.png) **Programi** (winget, preseti, USB) | ![Izvještaj](docs/slike/izvjestaj.png) **Izvještaj** i `inventar.csv` |

*Slike su napravljene na Windows zoomu od 150 % (14" Full HD), s lažnim podacima za ThinkPad T15s.*

## Preuzimanje i pokretanje

1. Otvorite **[Releases](../../releases)** i preuzmite `LaptopTester_vX.Y.Z.zip`.
2. Raspakujte folder `LaptopTester` na USB (npr. `E:\LaptopTester\`).
3. Na laptopu pokrenite `LaptopTester.exe`, a na pitanje za administratorska prava (UAC) kliknite **Da**.

**Zahtjevi:** Windows 10 (1803+) ili Windows 11. .NET Framework 4.7.2+ je već ugrađen u Windows, pa ne treba ništa instalirati.
Bez admin prava program radi, ali ne može čitati SMART, TPM ni BitLocker, niti skenirati površinu diska.

> `.exe` nema digitalni potpis, pa SmartScreen ili antivirus mogu upozoriti. Koristite samo fajl iz Releases ovog repozitorija.

## Šta se sprema na USB

Sve ostaje pored `.exe` fajla. Ako je USB zaštićen od pisanja, koristi se `Dokumenti\LaptopTester`.

```
LaptopTester\
├── LaptopTester.exe
├── PROCITAJ.txt
├── LaptopTester.ini        postavke (tehničar, CSV separator, portovi, veličina prikaza…)
├── programi.ini            katalog programa (može se uređivati)
├── Profili\                postavke po modelu (raspored tastature, portovi, ručne provjere)
├── Programi\               instalacije bez interneta (.msi / .exe / .msix)
├── Drajveri\<model>\       drajveri izvezeni s prvog laptopa serije
├── Alati\HPIA\             (po želji) HP Image Assistant
└── Izvjestaji\
    ├── inventar.csv        jedan red po spremanju, za Excel / interni sistem
    ├── performanse.csv     rezultati analize performansi (poređenje modela)
    ├── Za kupca\           sažeci za kupce (A4 HTML)
    └── .sesije\            automatski sačuvani rezultati po S/N
```

## Preporučeni radni tok

1. Pokrenite program i sačekajte da se konfiguracija iščita (5–30 s).
2. **Pregled:** pogledajte upozorenja, posebno pločice *Sigurnost i vlasništvo* i *Stabilnost sistema*.
3. **Testovi → Pokreni sve redom (čarobnjak)**.
4. **Performanse i stres → Standardno** (~11 min, laptop na punjaču).
5. **Servisni alati → Drajveri → Nedostajući drajveri.** Na prvom laptopu serije izvezite drajvere na USB, a na ostalim komadima ih program sam prepozna.
6. **Programi:** izaberite preset pa **Instaliraj odabrano**.
7. **Izvještaj:** unesite interni broj, ocjenu i kozmetiku, pa **Spremi** (Ctrl+S).
8. Na glavnom računaru otvorite `USB\Izvjestaji\inventar.csv`.

## Za programere

### Tehnologija i pravila

- C# WinForms, **.NET Framework 4.7.2**, `LangVersion latest`, 64-bit (AnyCPU, bez Prefer32Bit).
- **Jedan prenosivi exe**: nema NuGet paketa u runtime-u ni dodatnih DLL-ova. Jedini paket je `Microsoft.NETFramework.ReferenceAssemblies`, i to samo za build.
- UI je na bosanskom (ijekavica). Svaki problem se objašnjava kroz *šta znači* i *šta uraditi*.
- Sva tvrda pravila i zamke su u [`AGENTS.md`](AGENTS.md). Pročitajte ga prije izmjena.

### Build

Windows (Visual Studio 2022 ili .NET SDK 8+):

```bash
dotnet build LaptopTester.csproj -c Release
```

Rezultat: `bin\Release\LaptopTester.exe`. Na Linuxu radi isto, uz instaliran .NET SDK 8.

### Automatske provjere

```bash
dotnet build tools/checks/Checks.csproj -c Release
```

Zatim pokrenite `tools\checks\bin\Release\Checks.exe` (na Windowsu).

`Checks.exe` testira izvještaje, CSV, profile, WinUtil pokretač, benchmarke, SMART logiku, prepoznavanje drajvera, konstrukciju svih stranica i test prozora i filter servisnih alata. Svaki push automatski pokreće isti build i provjere na GitHubu (vidi [Actions](../../actions)).

Alternativa bez .NET SDK-a, iz PowerShell-a 7 (Roslyn): `pwsh -File checks\build-local.ps1 -Test`.

### Provjera izgleda na Linuxu (Mono + Xvfb)

`tools/ui-harness` učitava `LaptopTester.exe` s lažnim podacima i slika sve stranice i test prozore. Pomoću `LT_SIM_DPI` simulira Windows zoom:

```bash
cd tools/ui-harness && dotnet build -c Release -o out
LT_SIM_DPI=144 H_W=1920 H_H=1032 xvfb-run -a -s "-screen 0 1920x1080x24" mono out/Harness.exe shots
```

Modovi (`details`, `perf`, `drivers`, `settings`…) i sve varijable su opisani u [`AGENTS.md`](AGENTS.md) §3.

## Struktura repozitorija

```
.
├── src/
│   ├── Program.cs           Main, verzija, putanje (AppPaths), postavke (Settings), App, Log
│   ├── MainForm.cs          glavni prozor, bočni meni, Page bazna klasa
│   ├── Ui/Theme.cs          boje, skaliranje (S, F, AutoFit), kontrole (UiButton, Card, WrapLabel, ScrollHost…)
│   ├── Hw/                  iščitavanje hardvera (WMI, registar, SMART, baterija, WLAN, sigurnost)
│   ├── Pages/               stranice: Pregled, Testovi, Disk, Baterija/Mreža, Performanse, Programi,
│   │                        Servisni alati, Nedostajući drajveri, WinUtil, Izvještaj
│   ├── Perf/                analiza performansi (CPU, RAM, GPU/WebGL, napajanje, nalazi, poređenje)
│   ├── Report/              TXT/HTML/JSON/CSV izvještaji, izvještaj za kupca, naljepnica i oglas
│   └── Tests/               test prozori (tastatura, ekran, zvuk, touchpad, portovi, kamera, površina diska…)
├── checks/                  Checks.cs.txt (automatske provjere) + build-local.ps1 (Roslyn build)
├── tools/
│   ├── checks/              Checks.csproj: dotnet build za provjere
│   └── ui-harness/          snimci ekrana pod Mono-om + simulacija DPI-ja
├── docs/slike/              slike za ovaj README
├── .github/                 CI (build, provjere, izdanja), šabloni za prijavu greške i prijedloge
├── LaptopTester.csproj
├── app.manifest             admin prava, DPI, verzija
├── PROCITAJ.txt             uputstvo za korisnika (UTF-8 s BOM-om, CRLF)
├── AGENTS.md                upute za AI agente i programere (pravila, arhitektura, zamke)
└── CHANGELOG.md             historija verzija
```

## Izdavanje nove verzije

1. Promijenite verziju na **tri mjesta**: `src/Program.cs` (`Program.Version`), `LaptopTester.csproj` (`<Version>`) i `app.manifest` (`assemblyIdentity version="X.Y.Z.0"`).
2. Dopišite `PROCITAJ.txt` (sekcija *NOVO U X.Y.Z*) i `CHANGELOG.md`.
3. Commit, pa tag:
   ```bash
   git tag vX.Y.Z
   git push origin main --tags
   ```
4. GitHub Actions sam napravi build i pokrene provjere. Zatim kreira **Release** sa `LaptopTester_vX.Y.Z.zip` (exe + PROCITAJ.txt) i napomenama iz `CHANGELOG.md`. Ako se tag ne poklapa s verzijom u `LaptopTester.csproj`, build se prekida.

## Rad s AI agentima (Codex, Claude)

[`AGENTS.md`](AGENTS.md) je glavni dokument za svakog agenta. Sadrži:

- tvrda pravila: jedan exe, bez NuGet-a u runtime-u, UI na bosanskom, čitljivost na svim ekranima, potvrda za destruktivne akcije, privatnost;
- build, provjere i UI harness;
- mapu arhitekture (koji fajl šta radi);
- recepte "kako dodati…" (test, stranicu, servisni alat, drajver, nalaz);
- zamke iz prakse i stanje projekta, uključujući šta još nije provjereno na pravom laptopu.

Kad agent završi, neka dopuni `AGENTS.md` (historija verzija, novi fajlovi, nove zamke).

## Historija verzija

Sažetak je ispod, a sve detalje ima [`CHANGELOG.md`](CHANGELOG.md).

| Verzija | Šta je novo |
|---|---|
| **1.3.1** | Čitljivo na svim ekranima i zoomovima, kompaktni Servisni alati, ispravljen Chris Titus WinUtil, Veličina prikaza u Postavkama |
| **1.3.0** | Nedostajući drajveri (USB / Windows Update / alat proizvođača), bulk tok za drajvere |
| **1.2.0** | Brzi prijem, profili po modelu, poređenje prije/poslije servisa, izvještaj za kupca, filter alata *(Codex)* |
| **1.1.0** | Novi izgled, performanse i stres, sigurnost i stabilnost, programi, servisni alati |
| **1.0.1** | Prva verzija: iščitavanje konfiguracije, testovi, izvještaji, `inventar.csv` |

## Privatnost

Program nema telemetriju i ništa ne šalje na internet. Podaci o laptopu i izvještaji ostaju na USB-u. Internet se koristi samo kad ga sami pokrenete: winget, Windows Update, WinUtil, garancija ili stranice proizvođača. Takve akcije su u programu označene strelicom ↗.

Repozitorij je privatan, sva prava zadržana.

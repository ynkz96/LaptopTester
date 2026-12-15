# LaptopTester — upute za AI agente (Codex, Claude…) i programere

> Ovaj fajl opisuje projekat, pravila i stanje. Pročitaj ga cijelog prije bilo kakve izmjene.
> Korisnički priručnik (za tehničara) je `PROCITAJ.txt`. Pregled za ljude: `README.md`,
> historija: `CHANGELOG.md`. Repozitorij: https://github.com/ynkz96/LaptopTester (privatni).

## 1. Šta je ovo i za koga

**LaptopTester** je prenosivi Windows alat (jedan `.exe`, radi s USB-a bez instalacije) za
**servisera laptopa u firmi Doper Tech (BiH)**. Firma kupuje rabljene poslovne laptope u
velikim serijama (npr. 20× Dell Latitude 5510, 50× Lenovo ThinkPad T15s, 100× ThinkBook 14 G2),
reinstalira Windows, testira svaki komad i prodaje ih.

Program na svakom laptopu:
1. iščita kompletnu konfiguraciju (model, S/N, CPU, RAM, disk + SMART, baterija, ekran/EDID,
   mreža, Windows i aktivacija, sigurnost/zaključavanje, stabilnost iz dnevnika događaja);
2. vodi kroz testove hardvera (tastatura, ekran, zvuk, mikrofon, touchpad, kamera, portovi,
   baterija, WiFi/BT, disk, CPU, RAM, GPU);
3. radi naprednu analizu performansi i stres test s objašnjenjem **jednostavnim jezikom**;
4. pomaže pripremu za prodaju (programi, bloatware, licenca, drajveri, Sysprep, naljepnica, oglas);
5. **na klik** pravi izvještaj (TXT/HTML/JSON) i red u `inventar.csv` za uvoz u interni sistem.

**Cilj:** jedan brz, lagan, "sve-u-jednom" alat koji serviseru štedi vrijeme na velikim serijama
i daje pouzdan, razumljiv zaključak o stanju svakog komada.

## 2. Tvrda pravila (ne kršiti)

- **Jedan prenosivi exe.** .NET Framework **4.7.2**, WinForms, C# `LangVersion latest`.
  **Nema NuGet paketa u runtime-u niti dodatnih DLL-ova** (jedini paket je
  `Microsoft.NETFramework.ReferenceAssemblies`, samo za build). Smiju se koristiti samo
  assembly-ji koji dolaze uz Windows (System.Management, System.Numerics, System.Xml.Linq…).
  Resursi (npr. `src/Perf/gpu.html`) idu kao `EmbeddedResource`.
- **Bez instalacije, bez registracije servisa, bez interneta za osnovne funkcije.**
  Sve se sprema pored exe-a (`AppPaths`), fallback `Dokumenti\LaptopTester`.
- **UI je na bosanskom (ijekavica)**, kratko i jasno. Svaki problem objasniti: *šta znači* i *šta uraditi*.
- **Nikad ne srušiti program zbog nedostupnog podatka.** Svaki korak prikupljanja je izolovan
  (`try/catch`, `Step(...)` u `HwCollector`); nedostupno = "Nepoznato"/"n/d", ne izuzetak.
- **Destruktivne akcije** (BitLocker off, deinstalacija, Sysprep, reset, brisanje) uvijek traže potvrdu.
  Skeniranje površine diska je i mora ostati **samo čitanje**.
- **Privatnost:** nema telemetrije ni slanja podataka. Podaci o laptopu i korisniku ostaju lokalno.
- **`inventar.csv`**: kolone su fiksnim redom (`ReportBuilder.Row`). Dodavanje kolone mijenja
  zaglavlje → program sam pravi novi `inventar_<datum>.csv` (stari se ne dira). Svaku promjenu
  kolona upisati u `PROCITAJ.txt` (sekcija "UVOZ U INTERNI SISTEM").
- **`PROCITAJ.txt`** je UTF-8 **s BOM-om** i **CRLF** krajevima linija (čita se u Notepadu).
  Ako ga mijenjaš Pythonom: `open(..., 'w', encoding='utf-8-sig', newline='')` i `\r\n`.
- **Verzija** je na tri mjesta: `src/Program.cs` (`Program.Version`), `LaptopTester.csproj` (`<Version>`)
  i `app.manifest` (`assemblyIdentity version="X.Y.Z.0"`).
- **Instalacija drajvera** ide samo iz legitimnih izvora: `pnputil` iz foldera koji je tehničar
  izvezao/odabrao, Windows Update (WUA COM) i službeni alati proizvođača. Ne dodavati
  "driver booster" alate ni preuzimanja drajvera s neslužbenih stranica.
- **Mora biti čitljivo na svakom ekranu** (Windows zoom 100–200 %, 1366×768 … 4K, mali prozor).
  Svi fontovi idu kroz `Theme.F(...)` (nikad `new Font(...)` direktno – inače ih ne prati
  `FontScale`/zoom/simulacija), razmaci kroz `Theme.S()`. Visina reda teksta se **mjeri**
  (`Theme.LineHeight(font)`, `TextRenderer.MeasureText`), ne pogađa fiksnim `S(22)`.
  Tekst koji može preći u novi red ide u `WrapLabel` (sama podesi visinu); raspored koji ne
  stane → scroll (`ScrollHost`, `AutoScrollMinSize`), nikad odsijecanje. Svaki novi prozor s
  fiksnom veličinom: `Ui.FitToScreen(form)` odmah nakon `Size = …` (inače na 150 % ode van ekrana).
  Prije predaje provjeriti harness na 100/150/175 % (vidi §3).
- Hardverske podatke (pogotovo Lenovo/Dell/HP WMI klase) ne izmišljati. Ako nisi siguran u
  ime klase/polja, napravi to kao "best effort" s fallbackom na "Nepoznato".

## 3. Build i pokretanje

```bash
# Windows ili Linux, .NET SDK 8+ (Visual Studio 2022 također radi)
dotnet build -c Release            # → bin/Release/LaptopTester.exe
```
- Na Windowsu: pokreni `bin\Release\LaptopTester.exe` (traži admin preko `app.manifest`,
  `highestAvailable`). Bez admina radi, ali bez SMART-a, TPM-a, BitLockera, skeniranja površine.
- Pakovanje za korisnika: `dist/LaptopTester/` = `LaptopTester.exe` + `PROCITAJ.txt`, zip
  `dist/LaptopTester_vX.Y.Z.zip` (`dist/` nije u gitu). Isto radi CI, vidi "CI i izdanja".

### Testiranje na Linuxu (bez Windowsa)
Na Linuxu se exe može pokrenuti pod **Mono + Xvfb** samo za provjeru UI-a (WMI, kernel32,
Windows dnevnik, baterija itd. tamo ne rade; to je očekivano). Alat je u `tools/ui-harness`:

```bash
dotnet build -c Release                                  # glavni exe
cd tools/ui-harness && dotnet build -c Release -o out    # harness (kopira LaptopTester.exe u out/)
mkdir -p shots
xvfb-run -a -s "-screen 0 1400x900x24" mono out/Harness.exe shots [mod]
```
Harness učitava `LaptopTester.exe` (ili putanju iz `LT_EXE`), ubacuje lažni `HwInfo`
(ThinkPad T15s) i slika ekrane u `shots/`.

**Skaliranje / veličina ekrana** (Mono uvijek javlja 96 DPI, a Xvfb `-dpi`/`Xft.dpi` ne pomažu):
- `LT_SIM_DPI=120|144|168|192` – program se ponaša kao Windows na 125/150/175/200 % (čita ga `Theme.Init`,
  radi i u pravom exe-u, ali je namijenjeno samo za testiranje);
- `H_W`/`H_H` – veličina glavnog prozora (zadano 1320×840); veličinu "ekrana" daje `-screen` u xvfb-run;
- `H_PAGES=1,8` – slikaj samo te stranice; `H_NOFORMS=1` – preskoči test prozore.
Primjer (14" Full HD na 150 %, kao korisnikov ASUS):
`LT_SIM_DPI=144 H_W=1920 H_H=1032 xvfb-run -a -s "-screen 0 1920x1080x24" mono out/Harness.exe shots`.
Minimalni set prije predaje: 100 % 1366×728, 150 % 1920×1032, 175 % 1920×1032, 200 % 2560×1552.
Harness ispisuje `SCALE … FONT …px WINDOW …` (SCALE uključuje automatsko smanjenje, vidi §6).

Modovi:
- *(bez moda)*: sve stranice (`page1..9.png`) i svi test prozori (`test_*.png`);
- `details`: Pregled + prozori detalja pločica; pločice zadaje `H_KEYS=disk,cpu,sec,stab`, a `H_BAD=1` uključuje "loš" scenarij;
- `perf`: kompletna analiza performansi (Brzo, bez GPU-a), ispisuje tekstualni izvještaj;
- `gpu`: pokreće GPU server i ispisuje URL; stranicu otvara `gpu_pw.js` (Playwright + SwiftShader);
- `surface`: skeniranje površine s lažnim diskom; `H_FULL=1` za kompletan način;
- `disp`: test odziva, popravak piksela i test ekrana;
- `label`: generiše `shots/label.html` i ispisuje tekst oglasa;
- `report`: izvještaj;
- `settings`: dijalog Postavke (`settings.png`; harness se poslije ne ugasi sam – timeout je normalan);
- `drivers`: alat Nedostajući drajveri s 12 lažnih uređaja, 6 lažnih Windows Update drajvera
  (sporih 2,5 s, da se vidi pretraga) i lažnim `.inf` fajlovima u `Drajveri/<model>/`
  (`drivers_searching.png`, `drivers.png`, `drivers_sel.png`).
Pomoćne skripte (Node + Playwright, `NODE_PATH=$(npm root -g)`): `html_pw.js <html> <png>`,
`label_pw.js <html> <png>` (barkod se može provjeriti s `pip install zxing-cpp pillow`).
Pod Mono-om su normalne greške: "WMI not implemented", kernel32 P/Invoke, `System.Xml.Linq`, `PowerStatus`.
Slike u `docs/slike/` (za README) su snimci harnessa na `LT_SIM_DPI=144`, `H_W=1920 H_H=1032`, smanjeni
na 1280 px širine. Kad se izgled stranice bitno promijeni, zamijeni odgovarajuću sliku (isto ime).

### Automatske provjere (`checks/`)
`checks/Checks.cs.txt` su provjere bez okvira za testiranje (Codex). Gradi ih
`tools/checks/Checks.csproj` (kompajlira `src/**/*.cs` + `checks/Checks.cs.txt`):
```bash
dotnet build tools/checks/Checks.csproj -c Release   # → tools/checks/bin/Release/Checks.exe
```
Na Windowsu pokreni `tools\checks\bin\Release\Checks.exe` (izlazni kod 0 = sve OK, 1 = prva
neuspjela provjera je na stderr). Alternativa bez SDK-a: `pwsh -File checks\build-local.ps1 -Test`
(Roslyn iz PowerShella, pravi `bin\Checks.exe`). Na Linuxu `xvfb-run -a mono Checks.exe` staje na
"System paths" (nema powershell.exe); za ostatak napravi kopiju u kojoj `Check` ispisuje FAIL umjesto
izuzetka. Pod Mono-om su očekivani padovi samo "System paths", "Disk 4 MiB" (VirtualAlloc) i prozor
baterije (`PowerStatus`). Sve ostalo mora biti OK. Nova funkcija → nova provjera u `Checks.cs.txt`.

### CI i izdanja (`.github/workflows/build.yml`)
Na svaki push na `main` i svaki PR GitHub Actions (windows-latest) provjeri da je verzija ista na
tri mjesta, napravi build `LaptopTester.exe` i `Checks.exe`, pokrene provjere i spremi paket
(exe + PROCITAJ.txt) kao artefakt. **Izdanje:**
1. verzija u `src/Program.cs`, `LaptopTester.csproj`, `app.manifest` (`X.Y.Z.0`);
2. `PROCITAJ.txt` (NOVO U X.Y.Z) i `CHANGELOG.md` (`## [X.Y.Z] - datum`, napomene izdanja se uzimaju
   odatle);
3. commit, `git tag vX.Y.Z`, `git push origin main --tags` → CI kreira Release sa
   `LaptopTester_vX.Y.Z.zip` i SHA-256 exe-a. Tag koji se ne poklapa s verzijom ruši build.
`.gitattributes`: u repozitoriju je LF; `PROCITAJ.txt` i `*.ps1` se na disku pišu s CRLF.

## 4. Arhitektura (src/)

| Fajl | Šta radi |
|---|---|
| `Program.cs` | `Main`, `Program.Version`, `AppPaths` (putanje pored exe-a), `Settings` (LaptopTester.ini), `Log`, `App` (globalno stanje: `App.Hw`, `App.Results`, `App.Meta`, `App.Main`, `Launch`, `Copy`, `IsAdmin`, `RestartAsAdmin`) |
| `MainForm.cs` | Glavni prozor, bočni meni, `Page` bazna klasa (`OnHwLoaded`, `OnActivated`), `AddPage`, `GoTo<T>()`, `Toast`, prečice (Ctrl+S, F5, Ctrl+1…9), pokretanje `HwCollector` |
| `Native.cs` | P/Invoke (CreateFile/ReadFile/DeviceIoControl, VirtualAlloc, tastatura hook, memorija…) |
| `GlobalUsings.cs` | globalni `using`-i |
| **Ui/** `Theme.cs` | Boje, `Theme.S()` (DPI × zoom skaliranje), `Theme.F()` (svi fontovi), `Theme.LineHeight()`, `Theme.AutoFit` (smanjenje na premalom ekranu), `G` (Segoe Fluent glifovi), `Lvl` (Normal/Good/Warn/Bad/Muted), `Ui` helperi (Lbl, Flow, Text, AddTop/Bottom/Left/Right/Fill, FmtBytes, FmtDisk, FmtSpan), kontrole: `UiButton`/`BtnKind`, `Card`, `ScoreRing`, `Spinner`, `GradientPanel`, `Meter`, `KvList`, `MiniChart`, `NavItem`, `ToastPanel`, `WrapLabel` (labela koja prati visinu teksta), `ScrollHost` (panel sa scrollom i ručnim rasporedom), `Ui.ContentWidth` (širina bez okomite trake) |
| **Hw/** `HwCollector.cs` | Prikupljanje svega (WMI + registar), korak po korak, svaki izolovan; puni `HwInfo` (ključevi + `InfoSection`) i upozorenja |
| `HwInfo.cs` | `HwInfo` (`Get/Set` ključ→vrijednost, `Sections`, `Warnings`, `Disks`, `Batteries`, `Displays`…), `InfoSection`, `DiskData`, `DisplayName` |
| `SecurityProbe.cs` | BIOS lozinke (Lenovo/Dell/HP WMI), Computrace, Autopilot, MDM, Entra ID, lokalni nalozi; stabilnost iz Event Loga (BSOD 1001, WHEA, Kernel-Power 41, disk 7/51/153, NTFS 55, stor 129), minidump, pending reboot, CMOS sat |
| `Smart.cs`, `Battery.cs`, `Audio.cs`, `Wlan.cs`, `Wmi.cs` | SMART/NVMe log, baterija, zvuk (Core Audio), WLAN API, `Wmi`/`Reg`/`Shell` helperi |
| **Pages/** `OverviewPage.cs` | Pregled: hero (model, čipovi, ocjena 0–100), 12 pločica (`StatTile`: cpu, ram, disk, gpu, screen, bat, win, net, dev, sec, stab, tests), detalji na klik, upozorenja; klasa `Vendor` (garancija/drajveri po S/N). Raspored u `ArrangeBody` (`ScrollHost`): 3/4/6 kolona prema prostoru, visina pločica iz `StatTile.MinHeight()/PrefHeight()`, scroll kad ne stane |
| `TestsPage.cs` | Kartice testova, čarobnjak, ručne provjere, `Prompt` dijalog |
| `DiskPage.cs` | SMART kartice, test brzine (`DiskBench`, uklj. USB [USB] s objašnjenjem), dugme za skeniranje površine |
| `BatteryNetworkPages.cs` | Baterija (uživo, graf, powercfg) i Mreža |
| `PerfPage.cs` | UI analize performansi (profil, faze uživo, graf, nalazi, HTML) |
| `SoftwarePage.cs` | Katalog programa (`programi.ini`, winget, msstore, offline folder `Programi\`, Ninite fallback) |
| `ToolsPage.cs` | Servisni alati: `ToolCard` (kartica) + `ButtonGrid` (dugmad u mreži, širina ćelije prema najdužem tekstu, `SharedCell` ista za sve kartice), `MasonryPanel` (kartice u kolone, svaka ide u najkraću kolonu), filter po nazivu; `ShowSettings` (uklj. Veličina prikaza → `Settings.UiZoom`); `CommandRunnerForm` (komanda s izlazom uživo) |
| `DriverTool.cs` | **Nedostajući drajveri**: `DriverScan` (Win32_PnPEntity: greške ≠ 0, osnovni Windows drajver – BasicDisplay/HDAudio, onemogućeni; `Override` za testove), `DriverKnowledge` (HW ID → vrsta, šta je, paket, važnost; PCI/USB/ACPI/HDAUDIO pravila), `UsbDriverIndex` (indeks `.inf` fajlova iz `Drajveri\`), `WuDrivers` (WUA COM kasno vezivanje: pretraga/preuzimanje/instalacija drajvera, `SearchOverride`), `DriverTools` (ime foldera modela, Lenovo System Update / Dell Command Update / HP Image Assistant), `DriverForm` (UI) |
| `OnlineTools.cs` | Pokretač Chris Titus WinUtil: potvrda → `powershell -NoProfile -STA -ExecutionPolicy Bypass -EncodedCommand …` kao admin (isto kao WinUtil-ov vlastiti relaunch; Bypass važi samo za taj proces). Skripta preuzima `christitus.com/win`, rezerva GitHub `releases/latest/download/winutil.ps1`, odbija HTML (`HtmlPattern`) i premale odgovore, pokreće `& ([ScriptBlock]::Create($code))`, a prozor ostaje otvoren s porukom ako nešto pukne |
| `ServiceTools.cs` | Licenca (OEM ključ, changepk, slmgr), instalirani programi, startup, bloatware (Appx), BitLocker, sat, mreža, energija; `ListToolForm` |
| `ReportPage.cs` | Unos meta podataka i spremanje izvještaja |
| **Perf/** `PerfSuite.cs` | Orkestracija faza (sys, idle, cpu, stress, ram, gpu, combo, an) na pozadinskoj niti + monitor uživo |
| `CpuBench.cs` | 5 benchmarka (int, SSE/Vector4, ZIP, AES, sort), mjerenje GHz, `StressUnit` s provjerom rezultata, `CpuLoad` |
| `MemBench.cs` | RAM konfiguracija (WMI), propusnost, latencija (pointer chase), provjera grešaka |
| `GpuBench.cs` + `gpu.html` | Lokalni HTTP server + Edge/Chrome `--app` prozor, WebGL benchmark, VRAM test, hash provjera, hibridna grafika |
| `SysProbe.cs` | Napajanje (powrprof), procesi u pozadini, temperatura, `LoadMeter` |
| `PerfModel.cs` | `Finding`, `FSev`, `PerfProfile`, `PerfResult` |
| `PerfAnalyzer.cs` | Pravila → nalazi na bosanskom (šta znači / šta uraditi), poređenje s istim modelom (`performanse.csv`), tekst i HTML izvještaj |
| `ServiceComparison.cs` | Poređenje prije/poslije servisa za isti S/N (osnova u `.sesije\`, samo potpuna mjerenja) |
| **Report/** `ReportBuilder.cs` | TXT/HTML/JSON izvještaj, `Row()` = kolone inventara, CSV/TSV (zaštita od Excel formula u ćeliji) |
| `CustomerReport.cs` | Sažetak za kupca (A4 HTML, bez internih podataka, licenci i mreže) |
| `Results.cs` | `TestDefs` (13 testova), `TestResults`, `ReportMeta`, `Session` (auto-spremanje po S/N) |
| `LabelBuilder.cs` | `Code128` (SVG barkod), naljepnica 100×62 mm, tekst za oglas (OLX) |
| **Tests/** | `TestFormBase` + test prozori: `KeyboardTest`, `DisplayTest` (+ `DisplayExtras`: ghosting, popravak piksela), `AudioTests`, `TouchpadTest`, `PortsTest`, `SmallTests` (kamera, WiFi…), `SurfaceScan` (mapa blokova) |

## 5. Kako dodati…

- **Novi podatak o hardveru:** u `HwCollector` (ili novi `*Probe.cs` + `Step(...)` u `Collect`)
  → `h.Set("Kljuc", vrijednost)` + red u odgovarajućoj `InfoSection` (`s.Add(naziv, vrijednost, Lvl)`)
  → po potrebi `h.Warnings.Add((Lvl.Warn, "tekst"))`. Ako ide u inventar → `ReportBuilder.Row` + `PROCITAJ.txt`.
- **Novi test:** `TestDef` u `TestResults.Defs` (ključ, naziv, glif, opis, interaktivan) → forma
  koja nasljeđuje `TestFormBase` → mapiranje u `TestsPage.CreateForm`/`Run` → po želji u `WizardOrder`.
  Rezultat: `App.Results.Set(key, TStatus, note, details)`. Napomena: novi test = nova kolona u CSV-u.
- **Nova stranica:** klasa `: Page` → `AddPage("Grupa", "Naziv", G.Glif, new XPage())` u `MainForm`.
- **Novi servisni alat:** statička metoda u `ServiceTools` → stavka u odgovarajućoj `Group(...)` u `ToolsPage`.
  Za komande koristi `CommandRunnerForm.Run(naslov, exe, args)`; za admin `ServiceTools.NeedAdmin`.
- **Novi prepoznati uređaj za drajvere:** pravilo u `DriverKnowledge.Describe` (po PCI/USB vendoru,
  PCI klasi ili ACPI ID-u) → `Set(d, vrsta, važnost 0–2, šta je, paket, kratki naslov)`. Provjera u
  `checks/Checks.cs.txt` (sekcija "Driver:") i u harness modu `drivers`.
- **Novi nalaz u analizi performansi:** pravilo u `PerfAnalyzer.Analyze` → `Finding(sev, oblast, naslov, šta znači, šta uraditi)`.
- **Novi program u katalogu:** podrazumijevana lista u `SwCatalog` (SoftwarePage.cs); format linije
  `Kategorija | Naziv | WingetId[@msstore] | Opis | preseti | detekcija`.

## 6. Zamke (naučeno na teži način)

- **.NET Framework 4.7.2 ≠ moderni .NET:** nema `Vector<T>` (koristi `System.Numerics.Vector4`),
  nema `string.Contains(char)` (koristi `IndexOf`), `record` traži `IsExternalInit` (koristi klasu),
  `IEnumerable.Count` je metoda `Count()`.
- **WinForms docking (`Ui.Add*`):** ranije dodana kontrola je *vanjska*. Redoslijed:
  `AddFill`, pa trake koje trebaju ići preko cijele širine (`AddTop`/`AddBottom`), pa bočni paneli.
- **`Ui.Flow` s `AutoSize=true`** mora imati `AutoSizeMode.GrowAndShrink` (sada je podrazumijevano u `Ui.Flow`),
  inače panel ostane visok 100 px i preklapa druge kontrole.
- **Animacije/fullscreen petlje:** ne praviti beskonačni `BeginInvoke`/`Invalidate` lanac na UI niti
  (izgladni `WM_TIMER`, tajmeri ostatka programa staju). Takt na pozadinskoj niti (`DwmFlush`) → vidi `FullscreenBase`.
- **Dugi poslovi** (WMI, benchmark, skeniranje) idu na pozadinsku nit; UI ažurirati preko `BeginInvoke`.
- **Device putanje** (`\\.\PhysicalDriveN`) otvarati preko `Native.CreateFile` (FileStream ih na .NET Frameworku ne dozvoljava);
  `FILE_FLAG_NO_BUFFERING` traži poravnat bafer → `VirtualAlloc`.
- **Mono** služi samo za screenshotove; nikad ne zaključivati o radu hardverskih funkcija iz Mono-a.
- **Mono `ClientSize` ne oduzima okomitu traku za scroll** (Windows oduzima) → za širinu sadržaja
  u panelima sa scrollom koristi `Ui.ContentWidth(panel)`, inače sadržaj ode ispod trake i pojavi se vodoravni scroll.
- **Skaliranje:** `S()` i fontovi rastu zajedno, ali širina prozora ne – tekst koji na 100 % stane u 2 reda
  na uskom prozoru treba 3–4. Zato nikad fiksna visina za tekst koji se prelama (bio je uzrok odsječenih
  pločica na Pregledu na 14" Full HD/150 %). Kontrola s `MinimumSize` većim od reda mreže prelazi u
  sljedeći red (dugmad u `ButtonGrid` imaju `MinimumSize = Size.Empty`).
- **`Theme.AutoFit`:** ako je radni prostor u logičkim pikselima (rezolucija ÷ DPI ÷ zoom) manji od
  `Theme.DesignW×DesignH` (1180×660), `Scale`/`FontScale` se smanje (najviše na 80 %). Radi samo kad je
  `Settings.UiZoom == 100` (Automatski); ručno odabran zoom se poštuje.
- **WinUtil skripta počinje s `<#`** (blok komentar), ne s BOM-om. Provjera "je li server vratio HTML"
  mora gledati HTML tagove (`OnlineTools.HtmlPattern`), ne samo `<` – u 1.2.0/1.3.0 je zbog toga WinUtil
  uvijek odbijen. Provjera "Launcher HTML guard" u `Checks.cs.txt` to čuva.

## 7. Stanje projekta

### Historija verzija
Detaljno u `CHANGELOG.md`; svaka verzija ima tag `vX.Y.Z` u gitu.
- **1.0.1** (Claude): prva verzija – iščitavanje, testovi, izvještaji, `inventar.csv`.
- **1.1.0** (Claude): kompletan alat, analiza performansi, servisni alati, naljepnica/oglas.
- **1.2.0** (Codex, lokalno): Brzi prijem, profili po modelu (`Profili\`), poređenje prije/poslije
  servisa, izvještaj za kupca, filter servisnih alata, `App.Redact` (OEM ključ samo zadnjih 5 znakova),
  `App.SystemTool`/`App.PowerShell` (apsolutne putanje sistemskih alata), sigurniji DiskBench/TEMP/koš,
  token za GPU server (`/gpu?t=…`, korijen vraća 404), `checks/`.
- **1.3.0** (Claude): spojen 1.2.0 patch, osim MAS pokretača iz `OnlineTools` (Claude ga nije preuzeo);
  alat **Nedostajući drajveri**; `MasonryPanel` u Servisnim alatima; harness mod `drivers`;
  6 novih provjera drajvera u `Checks.cs.txt`.
- **1.3.1** (Claude): čitljivo na svim skaliranjima (sve kroz `Theme.F`, `LT_SIM_DPI` simulacija, Pregled
  s 3/4/6 kolona i scrollom, `WrapLabel`, dinamična zaglavlja test prozora i stranica, `Theme.AutoFit`,
  Postavke → Veličina prikaza); kompaktni Servisni alati (`ToolCard`/`ButtonGrid`/masonry); popravljen
  WinUtil pokretač (lažno odbijanje `<#`, rezervni GitHub izvor, `-STA`, poruke u prozoru); provjere
  "Launcher WinUtil" i "Launcher HTML guard"; `Ui.FitToScreen`; GitHub repozitorij (README, CHANGELOG,
  CI s provjerama i izdanjima, `tools/checks/Checks.csproj`, `docs/slike/`).

### Urađeno (do v1.3.1)
- Iščitavanje konfiguracije + Pregled (ocjena, 12 pločica, detalji, upozorenja), garancija/drajveri po S/N.
- 13 testova (uklj. automatska detekcija portova, čarobnjak, ručne provjere, auto-spremanje sesije).
- Sigurnost i vlasništvo + stabilnost sistema (60 dana).
- Napredna analiza performansi CPU/RAM/GPU s objašnjenjima, HTML izvještajem i poređenjem istog modela.
- Disk: SMART, brzina (uklj. USB 2/3 verdikt), skeniranje površine (samo čitanje).
- Ekran: obrasci boja, svjetlina, test odziva (ghosting), popravak zaglavljenih piksela.
- Programi (winget, preseti, offline USB), servisni alati (licenca, bloatware, startup, BitLocker, sat, mreža…),
  naljepnica s Code128 barkodom, tekst za oglas.
- Izvještaji TXT/HTML/JSON + `inventar.csv`, izvještaj za kupca, `PROCITAJ.txt`.
- Nedostajući drajveri: otkrivanje (greška / osnovni drajver / onemogućen), objašnjenje i važnost,
  instalacija s USB foldera modela, Windows Update-a, proizvoljnog foldera ili alatom proizvođača.

### Nije provjereno na stvarnom Windows laptopu (prioritet za testiranje)
- čitanje temperature (`MSAcpi_ThermalZoneTemperature` / ThermalZoneInformation);
- GPU test u Edge `--app` prozoru (posebno hibridna grafika i `UserGpuPreferences`);
- powrprof API-ji (plan napajanja, maks. stanje procesora, power mode overlay);
- BIOS lozinke i Computrace preko WMI-ja proizvođača (Lenovo/Dell/HP);
- čitanje Windows Event Loga (BSOD/WHEA/disk);
- skeniranje površine na stvarnom disku (`\\.\PhysicalDriveN`), `DwmFlush` takt;
- winget instalacija, uklanjanje Appx paketa, slmgr/changepk tokovi;
- **izgled na pravom Windowsu** na 125/150/175 % (simulirano pod Mono-om; Windows ClearType i
  ComboBox/ListView visine se malo razlikuju) i `Theme.AutoFit` na 1366×768;
- **WinUtil** do kraja (preuzimanje + otvaranje WPF prozora) na Windows PowerShell 5.1;
- **drajveri:** WUA COM pretraga/instalacija (`Microsoft.Update.Session`, `ServerSelection=2`),
  `pnputil /add-driver … /install` i kodovi izlaza (0/3010/259), `/enable-device`, `/scan-devices`,
  CLI Lenovo System Update (`tvsu.exe /CM …`), Dell `dcu-cli.exe /applyUpdates`, HPIA `/Operation:Analyze …`,
  te tačnost `DriverKnowledge` pravila na stvarnim T15s / 5510 / ThinkBook 14 G2 laptopima.

## 8. Ideje za dalje (backlog, nije urađeno)

- **Batch/serija mod:** jedan klik = iščitaj + automatski testovi (disk, perf Brzo, stabilnost) + spremi;
  pregled cijele serije (npr. 50× T15s) s poređenjem i "outlier" komadima.
- **Kontrolna lista po modelu:** profili u `Profili\` već pamte raspored tastature, portove i ručne
  provjere (1.2.0); dalje: očekivana oprema (WWAN, čitač otiska, kamera) prema MTM/SKU.
- **Drajveri:** "zlatni" paket po modelu s potvrđenim verzijama, poređenje verzija instaliranih
  drajvera s USB paketom, BIOS/firmware ažuriranja preko alata proizvođača (samo uz potvrdu).
- **Direktan uvoz u interni sistem** (API/HTTP POST ili dijeljeni folder) — tek kad korisnik da format/API.
- **BIOS ažuriranje i postavke** preko alata proizvođača (Lenovo Thin Installer, Dell Command | Configure, HP BCU) — samo uz potvrdu.
- **Provjera ventilatora** (RPM gdje WMI proizvođača to daje) i baterije pod opterećenjem (pad napona).
- **Test zvučnika mikrofonom** (automatsko mjerenje: pusti ton, snimi, provjeri kanale).
- **Engleska verzija UI-a** (sav tekst je trenutno direktno u kodu, na bosanskom).
- **Digitalni potpis exe-a** (manje SmartScreen/antivirus upozorenja).

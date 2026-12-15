# Historija verzija

Format: najnovija verzija je na vrhu. Uz svaku verziju piše ko ju je radio, a za korisnika su iste izmjene opisane i u `PROCITAJ.txt` (sekcije *NOVO U …*).

## [1.3.1] - 2026-12-15

### Ispravljeno
- **Čitljivo na svim ekranima.** Na laptopima s uvećanim prikazom (npr. 14" Full HD na 150 %) dio teksta na Pregledu bio je odsječen. Sada:
  - Pregled bira 3, 4 ili 6 kolona pločica prema širini. Ako ni tako ne stane, stranica se scrolla.
  - Upute u test prozorima, poruke na stranicama Programi, Mreža i Izvještaj i zaključak analize performansi prelaze u novi red umjesto da se skrate (`WrapLabel`).
  - Naslov i opis stranice više ne idu ispod dugmadi Osvježi/Spremi.
  - Veći prozori (Nedostajući drajveri, skeniranje površine, liste…) se ne otvaraju veći od ekrana (`Ui.FitToScreen`).
  - Na grafikonima baterije se oznake osa više ne preklapaju.
- **Chris Titus WinUtil se nije pokretao.** Provjera "da li je server vratio web stranicu" odbijala je pravu skriptu, jer ona počinje s `<#`. Sada:
  - preuzima se s christitus.com/win, a rezerva je zvanično GitHub izdanje;
  - PowerShell prozor ostaje otvoren i ispiše razlog ako nešto ne uspije;
  - pokreće se kao administrator, s `-ExecutionPolicy Bypass` samo za taj prozor.

### Dodano
- Na premalom ekranu (npr. 1366×768 na 125 %) program se sam malo smanji (`Theme.AutoFit`).
- **Postavke → Veličina prikaza** (Automatski, 80–150 %), uz ponudu za ponovno pokretanje programa.
- `tools/checks/Checks.csproj`: automatske provjere se grade s `dotnet build`. Dodan je i način `settings` u UI harness.
- GitHub repozitorij: README sa slikama, CHANGELOG, CI (build, provjere, izdanja), šabloni za prijave.

### Promijenjeno
- Servisni alati su kompaktni: dugmad u mreži, kartice jedna do druge bez praznog prostora.
- Testovi: kartice se rastegnu na širinu prozora, a sažetak ide ispod dugmadi kad nema mjesta.
- Programi: kolone liste se prilagođavaju širini, a poruka o winget-u se vidi cijela.
- Iz `AGENTS.md` i `PROCITAJ.txt` uklonjena su pravila o MAS pokretaču koja je dodao Claude.

*Rad: Claude*

## [1.3.0] - 2026-12-15

### Dodano
- **Nedostajući drajveri** (Servisni alati → Drajveri; također s pločica Uređaji i Grafika, iz Brzog prijema i dvoklikom na upozorenje):
  - pronalazi uređaje bez drajvera ili s greškom, uređaje s osnovnim Windows drajverom i onemogućene uređaje;
  - za svaki objasni šta je, koliko je bitan (Bitno / Preporučeno / Opcionalno) i koji paket ga rješava;
  - izvori za instalaciju: USB `Drajveri\<model>`, Windows Update (samo drajveri), folder s `.inf` fajlovima, alat proizvođača (Lenovo System Update, Dell Command Update, HP Image Assistant), katalog po HW ID-u;
  - "Instaliraj označeno" sve uradi odjednom, ponovo skenira i ponudi restart.
- **Bulk tok za drajvere:** na prvom laptopu serije izvezete drajvere na USB, a na ostalim komadima ih alat sam prepozna i označi.

### Promijenjeno
- Servisni alati: kartice se slažu u kolone (masonry), grupa Drajveri je prva.
- Spojene izmjene iz 1.2.0 (Codex), osim MAS pokretača.

*Rad: Claude*

## [1.2.0] - 2026-12-15

### Dodano
- **Pregled → Brzi prijem:** baterija, diskovi, drajveri, tragovi upravljanja, upozorenja i preostale provjere na jednom mjestu.
- **Profili po modelu** (`Profili\`): raspored tastature, portovi i ručne provjere se pamte po proizvođaču i modelu.
- **Performanse → Nalazi:** poređenje prije/poslije servisa za isti S/N, model i CPU (bodovi, temperatura, pad takta, greške).
- **Izvještaj → Za kupca (HTML):** A4 sažetak bez internih podataka, spreman za štampu ili PDF.
- Servisni alati: pretraga po nazivu i grupi (Esc briše), oznaka ↗ za akcije koje koriste internet, putanja izvještaja u statusnoj traci.
- **Vanjski alati:** Chris Titus Tech WinUtil.
- `checks/Checks.cs.txt` i `checks/build-local.ps1`: automatske provjere.

### Sigurnost
- Novi izvještaji prikazuju samo zadnjih pet znakova OEM ključa.
- Test diska koristi vlastiti fajl.
- Čišćenje TEMP-a traži potvrdu, preskače linkove i čuva fajlove mijenjane u zadnja 24 sata. Pražnjenje koša traži zasebnu potvrdu.

*Rad: OpenAI Codex (lokalno). Ova verzija nije izdana kao poseban `.exe`.*

## [1.1.0] - 2026-12-14

### Dodano
- **Novi izgled:** pregled s ocjenom stanja (0–100) i 12 pločica, a klik otvara detalje komponente.
- **Performanse i stres:**
  - benchmark procesora;
  - dugotrajno opterećenje s provjerom grešaka u računanju;
  - RAM (propusnost, latencija, kanali);
  - WebGL test grafike, hlađenje i napajanje;
  - objašnjenje svakog nalaza, HTML izvještaj i poređenje s istim modelom (`performanse.csv`).
- **Sigurnost i vlasništvo:** BIOS lozinka, Windows Autopilot, Intune/MDM, Entra ID, Computrace/Absolute, BitLocker, lokalni nalozi.
- **Stabilnost sistema** (60 dana): BSOD s objašnjenjem koda, WHEA, neočekivana gašenja, greške diska.
- **Programi:** winget katalog (`programi.ini`), preseti, instalacija s USB-a bez interneta, Ninite.
- **Servisni alati:** aktivacija ključem iz BIOS-a, deinstalacija, programi pri pokretanju, bloatware, BitLocker, sat, reset mreže, naljepnica s barkodom S/N, tekst za oglas.
- **Disk:** skeniranje površine (samo čitanje) i test brzine USB stickova (USB 2.0 / USB 3).
- **Ekran:** test odziva (ghosting) i popravak zaglavljenih piksela.
- Testovi Procesor, RAM i Grafika (GPU), ukupno 13 testova.

*Rad: Claude*

## [1.0.1] - 2026-12-14

Prva verzija.

- Jedan prenosivi `.exe` (.NET Framework 4.7.2) koji radi direktno s USB-a i traži administratorska prava.
- **Pregled:**
  - proizvođač, model, MTM/SKU, S/N, BIOS, UEFI/Secure Boot/TPM;
  - CPU, RAM (moduli, lemljeno/slotovi), disk i SMART, grafika;
  - ekran (panel iz EDID-a), baterija, mreža, kamera, čitač otiska;
  - Windows i aktivacija, OEM ključ, uređaji bez drajvera;
  - klik na pločicu otvara detalje.
- **Testovi:** tastatura, ekran, zvučnici, mikrofon, touchpad, kamera, portovi, baterija/punjač, WiFi/BT, disk, uz čarobnjak i ručne provjere (✔ / ✖ / N/A).
- **Izvještaji:** TXT/HTML/JSON i jedan red po laptopu u `Izvjestaji\inventar.csv`.
- Automatsko čuvanje sesije po serijskom broju, s nastavkom nakon restarta (do 14 dana).
- Izvoz drajvera po modelu u `Drajveri\`.

*Rad: Claude*

[1.3.1]: https://github.com/ynkz96/LaptopTester/compare/v1.3.0...v1.3.1
[1.3.0]: https://github.com/ynkz96/LaptopTester/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/ynkz96/LaptopTester/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/ynkz96/LaptopTester/compare/v1.0.1...v1.1.0
[1.0.1]: https://github.com/ynkz96/LaptopTester/releases/tag/v1.0.1

namespace LaptopTester;

/// <summary>Interaktivni alati. Izvori su fiksni, bez putanja ili argumenata iz INI fajla.</summary>
static class OnlineTools
{
    public enum Tool { WinUtil, Mas }

    /// <summary>Službeni izvori, redom: kratki link autora pa direktno zadnje izdanje na GitHubu
    /// (isti URL koji WinUtil sam koristi kad se ponovo pokreće kao administrator).</summary>
    internal static string[] Sources(Tool tool) => tool switch
    {
        Tool.Mas => new[] { "https://get.activated.win" },
        Tool.WinUtil => new[] { "https://christitus.com/win", "https://github.com/ChrisTitusTech/winutil/releases/latest/download/winutil.ps1" },
        _ => throw new ArgumentOutOfRangeException(nameof(tool))
    };

    /// <summary>Prepoznaje HTML stranicu (greška servera, prijava na WiFi mreži hotela i sl.).
    /// Prava skripta počinje komentarom "&lt;#", pa samo znak "&lt;" nije dovoljan dokaz.</summary>
    internal const string HtmlPattern = @"^\s*<(!doctype|html|head|body|\?xml)\b";

    /// <summary>Tekst po kojem se prepoznaje da je preuzeta baš WinUtil skripta.</summary>
    internal const string Marker = "winutil";

    /// <summary>PowerShell kod koji preuzme skriptu i pokrene je. Preuzima bajte i dekodira ih kao UTF-8
    /// (Windows PowerShell 5.1 bi bez charseta pogrešno dekodirao znakove poput "—"), provjerava da je
    /// stigla skripta, pa je pokreće kao ScriptBlock – isto kao službeni WinUtil bootstrap.</summary>
    internal static string Script(Tool tool)
    {
        string urls = string.Join(",", Sources(tool).Select(u => "'" + u + "'"));
        if (tool == Tool.Mas)
            return string.Join("\n", new[]
            {
                "$Host.UI.RawUI.WindowTitle = 'LaptopTester - Massgrave (MAS)'",
                "try {",
                "  [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12",
                "  $code = Invoke-RestMethod -UseBasicParsing -Uri " + urls + " -TimeoutSec 60 -ErrorAction Stop",
                "  if ($code -isnot [string] -or [string]::IsNullOrWhiteSpace($code) -or $code -match '" + HtmlPattern + "') { throw 'Neocekivan odgovor servera.' }",
                "  & ([ScriptBlock]::Create($code))",
                "} catch {",
                "  Write-Host ('Massgrave: ' + $_.Exception.Message) -ForegroundColor Red",
                "  Read-Host 'Enter za izlaz' | Out-Null; exit 1",
                "}"
            });
        return string.Join("\n", new[]
        {
            "$Host.UI.RawUI.WindowTitle = 'LaptopTester - Chris Titus WinUtil'",
            "try { [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12 } catch { }",
            "$code = $null",
            "foreach ($u in @(" + urls + ")) {",
            "  try {",
            "    Write-Host ('Preuzimam WinUtil: ' + $u)",
            "    $wc = New-Object Net.WebClient",
            "    $wc.Headers['User-Agent'] = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) WindowsPowerShell/5.1'",
            "    $t = [Text.Encoding]::UTF8.GetString($wc.DownloadData($u)).TrimStart([char]0xFEFF)",
            "    if ($t -match '" + HtmlPattern + "') { throw 'Server je vratio web stranicu umjesto skripte (prijava na mrezu, blokada ili greska servera).' }",
            "    if ($t.Length -lt 10000 -or $t.IndexOf('" + Marker + "', [StringComparison]::OrdinalIgnoreCase) -lt 0) { throw 'Preuzeti sadrzaj nije WinUtil skripta.' }",
            "    $code = $t; break",
            "  } catch { Write-Host ('  Nije uspjelo: ' + $_.Exception.Message) -ForegroundColor Yellow }",
            "}",
            "if (-not $code) {",
            "  Write-Host ''",
            "  Write-Host 'WinUtil nije preuzet. Provjerite internet (i da antivirus ili firewall ne blokira PowerShell).' -ForegroundColor Red",
            "  Read-Host 'Enter za izlaz' | Out-Null; exit 1",
            "}",
            "Write-Host 'Pokrecem WinUtil (prozor se otvara za nekoliko sekundi)...' -ForegroundColor Green",
            "try { & ([ScriptBlock]::Create($code)) }",
            "catch {",
            "  Write-Host ''",
            "  Write-Host ('WinUtil je prijavio gresku: ' + $_.Exception.Message) -ForegroundColor Red",
            "  Read-Host 'Enter za izlaz' | Out-Null; exit 1",
            "}",
        });
    }

    /// <summary>Kod ide kao -EncodedCommand (UTF-16LE, base64): nema problema s navodnicima ni znakom $ u komandnoj liniji.
    /// -STA jer WinUtil koristi WPF prozor; -ExecutionPolicy Bypass važi samo za ovaj proces (isto radi i sam WinUtil
    /// kad se ponovo pokreće kao administrator) – politika postavljena preko Group Policy-ja i dalje ima prednost.</summary>
    internal static ProcessStartInfo StartInfo(Tool tool)
    {
        if (tool == Tool.Mas)
            return new ProcessStartInfo(App.PowerShell, "-NoLogo -NoProfile -Command \"" + Script(tool) + "\"")
            {
                UseShellExecute = true, Verb = "runas", WorkingDirectory = Environment.SystemDirectory,
                WindowStyle = ProcessWindowStyle.Normal
            };
        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(Script(tool)));
        return new ProcessStartInfo(App.PowerShell, "-NoLogo -NoProfile -STA -ExecutionPolicy Bypass -EncodedCommand " + encoded)
        {
            UseShellExecute = true, Verb = "runas", WorkingDirectory = Environment.SystemDirectory,
            WindowStyle = ProcessWindowStyle.Normal
        };
    }

    public static void Open(Tool tool)
    {
        bool mas = tool == Tool.Mas;
        string title = mas ? "Massgrave • Microsoft Activation Scripts" : "Chris Titus Tech • WinUtil";
        string purpose = mas ? "Windows i Office • Koristite samo na uređajima s odgovarajućom licencom."
                             : "Instalacije, podešavanja i popravke Windowsa. Provjerite odabrane promjene u WinUtilu.";
        string prompt = purpose + "\n\nIzvor skripte\n" + string.Join("\n", Sources(tool)) +
            "\n\nPowerShell će preuzeti i pokrenuti trenutnu verziju s administratorskim pravima. " +
            "Sadržaj se može promijeniti i LaptopTester ne provjerava potpis skripte. Potreban je internet.\n\nOtvoriti alat?";
        if (MessageBox.Show(App.Main, prompt, title, MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try
        {
            using var process = Process.Start(StartInfo(tool));
            App.Main?.Toast(mas ? "Nakon aktivacije pritisnite F5 za provjeru Windowsa." : "WinUtil se preuzima u PowerShell prozoru i otvara za 5–20 sekundi.");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        { App.Main?.Toast("Pokretanje je otkazano."); }
        catch (Exception ex)
        {
            Log.Write(title + ": " + ex.Message);
            MessageBox.Show(App.Main, "Pokretanje nije uspjelo.\n" + ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}

namespace LaptopTester;

/// <summary>Interaktivni alati. Izvori su fiksni, bez putanja ili argumenata iz INI fajla.</summary>
static class OnlineTools
{
    public enum Tool { Mas, WinUtil }

    static string Source(Tool tool) => tool switch
    {
        Tool.Mas => "https://get.activated.win",
        Tool.WinUtil => "https://christitus.com/win",
        _ => throw new ArgumentOutOfRangeException(nameof(tool))
    };

    internal static ProcessStartInfo StartInfo(Tool tool)
    {
        string script =
            "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; " +
            "try { $code = Invoke-RestMethod -UseBasicParsing -Uri '" + Source(tool) + "' -TimeoutSec 60 -ErrorAction Stop; " +
            "if ($code -isnot [string] -or [string]::IsNullOrWhiteSpace($code) -or $code.TrimStart().StartsWith('<')) { throw 'Neocekivan odgovor servera.' }; " +
            "Invoke-Expression $code } catch { Write-Host $_.Exception.Message -ForegroundColor Red; " +
            "Read-Host 'Provjerite vezu i dostupnost alata. Enter za izlaz'; exit 1 }";
        return new ProcessStartInfo(App.PowerShell, "-NoLogo -NoProfile -Command \"" + script + "\"")
        {
            UseShellExecute = true, Verb = "runas", WorkingDirectory = Environment.SystemDirectory,
            WindowStyle = ProcessWindowStyle.Normal
        };
    }

    public static void Open(Tool tool)
    {
        bool mas = tool == Tool.Mas;
        string title = mas ? "Massgrave • Microsoft Activation Scripts" : "Chris Titus Tech • WinUtil";
        string purpose = mas ? "Windows i Office • Koristite samo na uređajima s odgovarajućom licencom. Alat ne daje licencu."
                             : "Instalacije, podešavanja i popravke Windowsa. Provjerite odabrane promjene u WinUtilu.";
        string prompt = purpose + "\n\nIzvor skripte\n" + Source(tool) +
            "\n\nPowerShell će preuzeti i pokrenuti trenutnu verziju s administratorskim pravima. " +
            "Sadržaj se može promijeniti i LaptopTester ne provjerava potpis skripte. Potreban je internet.\n\nOtvoriti alat?";
        if (MessageBox.Show(App.Main, prompt, title, MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try
        {
            using var process = Process.Start(StartInfo(tool));
            App.Main?.Toast(mas ? "Nakon zatvaranja alata pritisnite F5 za provjeru Windowsa." : "Provjerite WinUtil u zasebnom prozoru.");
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

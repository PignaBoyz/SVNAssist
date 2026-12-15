using System.Diagnostics;

namespace SVNAssist.Services;

/// <summary>Comandi interattivi che SVNAssist sa lanciare in una finestra console visibile.</summary>
internal enum ConsoleCommand
{
    /// <summary>Installa il client a riga di comando di Subversion (SlikSVN) con winget.</summary>
    InstallSvn,

    /// <summary>Installa GitHub CLI con winget.</summary>
    InstallGitHubCli,

    /// <summary>Login a GitHub con il flusso da browser (nessun prompt da compilare).</summary>
    GitHubLogin,

    /// <summary>Installa Claude Code con lo script ufficiale PowerShell.</summary>
    InstallClaudeCode,

    /// <summary>Avvia <c>claude</c>: al primo avvio chiede il login.</summary>
    ClaudeLogin,

    /// <summary>Scarica Azure CLI (ZIP ufficiale) in una cartella dell'utente: l'MSI di winget chiede l'amministratore.</summary>
    InstallAzureCli,

    /// <summary><c>az login</c>: accesso con l'account aziendale dal browser.</summary>
    AzureLogin,
}

/// <summary>
/// Lancia comandi interattivi (winget, gh, claude, az) in una console visibile, così l'utente
/// non deve aprire un terminale a mano.
/// </summary>
/// <remarks>
/// La riga di comando è costruita solo da costanti (mai da input utente o impostazioni):
/// gli unici valori variabili sono i percorsi di <c>claude.exe</c> e <c>az.cmd</c> trovati sul disco.
/// La costruzione è una funzione pura (<see cref="Build"/>) testabile; <see cref="Launch"/> è minimale.
/// </remarks>
internal static class ConsoleLauncher
{
    /// <summary>
    /// Pacchetto ZIP ufficiale di Microsoft in <see cref="AzureCli.UserFolder"/>, senza amministratore. Si scompatta in una cartella nuova e si sostituisce
    /// quella vecchia solo a estrazione riuscita. tar.exe (di Windows 10+) regge i percorsi lunghi, Expand-Archive no. Niente virgolette doppie: sta dentro -Command "...".
    /// </summary>
    internal const string InstallAzureScript =
        "& { $ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'; " +
        "[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12; [Net.WebRequest]::DefaultWebProxy.Credentials=[Net.CredentialCache]::DefaultNetworkCredentials; " +
        "$r=Join-Path $env:LOCALAPPDATA 'SVNAssist'; $d=Join-Path $r 'az'; $n=Join-Path $r 'az-new'; $z=Join-Path $r 'az.zip'; " +
        "New-Item -ItemType Directory -Force $r | Out-Null; if (Test-Path $n) { Remove-Item $n -Recurse -Force }; New-Item -ItemType Directory $n | Out-Null; " +
        "Write-Host 'Azure CLI: download...'; Invoke-WebRequest -UseBasicParsing https://aka.ms/installazurecliwindowszipx64 -OutFile $z; " +
        "Write-Host 'Azure CLI: unzip...'; & (Join-Path $env:SystemRoot 'System32\\tar.exe') -xf $z -C $n; if ($LASTEXITCODE -ne 0) { throw 'unzip' }; " +
        "if (Test-Path $d) { Remove-Item $d -Recurse -Force }; Move-Item $n $d; Remove-Item $z; & (Join-Path $d 'bin\\az.cmd') version }";

    /// <summary>Costruisce eseguibile e argomenti per il comando richiesto.</summary>
    /// <param name="command">Comando da lanciare.</param>
    /// <param name="claudeExePath">Percorso di <c>claude.exe</c> (solo per <see cref="ConsoleCommand.ClaudeLogin"/>).</param>
    internal static (string FileName, string Arguments) Build(ConsoleCommand command, string? claudeExePath = null)
        => command switch
        {
            // cmd /k lascia la finestra aperta a fine comando: l'utente vede l'esito.
            ConsoleCommand.InstallSvn => ("cmd.exe",
                "/k winget install --id Slik.Subversion -e --accept-package-agreements --accept-source-agreements"),
            ConsoleCommand.InstallGitHubCli => ("cmd.exe",
                "/k winget install --id GitHub.cli -e --accept-package-agreements --accept-source-agreements"),
            ConsoleCommand.GitHubLogin => ("cmd.exe",
                "/k gh auth login --hostname github.com --git-protocol https --web"),
            ConsoleCommand.InstallClaudeCode => ("powershell.exe",
                "-NoExit -Command \"irm https://claude.ai/install.ps1 | iex\""),
            ConsoleCommand.ClaudeLogin => ("cmd.exe",
                string.IsNullOrWhiteSpace(claudeExePath) ? "/k claude" : $"/k \"\"{claudeExePath}\"\""),
            ConsoleCommand.InstallAzureCli => ("powershell.exe", $"-NoProfile -NoExit -Command \"{InstallAzureScript}\""),
            ConsoleCommand.AzureLogin => ("cmd.exe", $"/k {AzureCli.Command("login --allow-no-subscriptions")}"),
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };

    /// <summary>
    /// Riga di comando da scrivere in un terminale dell'host (<c>IHost.RunInTerminalAsync</c>), sintassi PowerShell
    /// (il terminale di Visual Studio): niente <c>cmd /k</c>, il terminale resta aperto da solo.
    /// </summary>
    internal static string ShellCommand(ConsoleCommand command, string? claudeExePath = null)
        => command switch
        {
            ConsoleCommand.InstallSvn => "winget install --id Slik.Subversion -e --accept-package-agreements --accept-source-agreements",
            ConsoleCommand.InstallGitHubCli => "winget install --id GitHub.cli -e --accept-package-agreements --accept-source-agreements",
            ConsoleCommand.GitHubLogin => "gh auth login --hostname github.com --git-protocol https --web",
            ConsoleCommand.InstallClaudeCode => "irm https://claude.ai/install.ps1 | iex",
            ConsoleCommand.ClaudeLogin => string.IsNullOrWhiteSpace(claudeExePath) ? "claude" : $"& \"{claudeExePath}\"",
            ConsoleCommand.InstallAzureCli => InstallAzureScript,
            ConsoleCommand.AzureLogin => "az login --allow-no-subscriptions",
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };

    /// <summary>Avvia il comando in una finestra visibile. <c>false</c> se non è stato possibile avviarla.</summary>
    internal static bool Launch(ConsoleCommand command, string? claudeExePath = null)
    {
        try
        {
            SVNAssist.Rpc.PathRefresh.Refresh();   // la console eredita il PATH: dopo un'installazione deve conoscere il programma nuovo (az, gh, claude)
            var (file, args) = Build(command, claudeExePath);
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = file,
                Arguments = args,
                UseShellExecute = true,
            });
            return process is not null;
        }
        catch
        {
            return false;
        }
    }
}

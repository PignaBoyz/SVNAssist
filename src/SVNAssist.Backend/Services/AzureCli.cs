using System.IO;

namespace SVNAssist.Services;

/// <summary>Dove sta Azure CLI: installata (PATH) o nella cartella dell'utente (<see cref="UserFolder"/>), per chi non e' amministratore del PC.</summary>
internal static class AzureCli
{
    internal static string UserFolder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SVNAssist", "az");

    /// <summary>Riga da dare a <c>cmd /c</c> o <c>/k</c>. Senza Azure CLI resta <c>az ...</c>: l'errore di cmd si traduce in "non installato".</summary>
    internal static string Command(string arguments, string? userFolder = null)
    {
        var local = Path.Combine(userFolder ?? UserFolder, "bin", "az.cmd");
        // virgolette doppie: cmd toglie la prima e l'ultima della riga
        return SvnLocator.FindExecutable("az.cmd") is null && File.Exists(local) ? $"\"\"{local}\" {arguments}\"" : "az " + arguments;
    }
}

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Moteur;

namespace Editeur;

static class Programme
{
    static async Task<int> Main(string[] args)
    {
        string? Valeur(string nom) => Array.IndexOf(args, nom) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;
        string page = Liaison.Page(Valeur("--page"));
        MiseAJour.Reprendre();
        if (!Liaison.Commencer(page)) return 0; // déjà ouvert : l'autre fenêtre a reçu la page
        Liaison.Noter();
        try
        {
            var archives = new Archives(Path.Combine(AppContext.BaseDirectory, "donnees"));
            var noms = LireNoms(archives);
            var catalogue = Catalogue.Lire(LireMoteur(archives, "objets.json"), Progression.Lire(LireMoteur(archives, "progression.json")));
            // --dossier désigne un dossier de sauvegardes (st_…), le moteur attend celui qui les contient.
            string racine = Valeur("--dossier") is { } d ? Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(d)))! : Parties.RacineParDefaut;
            string? copies = Valeur("--copies");
            var reglages = new Reglages(copies != null ? Path.GetDirectoryName(Path.GetFullPath(copies))! : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StarwrightV2", "Réglages"));
            // La V1 garde ses réglages à côté de ses copies de sécurité.
            if (Environment.GetEnvironmentVariable("EDITEUR_ESSAI_V1") is { } v1) reglages.ReprendreV1(v1);
            else if (copies == null) reglages.ReprendreV1(Path.GetDirectoryName(Copies.RacineParDefaut)!);
            // Après une mise à jour, l'ancienne version (V1 comprise) donne son port et sa clé : sa fenêtre n'a plus qu'à se recharger.
            string cle = Environment.GetEnvironmentVariable("EDITEUR_CLE") is { Length: >= 20 and <= 128 } c && c.All(char.IsAsciiLetterOrDigit) ? c : RandomNumberGenerator.GetHexString(48);

            var serveur = new Serveur(archives, new Partages(racine, copies ?? Copies.RacineParDefaut, noms, catalogue, reglages), reglages, cle, args);
            int port = await serveur.Demarrer(int.TryParse(Valeur("--port"), out int p) ? p : 0);
            string url = $"http://127.0.0.1:{port}/#{cle}" + (page != "" ? "," + page : "");
            Console.WriteLine(url);

            bool fenetre = !args.Contains("--sans-fenetre");
            if (fenetre) Montrer(url, serveur.Arreter);
            await serveur.Attendre(rester: args.Contains("--rester"));
#if FENETRE
            Fenetre.Fermer();
#endif
            Environment.Exit(0); // rien ne doit garder le port : une nouvelle version l'attend peut-être
            return 0;
        }
        catch (Exception e) when (e is Refus or ErreurSauvegarde or IOException or UnauthorizedAccessException)
        {
            Prevenir(e.Message);
            return 1;
        }
    }

    static byte[] LireMoteur(Archives archives, string nom) =>
        (archives.Lire("moteur/" + nom) ?? throw new Refus("Le fichier « donnees/moteur.zip » est absent ou incomplet.")).Octets;

    static TableNoms LireNoms(Archives archives)
    {
        using var j = JsonDocument.Parse(LireMoteur(archives, "mapping.json"));
        return new TableNoms(j.RootElement.GetProperty("Mapping").EnumerateArray().Select(e => (e.GetProperty("Key").GetString()!, e.GetProperty("Value").GetString()!)).ToList());
    }

    /// <summary>Notre fenêtre si WebView2 est là, sinon Edge, sinon le navigateur du joueur.</summary>
    static void Montrer(string url, Action fermee)
    {
#if FENETRE
        if (Fenetre.Ouvrir(url, fermee)) return;
        try { Process.Start(new ProcessStartInfo("msedge.exe", $"--app=\"{url}\"") { UseShellExecute = true })?.Dispose(); return; }
        catch (System.ComponentModel.Win32Exception) { }
#endif
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); } catch (System.ComponentModel.Win32Exception) { }
    }

    static void Prevenir(string message)
    {
        Console.Error.WriteLine(message);
#if FENETRE
        MessageBoxW(0, message, "Starwright", 0x30);
#endif
    }
#if FENETRE
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int MessageBoxW(IntPtr h, string texte, string titre, uint genre);
#endif
}

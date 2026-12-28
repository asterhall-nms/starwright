using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;

namespace Editeur;

// NMSE: this only links the editor to my other tools. You can leave this file out.
/// <summary>
/// La liaison avec les autres outils de la suite. Au démarrage, chacun note où il se trouve dans un petit fichier d'un dossier commun ;
/// les autres n'ont plus qu'à le lire. Les fichiers portent le rôle des outils, pas leur nom ni celui de leur programme, qui peuvent changer.
/// </summary>
static class Liaison
{
    const string Moi = "save-editor.txt";
    static readonly Dictionary<string, string> Noms = new() { ["launcher"] = "Asterhall", ["mod-settings"] = "Startuner", ["companion"] = "Stardex" };
    static readonly Dictionary<string, DateTime> lances = [];

    /// <summary>Commun à toute la suite : ne pas le renommer. Hors de Windows, seulement pour les essais.</summary>
    static string? Dossier => OperatingSystem.IsWindows() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NMS Tools") : Environment.GetEnvironmentVariable("EDITEUR_ESSAI_LIAISON");

    public static void Noter()
    {
        if (Dossier is not { Length: > 0 } d || Environment.ProcessPath is not { } moi) return;
        try { Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, Moi), moi); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Le programme d'un outil, s'il est toujours là où il l'a noté.</summary>
    static string? Trouver(string role)
    {
        try
        {
            if (!Noms.ContainsKey(role)) throw new Refus("Outil inconnu.");
            if (Dossier is not { Length: > 0 } d || Path.Combine(d, role + ".txt") is var f && !File.Exists(f)) return null;
            string exe = File.ReadAllText(f, Encoding.UTF8).Trim();
            return Path.IsPathFullyQualified(exe) && exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(exe) ? exe : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Ce que la page montre de la suite : les outils présents, et, si Asterhall en fait partie, le profil qu'il range (docs/PROFIL.md de son dépôt).</summary>
    public static JsonObject Suite()
    {
        var o = new JsonObject(); foreach (var r in Noms.Keys) o[r] = Trouver(r) != null;
        string pseudo = ""; int version = 0;
        try
        {
            if (Trouver("launcher") != null && Dossier is { Length: > 0 } d && Path.Combine(d, "profil.json") is var f && File.Exists(f) && new FileInfo(f).Length < 1 << 16 && JsonNode.Parse(File.ReadAllText(f)) is JsonObject p && (int?)p["format"] == 1)
            { pseudo = (string?)p["pseudo"] ?? ""; version = (int?)p["version"] ?? 0; if (pseudo.Length > 200) pseudo = ""; }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or FormatException) { pseudo = ""; }
        return new() { ["outils"] = o, ["pseudo"] = pseudo, ["version"] = version };
    }
    public static byte[]? Avatar()
    {
        try { return Dossier is { Length: > 0 } d && new FileInfo(Path.Combine(d, "avatar.png")) is { Exists: true, Length: < 4 << 20 } f ? File.ReadAllBytes(f.FullName) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Propose une apparence à Asterhall, qui en fait l'avatar du joueur. La sauvegarde n'est pas touchée.</summary>
    public static void Proposer(string apparence)
    {
        if (Dossier is not { Length: > 0 } d || Trouver("launcher") == null) throw new Refus("Asterhall est introuvable. Ouvre-le une fois, puis réessaie.");
        // Écrit à côté, puis renommé : Asterhall ne lit jamais un fichier à moitié écrit.
        string f = Path.Combine(d, "avatar-propose.json"), n = f + ".neuf"; File.WriteAllText(n, "{\"format\":1,\"de\":\"Starwright\",\"apparence\":" + apparence + "}"); File.Move(n, f, true);
    }

    /// <summary>Ramène l'outil devant s'il est ouvert, le lance sinon. Rend « devant », « lance » ou « absent ».</summary>
    public static string Ouvrir(string role, string page = "")
    {
        if (Trouver(role) is not { } exe) return "absent";
        // Avec une page, on relance toujours : l'outil déjà ouvert la reçoit et passe devant tout seul.
        if (page == "" && OperatingSystem.IsWindows() && Montrer(exe)) return "devant";
        if (page == "" && DateTime.UtcNow - lances.GetValueOrDefault(role) < TimeSpan.FromSeconds(8)) return "lance"; // il est en train de s'ouvrir
        var p = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! };
        if (page != "") { p.ArgumentList.Add("--page"); p.ArgumentList.Add(page); }
        foreach (var k in p.Environment.Keys.Where(k => k.StartsWith("EDITEUR_", StringComparison.OrdinalIgnoreCase)).ToList()) p.Environment.Remove(k); // nos variables de redémarrage ne le regardent pas
        try { Process.Start(p)?.Dispose(); } catch (System.ComponentModel.Win32Exception e) { throw new Refus($"Windows n'a pas pu ouvrir {Noms[role]}. (" + e.Message + ")"); }
        lances[role] = DateTime.UtcNow; return "lance";
    }

    // --- « --page apparence » : un autre outil demande une page ----------------------
    // Le premier éditeur ouvert tient ce fichier. Un éditeur lancé avec une page la lui passe, puis s'arrête ; lancé sans page, il s'ouvre comme toujours.
    static string Coin => Environment.GetEnvironmentVariable("EDITEUR_ESSAI_DOSSIER") is { Length: > 0 } e ? e : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EditeurSauvegardeNMS");
    static string Demande => Path.Combine(Coin, "demande.txt");
    static FileStream? seul;
    static readonly string[] Pages = ["accueil", "vaisseaux", "outils", "cherche", "build", "buildo", "fregates", "escadron", "avoir", "savoirs", "compagnons", "colonies", "voyages", "missions", "etapes", "recompenses", "apparence", "copies", "version", "apropos"];
    public static string Page(string? p) => p != null && Pages.Contains(p) ? p : "";

    /// <summary>Faux quand un éditeur déjà ouvert a reçu la page : il n'y a plus qu'à s'arrêter.</summary>
    public static bool Commencer(string page)
    {
        try { Directory.CreateDirectory(Coin); seul = new FileStream(Path.Combine(Coin, "ouvert"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); File.Delete(Demande); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (seul != null || page == "") return true;
            try { if (OperatingSystem.IsWindows()) AllowSetForegroundWindow(-1); File.WriteAllText(Demande + ".neuf", page); File.Move(Demande + ".neuf", Demande, true); return false; } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { return true; }
        }
    }
    /// <summary>La page demandée depuis le dernier passage, une seule fois.</summary>
    public static string Prendre()
    {
        if (seul == null) return "";
        try { if (!File.Exists(Demande)) return ""; string p = File.ReadAllText(Demande).Trim(); File.Delete(Demande); return Page(p); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }

    static bool Montrer(string exe)
    {
        bool trouve = false;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            using (p)
                try
                {
                    if (trouve || p.MainWindowHandle is var h && h == 0 || !string.Equals(p.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase)) continue;
                    if (IsIconic(h)) ShowWindowAsync(h, 9);
                    SetForegroundWindow(h); trouve = true;
                }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { } // fermé entre-temps
        return trouve;
    }
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processus);
}

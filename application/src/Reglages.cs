using System.Text.Json;
using System.Text.Json.Nodes;

namespace Editeur;

/// <summary>Les préférences de l'interface, une par fichier. Aucune ne touche une sauvegarde.</summary>
sealed class Reglages(string dossier)
{
    static readonly string[] Memoires = ["raccourcis", "favoris", "conseils", "bilan", "bandeau"];
    readonly Lock _verrou = new();

    /// <summary>
    /// Au premier lancement, copie les préférences de la V1. Ses fichiers ne sont jamais modifiés, un réglage déjà fait ici
    /// n'est jamais remplacé, et la reprise n'a lieu qu'une fois : ce que le joueur retire ensuite ne revient pas.
    /// </summary>
    public void ReprendreV1(string dossierV1)
    {
        const string Temoin = "repris-de-la-v1.txt";
        if (File.Exists(Chemin(Temoin)) || !Directory.Exists(dossierV1) || Path.GetFullPath(dossierV1) == Path.GetFullPath(dossier)) return;
        try
        {
            Directory.CreateDirectory(dossier);
            foreach (string nom in (string[])["langue.txt", "theme.txt", "jeu-ouvert.txt", "apercus.json", .. Memoires.Select(m => m + ".json")])
                if (File.Exists(Path.Combine(dossierV1, nom)) && !File.Exists(Chemin(nom))) File.Copy(Path.Combine(dossierV1, nom), Chemin(nom));
            File.WriteAllText(Chemin(Temoin), "Les réglages de Starwright 1 ont été copiés ici une fois. Ne pas supprimer ce fichier.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // l'application s'ouvre avec ses réglages d'origine, et réessaiera
    }

    string Chemin(string nom) => Path.Combine(dossier, nom);

    string? Lire(string nom)
    {
        lock (_verrou)
            try { return File.Exists(Chemin(nom)) ? File.ReadAllText(Chemin(nom)) : null; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    void Ecrire(string nom, string texte)
    {
        lock (_verrou)
            try
            {
                // Écrit à côté, puis renommé : un arrêt brutal ne laisse jamais un fichier à moitié écrit.
                Directory.CreateDirectory(dossier); File.WriteAllText(Chemin(nom) + ".neuf", texte); File.Move(Chemin(nom) + ".neuf", Chemin(nom), true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new Refus("Windows n'a pas pu garder ce réglage. (" + e.Message + ")"); }
    }

    JsonNode? LireJson(string nom)
    {
        try { return Lire(nom) is { } t ? JsonNode.Parse(t) : null; } catch (JsonException) { return null; }
    }

    /// <summary>« langue » ou « theme » : un mot court, choisi par la page.</summary>
    public string? Mot(string nom) => Lire(nom + ".txt")?.Trim();
    public void Mot(string nom, string valeur)
    {
        if (valeur.Length is 0 or > 20 || !valeur.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')) throw new Refus("Réglage inconnu.");
        Ecrire(nom + ".txt", valeur);
    }

    public JsonNode? Memoire(string nom) => LireJson(Fichier(nom));
    public void Memoire(string nom, JsonNode? valeur) 
    {
        string fichier = Fichier(nom), texte = valeur?.ToJsonString() ?? "null";
        if (texte.Length > 1 << 16) throw new Refus("Ce réglage est trop long pour être gardé.");
        Ecrire(fichier, texte);
    }
    static string Fichier(string nom) => Memoires.Contains(nom) ? nom + ".json" : throw new Refus("Réglage inconnu.");

    /// <summary>Les pièces que le joueur a indiquées pour l'aperçu d'un vaisseau, rangées par numéro d'apparence.</summary>
    public JsonObject Apercus() => LireJson("apercus.json") as JsonObject ?? [];
    public JsonObject Apercu(string graine, JsonArray pieces)
    {
        if (graine.Length is 0 or > 20 || pieces.Count > 10) throw new Refus("Ce numéro d'apparence n'est pas valable.");
        var tout = Apercus(); tout[graine] = pieces.DeepClone(); Ecrire("apercus.json", tout.ToJsonString()); return tout;
    }

    /// <summary>L'option « enregistrer quand le jeu est ouvert » : le fichier est là, ou non.</summary>
    public bool EcranTitre
    {
        get => File.Exists(Chemin("jeu-ouvert.txt"));
        set { if (value) Ecrire("jeu-ouvert.txt", "oui"); else try { File.Delete(Chemin("jeu-ouvert.txt")); } catch (DirectoryNotFoundException) { } }
    }
}

using System.Collections.Frozen;
using System.Text.Json;

namespace Moteur;

/// <summary>
/// Ce que le jeu permet d'apprendre, de débloquer ou de porter, lu dans donnees/progression.json (voir
/// outils/progression.py). Les identifiants y sont écrits sans « ^ ».
/// </summary>
public sealed class Progression
{
    /// <summary>La version des missions que nos étapes décrivent : elles changent de numéro d'une version à l'autre.</summary>
    public required int VersionMissions { get; init; }
    public required FrozenSet<string> Technologies { get; init; }
    public required FrozenSet<string> Plans { get; init; }
    /// <summary>Les plans de la boutique de vif-argent : le jeu les note aussi avec les objets spéciaux.</summary>
    public required FrozenSet<string> Boutique { get; init; }
    public required FrozenSet<string> Recettes { get; init; }
    /// <summary>Chaque groupe de mots, et le rang de son peuple.</summary>
    public required FrozenDictionary<string, int> Mots { get; init; }
    /// <summary>Les étapes qu'on peut passer sans danger, par mission.</summary>
    public required FrozenDictionary<string, FrozenSet<int>> Etapes { get; init; }
    /// <summary>Chaque compteur de la partie : vrai s'il est décimal, faux s'il est entier.</summary>
    public required FrozenDictionary<string, bool> Compteurs { get; init; }
    /// <summary>Par sorte de récompense (s, t, q, a) : son identifiant, puis l'objet reçu.</summary>
    public required FrozenDictionary<string, FrozenDictionary<string, string>> Recompenses { get; init; }
    /// <summary>Les récompenses qui se construisent : le jeu les note aussi avec les plans.</summary>
    public required FrozenSet<string> Constructibles { get; init; }
    public required FrozenSet<string> Peuples { get; init; }
    /// <summary>Chaque pièce d'apparence, et l'objet qui la débloque (vide s'il n'y en a pas).</summary>
    public required FrozenDictionary<string, string> Pieces { get; init; }
    public required FrozenDictionary<string, FrozenSet<string>> Motifs { get; init; }
    /// <summary>« Palette Variante ».</summary>
    public required FrozenSet<string> Couleurs { get; init; }
    /// <summary>Chaque titre, et l'objet qui le débloque (vide s'il n'y en a pas).</summary>
    public required FrozenDictionary<string, string> Titres { get; init; }
    public required FrozenSet<string> Atouts { get; init; }

    public static Progression Lire(string chemin)
    {
        try
        {
            return Lire(File.ReadAllBytes(chemin));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurSauvegarde($"Données de progression illisibles ({chemin}) : {e.Message}");
        }
    }

    public static Progression Lire(byte[] octets)
    {
        try
        {
            using var json = JsonDocument.Parse(octets);
            var racine = json.RootElement;
            FrozenSet<string> Liste(string nom) => Textes(racine.GetProperty(nom));
            return new()
            {
                VersionMissions = racine.GetProperty("version").GetInt32(),
                Technologies = Liste("technologies"),
                Plans = Liste("plans"),
                Boutique = Liste("boutique"),
                Recettes = Liste("recettes"),
                Mots = Table(racine.GetProperty("mots"), m => m.GetInt32()),
                Etapes = Table(racine.GetProperty("etapes"), l => l.EnumerateArray().Select(e => e.GetInt32()).ToFrozenSet()),
                Compteurs = Table(racine.GetProperty("compteurs"), c => c.GetString() == "F"),
                Recompenses = Table(racine.GetProperty("recompenses"), r => Table(r, x => x.GetString()!)),
                Constructibles = Liste("constructibles"),
                Peuples = Liste("peuples"),
                Pieces = Table(racine.GetProperty("pieces"), p => p.GetString()!),
                Motifs = Table(racine.GetProperty("motifs"), Textes),
                Couleurs = Liste("couleurs"),
                Titres = Table(racine.GetProperty("titres"), t => t.GetString()!),
                Atouts = Liste("atouts"),
            };
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new ErreurSauvegarde($"Données de progression illisibles : {e.Message}");
        }
    }

    private static FrozenSet<string> Textes(JsonElement json) => json.EnumerateArray().Select(e => e.GetString()!).ToFrozenSet(StringComparer.Ordinal);

    private static FrozenDictionary<string, T> Table<T>(JsonElement json, Func<JsonElement, T> valeur) =>
        json.EnumerateObject().ToFrozenDictionary(p => p.Name, p => valeur(p.Value), StringComparer.Ordinal);
}

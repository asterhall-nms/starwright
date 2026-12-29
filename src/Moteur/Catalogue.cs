using System.Text.Json;

namespace Moteur;

/// <summary>Sorte d'un objet. Un module est une technologie à rang, dont un numéro fixe les bonus.</summary>
public enum Sorte { Substance, Produit, Technologie, Module }

/// <summary>Un objet du jeu.</summary>
/// <param name="Sorte">Sa sorte.</param>
/// <param name="Nombre">Multiplicateur de pile (-1 : inconnu), ou charge complète d'une technologie.</param>
public sealed record Objet(Sorte Sorte, int Nombre)
{
    public bool EstTechnologie => Sorte is Sorte.Technologie or Sorte.Module;
}

/// <summary>Les objets du jeu et les tailles de pile, lus dans donnees/objets.json (voir outils/catalogue.py).</summary>
public sealed class Catalogue
{
    private const string ReglageParDefaut = "High";
    private const string GroupeParDefaut = "Personal";

    private sealed record Piles(int LimiteSubstance, int LimiteProduit, Dictionary<string, int> Substances, Dictionary<string, int> Produits);

    private readonly Dictionary<string, Objet> _objets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Piles> _piles = new(StringComparer.Ordinal);

    private Catalogue(Progression progression) => Progression = progression;

    /// <summary>Ce que le jeu permet d'apprendre, de débloquer ou de porter.</summary>
    public Progression Progression { get; }

    public static Catalogue Lire(string chemin, Progression progression)
    {
        try
        {
            return Lire(File.ReadAllBytes(chemin), progression);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurSauvegarde($"Liste des objets illisible ({chemin}) : {e.Message}");
        }
    }

    public static Catalogue Lire(byte[] octets, Progression progression)
    {
        try
        {
            using var json = JsonDocument.Parse(octets);
            var catalogue = new Catalogue(progression);
            foreach (var objet in json.RootElement.GetProperty("objets").EnumerateObject())
                catalogue._objets.Add(objet.Name, new Objet(objet.Value[0].GetString() switch
                {
                    "S" => Sorte.Substance,
                    "P" => Sorte.Produit,
                    "T" => Sorte.Technologie,
                    "M" => Sorte.Module,
                    var autre => throw new JsonException($"sorte « {autre} »"),
                }, objet.Value[1].GetInt32()));
            foreach (var reglage in json.RootElement.GetProperty("piles").EnumerateObject())
                catalogue._piles.Add(reglage.Name, new Piles(
                    reglage.Value.GetProperty("SubstanceStackLimit").GetInt32(), reglage.Value.GetProperty("ProductStackLimit").GetInt32(),
                    Groupes(reglage.Value.GetProperty("MaxSubstanceStackSizes")), Groupes(reglage.Value.GetProperty("MaxProductStackSizes"))));
            return catalogue;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new ErreurSauvegarde($"Liste des objets illisible : {e.Message}");
        }
    }

    private static Dictionary<string, int> Groupes(JsonElement json) =>
        json.EnumerateObject().ToDictionary(g => g.Name, g => g.Value.GetInt32(), StringComparer.Ordinal);

    /// <summary>L'objet de cet identifiant, sans « ^ » ni numéro, ou null s'il n'est pas connu.</summary>
    public Objet? Trouver(string identifiant) => _objets.GetValueOrDefault(identifiant);

    /// <summary>
    /// La plus grande pile d'une substance ou d'un produit. Elle dépend du groupe de l'inventaire et du réglage de
    /// difficulté de la partie. Null si le jeu ne la donne pas.
    /// </summary>
    public int? Pile(Objet objet, string? groupe, string? reglage)
    {
        if (objet.EstTechnologie || objet.Nombre < 0)
            return null;
        var piles = _piles.GetValueOrDefault(reglage ?? "") ?? _piles[ReglageParDefaut];
        var (limite, tailles) = objet.Sorte == Sorte.Substance
            ? (piles.LimiteSubstance, piles.Substances)
            : (piles.LimiteProduit, piles.Produits);
        var taille = tailles.TryGetValue(groupe ?? "", out var connue) ? connue : tailles[GroupeParDefaut];
        return (int)Math.Clamp((long)objet.Nombre * taille, 1, limite);
    }
}

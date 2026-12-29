using System.Text.Json;

namespace Moteur;

/// <summary>
/// Correspondance entre les codes courts du fichier et les noms lisibles, lue dans le fichier
/// mapping.json publié par MBINCompiler. Un code absent de la table, ou auquel elle donne
/// plusieurs noms sans que l'on sache lequel est le bon, n'a pas de nom lisible : il reste tel quel.
/// </summary>
public sealed class TableNoms
{
    // Deux noms de la table donnent le même code : l'observation d'une sauvegarde dit lequel est le bon.
    private static readonly Dictionary<string, string> Tranches = new()
    {
        ["NE3"] = "ShipShield",            // un nombre, à côté de la santé et du bouclier du joueur
        ["V86"] = "RocketLockerInventory", // un inventaire, avec ses cases
    };

    private readonly Dictionary<string, string> _noms = [];
    private readonly Dictionary<string, string> _codes = [];

    public TableNoms(IEnumerable<(string Code, string Nom)> entrees)
    {
        var uniques = entrees.Distinct().ToList();
        foreach (var groupe in uniques.GroupBy(e => e.Code))
            if (groupe.Count() == 1)
                _noms[groupe.Key] = groupe.Single().Nom;
            else if (Tranches.TryGetValue(groupe.Key, out var nom) && groupe.Any(e => e.Nom == nom))
                _noms[groupe.Key] = nom;
        foreach (var groupe in _noms.GroupBy(e => e.Value))
            if (groupe.Count() == 1)
                _codes[groupe.Key] = groupe.Single().Key;
    }

    public static TableNoms Lire(string chemin)
    {
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(chemin));
            return new TableNoms(json.RootElement.GetProperty("Mapping").EnumerateArray()
                .Select(e => (e.GetProperty("Key").GetString()!, e.GetProperty("Value").GetString()!)).ToList());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                      or KeyNotFoundException or InvalidOperationException)
        {
            throw new ErreurSauvegarde($"Table des noms illisible ({chemin}) : {e.Message}");
        }
    }

    public bool Connait(string code) => _noms.ContainsKey(code);

    /// <summary>Nom lisible d'un code, ou le code lui-même s'il n'en a pas.</summary>
    public string Nom(string code) => _noms.GetValueOrDefault(code, code);

    /// <summary>Code d'un nom lisible, ou null si la table ne permet pas de le donner avec certitude.</summary>
    public string? Code(string nom) => _codes.GetValueOrDefault(nom);
}

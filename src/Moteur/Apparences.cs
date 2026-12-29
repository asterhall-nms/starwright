using System.Text.Json;

namespace Moteur;

/// <summary>
/// Les pièces de vaisseau, les pièces de bâton et les traits de frégate que le jeu connaît, lus dans donnees/apparences.json
/// (voir outils/apparences.py), rangé dans le programme.
/// </summary>
internal static class Apparences
{
    /// <summary>Pour chaque type de vaisseau qui se compose de pièces, celles permises à chacun de ses emplacements.</summary>
    public static readonly Dictionary<string, HashSet<string>[]> Vaisseaux;

    /// <summary>Les têtes, les cœurs et les manches.</summary>
    public static readonly HashSet<string>[] Baton;

    public static readonly HashSet<string> TypesDeFregate;
    public static readonly HashSet<string> TraitsDeFregate;

    static Apparences()
    {
        using var flux = typeof(Apparences).Assembly.GetManifestResourceStream("apparences.json")!;
        using var json = JsonDocument.Parse(flux);
        var racine = json.RootElement;
        Vaisseaux = racine.GetProperty("vaisseaux").EnumerateObject().ToDictionary(v => v.Name, v => Emplacements(v.Value));
        Baton = Emplacements(racine.GetProperty("baton"));
        TypesDeFregate = Ensemble(racine.GetProperty("fregates").GetProperty("types"));
        TraitsDeFregate = Ensemble(racine.GetProperty("fregates").GetProperty("traits"));
    }

    private static HashSet<string>[] Emplacements(JsonElement json) => [.. json.EnumerateArray().Select(Ensemble)];

    private static HashSet<string> Ensemble(JsonElement json) => [.. json.EnumerateArray().Select(e => e.GetString()!)];
}

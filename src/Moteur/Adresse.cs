using System.Globalization;

namespace Moteur;

/// <summary>
/// Un lieu de l'univers. Le jeu l'écrit tantôt en coordonnées, tantôt en un seul nombre, dont les chiffres
/// hexadécimaux sont, de gauche à droite : planète (1), système (3), galaxie (2), Y (2), Z (3), X (3).
/// </summary>
internal readonly record struct Adresse(int Galaxie, int X, int Y, int Z, int Systeme, int Planete)
{
    public static Adresse Lire(Noeud noeud)
    {
        if (noeud.Genre == Genre.Objet)
        {
            int Coordonnee(string nom) => (int)(noeud.Chercher("GalacticAddress/" + nom)?.LireEntier() ?? 0);
            return new((int)(noeud.Champ("RealityIndex")?.LireEntier() ?? 0), Coordonnee("VoxelX"), Coordonnee("VoxelY"),
                Coordonnee("VoxelZ"), Coordonnee("SolarSystemIndex"), Coordonnee("PlanetIndex"));
        }

        var nombre = noeud.Genre == Genre.Texte ? DepuisTexte(noeud.LireTexte()) : noeud.LireEntier();
        return new(Champ(nombre, 32, 8), Signe(Champ(nombre, 0, 12), 12), Signe(Champ(nombre, 24, 8), 8),
            Signe(Champ(nombre, 12, 12), 12), Champ(nombre, 40, 12), Champ(nombre, 52, 4));
    }

    /// <summary>L'adresse en un seul nombre, comme dans une base.</summary>
    public long EnNombre() =>
        Bits(Planete, 4) << 52 | Bits(Systeme, 12) << 40 | Bits(Galaxie, 8) << 32 | Bits(Y, 8) << 24 | Bits(Z, 12) << 12 | Bits(X, 12);

    private static long Bits(int valeur, int bits) => valeur & ((1L << bits) - 1);

    private static long DepuisTexte(string texte) =>
        texte.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
        && long.TryParse(texte.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var nombre)
            ? nombre
            : throw new ErreurSauvegarde("Cette adresse n'existe pas.");

    private static int Champ(long nombre, int rang, int bits) => (int)(nombre >> rang) & ((1 << bits) - 1);

    private static int Signe(int valeur, int bits) => valeur >= 1 << (bits - 1) ? valeur - (1 << bits) : valeur;
}

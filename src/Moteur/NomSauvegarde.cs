using System.Globalization;
using System.Text.RegularExpressions;

namespace Moteur;

/// <summary>Nom de fichier d'une sauvegarde : save.hg, save2.hg, jusqu'à save30.hg.</summary>
public sealed partial record NomSauvegarde
{
    private NomSauvegarde(string fichier, int numero)
    {
        Fichier = fichier;
        NumeroFichier = numero;
    }

    public string Fichier { get; }

    public string Compagnon => "mf_" + Fichier;

    public string SansExtension => Path.GetFileNameWithoutExtension(Fichier);

    /// <summary>1 pour save.hg, 2 pour save2.hg, et ainsi de suite.</summary>
    public int NumeroFichier { get; }

    /// <summary>Une partie a deux fichiers : 1 et 2 pour la partie 1, 3 et 4 pour la partie 2…</summary>
    public int NumeroPartie => (NumeroFichier + 1) / 2;

    /// <summary>Rang qui sert à chiffrer le fichier compagnon.</summary>
    internal uint Rang => (uint)NumeroFichier + 1;

    public static NomSauvegarde? Lire(string fichier)
    {
        var m = Forme().Match(fichier);
        if (!m.Success)
            return null;
        var numero = m.Groups[1].Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 1;
        return new NomSauvegarde(fichier, numero);
    }

    [GeneratedRegex(@"\Asave([2-9]|[12][0-9]|30)?\.hg\z")]
    private static partial Regex Forme();
}

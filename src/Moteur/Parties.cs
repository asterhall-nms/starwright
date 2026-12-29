using System.Security.Cryptography;
using System.Text;

namespace Moteur;

/// <summary>Une sauvegarde trouvée sur le PC, sans l'avoir ouverte.</summary>
public sealed record Partie(string Dossier, NomSauvegarde Fichier, DateTime DateUtc)
{
    public string Chemin => Path.Combine(Dossier, Fichier.Fichier);

    /// <summary>Identifiant stable tant que le fichier garde le même chemin ; ne révèle pas ce chemin.</summary>
    public string Id { get; } = Convert.ToHexStringLower(
        SHA256.HashData(Encoding.UTF8.GetBytes(Path.Combine(Dossier, Fichier.Fichier))))[..16];
}

/// <summary>Une sauvegarde ouverte en lecture.</summary>
public sealed record PartieOuverte(string Empreinte, Contenu Contenu);

/// <summary>Résumé d'une partie ou d'une copie, ou la raison pour laquelle elle est illisible.</summary>
public sealed record Apercu(Resume? Resume, string? Probleme)
{
    internal static Apercu Essayer(Func<Contenu> lire)
    {
        try
        {
            return new Apercu(Resume.Lire(lire()), null);
        }
        catch (ErreurSauvegarde e)
        {
            return new Apercu(null, e.Message);
        }
    }
}

/// <summary>Trouve et ouvre les sauvegardes Steam. N'écrit jamais.</summary>
public sealed class Parties(string racine, TableNoms noms)
{
    /// <summary>Emplacement des sauvegardes sous Windows : %APPDATA%\HelloGames\NMS.</summary>
    public static string RacineParDefaut => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HelloGames", "NMS");

    /// <summary>Un dossier par compte Steam, nommé « st_ » puis le numéro du compte.</summary>
    public IReadOnlyList<string> Dossiers() =>
        Directory.Exists(racine) ? [.. Directory.EnumerateDirectories(racine, "st_*").Order(StringComparer.Ordinal)] : [];

    /// <summary>Toutes les sauvegardes, la plus récente d'abord.</summary>
    public IReadOnlyList<Partie> Lister() =>
    [
        .. from dossier in Dossiers()
           from chemin in Directory.EnumerateFiles(dossier, "save*.hg")
           let nom = NomSauvegarde.Lire(Path.GetFileName(chemin))
           where nom is not null
           let partie = new Partie(dossier, nom, File.GetLastWriteTimeUtc(chemin))
           orderby partie.DateUtc descending, nom.NumeroFichier descending
           select partie,
    ];

    public Partie Trouver(string id) =>
        Lister().FirstOrDefault(p => p.Id == id) ?? throw new ErreurSauvegarde(Fichiers.PrincipalAbsent);

    public PartieOuverte Ouvrir(Partie partie)
    {
        var fichiers = Fichiers.Lire(partie.Dossier, partie.Fichier);
        return new PartieOuverte(fichiers.Empreinte, fichiers.LireContenu(noms));
    }

    /// <summary>Résumé d'une partie. Une partie illisible est signalée, sans bloquer les autres.</summary>
    public Apercu Apercevoir(Partie partie) => Apercu.Essayer(() => Ouvrir(partie).Contenu);
}

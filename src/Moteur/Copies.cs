using System.Globalization;
using System.Text;

namespace Moteur;

/// <summary>Une copie de sécurité. Son nom est celui de son dossier.</summary>
public sealed record Copie(string Nom, string Dossier, NomSauvegarde Fichier);

/// <summary>
/// Les copies de sécurité, rangées comme dans la première version de Starwright : un dossier par copie,
/// « AAAA-MM-JJ HH-MM-SS save2 », avec la sauvegarde, son compagnon et origine.txt (le dossier d'origine).
/// Aucune copie n'est jamais supprimée.
/// </summary>
public sealed class Copies(string racine, TableNoms noms)
{
    private const string FichierOrigine = "origine.txt";
    private const string Incomplete = "La copie de sécurité est incomplète. Rien n'a été modifié.";

    /// <summary>Emplacement sous Windows, le même que dans la première version de Starwright.</summary>
    public static string RacineParDefaut => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Éditeur de sauvegarde NMS", "Copies de sécurité");

    /// <summary>De la plus récente à la plus ancienne. Un dossier qui n'est pas une copie est ignoré.</summary>
    public IReadOnlyList<Copie> Lister()
    {
        if (!Directory.Exists(racine))
            return [];
        var copies = new List<Copie>();
        foreach (var dossier in Directory.EnumerateDirectories(racine))
        {
            var sauvegardes = Directory.GetFiles(dossier, "save*.hg");
            if (sauvegardes.Length == 1 && File.Exists(Path.Combine(dossier, FichierOrigine))
                && NomSauvegarde.Lire(Path.GetFileName(sauvegardes[0])) is { } fichier)
                copies.Add(new Copie(Path.GetFileName(dossier), dossier, fichier));
        }
        return [.. copies.OrderByDescending(c => c.Nom, StringComparer.Ordinal)];
    }

    /// <summary>Trouve une copie par son nom dans la liste ; un chemin n'est donc jamais accepté.</summary>
    public Copie Trouver(string nom) =>
        Lister().FirstOrDefault(c => c.Nom == nom) ?? throw new ErreurSauvegarde("Cette copie n'existe plus.");

    public Contenu Ouvrir(Copie copie) => LireFichiers(copie).LireContenu(noms);

    /// <summary>Résumé d'une copie, à comparer à celui de la partie. Une copie illisible est signalée.</summary>
    public Apercu Apercevoir(Copie copie) => Apercu.Essayer(() => Ouvrir(copie));

    internal Fichiers LireFichiers(Copie copie) => Fichiers.Lire(copie.Dossier, copie.Fichier);

    internal string LireOrigine(Copie copie)
    {
        try
        {
            return File.ReadAllText(Path.Combine(copie.Dossier, FichierOrigine)).Trim();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurSauvegarde("Le dossier d'origine de cette copie est introuvable.");
        }
    }

    /// <summary>Range une copie, la relit, et rend son dossier.</summary>
    internal string Creer(Fichiers fichiers, string dossierOrigine, DateTime dateLocale)
    {
        try
        {
            Directory.CreateDirectory(racine);
            var nom = dateLocale.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture) + " " + fichiers.Nom.SansExtension;
            var dossier = Path.Combine(racine, nom);
            for (var n = 2; Path.Exists(dossier); n++)
                dossier = Path.Combine(racine, $"{nom} ({n})");
            Directory.CreateDirectory(dossier);

            EcritureDisque.Neuf(Path.Combine(dossier, fichiers.Nom.Fichier), fichiers.Principal);
            if (fichiers.Compagnon is not null)
                EcritureDisque.Neuf(Path.Combine(dossier, fichiers.Nom.Compagnon), fichiers.Compagnon);
            EcritureDisque.Neuf(Path.Combine(dossier, FichierOrigine), new UTF8Encoding(false).GetBytes(dossierOrigine));

            var copie = new Copie(Path.GetFileName(dossier), dossier, fichiers.Nom);
            if (!LireFichiers(copie).Identiques(fichiers) || LireOrigine(copie) != dossierOrigine)
                throw new ErreurSauvegarde(Incomplete);
            return dossier;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurSauvegarde(Incomplete);
        }
    }
}

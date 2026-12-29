using System.Text.RegularExpressions;

namespace Moteur;

/// <summary>
/// Écrit une version modifiée d'une sauvegarde dans un autre dossier, pour les essais. Le dossier du jeu
/// est refusé et un fichier existant n'est jamais remplacé : pour enregistrer une vraie partie, utiliser
/// <see cref="Enregistreur"/>.
/// </summary>
public static partial class CopieDeTravail
{
    public static Contenu Lire(string chemin, TableNoms noms) => LireFichiers(chemin).LireContenu(noms);

    public static void Ecrire(string chemin, Contenu contenu, string dossier)
    {
        dossier = Path.GetFullPath(dossier);
        if (DossierDuJeu().IsMatch(dossier))
            throw new ErreurSauvegarde("Écriture refusée : c'est le dossier de sauvegardes du jeu.");

        var nouveaux = LireFichiers(chemin).AvecContenu(contenu);
        var principal = Path.Combine(dossier, nouveaux.Nom.Fichier);
        var compagnon = Path.Combine(dossier, nouveaux.Nom.Compagnon);
        if (Path.Exists(principal) || Path.Exists(compagnon))
            throw new ErreurSauvegarde("Écriture refusée : ce dossier contient déjà cette sauvegarde.");

        try
        {
            Directory.CreateDirectory(dossier);
            EcritureDisque.Neuf(principal, nouveaux.Principal);
            EcritureDisque.Neuf(compagnon, nouveaux.Compagnon!);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurSauvegarde($"Écriture impossible : {e.Message}");
        }
    }

    private static Fichiers LireFichiers(string chemin)
    {
        var nom = NomSauvegarde.Lire(Path.GetFileName(chemin))
            ?? throw new ErreurSauvegarde("Le fichier doit s'appeler save.hg, save2.hg… jusqu'à save30.hg.");
        return Fichiers.Lire(Path.GetDirectoryName(Path.GetFullPath(chemin))!, nom);
    }

    [GeneratedRegex(@"[\\/]HelloGames[\\/]NMS([\\/]|\z)", RegexOptions.IgnoreCase)]
    private static partial Regex DossierDuJeu();
}

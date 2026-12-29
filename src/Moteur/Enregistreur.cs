using System.Diagnostics;

namespace Moteur;

/// <summary>
/// Le seul endroit qui écrit dans le dossier du jeu. Chaque écriture est précédée d'une copie de
/// sécurité relue, passe par des fichiers provisoires, et se défait d'elle-même en cas d'échec.
/// </summary>
public sealed class Enregistreur(Parties parties, Copies copies, TableNoms noms)
{
    private const string Provisoire = ".starwright-provisoire";
    private const string ChangeePendant = "La sauvegarde a changé pendant ce temps. Rien n'a été modifié : rouvre-la.";

    private readonly Lock _verrou = new();

    /// <summary>Option du joueur, désactivée au départ : enregistrer jeu ouvert, depuis l'écran titre.</summary>
    public bool EcranTitrePermis { get; set; }

    /// <summary>Dit si le jeu est ouvert.</summary>
    public Func<bool> JeuOuvert { get; init; } = ProcessusDuJeu;

    // Remplaçables dans les essais, pour simuler une panne ou une date.
    internal Action<string, string> Deplacer { get; init; } = (de, vers) => File.Move(de, vers, overwrite: true);
    internal Func<DateTime> Maintenant { get; init; } = () => DateTime.Now;

    /// <summary>
    /// Applique des changements à une partie et l'enregistre. Si un changement lève une
    /// <see cref="ErreurSauvegarde"/>, rien n'est écrit.
    /// </summary>
    /// <param name="partie">La partie à changer.</param>
    /// <param name="empreinte">Empreinte reçue à l'ouverture : refuse si le fichier a changé depuis.</param>
    /// <param name="changer">Modifie le contenu qu'on lui donne.</param>
    /// <param name="ecranTitre">Le joueur vient de confirmer qu'il est sur l'écran titre.</param>
    /// <returns>Le dossier de la copie de sécurité.</returns>
    public string Enregistrer(Partie partie, string empreinte, Action<Contenu> changer, bool ecranTitre = false)
    {
        lock (_verrou)
        {
            RefuserJeuOuvert(ecranTitre, "enregistre");
            var actuels = Fichiers.Lire(partie.Dossier, partie.Fichier);
            if (actuels.Empreinte != empreinte)
                throw new ErreurSauvegarde("Le jeu a modifié cette sauvegarde depuis son ouverture. Rouvre-la avant de la changer.");

            var contenu = actuels.LireContenu(noms);
            changer(contenu);
            var nouveaux = actuels.AvecContenu(contenu);

            var copie = copies.Creer(actuels, partie.Dossier, Maintenant());
            Remplacer(partie.Dossier, actuels, nouveaux, () => RefuserJeuOuvert(ecranTitre, "enregistre"));
            return copie;
        }
    }

    /// <summary>
    /// Remet une copie de sécurité à la place de la partie, après avoir copié la partie actuelle.
    /// </summary>
    /// <returns>La partie restaurée.</returns>
    public Partie Restaurer(Copie copie, bool ecranTitre = false)
    {
        lock (_verrou)
        {
            RefuserJeuOuvert(ecranTitre, "réessaie");
            var origine = copies.LireOrigine(copie);
            var dossier = parties.Dossiers().FirstOrDefault(d => MemeDossier(d, origine))
                ?? throw new ErreurSauvegarde("Le dossier d'origine de cette copie est introuvable.");

            var anciens = copies.LireFichiers(copie);
            anciens.LireContenu(noms);
            if (anciens.Compagnon is null)
                throw new ErreurSauvegarde("La copie de sécurité est incomplète. Rien n'a été modifié.");

            // La partie actuelle est copiée telle quelle, même si elle est abîmée.
            var actuels = File.Exists(Path.Combine(dossier, copie.Fichier.Fichier)) ? Fichiers.Lire(dossier, copie.Fichier) : null;
            if (actuels is not null)
                copies.Creer(actuels, dossier, Maintenant());
            Remplacer(dossier, actuels, anciens, () => RefuserJeuOuvert(ecranTitre, "réessaie"));

            return new Partie(dossier, copie.Fichier, File.GetLastWriteTimeUtc(Path.Combine(dossier, copie.Fichier.Fichier)));
        }
    }

    private void Remplacer(string dossier, Fichiers? actuels, Fichiers nouveaux, Action dernierControle)
    {
        var principal = Path.Combine(dossier, nouveaux.Nom.Fichier);
        var compagnon = Path.Combine(dossier, nouveaux.Nom.Compagnon);
        try
        {
            Preparer(principal, nouveaux.Principal);
            Preparer(compagnon, nouveaux.Compagnon!);

            dernierControle();
            var inchange = actuels is null
                ? !File.Exists(principal)
                : Fichiers.Lire(dossier, nouveaux.Nom).Identiques(actuels);
            if (!inchange)
                throw new ErreurSauvegarde(ChangeePendant);

            try
            {
                Deplacer(principal + Provisoire, principal);
                Deplacer(compagnon + Provisoire, compagnon);
                if (!Fichiers.Lire(dossier, nouveaux.Nom).Identiques(nouveaux))
                    throw new IOException("Le fichier relu est différent.");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ErreurSauvegarde)
            {
                Revenir(principal, actuels?.Principal);
                Revenir(compagnon, actuels?.Compagnon);
                throw new ErreurSauvegarde(
                    $"L'écriture a échoué, ta sauvegarde d'origine a été remise en place. {e.Message}");
            }
        }
        catch (UnauthorizedAccessException e)
        {
            throw new ErreurSauvegarde($"Windows a refusé l'accès au fichier : {e.Message}");
        }
        catch (IOException)
        {
            throw new ErreurSauvegarde("La vérification de l'enregistrement a échoué. Rien n'a été modifié.");
        }
        finally
        {
            Nettoyer(principal + Provisoire);
            Nettoyer(compagnon + Provisoire);
        }
    }

    private static void Preparer(string chemin, byte[] octets)
    {
        File.Delete(chemin + Provisoire);
        EcritureDisque.Neuf(chemin + Provisoire, octets);
        if (!File.ReadAllBytes(chemin + Provisoire).AsSpan().SequenceEqual(octets))
            throw new IOException();
    }

    private static void Revenir(string chemin, byte[]? octets)
    {
        try
        {
            if (octets is null)
            {
                File.Delete(chemin);
            }
            else if (!File.Exists(chemin) || !File.ReadAllBytes(chemin).AsSpan().SequenceEqual(octets))
            {
                Preparer(chemin, octets);
                File.Move(chemin + Provisoire, chemin, overwrite: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurSauvegarde(
                "L'écriture a échoué et ta sauvegarde d'origine n'a pas pu être remise en place. "
                + $"Restaure la dernière copie de sécurité. {e.Message}");
        }
    }

    // Un fichier provisoire oublié ne gêne pas le jeu et sera remplacé à la prochaine écriture.
    private static void Nettoyer(string chemin)
    {
        try
        {
            File.Delete(chemin);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void RefuserJeuOuvert(bool ecranTitre, string suite)
    {
        if (JeuOuvert() && !(EcranTitrePermis && ecranTitre))
            throw new ErreurSauvegarde($"No Man's Sky est ouvert. Ferme le jeu, puis {suite}.");
    }

    // Sous Windows, la casse et une barre finale ne changent pas le dossier désigné.
    private static bool MemeDossier(string a, string b)
    {
        try
        {
            return string.Equals(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool ProcessusDuJeu()
    {
        var trouves = Process.GetProcessesByName("NMS");
        foreach (var processus in trouves)
            processus.Dispose();
        return trouves.Length > 0;
    }
}

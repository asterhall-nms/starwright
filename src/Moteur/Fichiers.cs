using System.Security.Cryptography;

namespace Moteur;

/// <summary>Les octets d'une sauvegarde et de son compagnon, tels qu'ils sont sur le disque.</summary>
internal sealed record Fichiers(NomSauvegarde Nom, byte[] Principal, byte[]? Compagnon)
{
    public const string PrincipalAbsent = "Cette sauvegarde n'existe plus.";

    public string Empreinte { get; } = Convert.ToHexString(SHA256.HashData(Principal));

    public static Fichiers Lire(string dossier, NomSauvegarde nom)
    {
        var principal = Path.Combine(dossier, nom.Fichier);
        var compagnon = Path.Combine(dossier, nom.Compagnon);
        try
        {
            var avant = Etat(principal);
            if (avant is null)
                throw new ErreurSauvegarde(PrincipalAbsent);
            var lus = new Fichiers(nom, File.ReadAllBytes(principal),
                File.Exists(compagnon) ? File.ReadAllBytes(compagnon) : null);
            if (Etat(principal) != avant)
                throw new ErreurSauvegarde("Le jeu est en train d'enregistrer. Réessaie dans un instant.");
            return lus;
        }
        catch (UnauthorizedAccessException e)
        {
            throw new ErreurSauvegarde($"Windows a refusé l'accès au fichier : {e.Message}");
        }
        catch (IOException)
        {
            throw new ErreurSauvegarde("Le jeu est en train d'enregistrer. Réessaie dans un instant.");
        }
    }

    public bool Identiques(Fichiers autre) =>
        Principal.AsSpan().SequenceEqual(autre.Principal)
        && (Compagnon is null) == (autre.Compagnon is null)
        && Compagnon.AsSpan().SequenceEqual(autre.Compagnon);

    public Contenu LireContenu(TableNoms noms)
    {
        try
        {
            return Contenu.Analyser(Conteneur.Decompresser(Principal), noms);
        }
        catch (ErreurSauvegarde e)
        {
            throw new ErreurSauvegarde($"Ce fichier n'a pas pu être lu : {e.Message}");
        }
    }

    /// <summary>
    /// Fabrique les deux fichiers pour un nouveau contenu, puis les relit en mémoire. Refuse si le
    /// compagnon actuel manque, est d'un format non pris en charge, ou ne va pas avec la sauvegarde.
    /// </summary>
    public Fichiers AvecContenu(Contenu contenu)
    {
        var infos = LireCompagnon();
        var octets = contenu.Octets();
        var principal = Conteneur.Compresser(octets);
        var nouveaux = new Fichiers(Nom, principal, infos.AvecTailles(octets.Length, principal.Length).Chiffrer(Nom.Rang));

        nouveaux.LireCompagnon();
        if (!Conteneur.Decompresser(nouveaux.Principal).AsSpan().SequenceEqual(octets))
            throw new ErreurSauvegarde("La vérification de l'enregistrement a échoué. Rien n'a été modifié.");
        return nouveaux;
    }

    /// <summary>Déchiffre le compagnon et vérifie que ses tailles sont celles de la sauvegarde.</summary>
    private Accompagnement LireCompagnon()
    {
        if (Compagnon is null)
            throw new ErreurSauvegarde($"Le fichier d'accompagnement {Nom.Compagnon} est introuvable. Rien n'a été modifié.");
        var infos = Accompagnement.Dechiffrer(Compagnon, Nom.Rang);
        if (infos.TailleFichier != Principal.Length || infos.TailleDecompressee != Conteneur.Decompresser(Principal).Length)
            throw new ErreurSauvegarde("Cette sauvegarde n'a pas la structure attendue.");
        return infos;
    }

    private static (long, DateTime)? Etat(string chemin)
    {
        var infos = new FileInfo(chemin);
        return infos.Exists ? (infos.Length, infos.LastWriteTimeUtc) : null;
    }
}

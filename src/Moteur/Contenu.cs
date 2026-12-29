namespace Moteur;

/// <summary>Le contenu décompressé d'une sauvegarde : un texte JSON suivi d'un octet nul.</summary>
public sealed class Contenu
{
    private readonly TableNoms _noms;

    private Contenu(Noeud racine, TableNoms noms)
    {
        Racine = racine;
        _noms = noms;
    }

    public Noeud Racine { get; }

    /// <summary>L'état du joueur : celui de l'expédition si elle est en cours, sinon celui de la partie.</summary>
    public Noeud Joueur => Racine[EnExpedition ? "ExpeditionContext" : "BaseContext"]["PlayerStateData"];

    public bool EnExpedition => Racine["ActiveContext"].LireTexte() == "Season";

    public static Contenu Analyser(byte[] octets, TableNoms noms)
    {
        if (octets.Length < 2 || octets[^1] != 0)
            throw new ErreurSauvegarde("Le contenu ne finit pas par l'octet nul attendu : sauvegarde incomplète ?");
        var racine = Analyseur.Analyser(octets, octets.Length - 1, noms);
        if (racine.Genre != Genre.Objet)
            throw new ErreurSauvegarde("Le contenu n'est pas celui d'une sauvegarde.");
        return new Contenu(racine, noms);
    }

    /// <summary>Copie indépendante : la modifier ne touche pas à celle-ci.</summary>
    public Contenu Copier() => new(Racine.Copier(), _noms);

    public byte[] Octets()
    {
        using var sortie = new MemoryStream();
        Racine.Ecrire(sortie);
        sortie.WriteByte(0);
        return sortie.ToArray();
    }
}

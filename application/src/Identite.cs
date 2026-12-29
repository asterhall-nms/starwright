namespace Editeur;

/// <summary>
/// Ce qui change selon l'endroit où Starwright V2 est publié. Tout est ici : la page demande le dépôt au programme,
/// et outils/verifier-sortie.js contrôle le reste avant une publication.
/// </summary>
static class Identite
{
    /// <summary>Le dépôt GitHub où les versions sont publiées. C'est celui de la V1, dont les joueurs reçoivent ainsi la V2 comme une mise à jour.</summary>
    public const string Depot = "clement669/nms-save-editor";
    /// <summary>Le fichier par lequel les autres outils de la suite nous trouvent. Le même que la V1, que cette version remplace : Asterhall ne connaît que lui.</summary>
    public const string Liaison = "save-editor.txt";
}

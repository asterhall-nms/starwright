namespace Editeur;

/// <summary>
/// Ce qui change selon l'endroit où Starwright V2 est publié. Tout est ici : la page demande le dépôt au programme,
/// et outils/verifier-sortie.js contrôle le reste avant une publication.
/// </summary>
static class Identite
{
    /// <summary>Le dépôt GitHub où les versions sont publiées. C'est celui de la V1, dont les joueurs reçoivent ainsi la V2 comme une mise à jour.</summary>
    public const string Depot = "asterhall-nms/starwright";
    /// <summary>
    /// Les seuls dépôts dont une archive est acceptée. Les autres sont les noms que ce dépôt a eus ou peut prendre : l'organisation de la suite, et l'adresse d'avant le déménagement.
    /// La 2.0.0 et les versions d'avant ne connaissent que cette dernière.
    /// </summary>
    public static readonly string[] Depots = [Depot, "asterhall-nms/starwright", "asterhall-nms/nms-save-editor", "clement669/nms-save-editor"];
    /// <summary>Le fichier par lequel les autres outils de la suite nous trouvent. Le même que la V1, que cette version remplace : Asterhall ne connaît que lui.</summary>
    public const string Liaison = "save-editor.txt";
}

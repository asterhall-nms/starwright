namespace Moteur;

internal static class EcritureDisque
{
    /// <summary>Crée un fichier et attend qu'il soit vraiment sur le disque. Refuse s'il existe déjà.</summary>
    public static void Neuf(string chemin, byte[] octets)
    {
        using var flux = new FileStream(chemin, FileMode.CreateNew, FileAccess.Write);
        flux.Write(octets);
        flux.Flush(flushToDisk: true);
    }
}

using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Editeur;

/// <summary>Les fichiers de la page, lus dans les archives du dossier « donnees » placé à côté du programme.</summary>
sealed partial class Archives
{
    [GeneratedRegex("^(page|moteur|textures|modeles-[a-z]+)\\.zip$")] private static partial Regex Nos();
    readonly Dictionary<string, (ZipArchive Archive, ZipArchiveEntry Fichier)> _fichiers = new(StringComparer.Ordinal);

    public Archives(string dossier)
    {
        if (!Directory.Exists(dossier)) throw new Refus("Le dossier « donnees » est introuvable à côté du programme.");
        foreach (var chemin in Directory.GetFiles(dossier, "*.zip").Order(StringComparer.Ordinal))
        {
            // Une mise à jour n'efface pas les archives d'une ancienne version : les ignorer, sinon leurs fichiers prendraient la place des nôtres.
            if (!Nos().IsMatch(Path.GetFileName(chemin))) continue;
            // Lue en partage : la mise à jour doit pouvoir renommer l'archive pendant que l'application tourne.
            var archive = new ZipArchive(new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete));
            string debut = Path.GetFileName(chemin) == "moteur.zip" ? "moteur/" : "";
            foreach (var f in archive.Entries.Where(f => f.Name != "")) _fichiers[debut + f.FullName.Replace('\\', '/')] = (archive, f);
        }
    }

    /// <summary>Le contenu d'un fichier et une marque qui change avec lui, ou rien s'il n'existe pas.</summary>
    public (byte[] Octets, string Marque)? Lire(string nom)
    {
        if (!_fichiers.TryGetValue(nom, out var f)) return null;
        lock (f.Archive) // une archive ne se lit que par un fil à la fois
        {
            var octets = new byte[f.Fichier.Length];
            using var source = f.Fichier.Open(); source.ReadExactly(octets);
            return (octets, $"\"{f.Fichier.Crc32:x8}{octets.Length:x}\"");
        }
    }
}

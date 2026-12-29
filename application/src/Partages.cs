using System.Collections.Concurrent;
using System.Text.Json;
using Moteur;

namespace Editeur;

/// <summary>Les parties et leurs copies de sécurité, telles que la page les demande. Tout passe par le moteur.</summary>
sealed class Partages(string racine, string dossierCopies, TableNoms noms, Catalogue catalogue, Reglages reglages)
{
    readonly Parties _parties = new(racine, noms);
    readonly Copies _copies = new(dossierCopies, noms);
    // Lire le nom d'une partie demande de l'ouvrir : on ne le refait que si son fichier a changé.
    readonly ConcurrentDictionary<string, (DateTime Date, string Nom)> _noms = new();

    Enregistreur Enregistreur() => new(_parties, _copies, noms) { EcranTitrePermis = reglages.EcranTitre };

    string NomDe(Partie p)
    {
        if (_noms.TryGetValue(p.Id, out var n) && n.Date == p.DateUtc) return n.Nom;
        string nom = _parties.Apercevoir(p).Resume?.Nom ?? "";
        _noms[p.Id] = (p.DateUtc, nom);
        return nom;
    }

    public object Lister()
    {
        var parties = _parties.Lister();
        var nomsDes = parties.AsParallel().AsOrdered().Select(NomDe).ToList();
        return new
        {
            jeu = Enregistreur().JeuOuvert(), libre = reglages.EcranTitre, copies = dossierCopies, dossiers = _parties.Dossiers().Count,
            parties = parties.Select((p, i) => new
            {
                id = p.Id, fichier = p.Fichier.Fichier, numero = p.Fichier.NumeroFichier,
                date = new DateTimeOffset(p.DateUtc).ToUnixTimeMilliseconds(), nom = nomsDes[i],
            }),
        };
    }

    static byte[] Ecrire(Contenu contenu, string? empreinte)
    {
        using var s = new MemoryStream();
        s.Write(empreinte != null ? JsonSerializer.SerializeToUtf8Bytes(new { empreinte }).AsSpan(..^1) : "{"u8);
        s.Write(empreinte != null ? ",\"donnees\":"u8 : "\"donnees\":"u8);
        contenu.Racine.EcrireLisible(s); s.WriteByte((byte)'}');
        return s.ToArray();
    }

    public byte[] Ouvrir(string id) { var p = _parties.Ouvrir(_parties.Trouver(id)); return Ecrire(p.Contenu, p.Empreinte); }

    public object Enregistrer(string id, string empreinte, JsonElement changements, bool ecranTitre) =>
        new { copie = Enregistreur().Enregistrer(_parties.Trouver(id), empreinte, c => Ordres.Appliquer(c, changements, catalogue), ecranTitre) };

    public object ListerCopies() => _copies.Lister().Select(c => new { nom = c.Nom, fichier = c.Fichier.Fichier });
    public byte[] OuvrirCopie(string nom) => Ecrire(_copies.Ouvrir(_copies.Trouver(nom)), null);
    public object Restaurer(string nom, bool ecranTitre) => new { id = Enregistreur().Restaurer(_copies.Trouver(nom), ecranTitre).Id };
}

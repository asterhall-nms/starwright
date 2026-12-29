using System.Text;
using Moteur;

namespace Essais;

/// <summary>
/// Fabrique un petit dossier de jeu avec une sauvegarde inventée, pour que les essais ne dépendent
/// d'aucune partie réelle.
/// </summary>
internal sealed class Fabrique : IDisposable
{
    public static readonly TableNoms Noms = TableNoms.Lire(Path.Combine(AppContext.BaseDirectory, "mapping.json"));

    private readonly string _base = Directory.CreateTempSubdirectory("moteur-").FullName;

    public Fabrique()
    {
        Directory.CreateDirectory(Compte);
        Parties = new Parties(Jeu, Noms);
        Copies = new Copies(DossierCopies, Noms);
        Poser("save.hg", 2, Exemple());
    }

    public string Jeu => Path.Combine(_base, "NMS");
    public string Compte => Path.Combine(Jeu, "st_0");
    public string DossierCopies => Path.Combine(_base, "Copies de sécurité");
    public string Ailleurs => Path.Combine(_base, "ailleurs");
    public string Principal => Path.Combine(Compte, "save.hg");
    public string Compagnon => Path.Combine(Compte, "mf_save.hg");

    public Parties Parties { get; }
    public Copies Copies { get; }

    public Partie Partie => Parties.Lister().Single(p => p.Fichier.Fichier == "save.hg");

    public Enregistreur Enregistreur(Func<bool>? jeuOuvert = null, Action<string, string>? deplacer = null) =>
        new(Parties, Copies, Noms)
        {
            JeuOuvert = jeuOuvert ?? (() => false),
            Deplacer = deplacer ?? ((de, vers) => File.Move(de, vers, overwrite: true)),
            Maintenant = () => new DateTime(2026, 3, 14, 21, 5, 9),
        };

    /// <summary>Contenu couvrant les cas vus dans une vraie sauvegarde, plus long qu'un bloc compressé.</summary>
    public static byte[] Exemple(string nom = "Essai", int unites = 1234)
    {
        var debut = """
            {"Version":1,"Platform":"Win|Final","ActiveContext":"Main",
            "CommonStateData":{"SaveName":"NOM","TotalPlayTime":3600},
            "BaseContext":{"GameMode":1,"PlayerStateData":{"SaveSummary":"Dans l'espace","Units":-995936465,"Nanites":UNITES,
            "Specials":5,"DifficultyState":{"Preset":{"DifficultyPresetType":"Custom"}},
            "ShipOwnership":[{"Name":"Un","Resource":{"Filename":"A","Seed":[true,"0xA"]}},{"Name":"","Resource":{"Filename":"","Seed":[false,"0x0"]}}],
            "Multitools":[{"Name":"","Seed":[true,"0xB"]},{"Name":"","Seed":[false,"0x0"]}],
            "Position":[-0.0000076283313319436278,5.960464477539063e-8,1.0,-3]}},
            "DiscoveryManagerData":[
            """.Replace("\n", "").Replace("\r", "").Replace("NOM", nom).Replace("UNITES", unites.ToString());
        using var flux = new MemoryStream();
        flux.Write(Coder(debut));
        flux.Write("{\"???\":\"é\\u000E\\\""u8);
        flux.Write([0x80, 0x80, 0xAC, 0xEB, 0xBF]);
        flux.Write("\"}"u8);
        for (var i = 0; i < 100_000; i++)
            flux.Write(Encoding.ASCII.GetBytes($",{i}"));
        flux.Write("]}\0"u8);
        return flux.ToArray();
    }

    /// <summary>Les vrais fichiers portent les codes courts à la place des noms : on traduit avec la table.</summary>
    public static byte[] Coder(string json) => Encoding.UTF8.GetBytes(System.Text.RegularExpressions.Regex.Replace(
        json, "\"([A-Za-z0-9_]+)\":", m => $"\"{Noms.Code(m.Groups[1].Value)}\":"));

    /// <summary>Écrit une sauvegarde et son compagnon dans le dossier du compte.</summary>
    public void Poser(string fichier, uint rang, byte[] contenu)
    {
        var principal = Conteneur.Compresser(contenu);
        File.WriteAllBytes(Path.Combine(Compte, fichier), principal);
        File.WriteAllBytes(Path.Combine(Compte, "mf_" + fichier), CompagnonNeuf(contenu.Length, principal.Length, rang));
    }

    public static byte[] CompagnonNeuf(int tailleContenu, int tailleFichier, uint rang = 2,
        uint marque = Accompagnement.Marque, uint format = Accompagnement.Format,
        int taille = Accompagnement.Taille)
    {
        var mots = new uint[taille / 4];
        for (var i = 0; i < mots.Length; i++)
            mots[i] = (uint)i * 7919;
        mots[0] = marque;
        mots[1] = format;
        mots[14] = mots[21] = (uint)tailleContenu;
        mots[15] = (uint)tailleFichier;
        return ChiffreReference.Chiffrer(mots, rang);
    }

    /// <summary>Tous les fichiers du dossier du jeu, pour vérifier que rien n'a bougé.</summary>
    public Dictionary<string, string> Photo() =>
        Directory.EnumerateFiles(Jeu, "*", SearchOption.AllDirectories)
            .ToDictionary(c => c, c => Convert.ToHexString(File.ReadAllBytes(c)));

    public void Dispose() => Directory.Delete(_base, recursive: true);
}

using System.Text;
using System.Text.Json;

namespace Moteur;

/// <summary>
/// Les corvettes. Leurs pièces sont les objets d'une base de type « PlayerShipBase », dont <c>UserData</c> donne la place
/// du vaisseau.
/// </summary>
public static partial class Ordres
{
    private const string ModeleCorvette = DossierVaisseaux + "BIGGS/BIGGS.SCENE.MBIN";
    private const string RepereCentral = "^U_PARAGON";
    private const string PieceMalPlacee = "Une pièce est mal placée.";
    private const int PiecesAuPlus = 600;

    private static long Maintenant => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private static bool EstBaseDeCorvette(Noeud base_) => base_.Chercher("BaseType/PersistentBaseTypes")?.LireTexte() == "PlayerShipBase";

    private static List<Noeud> BasesDeCorvette(Noeud bases, int place) =>
        [.. bases.Enfants.Where(b => EstBaseDeCorvette(b) && Attendu(b, "UserData").LireEntier() == place)];

    // --- Créer ---

    /// <summary>Un vaisseau neuf et sa base, qui n'a encore que le repère central : un ordre « corvette » apporte les pièces.</summary>
    private static void AjouterCorvette(Travail travail, Demande demande)
    {
        // Comme le jeu : le numéro d'apparence d'une corvette est l'heure de sa création.
        var maintenant = Maintenant;
        PreparerVaisseau(travail, demande, ModeleCorvette, $"0x{maintenant:X}", 8, 5);

        var bases = Attendu(travail.Joueur, "PersistentPlayerBases", VaisseauMalForme);
        // Une base oubliée par une ancienne corvette de la même place : avec deux bases, le jeu ne saurait laquelle prendre.
        foreach (var ancienne in BasesDeCorvette(bases, demande.Place))
            ancienne.Retirer();

        var adresse = travail.Joueur.Champ("UniverseAddress") is { } lieu ? Adresse.Lire(lieu).EnNombre() : 0;
        var neuve = bases.Fabriquer($$"""
            {"BaseVersion":8,"OriginalBaseVersion":8,"GalacticAddress":{{adresse}},"Position":[0.0,0.0,0.0],"Forward":[0.0,0.0,1.0],
            "UserData":{{demande.Place}},"LastUpdateTimestamp":{{maintenant}},
            "Objects":[{"Timestamp":{{maintenant}},"ObjectID":"{{RepereCentral}}","UserData":4294967296000000,"Position":[0.0,0.0,0.0],"Up":[0.0,1.0,0.0],"At":[0.0,0.0,1.0]}],
            "RID":"","Owner":{"LID":"","UID":"","USN":"","PTK":"","TS":0},"Name":"Default","BaseType":{"PersistentBaseTypes":"PlayerShipBase"},
            "LastEditedById":"","LastEditedByUsername":"","ScreenshotAt":[0.0,0.0,0.0],"ScreenshotPos":[0.0,0.0,0.0],
            "GameMode":{"PresetGameMode":"Normal"},
            "Difficulty":{"DifficultyPreset":{"DifficultyPresetType":"Normal"},"PersistentBaseDifficultyFlags":0},
            "PlatformToken":"","IsReported":false,"IsFeatured":false,"AutoPowerSetting":{"BaseAutoPowerSetting":"UseDefault"} }
            """);
        if (ProprietaireDesBases(bases) is { } proprietaire)
            neuve["Owner"].RemplacerPar(proprietaire.Copier());
        bases.Ajouter(neuve);
    }

    /// <summary>Le joueur, tel que le jeu l'a écrit dans une base qui est forcément la sienne.</summary>
    private static Noeud? ProprietaireDesBases(Noeud bases) => bases.Enfants
        .FirstOrDefault(b => b.Chercher("BaseType/PersistentBaseTypes")?.LireTexte() is "HomePlanetBase" or "FreighterBase" or "PlayerShipBase")
        ?.Champ("Owner");

    // --- Assembler ---

    /// <summary>L'ordre « corvette » donne toutes les pièces voulues, dans l'ordre voulu : c'est lui qui choisit les modules actifs.</summary>
    private static void ChangerCorvette(Travail travail, Demande demande)
    {
        const string introuvables = "Les pièces de cette corvette n'ont pas été retrouvées.";
        var vaisseau = Element(travail, "ShipOwnership", demande);
        if (!Attendu(vaisseau, "Resource/Seed/0", VaisseauMalForme).LireBooleen() || !EstCorvette(vaisseau))
            throw new ErreurSauvegarde("Ce vaisseau n'est pas une corvette.");
        if (BasesDeCorvette(Attendu(travail.Joueur, "PersistentPlayerBases", introuvables), demande.Place) is not [var base_])
            throw new ErreurSauvegarde(introuvables);
        var liste = Attendu(base_, "Objects", introuvables);

        var demandees = Liste(Exige(demande, "pieces")).ToList();
        if (demandees.Count is < 1 or > PiecesAuPlus)
            throw new ErreurSauvegarde("Cette corvette a trop, ou trop peu, de pièces.");

        var maintenant = Maintenant;
        var depart = liste.Enfants.ToList();
        var reprises = new HashSet<int>();
        var voulues = demandees.Select(piece =>
            piece.ValueKind == JsonValueKind.Object && piece.TryGetProperty("de", out _)
                ? ReprendrePiece(depart, reprises, piece, maintenant)
                : NouvellePiece(travail, liste, piece, maintenant)).ToList();

        if (!voulues.Any(p => IdPiece(p) == RepereCentral))
            throw new ErreurSauvegarde("Le repère central d'une corvette ne se retire pas.");
        if (!voulues.Any(p => IdPiece(p).StartsWith("^B_COK_", StringComparison.Ordinal)))
            throw new ErreurSauvegarde("Il faut un cockpit.");

        foreach (var piece in depart)
            piece.Retirer();
        foreach (var piece in voulues)
            liste.Ajouter(piece);
        Attendu(base_, "LastUpdateTimestamp").Fixer(maintenant);
    }

    private static string IdPiece(Noeud piece) => Attendu(piece, "ObjectID").LireTexte();

    /// <summary>Une pièce déjà posée garde tout ce que la demande ne cite pas, même un champ inconnu. La repeindre ne change pas sa date.</summary>
    private static Noeud ReprendrePiece(List<Noeud> depart, HashSet<int> reprises, JsonElement json, long maintenant)
    {
        RefuserAutresCles(json, "de", "p", "u", "a", "c");
        if (!Entier(json.GetProperty("de"), out var de) || depart.ElementAtOrDefault(de) is not { } piece || !reprises.Add(de))
            throw new ErreurSauvegarde("Une pièce est utilisée deux fois.");
        if (Placement.Any(l => json.TryGetProperty(l.Cle, out _)))
        {
            foreach (var (champ, valeurs) in LirePlacement(json))
                Remettre(piece, champ, valeurs);
            Attendu(piece, "Timestamp").Fixer(maintenant);
        }
        if (json.TryGetProperty("c", out var c))
            Attendu(piece, "UserData").Fixer(Couleur(c));
        return piece;
    }

    private static Noeud NouvellePiece(Travail travail, Noeud liste, JsonElement json, long maintenant)
    {
        var identifiant = Texte(Exige(json, "id"));
        RefuserAutresCles(json, "id", "p", "u", "a", "c");
        if (identifiant?.StartsWith("B_", StringComparison.Ordinal) != true || travail.Catalogue.Trouver(identifiant) is null)
            throw new ErreurSauvegarde($"Pièce inconnue : {identifiant}");
        var couleur = Couleur(Exige(json, "c"));
        var placement = LirePlacement(json).Select(l => $"\"{l.Champ}\":{l.Valeurs}");
        return liste.Fabriquer(
            $$"""{"Timestamp":{{maintenant}},"ObjectID":"^{{identifiant}}","UserData":{{couleur}},{{string.Join(',', placement)}}}""");
    }

    /// <summary>Position, haut et avant d'une pièce : la clé reçue, le champ écrit, la plus grande valeur permise.</summary>
    private static readonly (string Cle, string Champ, double Limite)[] Placement =
        [("p", "Position", 200), ("u", "Up", 1.01), ("a", "At", 1.01)];

    private static List<(string Champ, string Valeurs)> LirePlacement(JsonElement json) =>
        [.. Placement.Select(l => (l.Champ, TroisNombres(Exige(json, l.Cle), l.Limite)))];

    private static string TroisNombres(JsonElement json, double limite)
    {
        if (json.ValueKind != JsonValueKind.Array || json.GetArrayLength() != 3)
            throw new ErreurSauvegarde(PieceMalPlacee);
        return $"[{string.Join(',', json.EnumerateArray().Select(v =>
            v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var nombre) && Math.Abs(nombre) <= limite
                ? Encoding.ASCII.GetString(EcritureJson.Decimal(nombre)) : throw new ErreurSauvegarde(PieceMalPlacee)))}]";
    }

    /// <summary>La teinte, de 0 à 150, est dans l'octet du bas ; la finition, de 0 à 3, dans les bits 24 et 25.</summary>
    private static int Couleur(JsonElement json) =>
        Entier(json, out var couleur) && (couleur & ~0x030000FF) == 0 && (couleur & 0xFF) <= 150
            ? couleur : throw new ErreurSauvegarde("Couleur inconnue.");
}

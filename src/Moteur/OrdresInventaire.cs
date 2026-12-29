using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Moteur;

/// <summary>L'ordre « inventaire » : il décrit tout le contenu voulu d'un inventaire, pas seulement les différences.</summary>
public static partial class Ordres
{
    private const string ObjetIntrouvable = "Objet d'origine introuvable.";
    private const string PasIci = "Cet objet ne va pas dans cet inventaire.";
    private const string HorsLimites = "Quantité hors limites.";

    private static readonly string[] InventairesDuJoueur =
    [
        "Inventory", "Inventory_TechOnly", "Inventory_Cargo",
        "FreighterInventory", "FreighterInventory_TechOnly", "FreighterInventory_Cargo",
        .. Enumerable.Range(1, 10).Select(n => $"Chest{n}Inventory"),
        "CookingIngredientsInventory", "FishPlatformInventory", "CorvetteStorageInventory", "ChestMagicInventory", "ChestMagic2Inventory",
    ];

    private static readonly string[] InventairesDeVehicule = ["Inventory", "Inventory_TechOnly", "Inventory_Cargo"];

    private readonly record struct Case(int Colonne, int Ligne);

    /// <summary>Un inventaire de la sauvegarde.</summary>
    private sealed record Inventaire(string Ou, Noeud Noeud)
    {
        public bool DeTechnologies => Ou.EndsWith("_TechOnly", StringComparison.Ordinal) || Ou.EndsWith(".Store", StringComparison.Ordinal);

        /// <summary>Hauteur jusqu'où il peut grandir, sur dix colonnes ; zéro s'il garde sa taille.</summary>
        public int HauteurPermise =>
            Ou.StartsWith("Freighter", StringComparison.Ordinal) || Ou.StartsWith("Vehicle", StringComparison.Ordinal) ? 0
            : DeTechnologies ? 6
            : Ou == "Inventory" || Ou.EndsWith(".Inventory", StringComparison.Ordinal) ? 12
            : 0;

        /// <summary>
        /// Le groupe qui fixe la taille des piles. Un vaisseau vide peut porter « Default » alors que le jeu y applique
        /// celui des vaisseaux.
        /// </summary>
        public string? Groupe
        {
            get
            {
                var groupe = Noeud.Chercher("StackSizeGroup/InventoryStackSizeGroup")?.LireTexte();
                return groupe != "Default" || !Ou.StartsWith("ShipOwnership.", StringComparison.Ordinal) ? groupe
                    : Ou.EndsWith("_Cargo", StringComparison.Ordinal) ? "ShipCargo" : "Ship";
            }
        }
    }

    private static Inventaire TrouverInventaire(Noeud joueur, JsonElement json)
    {
        const string inconnu = "Inventaire inconnu.";
        var ou = Texte(json) ?? throw new ErreurSauvegarde(inconnu);
        if (InventairesDuJoueur.Contains(ou))
            return new(ou, Attendu(joueur, ou));

        if (ou.Split('.') is not [var liste, var rang, var nom]
            || !(liste is "ShipOwnership" or "VehicleOwnership" && InventairesDeVehicule.Contains(nom) || liste == "Multitools" && nom == "Store")
            || !int.TryParse(rang, NumberStyles.None, CultureInfo.InvariantCulture, out var place)
            || rang != place.ToString(CultureInfo.InvariantCulture))
            throw new ErreurSauvegarde(inconnu);
        var proprietaire = joueur.Champ(liste)?.Enfants.ElementAtOrDefault(place) ?? throw new ErreurSauvegarde(inconnu);
        return new(ou, Attendu(proprietaire, nom));
    }

    /// <summary>Retient le contenu de départ des inventaires cités ou supprimés : les places « de » s'y rapportent, même après d'autres ordres.</summary>
    private static Dictionary<string, List<Noeud>> Departs(Noeud joueur, List<Demande> demandes)
    {
        var departs = new Dictionary<string, List<Noeud>>();
        foreach (var demande in demandes.Where(d => d.Quoi == "inventaire"))
        {
            var inventaire = TrouverInventaire(joueur, Exige(demande, "ou"));
            if (!departs.TryAdd(inventaire.Ou, [.. Attendu(inventaire.Noeud, "Slots").Enfants]))
                throw new ErreurSauvegarde("Le même inventaire est modifié deux fois.");
        }
        // Ce que contient un vaisseau ou un outil supprimé peut encore partir ailleurs.
        foreach (var demande in demandes)
            foreach (var ou in InventairesSupprimes(demande))
                if (joueur.Chercher(ou.Replace('.', '/') + "/Slots") is { } objets && !departs.TryAdd(ou, [.. objets.Enfants])
                    && !demandes.Any(d => d.Place == demande.Place && d.Quoi == (demande.Quoi == "supprimerOutil" ? "nouvelOutil" : "nouveauVaisseau")))
                    throw new ErreurSauvegarde(ModifieEtSupprime);
        return departs;
    }

    private static IEnumerable<string> InventairesSupprimes(Demande demande) => demande.Quoi switch
    {
        "supprimerVaisseau" => InventairesDeVehicule.Select(nom => $"ShipOwnership.{demande.Place}.{nom}"),
        "supprimerOutil" => [$"Multitools.{demande.Place}.Store"],
        _ => [],
    };

    private static void ChangerInventaire(Travail travail, Demande demande)
    {
        var inventaire = TrouverInventaire(travail.Joueur, Exige(demande, "ou"));
        RefuserFormeInconnue(inventaire.Noeud);
        var (largeur, hauteur) = FixerTaille(inventaire, demande);

        HashSet<Case> Cases(string cle) => [.. Liste(Exige(demande, cle)).Select(c => LireCase(c, largeur, hauteur))];
        var ouvertes = Cases("ouvertes");
        OuvrirCases(Attendu(inventaire.Noeud, "ValidSlotIndices"), ouvertes);
        SurchargerCases(inventaire, Cases("surcharges"), largeur, hauteur);
        FixerObjets(travail, inventaire, Exige(demande, "objets"), ouvertes, largeur, hauteur);
    }

    // --- La grille ---

    /// <summary>Un objet hors de la grille, ou deux sur la même case : la page ne sait pas les montrer, on n'y touche pas.</summary>
    private static void RefuserFormeInconnue(Noeud inventaire)
    {
        var (largeur, hauteur) = Taille(inventaire);
        bool Dedans(Case c) => c.Colonne >= 0 && c.Ligne >= 0 && c.Colonne < largeur && c.Ligne < hauteur;
        var objets = Attendu(inventaire, "Slots").Enfants.Select(o => LireIndex(Attendu(o, "Index"))).ToList();
        if (!objets.All(Dedans) || objets.Distinct().Count() != objets.Count
            || !Attendu(inventaire, "ValidSlotIndices").Enfants.Select(LireIndex).All(Dedans))
            throw new ErreurSauvegarde(StructureInattendue);
    }

    private static (int Largeur, int Hauteur) Taille(Noeud inventaire) =>
        ((int)Attendu(inventaire, "Width").LireEntier(), (int)Attendu(inventaire, "Height").LireEntier());

    private static (int Largeur, int Hauteur) FixerTaille(Inventaire inventaire, Demande demande)
    {
        const string impossible = "Cette taille d'inventaire n'est pas possible.";
        var (largeur, hauteur) = Taille(inventaire.Noeud);
        if (!demande.Contient("taille", out var json))
            return (largeur, hauteur);

        if (json.ValueKind != JsonValueKind.Array || json.GetArrayLength() != 2 || !Entier(json[0], out var l) || !Entier(json[1], out var h))
            throw new ErreurSauvegarde(impossible);
        // Un inventaire déjà plus grand que ce plafond garde sa taille.
        static bool Permise(int voulue, int actuelle, int plafond) => voulue == actuelle || voulue > actuelle && voulue <= plafond;
        var plafond = inventaire.HauteurPermise;
        if (!Permise(l, largeur, plafond > 0 ? 10 : 0) || !Permise(h, hauteur, plafond))
            throw new ErreurSauvegarde(impossible);
        inventaire.Noeud["Width"].Fixer(l);
        inventaire.Noeud["Height"].Fixer(h);
        return (l, h);
    }

    /// <summary>Les cases qui restent ouvertes ne bougent pas ; les nouvelles se mettent à la fin.</summary>
    private static void OuvrirCases(Noeud liste, HashSet<Case> voulues)
    {
        foreach (var fermee in liste.Enfants.Where(c => !voulues.Contains(LireIndex(c))).ToList())
            fermee.Retirer();
        var deja = liste.Enfants.Select(LireIndex).ToHashSet();
        foreach (var nouvelle in ParLigne(voulues.Where(c => !deja.Contains(c))))
            liste.Ajouter(liste.Fabriquer(Index(nouvelle)));
    }

    private static IEnumerable<Case> ParLigne(IEnumerable<Case> cases) => cases.OrderBy(c => c.Ligne).ThenBy(c => c.Colonne);

    /// <summary>Les cases spéciales d'un autre type, et celles hors de la grille, restent en place.</summary>
    private static void SurchargerCases(Inventaire inventaire, HashSet<Case> voulues, int largeur, int hauteur)
    {
        var liste = Attendu(inventaire.Noeud, "SpecialSlots");
        // Une même case peut être inscrite plusieurs fois : on les retire toutes.
        foreach (var (noeud, case_) in CasesSpeciales(liste, "TechBonus").ToList())
            if (case_.Colonne < largeur && case_.Ligne < hauteur && !voulues.Contains(case_))
                noeud.Retirer();
        var deja = CasesSpeciales(liste, "TechBonus").Select(c => c.Case).ToHashSet();
        foreach (var nouvelle in ParLigne(voulues.Where(c => !deja.Contains(c))))
        {
            if (!inventaire.DeTechnologies)
                throw new ErreurSauvegarde("Cet inventaire n'accepte pas de case surchargée.");
            liste.Ajouter(liste.Fabriquer($$"""{"Type":{"InventorySpecialSlotType":"TechBonus"},"Index":{{Index(nouvelle)}}}"""));
        }
    }

    private static IEnumerable<(Noeud Noeud, Case Case)> CasesSpeciales(Noeud liste, string type) =>
        from speciale in liste.Enfants
        where speciale.Chercher("Type/InventorySpecialSlotType")?.LireTexte() == type
        select (speciale, LireIndex(Attendu(speciale, "Index")));

    private static Case LireIndex(Noeud index) => new((int)Attendu(index, "X").LireEntier(), (int)Attendu(index, "Y").LireEntier());

    private static string Index(Case c) => string.Create(CultureInfo.InvariantCulture, $$"""{"X":{{c.Colonne}},"Y":{{c.Ligne}}}""");

    // --- Les objets ---

    /// <summary>La liste suit l'ordre de la demande. Un objet absent de la demande est retiré.</summary>
    private static void FixerObjets(Travail travail, Inventaire inventaire, JsonElement json, HashSet<Case> ouvertes, int largeur, int hauteur)
    {
        var occupees = new HashSet<Case>();
        var voulus = new List<Noeud>();
        foreach (var objet in Liste(json))
        {
            var case_ = LireCase(Exige(objet, "en"), largeur, hauteur);
            if (!occupees.Add(case_))
                throw new ErreurSauvegarde("Deux objets sont sur la même case.");
            if (!objet.TryGetProperty("de", out _))
            {
                // Seul un objet neuf exige une case ouverte : des parties réelles ont des objets sur des cases fermées.
                if (!ouvertes.Contains(case_))
                    throw new ErreurSauvegarde("Un objet est ajouté sur une case fermée.");
                voulus.Add(Creer(travail, inventaire, objet, case_));
                continue;
            }

            RefuserAutresCles(objet, "de", "dou", "en", "q", "reparer");
            var noeud = Reprendre(travail, inventaire, objet, out var dAilleurs);
            FixerQuantite(travail, inventaire, noeud, objet, dAilleurs);
            Attendu(noeud, "Index/X").Fixer(case_.Colonne);
            Attendu(noeud, "Index/Y").Fixer(case_.Ligne);
            if (Oui(objet, "reparer"))
                Reparer(inventaire.Noeud, noeud);
            voulus.Add(noeud);
        }

        var liste = Attendu(inventaire.Noeud, "Slots");
        if (liste.Enfants.SequenceEqual(voulus))
            return;
        foreach (var ancien in liste.Enfants.ToList())
            ancien.Retirer();
        foreach (var voulu in voulus)
            liste.Ajouter(voulu);
    }

    /// <summary>L'objet désigné par « de », et « dou » s'il vient d'un autre inventaire. Il garde toutes ses données.</summary>
    private static Noeud Reprendre(Travail travail, Inventaire inventaire, JsonElement objet, out bool dAilleurs)
    {
        var source = inventaire.Ou;
        if (objet.TryGetProperty("dou", out var dou))
            source = Texte(dou);
        // Une source absente de la demande garderait l'objet : il existerait alors en double.
        if (source is null || !travail.Departs.TryGetValue(source, out var depart)
            || !Entier(objet.GetProperty("de"), out var de) || depart.ElementAtOrDefault(de) is not { } original
            || !travail.Repris.Add(original))
            throw new ErreurSauvegarde(ObjetIntrouvable);
        dAilleurs = source != inventaire.Ou;
        // Un vaisseau supprimé puis remplacé a une liste neuve : l'objet vient alors de l'ancienne.
        if (!dAilleurs)
            return original.Parent == inventaire.Noeud["Slots"] ? original : original.Copier();

        if (EstTechnologie(original) != inventaire.DeTechnologies || DeTechnologies(source) != inventaire.DeTechnologies)
            throw new ErreurSauvegarde(PasIci);
        return original.Copier();
    }

    private static bool DeTechnologies(string ou) => new Inventaire(ou, null!).DeTechnologies;

    private static bool EstTechnologie(Noeud objet) => Attendu(objet, "Type/InventoryType").LireTexte() == "Technology";

    private static void FixerQuantite(Travail travail, Inventaire inventaire, Noeud objet, JsonElement json, bool dAilleurs)
    {
        var quantite = Attendu(objet, "Amount");
        var maximum = Attendu(objet, "MaxAmount");
        // Une pile déjà plus grande que sa limite est gardée, jamais réduite d'office.
        var permise = Math.Max(maximum.LireEntier(), quantite.LireEntier());
        var identifiant = Attendu(objet, "Id").LireTexte().TrimStart('^').Split('#')[0];
        // La pile suit le nouvel inventaire. Une technologie n'en a pas ; un objet inconnu ou tiré au sort garde la sienne.
        if (dAilleurs && !EstTechnologie(objet) && travail.Catalogue.Trouver(identifiant) is { } connu
            && Pile(travail, inventaire, connu) is { } pile)
        {
            permise = pile;
            maximum.Fixer(pile);
        }

        if (json.TryGetProperty("q", out var q))
        {
            if (!Entier(q, out var voulue) || voulue < 1 || voulue > permise)
                throw new ErreurSauvegarde(HorsLimites);
            quantite.Fixer(voulue);
        }
        else if (quantite.LireEntier() > permise)
            throw new ErreurSauvegarde("Cette pile est trop grande pour cet inventaire.");
    }

    private static int? Pile(Travail travail, Inventaire inventaire, Objet objet) => travail.Catalogue.Pile(objet, inventaire.Groupe,
        travail.Joueur.Chercher("DifficultyState/Settings/InventoryStackLimits/InventoryStackLimitsDifficulty")?.LireTexte());

    /// <summary>L'objet est en état et installé, et les cases que bloquait une technologie cassée se libèrent.</summary>
    private static void Reparer(Noeud inventaire, Noeud objet)
    {
        FixerDecimal(Attendu(objet, "DamageFactor"), 0);
        Attendu(objet, "FullyInstalled").Fixer(true);
        foreach (var (noeud, _) in CasesSpeciales(Attendu(inventaire, "SpecialSlots"), "BlockedByBrokenTech").ToList())
            noeud.Retirer();
    }

    private static Noeud Creer(Travail travail, Inventaire inventaire, JsonElement json, Case case_)
    {
        RefuserAutresCles(json, "id", "en", "q", "num", "auto");
        var identifiant = Texte(Exige(json, "id"));
        if (identifiant is null || travail.Catalogue.Trouver(identifiant) is not { } objet)
            throw new ErreurSauvegarde($"Objet inconnu : {identifiant}");
        if (objet.EstTechnologie != inventaire.DeTechnologies)
            throw new ErreurSauvegarde(PasIci);

        // Une technologie s'installe avec sa charge complète.
        var maximum = objet.EstTechnologie ? objet.Nombre
            : Pile(travail, inventaire, objet) ?? throw new ErreurSauvegarde("Cet objet ne peut pas être créé, seulement déplacé.");
        var quantite = objet.EstTechnologie ? maximum : 1;
        if (!objet.EstTechnologie && json.TryGetProperty("q", out var q) && (!Entier(q, out quantite) || quantite < 1 || quantite > maximum))
            throw new ErreurSauvegarde(HorsLimites);

        var numero = Numero(json, objet) is { } n ? "#" + n : "";
        var sorte = objet.Sorte switch { Sorte.Substance => "Substance", Sorte.Produit => "Product", _ => "Technology" };
        var auto = Oui(json, "auto") ? "true" : "false";
        return inventaire.Noeud.Fabriquer(string.Create(CultureInfo.InvariantCulture,
            $$"""{"Type":{"InventoryType":"{{sorte}}"},"Id":"^{{identifiant}}{{numero}}","Amount":{{quantite}},"MaxAmount":{{maximum}},"DamageFactor":0.0,"FullyInstalled":true,"AddedAutomatically":{{auto}},"Index":{{Index(case_)}}}"""));
    }

    /// <summary>
    /// Le numéro qui fixe les bonus d'un module : celui de l'original pour une copie, sinon un tirage. Le jeu en écrit de
    /// un à cinq chiffres. Un autre objet n'en a pas.
    /// </summary>
    private static string? Numero(JsonElement json, Objet objet) =>
        objet.Sorte != Sorte.Module ? null
        : json.TryGetProperty("num", out var num) && Texte(num) is { Length: >= 1 and <= 5 } texte && texte.All(char.IsAsciiDigit) ? texte
        : RandomNumberGenerator.GetInt32(100_000).ToString("D5", CultureInfo.InvariantCulture);

    // --- Lire la demande ---

    private static JsonElement Exige(Demande demande, string cle) => Exige(demande.Json, cle);

    private static JsonElement Exige(JsonElement json, string cle) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(cle, out var valeur) ? valeur : throw new ErreurSauvegarde(Inconnu);

    private static IEnumerable<JsonElement> Liste(JsonElement json) =>
        json.ValueKind == JsonValueKind.Array ? json.EnumerateArray() : throw new ErreurSauvegarde(Inconnu);

    private static void RefuserAutresCles(JsonElement json, params string[] connues)
    {
        if (json.EnumerateObject().Any(c => !connues.Contains(c.Name)))
            throw new ErreurSauvegarde(Inconnu);
    }

    private static bool Oui(JsonElement json, string cle) => json.TryGetProperty(cle, out var valeur) && valeur.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw new ErreurSauvegarde(Inconnu),
    };

    private static Case LireCase(JsonElement json, int largeur, int hauteur)
    {
        if (json.ValueKind != JsonValueKind.Array || json.GetArrayLength() != 2 || !Entier(json[0], out var colonne) || !Entier(json[1], out var ligne))
            throw new ErreurSauvegarde(Inconnu);
        return colonne >= 0 && ligne >= 0 && colonne < largeur && ligne < hauteur
            ? new(colonne, ligne)
            : throw new ErreurSauvegarde("Une case dépasse la taille de l'inventaire.");
    }
}

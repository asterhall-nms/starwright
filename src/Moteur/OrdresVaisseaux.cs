using System.Text.Json;

namespace Moteur;

/// <summary>Les vaisseaux et les multi-outils : les changer, en ajouter, en supprimer, choisir celui qu'on utilise.</summary>
public static partial class Ordres
{
    private const string VaisseauMalForme = "Cet emplacement de vaisseau n'a pas la structure attendue.";
    private const string OutilMalForme = "Cet emplacement d'outil n'a pas la structure attendue.";

    private const string DossierVaisseaux = "MODELS/COMMON/SPACECRAFT/";
    private const string DossierOutils = "MODELS/COMMON/WEAPONS/MULTITOOL/";

    /// <summary>Une personnalisation sans pièces ni couleurs : le jeu tire tout du numéro d'apparence.</summary>
    private const string SansPersonnalisation =
        """{"DescriptorGroups":[],"PaletteID":"^","Colours":[],"TextureOptions":[],"BoneScales":[],"Scale":1.0}""";

    /// <summary>Les types entre lesquels un vaisseau peut passer : ils partagent les mêmes technologies.</summary>
    private static readonly Dictionary<string, string> ModelesVaisseau = new()
    {
        ["Fighter"] = DossierVaisseaux + "FIGHTERS/FIGHTER_PROC.SCENE.MBIN",
        ["Dropship"] = DossierVaisseaux + "DROPSHIPS/DROPSHIP_PROC.SCENE.MBIN",
        ["Scientific"] = DossierVaisseaux + "SCIENTIFIC/SCIENTIFIC_PROC.SCENE.MBIN",
        ["Sail"] = DossierVaisseaux + "SAILSHIP/SAILSHIP_PROC.SCENE.MBIN",
        ["Shuttle"] = DossierVaisseaux + "SHUTTLE/SHUTTLE_PROC.SCENE.MBIN",
        ["Royal"] = DossierVaisseaux + "S-CLASS/S-CLASS_PROC.SCENE.MBIN",
    };

    private static readonly Dictionary<string, string> ModelesNouveauVaisseau = new(ModelesVaisseau)
    {
        ["Alien"] = DossierVaisseaux + "S-CLASS/BIOPARTS/BIOSHIP_PROC.SCENE.MBIN",
        ["Spectre"] = DossierVaisseaux + "S-CLASS/BIOPARTS/BIOFIGHTER.SCENE.MBIN",
    };

    private static readonly Dictionary<string, string> ModelesOutil = new()
    {
        ["classic"] = Outil("MULTITOOL"),
        ["royal"] = Outil("ROYALMULTITOOL"),
        ["sentinel"] = Outil("SENTINELMULTITOOL"),
        ["switch"] = Outil("SWITCHMULTITOOL"),
        ["atlas"] = Outil("ATLASMULTITOOL"),
        ["staff"] = Outil("STAFFMULTITOOL"),
        ["staffatlas"] = Outil("STAFFMULTITOOLATLAS"),
        ["staffruin"] = Outil("STAFFMULTITOOLRUIN"),
        ["staffbone"] = Outil("STAFFMULTITOOLBONE"),
        ["swarm"] = Outil("SWARMMULTITOOL"),
        ["retro"] = Outil("RETROMULTITOOL"),
        ["grub"] = Outil("GRUBCANNONMULTITOOL"),
    };

    /// <summary>Un vaisseau vivant se reconnaît à une caractéristique de plus.</summary>
    private static readonly string[] StatsVivant = ["SHIP_DAMAGE", "SHIP_SHIELD", "SHIP_HYPERDRIVE", "ALIEN_SHIP", "SHIP_AGILE"];

    private static string Outil(string nom) => $"{DossierOutils}{nom}.SCENE.MBIN";

    // --- Vaisseaux ---

    private static void ChangerVaisseau(Travail travail, Demande demande)
    {
        var vaisseau = VaisseauPossede(travail, demande);
        if (demande.Contient("nom", out var nom))
            Attendu(vaisseau, "Name", VaisseauMalForme).Fixer(Nom(nom));
        if (demande.Contient("modele", out var modele))
        {
            var fichier = Choix(modele, ModelesVaisseau, "Type de vaisseau inconnu.");
            if (TypeDe(vaisseau) is null)
                throw new ErreurSauvegarde("Le type de ce vaisseau ne se change pas.");
            Attendu(vaisseau, "Resource/Filename", VaisseauMalForme).Fixer(fichier);
            // Les pièces et les couleurs de l'ancien type n'iraient pas sur le nouveau.
            EffacerPersonnalisation(travail, demande.Place);
        }
        if (demande.Contient("graine", out var graine))
            FixerGraine(Attendu(vaisseau, "Resource/Seed", VaisseauMalForme), Graine(graine));
        FixerClasseEtStats(vaisseau, demande);
        if (demande.Contient("pieces", out var pieces))
            FixerPieces(travail, demande.Place, TypeDe(vaisseau), pieces);
    }

    private static void FixerClasseEtStats(Noeud vaisseau, Demande demande)
    {
        var soute = Attendu(vaisseau, "Inventory", VaisseauMalForme);
        var technologies = Attendu(vaisseau, "Inventory_TechOnly", VaisseauMalForme);
        if (demande.Contient("classe", out var classe))
            FixerClasse(Classe(classe), VaisseauMalForme, soute, technologies, Attendu(vaisseau, "Inventory_Cargo", VaisseauMalForme));
        if (demande.Contient("stats", out var stats))
            FixerStats(stats, StatsVaisseau, soute, technologies);
    }

    /// <summary>Le vaisseau visé, s'il existe.</summary>
    private static Noeud VaisseauPossede(Travail travail, Demande demande)
    {
        var vaisseau = Element(travail, "ShipOwnership", demande);
        return Attendu(vaisseau, "Resource/Seed/0", VaisseauMalForme).LireBooleen()
            ? vaisseau
            : throw new ErreurSauvegarde("Cet emplacement de vaisseau est vide.");
    }

    private static string Fichier(Noeud vaisseau) => Attendu(vaisseau, "Resource/Filename", VaisseauMalForme).LireTexte().ToUpperInvariant();

    private static bool EstCorvette(Noeud vaisseau) => Fichier(vaisseau).Contains("/BIGGS/", StringComparison.Ordinal);

    /// <summary>
    /// Le type d'un vaisseau, d'après le dossier de son modèle. Null s'il est vivant, sentinelle, corvette ou inconnu : il ne peut
    /// alors pas en changer.
    /// </summary>
    private static string? TypeDe(Noeud vaisseau)
    {
        var fichier = Fichier(vaisseau);
        if (fichier.Contains("/BIO", StringComparison.Ordinal) || fichier.Contains("INTERCEPTOR", StringComparison.Ordinal))
            return null;
        return ModelesVaisseau.FirstOrDefault(m => fichier.StartsWith(m.Value[..(m.Value.LastIndexOf('/') + 1)], StringComparison.Ordinal)).Key;
    }

    /// <summary>
    /// La fiche de personnalisation d'un vaisseau. Les six premières places ont les fiches 3 à 8 ; les six suivantes, ajoutées plus
    /// tard par le jeu, les fiches 17 à 22, après celles des véhicules et du cargo. Vu dans des parties de 25 fiches (2024) et de 26 ;
    /// null si la partie en a un autre nombre, car le rang d'un vaisseau n'y serait pas sûr.
    /// </summary>
    private static Noeud? Fiche(Travail travail, int place) =>
        travail.Joueur.Champ("CharacterCustomisationData")?.Enfants is { Count: 25 or 26 } fiches && place < 12
            ? fiches[place < 6 ? place + 3 : place + 11]
            : null;

    private static void EffacerPersonnalisation(Travail travail, int place)
    {
        if (Fiche(travail, place) is not { } fiche)
            return;
        Remettre(fiche, "SelectedPreset", "\"^\"");
        Remettre(fiche, "CustomData", SansPersonnalisation);
    }

    private static void FixerPieces(Travail travail, int place, string? type, JsonElement json)
    {
        if (type is null || !Apparences.Vaisseaux.TryGetValue(type, out var emplacements))
            throw new ErreurSauvegarde("La forme de ce type de vaisseau ne se change pas.");
        var pieces = Pieces(json, emplacements, videPermis: true, "Ces pièces ne vont pas sur ce vaisseau.");
        var groupes = Fiche(travail, place)?.Chercher("CustomData/DescriptorGroups")
            ?? throw new ErreurSauvegarde("Cette sauvegarde ne sait pas garder les pièces d'un vaisseau.");
        Remettre(groupes, pieces);
    }

    /// <summary>Une pièce par emplacement, dans l'ordre. Une liste vide, si elle est permise, rend la forme tirée du numéro.</summary>
    private static string Pieces(JsonElement json, HashSet<string>[] emplacements, bool videPermis, string refus)
    {
        var pieces = json.ValueKind == JsonValueKind.Array ? json.EnumerateArray().Select(Texte).ToList() : throw new ErreurSauvegarde(refus);
        if (pieces.Count == 0 ? !videPermis : pieces.Count != emplacements.Length || pieces.Where((p, i) => p is null || !emplacements[i].Contains(p)).Any())
            throw new ErreurSauvegarde(refus);
        return $"[{string.Join(',', pieces.Select(p => $"\"^{p}\""))}]";
    }

    private static void AjouterVaisseau(Travail travail, Demande demande)
    {
        var fichier = Choix(Exige(demande, "modele"), ModelesNouveauVaisseau, "Type de vaisseau inconnu.");
        var vaisseau = PreparerVaisseau(travail, demande, fichier, Graine(Exige(demande, "graine")), 7, 5);
        if (demande.Contient("pieces", out var pieces))
            FixerPieces(travail, demande.Place, TypeDe(vaisseau), pieces);
    }

    /// <summary>
    /// Installe un vaisseau neuf et vide à la place libre que vise la demande, puis lui donne le nom, la classe et les caractéristiques
    /// demandés. Sert aussi aux corvettes.
    /// </summary>
    private static Noeud PreparerVaisseau(Travail travail, Demande demande, string fichier, string graine, int largeurCargaison, int hauteurCargaison)
    {
        var vaisseau = Element(travail, "ShipOwnership", demande);
        if (Attendu(vaisseau, "Resource/Seed/0", VaisseauMalForme).LireBooleen())
            throw new ErreurSauvegarde("Cet emplacement de vaisseau est déjà pris.");
        ViderVaisseau(travail, vaisseau, demande.Place);
        vaisseau["Resource"]["Filename"].Fixer(fichier);
        FixerGraine(vaisseau["Resource"]["Seed"], graine);

        var stats = fichier.Contains("/BIOPARTS/", StringComparison.Ordinal) ? StatsVivant : StatsVaisseau;
        OuvrirInventaire(vaisseau["Inventory"], "Ship", 10, 12, ouvert: true, stats);
        OuvrirInventaire(vaisseau["Inventory_TechOnly"], "Default", 10, 6, ouvert: true, stats);
        OuvrirInventaire(vaisseau["Inventory_Cargo"], "ShipCargo", largeurCargaison, hauteurCargaison, ouvert: false, stats);

        if (demande.Contient("nom", out var nom))
            vaisseau["Name"].Fixer(Nom(nom));
        FixerClasseEtStats(vaisseau, demande);
        return vaisseau;
    }

    private static void SupprimerVaisseau(Travail travail, Demande demande)
    {
        var vaisseau = VaisseauPossede(travail, demande);
        if (EstCorvette(vaisseau))
            throw new ErreurSauvegarde("Une corvette est aussi une base : elle ne se supprime que dans le jeu.");
        ViderVaisseau(travail, vaisseau, demande.Place);
    }

    /// <summary>Rend une place de vaisseau libre. La taille et la classe de ses inventaires restent : sans case ouverte, elles ne servent plus.</summary>
    private static void ViderVaisseau(Travail travail, Noeud vaisseau, int place)
    {
        Attendu(vaisseau, "Name", VaisseauMalForme).Fixer("");
        Remettre(Attendu(vaisseau, "Resource", VaisseauMalForme), RessourceVide);
        foreach (var nom in InventairesDeVehicule)
            ViderInventaire(Attendu(vaisseau, nom, VaisseauMalForme), VaisseauMalForme);
        EffacerPersonnalisation(travail, place);
        // Vrai, le vaisseau suivant à cette place prendrait les palettes des anciennes versions du jeu.
        travail.Joueur.Champ("ShipUsesLegacyColours")?.Enfants.ElementAtOrDefault(place)?.Fixer(false);
    }

    private static void ChoisirVaisseau(Travail travail, Demande demande)
    {
        VaisseauPossede(travail, demande);
        Attendu(travail.Joueur, "PrimaryShip").Fixer(demande.Place);
    }

    // --- Multi-outils ---

    private static void ChangerOutil(Travail travail, Demande demande)
    {
        var outil = OutilPossede(travail, demande);
        var contenant = Attendu(outil, "Store", OutilMalForme);
        if (demande.Contient("nom", out var nom))
            Attendu(outil, "Name", OutilMalForme).Fixer(Nom(nom));
        if (demande.Contient("classe", out var classe))
            FixerClasse(Classe(classe), OutilMalForme, contenant);
        if (demande.Contient("stats", out var stats))
            FixerStats(stats, StatsOutil, contenant);
        if (demande.Contient("apparence", out var apparence))
            FixerApparence(outil, apparence);
    }

    private static Noeud OutilPossede(Travail travail, Demande demande)
    {
        var outil = Element(travail, "Multitools", demande);
        return Attendu(outil, "Seed/0", OutilMalForme).LireBooleen()
            ? outil
            : throw new ErreurSauvegarde("Cet emplacement d'outil est vide.");
    }

    private static void FixerApparence(Noeud outil, JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object)
            throw new ErreurSauvegarde(Inconnu);
        RefuserAutresCles(json, "modele", "graine", "pieces", "grand");
        const string inconnu = "Modèle d'outil inconnu.";
        var modele = json.TryGetProperty("modele", out var m) ? Texte(m) : null;
        var fichier = modele is not null && ModelesOutil.TryGetValue(modele, out var f) ? f : throw new ErreurSauvegarde(inconnu);
        var graine = Graine(Exige(json, "graine"));

        // Seul le bâton simple se compose de pièces ; les autres modèles perdent celles qu'ils auraient gardées.
        var pieces = json.TryGetProperty("pieces", out var p)
            ? Pieces(p, modele == "staff" ? Apparences.Baton : [], videPermis: modele != "staff", "Ces pièces de bâton ne vont pas ensemble.")
            : modele == "staff" ? throw new ErreurSauvegarde("Ces pièces de bâton ne vont pas ensemble.") : "[]";

        Attendu(outil, "Resource/Filename", OutilMalForme).Fixer(fichier);
        FixerGraine(Attendu(outil, "Seed", OutilMalForme), graine);
        if (outil.Chercher("CustomisationData/DescriptorGroups") is { } groupes)
            Remettre(groupes, pieces);
        else if (pieces != "[]")
            throw new ErreurSauvegarde("Cette sauvegarde ne sait pas garder les pièces d'un bâton.");
        if (json.TryGetProperty("grand", out _))
            Attendu(outil, "IsLarge", OutilMalForme).Fixer(Oui(json, "grand"));
    }

    private static void AjouterOutil(Travail travail, Demande demande)
    {
        var outil = Element(travail, "Multitools", demande);
        if (Attendu(outil, "Seed/0", OutilMalForme).LireBooleen())
            throw new ErreurSauvegarde("Cet emplacement d'outil est déjà pris.");
        if (!demande.Contient("classe", out var classe) || !demande.Contient("stats", out var stats))
            throw new ErreurSauvegarde("Il manque la classe ou les caractéristiques du nouvel outil.");
        var modele = travail.Joueur["Multitools"].Enfants.FirstOrDefault(o => o.Chercher("Seed/0")?.LireBooleen() == true)
            ?? throw new ErreurSauvegarde("Il faut déjà posséder un multi-outil.");

        ViderOutil(outil);
        // La place de l'écran sur l'outil ne se devine pas : on reprend celle d'un outil que la partie connaît.
        foreach (var champ in (string[])["Layout", "ScreenData"])
            if (outil.Champ(champ) is { } ici && modele.Champ(champ) is { } exemple)
                ici.RemplacerPar(exemple.Copier());
        // Les modes de tir de départ de la V1. Le jeu les change dès que le joueur choisit une arme.
        Remettre(outil, "PrimaryMode", "5");
        Remettre(outil, "SecondaryMode", "8");

        var contenant = outil["Store"];
        OuvrirInventaire(contenant, "Default", 10, 6, ouvert: true, StatsOutil);
        if (demande.Contient("nom", out var nom))
            outil["Name"].Fixer(Nom(nom));
        FixerClasse(Classe(classe), OutilMalForme, contenant);
        FixerStats(stats, StatsOutil, contenant);
        FixerApparence(outil, Exige(demande, "apparence"));
    }

    private static void SupprimerOutil(Travail travail, Demande demande) => ViderOutil(OutilPossede(travail, demande));

    /// <summary>Rend une place d'outil libre. Voir <see cref="ViderVaisseau"/>.</summary>
    private static void ViderOutil(Noeud outil)
    {
        Attendu(outil, "Name", OutilMalForme).Fixer("");
        Remettre(Attendu(outil, "Resource", OutilMalForme), RessourceVide);
        Remettre(outil, "Seed", GraineVide);
        ViderInventaire(Attendu(outil, "Store", OutilMalForme), OutilMalForme);
    }

    private static void ChoisirOutil(Travail travail, Demande demande)
    {
        OutilPossede(travail, demande);
        Attendu(travail.Joueur, "ActiveMultioolIndex").Fixer(demande.Place);
    }

    /// <summary>Après une suppression, le vaisseau ou l'outil actuel doit encore exister.</summary>
    private static void ExigerActuels(Noeud joueur, List<Demande> demandes)
    {
        bool Existe(string actuel, string liste, string graine) =>
            joueur.Champ(actuel)?.LireEntier() is >= 0 and <= int.MaxValue and var place
            && joueur.Champ(liste)?.Enfants.ElementAtOrDefault((int)place)?.Chercher(graine)?.LireBooleen() == true;

        if (demandes.Any(d => d.Quoi == "supprimerVaisseau") && !Existe("PrimaryShip", "ShipOwnership", "Resource/Seed/0")
            || demandes.Any(d => d.Quoi == "supprimerOutil") && !Existe("ActiveMultioolIndex", "Multitools", "Seed/0"))
            throw new ErreurSauvegarde("Il faut garder au moins un vaisseau et un multi-outil, et en choisir un comme actuel.");
    }

    // --- Communs ---

    private const string GraineVide = """[false,"0x0"]""";
    private const string RessourceVide = """{"Filename":"","Seed":[false,"0x0"],"ProceduralTexture":{"Samplers":[]},"AltId":""}""";

    /// <summary>Écrire un numéro d'apparence le marque aussi comme utilisé.</summary>
    private static void FixerGraine(Noeud graine, string numero)
    {
        Attendu(graine, "0").Fixer(true);
        Attendu(graine, "1").Fixer(numero);
    }

    /// <summary>Remplace une valeur, sauf si elle s'écrit déjà pareil.</summary>
    private static void Remettre(Noeud noeud, string json)
    {
        var voulu = noeud.Fabriquer(json);
        if (!voulu.MemesOctets(noeud))
            noeud.RemplacerPar(voulu);
    }

    /// <summary>De même pour un champ. Une sauvegarde qui n'a pas ce champ s'en passe.</summary>
    private static void Remettre(Noeud noeud, string champ, string json)
    {
        if (noeud.Champ(champ) is { } actuel)
            Remettre(actuel, json);
    }

    private static void ViderInventaire(Noeud inventaire, string refus)
    {
        foreach (var liste in (string[])["Slots", "ValidSlotIndices", "BaseStatValues", "SpecialSlots"])
            Remettre(Attendu(inventaire, liste, refus), "[]");
    }

    /// <summary>Donne sa taille, son groupe et ses caractéristiques à un inventaire vidé.</summary>
    private static void OuvrirInventaire(Noeud inventaire, string groupe, int largeur, int hauteur, bool ouvert, string[] stats)
    {
        inventaire["Width"].Fixer(largeur);
        inventaire["Height"].Fixer(hauteur);
        Remettre(inventaire, "Version", "1");
        Remettre(inventaire, "StackSizeGroup", $$"""{"InventoryStackSizeGroup":"{{groupe}}"}""");
        var valeurs = stats.Select(s => $$"""{"BaseStatID":"^{{s}}","Value":{{(s == "ALIEN_SHIP" ? "1.0" : "0.0")}}}""");
        Remettre(inventaire, "BaseStatValues", $"[{string.Join(',', valeurs)}]");
        if (!ouvert)
            return;
        var cases = Enumerable.Range(0, largeur * hauteur).Select(n => Index(new Case(n % largeur, n / largeur)));
        Remettre(inventaire, "ValidSlotIndices", $"[{string.Join(',', cases)}]");
    }
}

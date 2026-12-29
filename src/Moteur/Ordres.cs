using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Moteur;

/// <summary>
/// Les changements demandés par la page, appliqués au contenu d'une sauvegarde. Chaque ordre est un objet JSON
/// dont <c>quoi</c> donne le nom ; il ne contient que ce qui change. Le moteur vérifie tout lui-même.
/// </summary>
public static partial class Ordres
{
    private const string Inconnu = "Changement inconnu.";
    private const string EmplacementInconnu = "Emplacement inconnu.";
    private const string ModifieEtSupprime = "Un élément est à la fois modifié et supprimé.";
    private const string StructureInattendue = "Cette sauvegarde n'a pas la structure attendue.";

    private const string DossierCargos = "MODELS/COMMON/SPACECRAFT/INDUSTRIAL/";
    private const string DossierPersonnages = "MODELS/COMMON/PLAYER/PLAYERCHARACTER/";

    private static readonly string[] Classes = ["C", "B", "A", "S"];
    private static readonly string[] StatsVaisseau = ["SHIP_DAMAGE", "SHIP_SHIELD", "SHIP_HYPERDRIVE", "SHIP_AGILE"];
    private static readonly string[] StatsOutil = ["WEAPON_DAMAGE", "WEAPON_MINING", "WEAPON_SCAN"];
    private static readonly string[] StatsCargo = ["FREI_HYPERDRIVE", "FREI_FLEET"];

    private static readonly Dictionary<string, string> Monnaies = new()
    {
        ["unites"] = "Units",
        ["nanites"] = "Nanites",
        ["mercure"] = "Specials",
    };

    private static readonly Dictionary<string, string> ModelesCargo = new()
    {
        ["Tiny"] = DossierCargos + "FREIGHTERTINY_PROC.SCENE.MBIN",
        ["Small"] = DossierCargos + "FREIGHTERSMALL_PROC.SCENE.MBIN",
        ["Normal"] = DossierCargos + "FREIGHTER_PROC.SCENE.MBIN",
        ["Capital"] = DossierCargos + "CAPITALFREIGHTER_PROC.SCENE.MBIN",
        ["Pirate"] = DossierCargos + "PIRATEFREIGHTER.SCENE.MBIN",
    };

    private static readonly Dictionary<string, string> ModelesCapitaine = new()
    {
        ["Traders"] = DossierPersonnages + "NPCGEK.SCENE.MBIN",
        ["Warriors"] = DossierPersonnages + "NPCVYKEEN.SCENE.MBIN",
        ["Explorers"] = DossierPersonnages + "NPCKORVAX.SCENE.MBIN",
    };

    private static readonly string[] Factions =
    [
        "TRA_STANDING", "WAR_STANDING", "EXP_STANDING", "BUI_STANDING",
        "TGUILD_STAND", "WGUILD_STAND", "EGUILD_STAND", "PIRATE_STAND",
    ];

    private static readonly string[] FactionsSysteme =
    [
        "TRA_STANDING", "WAR_STANDING", "EXP_STANDING",
        "TGUILD_STAND", "WGUILD_STAND", "EGUILD_STAND", "SP_POI_MISSIONS",
    ];

    /// <summary>Un ordre : les clés qu'il accepte, s'il vise une place <c>i</c>, et ce qu'il fait.</summary>
    private sealed record Ordre(string[] Cles, bool AvecPlace, Action<Travail, Demande> Appliquer);

    private static readonly Dictionary<string, Ordre> Connus = new()
    {
        ["vaisseau"] = new(["nom", "modele", "graine", "classe", "stats", "pieces"], true, ChangerVaisseau),
        ["nouveauVaisseau"] = new(["nom", "modele", "graine", "classe", "stats", "pieces"], true, AjouterVaisseau),
        ["supprimerVaisseau"] = new([], true, SupprimerVaisseau),
        ["vaisseauActuel"] = new([], true, ChoisirVaisseau),
        ["outil"] = new(["nom", "classe", "stats", "apparence"], true, ChangerOutil),
        ["nouvelOutil"] = new(["nom", "classe", "stats", "apparence"], true, AjouterOutil),
        ["supprimerOutil"] = new([], true, SupprimerOutil),
        ["outilActuel"] = new([], true, ChoisirOutil),
        ["cargo"] = new(["nom", "modele", "graine", "race", "classe", "stats"], false, ChangerCargo),
        ["vehicule"] = new(["nom"], true, ChangerVehicule),
        ["corvette"] = new(["pieces"], true, ChangerCorvette),
        ["nouvelleCorvette"] = new(["nom", "classe", "stats"], true, AjouterCorvette),
        ["fregate"] = new(["nom", "type", "race", "graine", "classe", "stats", "traits", "reparer"], true, ChangerFregate),
        ["nouvelleFregate"] = new(["nom", "type", "race", "graine", "classe", "stats", "traits"], false, AjouterFregate),
        ["supprimerFregate"] = new([], true, SupprimerFregate),
        ["pilote"] = new(["ouvrir", "vide", "race", "type", "graineP", "graineV", "rang", "traits"], true, ChangerPilote),
        ["monnaies"] = new([.. Monnaies.Keys], false, ChangerMonnaies),
        ["reputation"] = new(["valeurs"], false, ChangerReputation),
        ["reputationSysteme"] = new(["valeurs"], true, ChangerReputationSysteme),
        ["base"] = new(["nom"], true, ChangerBase),
        ["teleporteur"] = new(["favori"], true, ChangerTeleporteur),
        ["supprimerTeleporteur"] = new([], true, SupprimerTeleporteur),
        ["inventaire"] = new(["ou", "objets", "ouvertes", "surcharges", "taille"], false, ChangerInventaire),
        ["connaissances"] = new(["t", "p", "r", "m", "glyphes"], false, ChangerConnaissances),
        ["mission"] = new(["id", "de", "a"], true, PasserEtape),
        ["etapes"] = new(["valeurs"], false, ChangerEtapes),
        ["recompenses"] = new(["s", "t", "q", "a"], false, DebloquerRecompenses),
        ["apparence"] = new(["pieces", "motifs", "couleurs", "formes", "taille"], false, ChangerApparence),
        ["titre"] = new(["id"], false, ChangerTitre),
        ["placesCompagnons"] = new(["n"], false, OuvrirPlacesDeCompagnons),
        ["compagnon"] = new(["liste", "nom", "confiance", "traits", "humeurs", "taille", "couleur", "eclore"], true, ChangerCompagnon),
        ["supprimerCompagnon"] = new(["liste"], true, SupprimerCompagnon),
        ["colonie"] = new(["nom", "population", "stats", "atouts"], true, ChangerColonie),
        ["voyage"] = new(["galaxie", "x", "y", "z", "systeme"], false, Voyager),
        ["combat"] = new([], false, ProvoquerCombat),
    };

    /// <summary>
    /// Nom de chaque ordre prêt, et les clés qu'il accepte en plus de sa place <c>i</c>. La page grise tout le reste.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> Prets { get; } =
        Connus.ToDictionary(o => o.Key, o => (IReadOnlyCollection<string>)o.Value.Cles);

    /// <summary>
    /// Applique une liste de changements. Lève une <see cref="ErreurSauvegarde"/> au premier refus : le contenu,
    /// peut-être à moitié changé, est alors à jeter.
    /// </summary>
    public static void Appliquer(Contenu contenu, JsonElement changements, Catalogue catalogue)
    {
        if (changements.ValueKind != JsonValueKind.Array)
            throw new ErreurSauvegarde(Inconnu);
        var demandes = changements.EnumerateArray().Select(Lire).ToList();
        RefuserModifieEtSupprime(demandes);
        var travail = new Travail(contenu.Joueur, catalogue, Departs(contenu.Joueur, demandes)) { Retraits = [.. demandes.Where(EstRetrait)] };

        // Retirer un élément décale les suivants : on le fait à la fin, de la dernière place à la première,
        // pour que toutes les places reçues restent celles de la sauvegarde d'origine.
        foreach (var demande in demandes.Where(d => !EstRetrait(d)))
            Connus[demande.Quoi].Appliquer(travail, demande);
        foreach (var demande in demandes.Where(EstRetrait).OrderByDescending(d => d.Place))
            Connus[demande.Quoi].Appliquer(travail, demande);

        ExigerActuels(contenu.Joueur, demandes);
        AccorderOutilEnMain(contenu.Joueur);
    }

    /// <summary>Ce que partagent les ordres d'une même demande.</summary>
    /// <param name="Joueur">L'état du joueur, modifié sur place.</param>
    /// <param name="Catalogue">Les objets connus.</param>
    /// <param name="Departs">Le contenu de départ de chaque inventaire cité : un objet s'y désigne par sa place.</param>
    private sealed record Travail(Noeud Joueur, Catalogue Catalogue, Dictionary<string, List<Noeud>> Departs)
    {
        /// <summary>Les objets de départ déjà repris : chacun ne sert qu'une fois.</summary>
        public HashSet<Noeud> Repris { get; } = [];

        /// <summary>Les retraits de la demande, faits après tout le reste.</summary>
        public required List<Demande> Retraits { get; init; }
    }

    private static bool EstRetrait(Demande demande) => demande.Quoi is "supprimerTeleporteur" or "supprimerFregate";

    // --- Lire une demande ---

    /// <summary>Un ordre reçu, dont le nom et les clés sont déjà reconnus.</summary>
    private sealed record Demande(string Quoi, int Place, JsonElement Json)
    {
        public bool Contient(string cle, out JsonElement valeur) => Json.TryGetProperty(cle, out valeur);
    }

    private static Demande Lire(JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object
            || !json.TryGetProperty("quoi", out var quoi)
            || Texte(quoi) is not { } nom
            || !Connus.TryGetValue(nom, out var ordre))
            throw new ErreurSauvegarde(Inconnu);

        // Une clé inconnue est refusée, jamais ignorée : le joueur croirait son changement enregistré.
        foreach (var champ in json.EnumerateObject())
            if (champ.Name != "quoi" && !(ordre.AvecPlace && champ.Name == "i") && !ordre.Cles.Contains(champ.Name))
                throw new ErreurSauvegarde(Inconnu);

        var place = -1;
        if (ordre.AvecPlace && !(json.TryGetProperty("i", out var i) && Entier(i, out place) && place >= 0))
            throw new ErreurSauvegarde(EmplacementInconnu);
        return new Demande(nom, place, json);
    }

    /// <summary>Ce que chaque suppression rend impossible à changer dans la même demande.</summary>
    private static readonly Dictionary<string, string> Suppressions = new()
    {
        ["supprimerTeleporteur"] = "teleporteur",
        ["supprimerFregate"] = "fregate",
        ["supprimerVaisseau"] = "vaisseau",
        ["supprimerOutil"] = "outil",
    };

    private static void RefuserModifieEtSupprime(List<Demande> demandes)
    {
        foreach (var (suppression, changement) in Suppressions)
        {
            var retires = new HashSet<int>();
            foreach (var demande in demandes.Where(d => d.Quoi == suppression))
                if (!retires.Add(demande.Place))
                    throw new ErreurSauvegarde(EmplacementInconnu);
            if (demandes.Any(d => d.Quoi == changement && retires.Contains(d.Place)))
                throw new ErreurSauvegarde(ModifieEtSupprime);
        }
        // Un compagnon se désigne par sa liste et sa place.
        static string? Cible(Demande d) => d.Contient("liste", out var liste) ? Texte(liste) + d.Place : null;
        var relaches = demandes.Where(d => d.Quoi == "supprimerCompagnon").Select(Cible).ToHashSet();
        if (demandes.Any(d => d.Quoi == "compagnon" && relaches.Contains(Cible(d))))
            throw new ErreurSauvegarde(ModifieEtSupprime);
    }

    private static string? Texte(JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.String)
            return null;
        try
        {
            return json.GetString();
        }
        catch (InvalidOperationException) // moitié de caractère isolée
        {
            return null;
        }
    }

    private static bool Entier(JsonElement json, out int valeur)
    {
        valeur = 0;
        return json.ValueKind == JsonValueKind.Number && json.TryGetInt32(out valeur);
    }

    private static string Nom(JsonElement json)
    {
        var nom = Texte(json)?.Trim();
        return nom is { Length: >= 1 and <= 40 } && !nom.Any(char.IsControl)
            ? nom
            : throw new ErreurSauvegarde("Un nom doit avoir de 1 à 40 caractères.");
    }

    private static string Classe(JsonElement json) =>
        Texte(json) is { } classe && Classes.Contains(classe) ? classe : throw new ErreurSauvegarde("Classe inconnue.");

    private static string Graine(JsonElement json)
    {
        var graine = Texte(json);
        return graine is { Length: >= 3 and <= 18 } && graine.StartsWith("0x", StringComparison.Ordinal) && graine[2] != '0'
            && graine.AsSpan(2).IndexOfAnyExcept("0123456789ABCDEF") < 0
            ? graine
            : throw new ErreurSauvegarde("Ce numéro d'apparence n'est pas valable.");
    }

    private static string Choix(JsonElement json, Dictionary<string, string> choix, string refus) =>
        Texte(json) is { } cle && choix.TryGetValue(cle, out var valeur) ? valeur : throw new ErreurSauvegarde(refus);

    private static IEnumerable<JsonProperty> Valeurs(JsonElement json) =>
        json.ValueKind == JsonValueKind.Object ? json.EnumerateObject() : throw new ErreurSauvegarde(Inconnu);

    // --- Trouver dans la sauvegarde ---

    private static Noeud Attendu(Noeud noeud, string chemin, string refus = StructureInattendue) =>
        noeud.Chercher(chemin) ?? throw new ErreurSauvegarde(refus);

    /// <summary>L'élément visé d'une liste du joueur.</summary>
    private static Noeud Element(Travail travail, string liste, Demande demande) =>
        travail.Joueur.Champ(liste)?.Enfants.ElementAtOrDefault(demande.Place)
        ?? throw new ErreurSauvegarde(EmplacementInconnu);

    // --- Cargo et véhicules ---

    private static void ChangerCargo(Travail travail, Demande demande)
    {
        var joueur = travail.Joueur;
        if (joueur.Chercher("CurrentFreighter/Filename")?.LireTexte() is null or "")
            throw new ErreurSauvegarde("Cette partie n'a pas de cargo.");

        if (demande.Contient("nom", out var json))
        {
            var nom = Nom(json);
            Attendu(joueur, "PlayerFreighterName").Fixer(nom);
            foreach (var arrivee in joueur.Champ("TeleportEndpoints")?.Enfants ?? [])
                if (arrivee.Champ("TeleporterType")?.LireTexte() == "Freighter")
                    Attendu(arrivee, "Name").Fixer(nom);
        }
        if (demande.Contient("modele", out var modele))
            Attendu(joueur, "CurrentFreighter/Filename").Fixer(Choix(modele, ModelesCargo, "Type de cargo inconnu."));
        if (demande.Contient("graine", out json))
        {
            var graine = Graine(json);
            Attendu(joueur, "CurrentFreighter/Seed/0").Fixer(true);
            Attendu(joueur, "CurrentFreighter/Seed/1").Fixer(graine);
        }
        if (demande.Contient("race", out var race))
            Attendu(joueur, "CurrentFreighterNPC/Filename").Fixer(Choix(race, ModelesCapitaine, "Équipage inconnu."));

        // La cargaison garde sa propre classe : seules la soute et les technologies comptent.
        if (demande.Contient("classe", out var classe))
            FixerClasse(Classe(classe), StructureInattendue, Attendu(joueur, "FreighterInventory"), Attendu(joueur, "FreighterInventory_TechOnly"));
        if (demande.Contient("stats", out var stats))
            FixerStats(stats, StatsCargo, Attendu(joueur, "FreighterInventory"), Attendu(joueur, "FreighterInventory_TechOnly"));
    }

    private static void ChangerVehicule(Travail travail, Demande demande)
    {
        var vehicule = Element(travail, "VehicleOwnership", demande);
        if (demande.Contient("nom", out var nom))
            Attendu(vehicule, "Name").Fixer(Nom(nom));
    }

    private static void FixerClasse(string classe, string refus, params Noeud[] inventaires)
    {
        foreach (var inventaire in inventaires)
            Attendu(inventaire, "Class/InventoryClass", refus).Fixer(classe);
    }

    private static void FixerStats(JsonElement json, string[] connues, params Noeud[] inventaires)
    {
        foreach (var stat in Valeurs(json))
        {
            if (stat.Value.ValueKind != JsonValueKind.Number || !stat.Value.TryGetDouble(out var valeur) || valeur is not (>= 0 and <= 999))
                throw new ErreurSauvegarde("Une caractéristique doit être comprise entre 0 et 999.");
            var trouvees = connues.Contains(stat.Name)
                ? inventaires.Select(i => ParIdentifiant(i.Champ("BaseStatValues"), "BaseStatID", stat.Name)).OfType<Noeud>().ToList()
                : [];
            if (trouvees.Count == 0)
                throw new ErreurSauvegarde("Cette caractéristique n'existe pas dans ta sauvegarde.");
            foreach (var trouvee in trouvees)
                FixerDecimal(Attendu(trouvee, "Value"), valeur);
        }
    }

    /// <summary>Le jeu écrit toujours « 90.0 ». Un autre outil a pu laisser « 90 » : on le remplace alors par un décimal.</summary>
    private static void FixerDecimal(Noeud noeud, double valeur)
    {
        if (noeud.Genre != Genre.Entier)
            noeud.Fixer(valeur);
        else if (!noeud.LireDecimal().Equals(valeur))
            noeud.RemplacerPar(noeud.Fabriquer(Encoding.ASCII.GetString(EcritureJson.Decimal(valeur))));
    }

    /// <summary>L'élément d'une liste qui porte cet identifiant, écrit avec un « ^ » dans la sauvegarde.</summary>
    private static Noeud? ParIdentifiant(Noeud? liste, string champ, string identifiant) =>
        liste?.Enfants.FirstOrDefault(e => e.Champ(champ)?.LireTexte() == "^" + identifiant);

    // --- Monnaies et réputation ---

    private static void ChangerMonnaies(Travail travail, Demande demande)
    {
        foreach (var (cle, champ) in Monnaies)
        {
            if (!demande.Contient(cle, out var json))
                continue;
            if (json.ValueKind != JsonValueKind.Number || !json.TryGetUInt32(out var montant))
                throw new ErreurSauvegarde("Un montant doit être un nombre entier entre 0 et 4 294 967 295.");
            Attendu(travail.Joueur, champ).FixerSansSigne(montant);
        }
    }

    private static void ChangerReputation(Travail travail, Demande demande)
    {
        var groupe = ParIdentifiant(travail.Joueur.Champ("Stats"), "GroupId", "GLOBAL_STATS")
            ?? throw new ErreurSauvegarde(StructureInattendue);
        FixerReputations(groupe, demande, Factions);
    }

    private static void ChangerReputationSysteme(Travail travail, Demande demande)
    {
        var groupe = Element(travail, "Stats", demande);
        if (groupe.Champ("GroupId")?.LireTexte() != "^SYSTEM_STATS")
            throw new ErreurSauvegarde("Système inconnu.");
        FixerReputations(groupe, demande, FactionsSysteme);
    }

    private static void FixerReputations(Noeud groupe, Demande demande, string[] connues)
    {
        if (!demande.Contient("valeurs", out var valeurs))
            return;
        foreach (var reputation in Valeurs(valeurs))
        {
            if (!connues.Contains(reputation.Name))
                throw new ErreurSauvegarde("Faction inconnue.");
            if (!Entier(reputation.Value, out var points) || points is < -5 or > 150)
                throw new ErreurSauvegarde("Une réputation doit être comprise entre -5 et 150.");
            var valeur = ParIdentifiant(groupe.Champ("Stats"), "Id", reputation.Name)?.Champ("Value")
                ?? throw new ErreurSauvegarde("Cette partie ne connaît pas encore cette faction.");
            // Le jeu n'écrit pas les zéros : un compteur nul n'a pas de champ « IntValue ».
            if (valeur.Champ("IntValue") is { } actuelle)
                actuelle.Fixer(points);
            else if (points != 0)
                valeur.AjouterChamp("IntValue", valeur.Fabriquer(points.ToString(CultureInfo.InvariantCulture)));
        }
    }

    // --- Bases et téléporteurs ---

    private static void ChangerBase(Travail travail, Demande demande)
    {
        var visee = Element(travail, "PersistentPlayerBases", demande);
        if (visee.Chercher("BaseType/PersistentBaseTypes")?.LireTexte() != "HomePlanetBase")
            throw new ErreurSauvegarde("Cette base ne se renomme pas ici.");
        if (!demande.Contient("nom", out var json))
            return;

        var nom = Nom(json);
        var actuel = Attendu(visee, "Name");
        foreach (var arrivee in ArriveesDe(visee, actuel.LireTexte(), travail.Joueur))
            arrivee["Name"].Fixer(nom);
        actuel.Fixer(nom);
    }

    /// <summary>
    /// Les téléporteurs d'une base : de type « Base », même adresse et même nom. Si deux bases voisines ont le même nom, la position
    /// les départage.
    /// </summary>
    private static List<Noeud> ArriveesDe(Noeud visee, string nom, Noeud joueur)
    {
        var adresse = Adresse.Lire(Attendu(visee, "GalacticAddress"));
        var arrivees = (joueur.Champ("TeleportEndpoints")?.Enfants ?? [])
            .Where(a => a.Champ("TeleporterType")?.LireTexte() == "Base" && a.Champ("Name")?.LireTexte() == nom
                && a.Champ("UniverseAddress") is { } lieu && Adresse.Lire(lieu) == adresse)
            .ToList();
        var position = visee.Champ("Position")?.ToString();
        var exactes = arrivees.Where(a => a.Champ("Position")?.ToString() == position).ToList();
        return exactes.Count > 0 ? exactes : arrivees;
    }

    private static void ChangerTeleporteur(Travail travail, Demande demande)
    {
        var arrivee = Element(travail, "TeleportEndpoints", demande);
        if (!demande.Contient("favori", out var favori))
            return;
        if (favori.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ErreurSauvegarde(Inconnu);
        // Les sauvegardes de 2024 n'ont pas encore ce champ.
        if (arrivee.Champ("IsFavourite") is { } actuel)
            actuel.Fixer(favori.GetBoolean());
        else if (favori.GetBoolean())
            arrivee.AjouterChamp("IsFavourite", arrivee.Fabriquer("true"));
    }

    private static void SupprimerTeleporteur(Travail travail, Demande demande)
    {
        var arrivee = Element(travail, "TeleportEndpoints", demande);
        if (arrivee.Champ("TeleporterType")?.LireTexte() is not ("Spacestation" or "SpacestationFixPosition"))
            throw new ErreurSauvegarde("Seule une station spatiale se retire des destinations.");
        arrivee.Retirer();
    }

    // --- Outil en main ---

    /// <summary>
    /// Le jeu garde un double de l'outil actuel : son contenu, son modèle et son numéro. Il doit toujours suivre
    /// l'original. Rien n'est écrit quand les deux sont déjà d'accord.
    /// </summary>
    private static void AccorderOutilEnMain(Noeud joueur)
    {
        var place = joueur.Champ("ActiveMultioolIndex")?.LireEntier() ?? -1;
        var outil = place is >= 0 and <= int.MaxValue ? joueur.Champ("Multitools")?.Enfants.ElementAtOrDefault((int)place) : null;
        if (outil?.Chercher("Seed/0")?.LireBooleen() != true)
            return;
        Accorder(outil.Champ("Store"), joueur.Champ("WeaponInventory"));
        Accorder(outil.Champ("Seed"), joueur.Chercher("CurrentWeapon/GenerationSeed"));
        if (outil.Chercher("Resource/Filename") is { } modele && modele.LireTexte() != "")
            Accorder(modele, joueur.Chercher("CurrentWeapon/Filename"));
    }

    private static void Accorder(Noeud? original, Noeud? copie)
    {
        if (original is not null && copie is not null && !original.MemesOctets(copie))
            copie.RemplacerPar(original.Copier());
    }
}

using System.Globalization;
using System.Text.Json;

namespace Moteur;

/// <summary>Les frégates et les pilotes de l'escadron.</summary>
public static partial class Ordres
{
    private const int FregatesMax = 30;
    private const string FregateMalFormee = "Cette frégate n'a pas la structure attendue.";

    private static readonly string[] ClesDePilote = ["race", "type", "graineP", "graineV", "rang", "traits"];
    private static readonly string[] Peuples = ["Traders", "Warriors", "Explorers"];

    // --- Frégates ---

    private static void ChangerFregate(Travail travail, Demande demande)
    {
        var fregate = Element(travail, "FleetFrigates", demande);
        FixerFregate(fregate, demande);
        if (demande.Contient("reparer", out _) && Oui(demande.Json, "reparer"))
        {
            Attendu(fregate, "DamageTaken", FregateMalFormee).Fixer(0);
            Attendu(fregate, "RepairsMade", FregateMalFormee).Fixer(0);
        }
    }

    private static void FixerFregate(Noeud fregate, Demande demande)
    {
        if (demande.Contient("nom", out var nom))
            Attendu(fregate, "CustomName", FregateMalFormee).Fixer(Nom(nom));
        if (demande.Contient("type", out var type))
            Attendu(fregate, "FrigateClass/FrigateClass", FregateMalFormee).Fixer(Parmi(type, Apparences.TypesDeFregate, "Type de frégate inconnu."));
        if (demande.Contient("race", out var race))
            Attendu(fregate, "Race/AlienRace", FregateMalFormee).Fixer(Parmi(race, Peuples, "Équipage inconnu."));
        if (demande.Contient("graine", out var graine))
            FixerGraine(Attendu(fregate, "ResourceSeed", FregateMalFormee), Graine(graine));
        if (demande.Contient("classe", out var classe))
            Attendu(fregate, "InventoryClass/InventoryClass", FregateMalFormee).Fixer(Classe(classe));
        if (demande.Contient("stats", out var stats))
            FixerStatistiques(Attendu(fregate, "Stats", FregateMalFormee), stats);
        if (demande.Contient("traits", out var traits))
            FixerTraits(Attendu(fregate, "TraitIDs", FregateMalFormee), traits);
    }

    private static string Parmi(JsonElement json, IReadOnlyCollection<string> choix, string refus) =>
        Texte(json) is { } texte && choix.Contains(texte) ? texte : throw new ErreurSauvegarde(refus);

    private static void FixerStatistiques(Noeud statistiques, JsonElement json)
    {
        const string refus = "Une statistique de frégate va de -10 à 50.";
        var voulues = json.ValueKind == JsonValueKind.Array ? json.EnumerateArray().ToList() : throw new ErreurSauvegarde(refus);
        if (voulues.Count != statistiques.Enfants.Count)
            throw new ErreurSauvegarde(FregateMalFormee);
        foreach (var (actuelle, voulue) in statistiques.Enfants.Zip(voulues))
        {
            if (!Entier(voulue, out var valeur))
                throw new ErreurSauvegarde(refus);
            // Une valeur que le jeu ou un autre outil a mise hors des bornes peut rester telle quelle.
            if (actuelle.LireEntier() == valeur)
                continue;
            if (valeur is < -10 or > 50)
                throw new ErreurSauvegarde(refus);
            actuelle.Fixer(valeur);
        }
    }

    private static void FixerTraits(Noeud traits, JsonElement json)
    {
        const string refus = "Une frégate a cinq traits.";
        var voulus = json.ValueKind == JsonValueKind.Array ? json.EnumerateArray().Select(Texte).ToList() : throw new ErreurSauvegarde(refus);
        if (voulus.Count != 5 || voulus.Contains(null) || traits.Enfants.Count != 5)
            throw new ErreurSauvegarde(refus);
        var remplis = voulus.Where(t => t != "").ToList();
        if (remplis.Distinct().Count() != remplis.Count)
            throw new ErreurSauvegarde("Le même trait est choisi deux fois.");
        foreach (var (actuel, voulu) in traits.Enfants.Zip(voulus))
        {
            if (actuel.LireTexte() == "^" + voulu)
                continue;
            if (voulu != "" && !Apparences.TraitsDeFregate.Contains(voulu!))
                throw new ErreurSauvegarde($"Trait inconnu : {voulu}");
            actuel.Fixer("^" + voulu);
        }
    }

    private static void AjouterFregate(Travail travail, Demande demande)
    {
        var flotte = Attendu(travail.Joueur, "FleetFrigates");
        if (flotte.Enfants.Count == 0)
            throw new ErreurSauvegarde("Il faut déjà posséder une frégate.");
        // Les frégates à retirer partent à la fin, mais laissent déjà leur place.
        if (flotte.Enfants.Count - travail.Retraits.Count(d => d.Quoi == "supprimerFregate") >= FregatesMax)
            throw new ErreurSauvegarde("Ta flotte est complète : 30 frégates.");
        if (((string[])["type", "race", "graine", "classe", "stats", "traits"]).Any(cle => !demande.Contient(cle, out _)))
            throw new ErreurSauvegarde("Il manque des informations sur la nouvelle frégate.");

        // Une frégate de la flotte donne la structure ; rien de son passé n'est gardé.
        var fregate = flotte.Enfants[0].Copier();
        Remettre(fregate, "CustomName", "\"\"");
        Remettre(fregate, "ForcedTraitsSeed", GraineVide);
        foreach (var compteur in (string[])["TotalNumberOfExpeditions", "TotalNumberOfSuccessfulEvents", "TotalNumberOfFailedEvents",
            "NumberOfTimesDamaged", "RepairsMade", "DamageTaken"])
            Remettre(fregate, compteur, "0");
        FixerFregate(fregate, demande);
        flotte.Ajouter(fregate);
    }

    private static void SupprimerFregate(Travail travail, Demande demande)
    {
        var fregate = Element(travail, "FleetFrigates", demande);
        if (fregate.Parent!.Enfants.Count == 1)
            throw new ErreurSauvegarde("Il faut garder au moins une frégate.");
        // Une expédition désigne ses frégates par leur place : celles qui suivent la frégate retirée reculent d'un rang.
        var places = (travail.Joueur.Champ("FleetExpeditions")?.Enfants ?? []).SelectMany(PlacesDeFregates).ToList();
        if (places.Any(p => p.LireEntier() == demande.Place))
            throw new ErreurSauvegarde("Une frégate partie en expédition ne se supprime pas.");
        foreach (var place in places.Where(p => p.LireEntier() > demande.Place))
            place.Fixer(place.LireEntier() - 1);
        fregate.Retirer();
    }

    /// <summary>
    /// Toutes les places de frégates citées par une expédition : ses listes (<c>AllFrigateIndices</c>, <c>ActiveFrigateIndices</c>…)
    /// et celles de ses événements.
    /// </summary>
    private static IEnumerable<Noeud> PlacesDeFregates(Noeud noeud) =>
        noeud.Genre == Genre.Tableau && noeud.Nom?.EndsWith("FrigateIndices", StringComparison.Ordinal) == true
            ? noeud.Enfants
            : noeud.Enfants.SelectMany(PlacesDeFregates);

    // --- Pilotes ---

    private static void ChangerPilote(Travail travail, Demande demande)
    {
        var pilote = Element(travail, "SquadronPilots", demande);
        if (demande.Contient("ouvrir", out _) && Oui(demande.Json, "ouvrir"))
            Attendu(travail.Joueur, $"SquadronUnlockedPilotSlots/{demande.Place}").Fixer(true);

        if (demande.Contient("vide", out _) && Oui(demande.Json, "vide"))
        {
            Remettre(pilote, "NPCResource", RessourceVide);
            Remettre(pilote, "ShipResource", RessourceVide);
            Remettre(pilote, "PilotRank", "0");
            return;
        }

        if (demande.Contient("race", out var race))
            Attendu(pilote, "NPCResource/Filename").Fixer(Choix(race, ModelesCapitaine, "Équipage inconnu."));
        if (demande.Contient("type", out var type))
            Attendu(pilote, "ShipResource/Filename").Fixer(Choix(type, ModelesVaisseau, "Type de vaisseau inconnu."));
        if (demande.Contient("graineP", out var graine))
            FixerGraine(Attendu(pilote, "NPCResource/Seed"), Graine(graine));
        if (demande.Contient("graineV", out graine))
            FixerGraine(Attendu(pilote, "ShipResource/Seed"), Graine(graine));
        if (demande.Contient("rang", out var rang))
            Attendu(pilote, "PilotRank").Fixer(Array.IndexOf(Classes, Classe(rang)));
        if (demande.Contient("traits", out var traits))
        {
            // Le plus grand entier que la page sache envoyer sans l'arrondir.
            if (traits.ValueKind != JsonValueKind.Number || !traits.TryGetInt64(out var numero) || numero is < 1 or > 9_007_199_254_740_991)
                throw new ErreurSauvegarde("Numéro de traits inconnu.");
            // Le jeu écrit ce numéro en entier, ou en texte « 0x… » quand il est grand.
            Remettre(Attendu(pilote, "TraitsSeed"), numero.ToString(CultureInfo.InvariantCulture));
        }

        // Un pilote sans vaisseau, ou l'inverse, n'existe pas dans le jeu.
        bool Complet(string ressource) =>
            Attendu(pilote, ressource + "/Seed/0").LireBooleen() && Attendu(pilote, ressource + "/Filename").LireTexte() != "";
        if (ClesDePilote.Any(cle => demande.Contient(cle, out _)) && !(Complet("NPCResource") && Complet("ShipResource")))
            throw new ErreurSauvegarde("Il manque des informations sur ce pilote.");
    }
}

using System.Globalization;
using System.Text.Json;

namespace Moteur;

/// <summary>Les ordres sur les compagnons, les colonies et les voyages.</summary>
public static partial class Ordres
{
    private const long Jour = 86400;
    private const int PopulationMax = 175;
    private const int AtoutsMax = 18;

    private static readonly string[] ListesDeCompagnons = ["Pets", "Eggs"];

    /// <summary>Ce que le jeu permet pour chaque statistique d'une colonie : population, bonheur, production, entretien, alerte, dette.</summary>
    private static readonly (int Min, int Max)[] BornesDeColonie = [(0, 175), (-30, 180), (0, 1_500_000), (0, 1_000_000), (0, 100), (0, 10_000_000)];

    // --- Compagnons ---

    private static void OuvrirPlacesDeCompagnons(Travail travail, Demande demande)
    {
        var places = Attendu(travail.Joueur, "UnlockedPetSlots").Enfants;
        if (!Entier(Exige(demande, "n"), out var voulues) || voulues < 0 || voulues > places.Count)
            throw new ErreurSauvegarde(EmplacementInconnu);
        var fermees = places.Where(p => !p.LireBooleen()).ToList();
        foreach (var place in fermees.Take(voulues - (places.Count - fermees.Count)))
            place.Fixer(true);
    }

    private static Noeud Compagnon(Travail travail, Demande demande, out string liste)
    {
        liste = Texte(Exige(demande, "liste")) is { } nom && ListesDeCompagnons.Contains(nom) ? nom : throw new ErreurSauvegarde(EmplacementInconnu);
        var compagnon = Element(travail, liste, demande);
        return EstLa(compagnon) ? compagnon : throw new ErreurSauvegarde("Cet emplacement de compagnon est vide.");
    }

    private static bool EstLa(Noeud compagnon) => Attendu(compagnon, "CreatureSeed/0").LireBooleen();

    private static void ChangerCompagnon(Travail travail, Demande demande)
    {
        var compagnon = Compagnon(travail, demande, out _);
        if (demande.Contient("nom", out var json))
            Attendu(compagnon, "CustomName").Fixer(Nom(json));
        if (demande.Contient("confiance", out json))
            FixerDecimal(Attendu(compagnon, "Trust"), Nombre(json, 0, 1));
        if (demande.Contient("traits", out json))
            FixerSuite(Attendu(compagnon, "Traits"), json, -1, 1);
        if (demande.Contient("humeurs", out json))
            FixerSuite(Attendu(compagnon, "Moods"), json, 0, 1);
        if (demande.Contient("taille", out json))
            FixerDecimal(Attendu(compagnon, "Scale"), Nombre(json, 0.2, 5));
        if (demande.Contient("couleur", out json))
        {
            var graine = Graine(json);
            Attendu(compagnon, "ColourBaseSeed/0").Fixer(true);
            Attendu(compagnon, "ColourBaseSeed/1").Fixer(graine);
        }
        if (Oui(demande.Json, "eclore"))
        {
            // Un œuf éclot un jour après sa ponte.
            var naissance = Attendu(compagnon, "BirthTime");
            naissance.Fixer(Math.Min(naissance.LireEntier(), DateTimeOffset.UtcNow.ToUnixTimeSeconds() - Jour));
        }
    }

    /// <summary>Une liste de même longueur que dans la sauvegarde ; <c>null</c> laisse la valeur en place.</summary>
    private static void FixerSuite(Noeud valeurs, JsonElement json, double min, double max)
    {
        var voulues = Liste(json).ToList();
        if (voulues.Count != valeurs.Enfants.Count)
            throw new ErreurSauvegarde(HorsDuJeu);
        for (var i = 0; i < voulues.Count; i++)
            if (voulues[i].ValueKind != JsonValueKind.Null)
                FixerDecimal(valeurs[i], Nombre(voulues[i], min, max));
    }

    /// <summary>Relâcher un compagnon remet sa place dans l'état exact d'une place vide de la même partie.</summary>
    private static void SupprimerCompagnon(Travail travail, Demande demande)
    {
        var compagnon = Compagnon(travail, demande, out var liste);
        var vide = Attendu(travail.Joueur, liste).Enfants.ToList().FindIndex(c => !EstLa(c));
        if (vide < 0)
            throw new ErreurSauvegarde("Il n'y a aucun emplacement libre pour servir de modèle.");
        compagnon.RemplacerPar(travail.Joueur.Trouver($"{liste}/{vide}").Copier());
        if (liste != "Pets")
            return;

        var accessoires = Attendu(travail.Joueur, "PetAccessoryCustomisation");
        accessoires[demande.Place].RemplacerPar(accessoires[vide].Copier());
        // Les sauvegardes de 2024 n'ont pas encore d'équipe de combat.
        foreach (var membre in travail.Joueur.Chercher("PetBattleTeam/TeamMembers")?.Enfants ?? [])
            if (Attendu(membre, "PetIndex").LireEntier() == demande.Place)
                membre["PetIndex"].Fixer(-1);
    }

    // --- Colonies ---

    private static void ChangerColonie(Travail travail, Demande demande)
    {
        var colonie = Element(travail, "SettlementStatesV2", demande);
        if (!EstAuJoueur(travail.Joueur, colonie))
            throw new ErreurSauvegarde("Cette colonie n'est pas à toi.");
        if (demande.Contient("nom", out var json))
            Attendu(colonie, "Name").Fixer(Nom(json));
        if (demande.Contient("population", out json))
            Attendu(colonie, "Population").Fixer(Borne(json, (0, PopulationMax)));
        if (demande.Contient("stats", out json))
            foreach (var stat in Valeurs(json))
            {
                if (!int.TryParse(stat.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var rang) || rang >= BornesDeColonie.Length)
                    throw new ErreurSauvegarde(HorsDuJeu);
                Attendu(colonie, $"Stats/{rang}").Fixer(Borne(stat.Value, BornesDeColonie[rang]));
            }
        if (demande.Contient("atouts", out json))
            FixerAtouts(travail, Attendu(colonie, "Perks"), json);
    }

    /// <summary>La partie garde aussi les colonies d'autres joueurs. Celles du joueur portent l'un de ses propres identifiants.</summary>
    private static bool EstAuJoueur(Noeud joueur, Noeud colonie)
    {
        var racine = joueur;
        while (racine.Parent is { } parent)
            racine = parent;
        var siens = racine.Chercher("CommonStateData/UsedDiscoveryOwnersV2")?.Enfants ?? [];
        return Attendu(colonie, "UniverseAddress") is not null && new[] { "LID", "UID", "USN" }.Any(cle =>
            colonie.Chercher("Owner/" + cle)?.LireTexte() is { Length: > 0 } proprietaire && siens.Any(s => s.Champ(cle)?.LireTexte() == proprietaire));
    }

    private static int Borne(JsonElement json, (int Min, int Max) bornes) =>
        Entier(json, out var valeur) && valeur >= bornes.Min && valeur <= bornes.Max ? valeur : throw new ErreurSauvegarde(HorsDuJeu);

    /// <summary>Un atout peut porter un numéro, « PROC_JOB#84937 », qui fixe son texte et sa force.</summary>
    private static void FixerAtouts(Travail travail, Noeud atouts, JsonElement json)
    {
        const string inconnue = "Particularité inconnue.";
        var connus = travail.Catalogue.Progression.Atouts;
        var deja = atouts.Enfants.Select(a => SansChapeau(a.LireTexte())).ToHashSet();
        var voulus = Reconnus(json, a => deja.Contains(a) || connus.Contains(a), inconnue);
        if (voulus.Count > Math.Max(AtoutsMax, atouts.Enfants.Count) || voulus.Distinct().Count() != voulus.Count)
            throw new ErreurSauvegarde(inconnue);
        RemplacerListe(atouts, voulus.Select(a => JsonSerializer.Serialize("^" + a)));
    }

    // --- Voyages ---

    private static void Voyager(Travail travail, Demande demande)
    {
        const string inexistante = "Cette adresse n'existe pas.";
        int Lire(string cle, int min, int max) =>
            Entier(Exige(demande, cle), out var valeur) && valeur >= min && valeur <= max ? valeur : throw new ErreurSauvegarde(inexistante);

        var arrivee = Attendu(travail.Joueur, "UniverseAddress");
        Attendu(arrivee, "RealityIndex").Fixer(Lire("galaxie", 0, 255));
        Attendu(arrivee, "GalacticAddress/VoxelX").Fixer(Lire("x", -2048, 2047));
        Attendu(arrivee, "GalacticAddress/VoxelY").Fixer(Lire("y", -128, 127));
        Attendu(arrivee, "GalacticAddress/VoxelZ").Fixer(Lire("z", -2048, 2047));
        Attendu(arrivee, "GalacticAddress/SolarSystemIndex").Fixer(Lire("systeme", 0, 4095));
        Attendu(arrivee, "GalacticAddress/PlanetIndex").Fixer(0);
        Attendu(travail.Joueur.Parent!, "SpawnStateData/LastKnownPlayerState").Fixer("InShip");
    }

    private static void ProvoquerCombat(Travail travail, Demande demande)
    {
        Attendu(travail.Joueur, "TimeLastSpaceBattle").Fixer(0);
        Attendu(travail.Joueur, "WarpsLastSpaceBattle").Fixer(0);
    }
}

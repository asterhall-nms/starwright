namespace Moteur;

/// <summary>Un vaisseau ou un multi-outil. La graine est son numéro d'apparence.</summary>
public sealed record Possession(int Place, string Nom, string Graine);

/// <summary>Ce qu'il faut pour reconnaître une partie et comparer deux de ses versions.</summary>
public sealed record Resume(
    string Nom,
    string Lieu,
    string? Mode,
    bool EnExpedition,
    TimeSpan TempsDeJeu,
    uint Unites,
    uint Nanites,
    uint VifArgent,
    IReadOnlyList<Possession> Vaisseaux,
    IReadOnlyList<Possession> Outils)
{
    public static Resume Lire(Contenu contenu)
    {
        var commun = contenu.Racine["CommonStateData"];
        var joueur = contenu.Joueur;
        return new Resume(
            commun["SaveName"].LireTexte(),
            joueur.Champ("SaveSummary")?.LireTexte() ?? "",
            joueur.Chercher("DifficultyState/Preset/DifficultyPresetType")?.LireTexte(),
            contenu.EnExpedition,
            TimeSpan.FromSeconds(commun["TotalPlayTime"].LireEntier()),
            joueur["Units"].LireEntierSansSigne(),
            joueur["Nanites"].LireEntierSansSigne(),
            joueur["Specials"].LireEntierSansSigne(),
            Possessions(joueur["ShipOwnership"], "Resource/Seed"),
            Possessions(joueur["Multitools"], "Seed"));
    }

    // Une graine est un couple [utilisée, numéro] ; une place libre a une graine non utilisée.
    private static List<Possession> Possessions(Noeud liste, string graine) =>
        liste.Enfants
            .Select((e, place) => (Element: e, Place: place, Graine: e.Trouver(graine)))
            .Where(p => p.Graine[0].LireBooleen())
            .Select(p => new Possession(p.Place, p.Element["Name"].LireTexte(), p.Graine[1].LireTexte()))
            .ToList();
}

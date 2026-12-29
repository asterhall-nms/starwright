using System.Globalization;
using System.Text.Json;

namespace Moteur;

/// <summary>Les ordres de progression : connaissances, missions, compteurs, récompenses, apparence et titre.</summary>
public static partial class Ordres
{
    private const string ConnaissanceInconnue = "Connaissance inconnue.";
    private const string HorsDuJeu = "Une valeur dépasse les limites du jeu.";
    private const int PeuplesDesMots = 9;

    private static readonly string[] FormesDuCorps = ["BODYSHAPE", "HEADPOSE", "GEKBODY"];

    /// <summary>
    /// Une liste d'identifiants du joueur, écrits avec un « ^ ». Elle ne reçoit jamais de doublon, et ce qu'elle contient
    /// déjà d'inconnu y reste.
    /// </summary>
    private sealed class Identifiants(Noeud liste)
    {
        private readonly HashSet<string> _presents = [.. liste.Enfants.Select(e => e.LireTexte())];

        public void Ajouter(string identifiant)
        {
            if (_presents.Add("^" + identifiant))
                liste.Ajouter(liste.Fabriquer(JsonSerializer.Serialize("^" + identifiant)));
        }

        public void Retirer(HashSet<string> identifiants)
        {
            foreach (var element in liste.Enfants.Where(e => identifiants.Contains(SansChapeau(e.LireTexte()))).ToList())
            {
                _presents.Remove(element.LireTexte());
                element.Retirer();
            }
        }
    }

    private static Identifiants ListeDuJoueur(Travail travail, string nom) => new(Attendu(travail.Joueur, nom));

    private static string SansChapeau(string identifiant) => identifiant.StartsWith('^') ? identifiant[1..] : identifiant;

    /// <summary>Des identifiants reçus, tous connus, dans l'ordre reçu.</summary>
    private static List<string> Reconnus(JsonElement json, Func<string, bool> connu, string refus) =>
        [.. Liste(json).Select(e => Texte(e) is { } identifiant && connu(identifiant) ? identifiant : throw new ErreurSauvegarde(refus))];

    // --- Connaissances ---

    private static void ChangerConnaissances(Travail travail, Demande demande)
    {
        var jeu = travail.Catalogue.Progression;
        if (Differences(demande, "t", jeu.Technologies.Contains) is { } technologies)
            Apprendre(technologies, ListeDuJoueur(travail, "KnownTech"));
        if (Differences(demande, "p", jeu.Plans.Contains) is { } plans)
        {
            Apprendre(plans, ListeDuJoueur(travail, "KnownProducts"));
            Apprendre((plans.Plus.FindAll(jeu.Boutique.Contains), plans.Moins.FindAll(jeu.Boutique.Contains)), ListeDuJoueur(travail, "KnownSpecials"));
        }
        if (Differences(demande, "r", jeu.Recettes.Contains) is { } recettes)
            Apprendre(recettes, ListeDuJoueur(travail, "KnownRefinerRecipes"));
        if (Differences(demande, "m", jeu.Mots.ContainsKey) is { } mots)
            ApprendreMots(Attendu(travail.Joueur, "KnownWordGroups"), mots, jeu);
        if (demande.Contient("glyphes", out var json))
            Attendu(travail.Joueur, "KnownPortalRunes").Fixer(Entier(json, out var glyphes) && glyphes is >= 0 and <= 65535
                ? glyphes
                : throw new ErreurSauvegarde("Glyphe inconnu."));
    }

    private static (List<string> Plus, List<string> Moins)? Differences(Demande demande, string cle, Func<string, bool> connu)
    {
        if (!demande.Contient(cle, out var json))
            return null;
        RefuserAutresCles(json, "plus", "moins");
        List<string> Lire(string sens) => json.TryGetProperty(sens, out var liste) ? Reconnus(liste, connu, ConnaissanceInconnue) : [];
        return (Lire("plus"), Lire("moins"));
    }

    private static void Apprendre((List<string> Plus, List<string> Moins) differences, Identifiants liste)
    {
        if (differences.Moins.Count > 0)
            liste.Retirer([.. differences.Moins]);
        foreach (var identifiant in differences.Plus)
            liste.Ajouter(identifiant);
    }

    /// <summary>Un groupe de mots connu porte une marque pour son peuple. Le jeu garde parfois un groupe sans aucune marque.</summary>
    private static void ApprendreMots(Noeud groupes, (List<string> Plus, List<string> Moins) mots, Progression jeu)
    {
        var connus = groupes.Enfants.GroupBy(g => Attendu(g, "Group").LireTexte()).ToDictionary(g => g.Key, g => g.First());
        foreach (var mot in mots.Plus)
        {
            var peuple = jeu.Mots[mot];
            if (connus.TryGetValue("^" + mot, out var groupe))
            {
                var marques = Attendu(groupe, "Races");
                while (marques.Enfants.Count < PeuplesDesMots)
                    marques.Ajouter(marques.Fabriquer("false"));
                marques[peuple].Fixer(true);
                continue;
            }
            var races = Enumerable.Range(0, PeuplesDesMots).Select(n => n == peuple);
            groupe = groupes.Fabriquer(JsonSerializer.Serialize(new { Group = "^" + mot, Races = races }));
            groupes.Ajouter(groupe);
            connus.Add("^" + mot, groupe);
        }
        var oublies = mots.Moins.Select(m => "^" + m).ToHashSet();
        foreach (var groupe in groupes.Enfants.Where(g => oublies.Contains(g["Group"].LireTexte())).ToList())
            groupe.Retirer();
    }

    // --- Missions et compteurs ---

    private static void PasserEtape(Travail travail, Demande demande)
    {
        var jeu = travail.Catalogue.Progression;
        if (Attendu(travail.Joueur, "MissionVersion").LireEntier() != jeu.VersionMissions)
            throw new ErreurSauvegarde("Le jeu a changé ses missions depuis cette version de l'éditeur.");
        var mission = Element(travail, "MissionProgress", demande);
        var identifiant = Texte(Exige(demande, "id"));
        if (!Entier(Exige(demande, "de"), out var de) || !Entier(Exige(demande, "a"), out var a))
            throw new ErreurSauvegarde(Inconnu);

        var progres = Attendu(mission, "Progress");
        if (Attendu(mission, "Mission").LireTexte() != "^" + identifiant || progres.LireEntier() != de)
            throw new ErreurSauvegarde("Cette mission a avancé depuis.");
        if (a <= de)
            throw new ErreurSauvegarde("Une mission ne revient pas en arrière.");
        // On s'arrête à la première étape qui ne se passe pas : « a » peut être très loin.
        var passables = jeu.Etapes.GetValueOrDefault(identifiant!);
        for (var etape = de; etape < a; etape++)
            if (passables?.Contains(etape) != true)
                throw new ErreurSauvegarde("Cette étape se joue dans le jeu.");
        progres.Fixer(a);
        Attendu(mission, "Data").Fixer(0);
    }

    private static void ChangerEtapes(Travail travail, Demande demande)
    {
        var groupe = ParIdentifiant(travail.Joueur.Champ("Stats"), "GroupId", "GLOBAL_STATS")
            ?? throw new ErreurSauvegarde(StructureInattendue);
        foreach (var compteur in Valeurs(Exige(demande, "valeurs")))
        {
            if (Factions.Contains(compteur.Name) || !travail.Catalogue.Progression.Compteurs.TryGetValue(compteur.Name, out var decimale))
                throw new ErreurSauvegarde("Compteur inconnu.");
            if (!Entier(compteur.Value, out var nombre) || nombre < 0)
                throw new ErreurSauvegarde("Un compteur doit être un nombre entier entre 0 et 2 147 483 647.");
            var valeur = ParIdentifiant(groupe.Champ("Stats"), "Id", compteur.Name)?.Champ("Value")
                ?? throw new ErreurSauvegarde("Cette partie ne connaît pas encore ce compteur.");
            FixerCompteur(valeur, decimale, nombre);
        }
    }

    /// <summary>Le jeu n'écrit pas les zéros : un compteur jamais touché n'a pas de champ. Il est alors ajouté, même pour 0.</summary>
    private static void FixerCompteur(Noeud valeur, bool decimale, int nombre)
    {
        var champ = decimale ? "FloatValue" : "IntValue";
        if (valeur.Champ(champ) is not { } actuelle)
        {
            valeur.AjouterChamp(champ, valeur.Fabriquer(nombre.ToString(CultureInfo.InvariantCulture) + (decimale ? ".0" : "")));
        }
        else if (decimale)
            FixerDecimal(actuelle, nombre);
        else
            actuelle.Fixer(nombre);
    }

    // --- Récompenses et titre ---

    private static void DebloquerRecompenses(Travail travail, Demande demande)
    {
        var jeu = travail.Catalogue.Progression;
        foreach (var (sorte, connues) in jeu.Recompenses.OrderBy(r => "stqa".IndexOf(r.Key[0])))
        {
            if (!demande.Contient(sorte, out var json))
                continue;
            var choisies = Reconnus(json, connues.ContainsKey, "Récompense inconnue.");
            var objets = choisies.ConvertAll(r => connues[r]);
            if (sorte is "s" or "t")
                Apprendre((choisies, []), ListeDuJoueur(travail, sorte == "s" ? "RedeemedSeasonRewards" : "RedeemedTwitchRewards"));
            Apprendre((objets, []), ListeDuJoueur(travail, "KnownSpecials"));
            Apprendre((objets.FindAll(jeu.Constructibles.Contains), []), ListeDuJoueur(travail, "KnownProducts"));
        }
    }

    private static void ChangerTitre(Travail travail, Demande demande)
    {
        if (Texte(Exige(demande, "id")) is not { } titre || !travail.Catalogue.Progression.Titres.TryGetValue(titre, out var objet))
            throw new ErreurSauvegarde("Titre inconnu.");
        Attendu(travail.Joueur, "BannerTitleId").Fixer("^" + titre);
        if (objet != "")
            ListeDuJoueur(travail, "KnownSpecials").Ajouter(objet);
    }

    // --- Apparence du personnage ---

    private static void ChangerApparence(Travail travail, Demande demande)
    {
        var fiche = Attendu(travail.Joueur, "CharacterCustomisationData/0");
        var tenue = Attendu(fiche, "CustomData");
        if (demande.Contient("pieces", out var json))
            FixerPieces(travail, Attendu(tenue, "DescriptorGroups"), json);
        if (demande.Contient("motifs", out json))
            FixerMotifs(travail, Attendu(tenue, "TextureOptions"), json);
        if (demande.Contient("couleurs", out json))
            FixerCouleurs(travail, Attendu(tenue, "Colours"), json);
        if (demande.Contient("formes", out json))
            FixerFormes(Attendu(tenue, "BoneScales"), json);
        if (demande.Contient("taille", out json))
            FixerArrondi(Attendu(tenue, "Scale"), Nombre(json, 0.5, 1.5));
        // Une tenue toute prête l'emporterait sur ces choix.
        Attendu(fiche, "SelectedPreset").Fixer("^");
    }

    private static void FixerPieces(Travail travail, Noeud portees, JsonElement json)
    {
        const string inconnue = "Pièce d'apparence inconnue.";
        var jeu = travail.Catalogue.Progression;
        var deja = portees.Enfants.Select(p => SansChapeau(p.LireTexte())).ToHashSet();
        var pieces = Reconnus(json, p => jeu.Peuples.Contains(p) || jeu.Pieces.ContainsKey(p) || deja.Contains(p), inconnue);
        if (pieces.Count(jeu.Peuples.Contains) != 1 || pieces.Distinct().Count() != pieces.Count)
            throw new ErreurSauvegarde(inconnue);
        RemplacerListe(portees, pieces.Select(p => JsonSerializer.Serialize("^" + p)));

        var speciaux = ListeDuJoueur(travail, "KnownSpecials");
        foreach (var piece in pieces)
            if (jeu.Pieces.TryGetValue(piece, out var objet) && objet != "")
                speciaux.Ajouter(objet);
    }

    private static void FixerMotifs(Travail travail, Noeud motifs, JsonElement json)
    {
        var connus = travail.Catalogue.Progression.Motifs;
        var deja = motifs.Enfants.Select(m => (Groupe(m), SansChapeau(Attendu(m, "TextureOptionName").LireTexte()))).ToHashSet();
        var voulus = Valeurs(json).Select(m => (Groupe: m.Name, Motif: Texte(m.Value) ?? "")).ToList();
        if (voulus.Any(m => !(connus.TryGetValue(m.Groupe, out var choix) && choix.Contains(m.Motif)) && !deja.Contains(m)))
            throw new ErreurSauvegarde("Motif inconnu.");
        RemplacerListe(motifs, voulus.Select(m =>
            JsonSerializer.Serialize(new { TextureOptionGroupName = "^" + m.Groupe, TextureOptionName = "^" + m.Motif })));

        static string Groupe(Noeud motif) => SansChapeau(Attendu(motif, "TextureOptionGroupName").LireTexte());
    }

    private static void FixerCouleurs(Travail travail, Noeud couleurs, JsonElement json)
    {
        foreach (var couleur in Valeurs(json))
        {
            var actuelle = couleurs.Enfants.FirstOrDefault(c =>
                Attendu(c, "Palette/Palette").LireTexte() + " " + Attendu(c, "Palette/ColourAlt").LireTexte() == couleur.Name);
            if (actuelle is null && !travail.Catalogue.Progression.Couleurs.Contains(couleur.Name))
                throw new ErreurSauvegarde("Couleur inconnue.");
            var teintes = Liste(couleur.Value).Select(t => Nombre(t, 0, 1)).ToList();
            if (teintes.Count != 3)
                throw new ErreurSauvegarde("Couleur inconnue.");
            if (actuelle is null)
            {
                var nom = couleur.Name.Split(' ');
                actuelle = couleurs.Fabriquer($$$"""{"Palette":{"Palette":"{{{nom[0]}}}","ColourAlt":"{{{nom[1]}}}","Index":-1},"Colour":[0.0,0.0,0.0,1.0]}""");
                couleurs.Ajouter(actuelle);
            }
            for (var i = 0; i < teintes.Count; i++)
                FixerArrondi(Attendu(actuelle, "Colour/" + i.ToString(CultureInfo.InvariantCulture)), teintes[i]);
        }
    }

    private static void FixerFormes(Noeud formes, JsonElement json)
    {
        foreach (var forme in Valeurs(json))
        {
            if (!FormesDuCorps.Contains(forme.Name))
                throw new ErreurSauvegarde("Forme inconnue.");
            var valeur = Nombre(forme.Value, 0, 1);
            if (ParIdentifiant(formes, "BoneName", forme.Name) is not { } actuelle)
            {
                actuelle = formes.Fabriquer($$"""{"BoneName":"^{{forme.Name}}","Scale":0.0}""");
                formes.Ajouter(actuelle);
            }
            FixerArrondi(Attendu(actuelle, "Scale"), valeur);
        }
    }

    // --- Outils ---

    private static double Nombre(JsonElement json, double min, double max) =>
        json.ValueKind == JsonValueKind.Number && json.TryGetDouble(out var valeur) && valeur >= min && valeur <= max
            ? valeur
            : throw new ErreurSauvegarde(HorsDuJeu);

    /// <summary>La page arrondit ces valeurs au millionième pour les montrer : une différence plus petite n'en est pas une.</summary>
    private static void FixerArrondi(Noeud noeud, double valeur)
    {
        if (Math.Abs(noeud.LireDecimal() - valeur) > 1e-6)
            FixerDecimal(noeud, valeur);
    }

    /// <summary>Remplace le contenu d'une liste. Un élément déjà là garde ses octets ; une liste identique ne change pas.</summary>
    private static void RemplacerListe(Noeud liste, IEnumerable<string> elements)
    {
        var anciens = liste.Enfants.ToList();
        var nouveaux = elements.Select(liste.Fabriquer).ToList();
        if (anciens.Count == nouveaux.Count && anciens.Zip(nouveaux).All(p => p.First.MemesOctets(p.Second)))
            return;
        foreach (var ancien in anciens)
            ancien.Retirer();
        foreach (var nouveau in nouveaux)
            liste.Ajouter(nouveau);
    }
}

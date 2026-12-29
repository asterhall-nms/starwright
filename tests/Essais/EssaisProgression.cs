using System.Text;
using System.Text.Json;
using Moteur;

namespace Essais;

/// <summary>Progression, compagnons, colonies et voyages : ce qui change, et que rien d'autre ne bouge.</summary>
public sealed class EssaisProgression
{
    private readonly Contenu _contenu = Contenu.Analyser([.. Fabrique.Coder(Partie()), 0], Fabrique.Noms);

    private Noeud Joueur => _contenu.Joueur;

    // --- Connaissances ---

    [Fact]
    public void Apprendre_ajoute_a_la_fin_sans_doublon_et_garde_l_inconnu() =>
        Changent("""{"quoi":"connaissances","t":{"plus":["PROTECT","LASER"],"moins":["JET1"]},"glyphes":5}""",
            ("KnownTech", """["^INVENTEE","^PROTECT","^LASER"]"""), ("KnownPortalRunes", "5"));

    [Fact]
    public void Un_plan_de_la_boutique_est_note_dans_deux_listes()
    {
        Changent("""{"quoi":"connaissances","p":{"plus":["BASE_HULK_04","CASING"]}}""",
            ("KnownProducts", """["^NANOTUBES","^BASE_HULK_04","^CASING"]"""), ("KnownSpecials", """["^DEJA","^BASE_HULK_04"]"""));
        Appliquer("""{"quoi":"connaissances","p":{"moins":["BASE_HULK_04","CASING"]}}""");
        Assert.Equal(Fabrique.Coder(Partie()), _contenu.Octets()[..^1]);
    }

    [Fact]
    public void Un_identifiant_appris_et_oublie_a_la_fois_reste_appris_en_dernier() =>
        Changent("""{"quoi":"connaissances","t":{"plus":["JET1"],"moins":["JET1"]},"m":{"plus":["ATLAS_THE"],"moins":["ATLAS_THE"]}}""",
            ("KnownTech", """["^INVENTEE","^JET1"]"""));

    [Fact]
    public void Une_recompense_du_journal_est_notee_aussi_avec_les_plans() =>
        Changent("""{"quoi":"recompenses","q":["SPEC_BB_TRACK01"]}""",
            ("KnownSpecials", """["^DEJA","^SPEC_BB_TRACK01"]"""), ("KnownProducts", """["^NANOTUBES","^SPEC_BB_TRACK01"]"""));

    [Fact]
    public void Un_mot_porte_la_marque_de_son_peuple()
    {
        Changent("""{"quoi":"connaissances","m":{"plus":["ATLAS_THE","BUI_A","TRA_A"],"moins":["EXP_A"]}}""",
            ("KnownWordGroups", """
            [{"Group":"^TRA_A","Races":[true,false,false,false,false,false,false,false,false]},
            {"Group":"^BUI_A","Races":[false,false,false,false,false,false,false,false,true]},
            {"Group":"^ATLAS_THE","Races":[false,false,false,false,true,false,false,false,false]}]
            """));
    }

    [Fact]
    public void Un_mot_dont_les_marques_sont_incompletes_les_retrouve()
    {
        var marques = Joueur.Trouver("KnownWordGroups/1/Races");
        while (marques.Enfants.Count > 3)
            marques[3].Retirer();
        Appliquer("""{"quoi":"connaissances","m":{"plus":["BUI_A"]}}""");
        Assert.Equal("[false,false,false,false,false,false,false,false,true]", Lisible(Joueur.Trouver("KnownWordGroups/1/Races")));
    }

    // --- Missions et compteurs ---

    [Fact]
    public void Une_etape_passee_remet_sa_donnee_a_zero() =>
        Changent("""{"quoi":"mission","i":0,"id":"ACT1_STEP6","de":11,"a":14}""", ("MissionProgress/0/Progress", "14"), ("MissionProgress/0/Data", "0"));

    [Fact]
    public void Un_compteur_garde_son_genre()
    {
        Appliquer("""{"quoi":"etapes","valeurs":{"ALIENS_MET":12,"DIST_WALKED":30,"DEATHS":4,"TIME":0,"DIST_FLY":7}}""");
        Assert.Equal(["""{"IntValue":12}""", """{"FloatValue":30.0}""", """{"IntValue":4}""", """{"FloatValue":0.0}""", """{"IntValue":0,"FloatValue":7.0,"Denominator":0.0}"""],
            Joueur.Trouver("Stats/0/Stats").Enfants.Take(5).Select(c => Lisible(c["Value"])));
    }

    // --- Récompenses et titre ---

    [Fact]
    public void Une_recompense_est_recue_et_debloquee() =>
        Changent("""{"quoi":"recompenses","s":["EXPD_DECAL23","EXPD_TITLE23"],"t":["TWITCH_406"],"a":["BUI_HEAD_1"]}""",
            ("RedeemedSeasonRewards", """["^EXPD_DECAL23","^EXPD_TITLE23"]"""), ("RedeemedTwitchRewards", """["^TWITCH_406"]"""),
            ("KnownSpecials", """["^DEJA","^EXPD_DECAL23","^EXPD_TITLE23","^S_POSTER29","^BUI_HEAD_1"]"""),
            ("KnownProducts", """["^NANOTUBES","^EXPD_DECAL23","^S_POSTER29"]"""));

    [Fact]
    public void Un_titre_debloque_son_objet()
    {
        Changent("""{"quoi":"titre","id":"T_TRA1"}""", ("BannerTitleId", "\"^T_TRA1\""));
        Changent("""{"quoi":"titre","id":"T_SHOP1"}""", ("BannerTitleId", "\"^T_SHOP1\""), ("KnownSpecials", """["^DEJA","^SPEC_TITLE1"]"""));
    }

    // --- Apparence ---

    [Fact]
    public void La_tenue_change_et_debloque_ses_pieces() =>
        Changent("""
            {"quoi":"apparence","pieces":["GEK_BASE","GEK_HEAD_1","ANCIENNE"],"motifs":{"TORSO_ASTRO":"TORSO_0"},"couleurs":{"Custom_Torso Primary":[0.5,0,1],"Custom_Legs Primary":[0,0.25,0]},"formes":{"BODYSHAPE":0.5,"GEKBODY":1},"taille":1.2}
            """,
            ("CharacterCustomisationData/0", """
            {"SelectedPreset":"^","CustomData":{"DescriptorGroups":["^GEK_BASE","^GEK_HEAD_1","^ANCIENNE"],"PaletteID":"^",
            "Colours":[{"Palette":{"Palette":"Custom_Torso","ColourAlt":"Primary"},"Colour":[0.5,0.0,1.0,1.0]},{"Palette":{"Palette":"Custom_Legs","ColourAlt":"Primary","Index":-1},"Colour":[0.0,0.25,0.0,1.0]}],
            "TextureOptions":[{"TextureOptionGroupName":"^TORSO_ASTRO","TextureOptionName":"^TORSO_0"}],
            "BoneScales":[{"BoneName":"^BODYSHAPE","Scale":0.5},{"BoneName":"^GEKBODY","Scale":1.0}],"Scale":1.2}}
            """));

    [Fact]
    public void Une_taille_arrondie_par_la_page_n_est_pas_un_changement()
    {
        Joueur.Trouver("CharacterCustomisationData/0/CustomData/Scale").Fixer(1.1000000238418579);
        Appliquer("""{"quoi":"apparence","couleurs":{},"formes":{},"taille":1.1}""");
        Assert.Equal(1.1000000238418579, Joueur.Trouver("CharacterCustomisationData/0/CustomData/Scale").LireDecimal());
    }

    // --- Compagnons ---

    [Fact]
    public void Les_places_s_ouvrent_dans_l_ordre_et_ne_se_ferment_jamais()
    {
        Changent("""{"quoi":"placesCompagnons","n":3}""", ("UnlockedPetSlots", "[true,true,true,false]"));
        Changent("""{"quoi":"placesCompagnons","n":1}""");
    }

    [Fact]
    public void Un_compagnon_change() =>
        Changent("""{"quoi":"compagnon","liste":"Pets","i":0,"nom":"Rex","confiance":1,"traits":[null,-1,0.5],"humeurs":[0,null],"taille":5,"couleur":"0xAB"}""",
            ("Pets/0/CustomName", "\"Rex\""), ("Pets/0/Trust", "1.0"), ("Pets/0/Traits", "[0.1,-1.0,0.5]"), ("Pets/0/Moods", "[0.0,0.5]"),
            ("Pets/0/Scale", "5.0"), ("Pets/0/ColourBaseSeed", """[true,"0xAB"]"""));

    [Fact]
    public void Un_oeuf_pret_a_eclore_a_plus_d_un_jour()
    {
        Appliquer("""{"quoi":"compagnon","liste":"Eggs","i":0,"eclore":true}""");
        var naissance = Joueur.Trouver("Eggs/0/BirthTime").LireEntier();
        Assert.InRange(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - naissance, 86400, 86460);
        Joueur.Trouver("Eggs/0/BirthTime").Fixer(12);
        Changent("""{"quoi":"compagnon","liste":"Eggs","i":0,"eclore":true}""");
    }

    [Fact]
    public void Un_compagnon_relache_ne_laisse_rien()
    {
        var vide = Joueur.Trouver("Pets/1").ToString();
        var nu = Joueur.Trouver("PetAccessoryCustomisation/1").ToString();
        Appliquer("""{"quoi":"supprimerCompagnon","liste":"Pets","i":0}""");
        Assert.Equal(vide, Joueur.Trouver("Pets/0").ToString());
        Assert.Equal(nu, Joueur.Trouver("PetAccessoryCustomisation/0").ToString());
        Assert.Equal([-1L, 2L], Joueur.Trouver("PetBattleTeam/TeamMembers").Enfants.Select(m => m["PetIndex"].LireEntier()));
        Assert.True(Joueur.Trouver("Pets/2/CreatureSeed/0").LireBooleen());
    }

    [Fact]
    public void Un_oeuf_relache_ne_touche_pas_aux_compagnons()
    {
        var pareil = Joueur.Trouver("Pets").ToString();
        Appliquer("""{"quoi":"supprimerCompagnon","liste":"Eggs","i":0}""");
        Assert.False(Joueur.Trouver("Eggs/0/CreatureSeed/0").LireBooleen());
        Assert.Equal(pareil, Joueur.Trouver("Pets").ToString());
        Assert.Equal([0L, 2L], Joueur.Trouver("PetBattleTeam/TeamMembers").Enfants.Select(m => m["PetIndex"].LireEntier()));
    }

    // --- Colonies et voyages ---

    [Fact]
    public void Une_colonie_du_joueur_change() =>
        Changent("""{"quoi":"colonie","i":0,"nom":"Bourg","population":175,"stats":{"1":-30,"5":10000000},"atouts":["STARTING_POS2","PROC_JOB#84937"]}""",
            ("SettlementStatesV2/0/Name", "\"Bourg\""), ("SettlementStatesV2/0/Population", "175"), ("SettlementStatesV2/0/Stats", "[1,-30,3,4,5,10000000,7,8]"),
            ("SettlementStatesV2/0/Perks", """["^STARTING_POS2","^PROC_JOB#84937"]"""));

    [Fact]
    public void Un_voyage_arrive_dans_l_espace_aux_commandes()
    {
        Changent("""{"quoi":"voyage","galaxie":255,"x":-2048,"y":127,"z":2047,"systeme":4095}""",
            ("UniverseAddress", """{"RealityIndex":255,"GalacticAddress":{"VoxelX":-2048,"VoxelY":127,"VoxelZ":2047,"SolarSystemIndex":4095,"PlanetIndex":0}}"""),
            ("%SpawnStateData/LastKnownPlayerState", "\"InShip\""));
    }

    [Fact]
    public void Un_combat_oublie_les_precedents() =>
        Changent("""{"quoi":"combat"}""", ("TimeLastSpaceBattle", "0"), ("WarpsLastSpaceBattle", "0"));

    // --- Refus ---

    [Theory]
    [InlineData("""{"quoi":"connaissances","t":{"plus":["INVENTEE"]}}""", "Connaissance inconnue.")]
    [InlineData("""{"quoi":"connaissances","t":{"moins":["INVENTEE"]}}""", "Connaissance inconnue.")]
    [InlineData("""{"quoi":"connaissances","p":{"plus":["PROTECT"]}}""", "Connaissance inconnue.")]
    [InlineData("""{"quoi":"connaissances","r":{"plus":[3]}}""", "Connaissance inconnue.")]
    [InlineData("""{"quoi":"connaissances","m":{"plus":["^ATLAS_THE"]}}""", "Connaissance inconnue.")]
    [InlineData("""{"quoi":"connaissances","m":{"autre":[]}}""", "Changement inconnu.")]
    [InlineData("""{"quoi":"connaissances","glyphes":65536}""", "Glyphe inconnu.")]
    [InlineData("""{"quoi":"mission","i":0,"id":"ACT1_STEP6","de":10,"a":12}""", "Cette mission a avancé depuis.")]
    [InlineData("""{"quoi":"mission","i":0,"id":"ACT1_STEP5","de":11,"a":12}""", "Cette mission a avancé depuis.")]
    [InlineData("""{"quoi":"mission","i":0,"id":"ACT1_STEP6","de":11,"a":11}""", "Une mission ne revient pas en arrière.")]
    [InlineData("""{"quoi":"mission","i":0,"id":"ACT1_STEP6","de":11,"a":2147483647}""", "Cette étape se joue dans le jeu.")]
    [InlineData("""{"quoi":"etapes","valeurs":{"TRA_STANDING":1}}""", "Compteur inconnu.")]
    [InlineData("""{"quoi":"etapes","valeurs":{"RIEN":1}}""", "Compteur inconnu.")]
    [InlineData("""{"quoi":"etapes","valeurs":{"MONEY":1}}""", "Cette partie ne connaît pas encore ce compteur.")]
    [InlineData("""{"quoi":"etapes","valeurs":{"ALIENS_MET":-1}}""", "Un compteur doit être un nombre entier entre 0 et 2 147 483 647.")]
    [InlineData("""{"quoi":"etapes","valeurs":{"DIST_WALKED":1.5}}""", "Un compteur doit être un nombre entier entre 0 et 2 147 483 647.")]
    [InlineData("""{"quoi":"recompenses","s":["TWITCH_406"]}""", "Récompense inconnue.")]
    [InlineData("""{"quoi":"titre","id":"T_RIEN"}""", "Titre inconnu.")]
    [InlineData("""{"quoi":"apparence","pieces":["GEK_HEAD_1"]}""", "Pièce d'apparence inconnue.")]
    [InlineData("""{"quoi":"apparence","pieces":["GEK_BASE","KORVAX_BASE"]}""", "Pièce d'apparence inconnue.")]
    [InlineData("""{"quoi":"apparence","pieces":["GEK_BASE","RIEN"]}""", "Pièce d'apparence inconnue.")]
    [InlineData("""{"quoi":"apparence","motifs":{"TORSO_ASTRO":"RIEN"}}""", "Motif inconnu.")]
    [InlineData("""{"quoi":"apparence","couleurs":{"Rien Primary":[0,0,0]}}""", "Couleur inconnue.")]
    [InlineData("""{"quoi":"apparence","couleurs":{"Custom_Torso Primary":[0,0]}}""", "Couleur inconnue.")]
    [InlineData("""{"quoi":"apparence","couleurs":{"Custom_Torso Primary":[0,0,1.1]}}""", "Une valeur dépasse les limites du jeu.")]
    [InlineData("""{"quoi":"apparence","formes":{"NMSC_WAIST":0}}""", "Forme inconnue.")]
    [InlineData("""{"quoi":"apparence","taille":1.6}""", "Une valeur dépasse les limites du jeu.")]
    [InlineData("""{"quoi":"placesCompagnons","n":5}""", "Emplacement inconnu.")]
    [InlineData("""{"quoi":"compagnon","liste":"Pets","i":1,"nom":"x"}""", "Cet emplacement de compagnon est vide.")]
    [InlineData("""{"quoi":"compagnon","liste":"Multitools","i":0,"nom":"x"}""", "Emplacement inconnu.")]
    [InlineData("""{"quoi":"compagnon","liste":"Pets","i":0,"taille":0.1}""", "Une valeur dépasse les limites du jeu.")]
    [InlineData("""{"quoi":"compagnon","liste":"Pets","i":0,"traits":[1]}""", "Une valeur dépasse les limites du jeu.")]
    [InlineData("""{"quoi":"compagnon","liste":"Pets","i":0,"nom":"x"},{"quoi":"supprimerCompagnon","liste":"Pets","i":0}""", "Un élément est à la fois modifié et supprimé.")]
    [InlineData("""{"quoi":"colonie","i":1,"nom":"x"}""", "Cette colonie n'est pas à toi.")]
    [InlineData("""{"quoi":"colonie","i":0,"population":176}""", "Une valeur dépasse les limites du jeu.")]
    [InlineData("""{"quoi":"colonie","i":0,"stats":{"4":101}}""", "Une valeur dépasse les limites du jeu.")]
    [InlineData("""{"quoi":"colonie","i":0,"stats":{"6":1}}""", "Une valeur dépasse les limites du jeu.")]
    [InlineData("""{"quoi":"colonie","i":0,"atouts":["RIEN"]}""", "Particularité inconnue.")]
    [InlineData("""{"quoi":"colonie","i":0,"atouts":["STARTING_POS2","STARTING_POS2"]}""", "Particularité inconnue.")]
    [InlineData("""{"quoi":"voyage","galaxie":256,"x":0,"y":0,"z":0,"systeme":0}""", "Cette adresse n'existe pas.")]
    [InlineData("""{"quoi":"voyage","galaxie":0,"x":0,"y":128,"z":0,"systeme":0}""", "Cette adresse n'existe pas.")]
    public void Refus(string ordres, string message) =>
        Assert.Equal(message, Assert.Throws<ErreurSauvegarde>(() => Appliquer(ordres)).Message);

    [Fact]
    public void Une_autre_version_des_missions_verrouille_tout()
    {
        Joueur["MissionVersion"].Fixer(43);
        Refus("""{"quoi":"mission","i":0,"id":"ACT1_STEP6","de":11,"a":12}""", "Le jeu a changé ses missions depuis cette version de l'éditeur.");
    }

    [Fact]
    public void Sans_place_vide_un_compagnon_ne_se_relache_pas()
    {
        Joueur.Trouver("Pets/1/CreatureSeed/0").Fixer(true);
        Refus("""{"quoi":"supprimerCompagnon","liste":"Pets","i":0}""", "Il n'y a aucun emplacement libre pour servir de modèle.");
    }

    // --- Outils d'essai ---

    private void Appliquer(string ordres)
    {
        using var json = JsonDocument.Parse($"[{ordres}]");
        Ordres.Appliquer(_contenu, json.RootElement, EssaisOrdres.Objets);
    }

    /// <summary>Vérifie que ces ordres changent ces valeurs, et rien d'autre. Un chemin en % part du contexte, pas du joueur.</summary>
    private void Changent(string ordres, params (string Chemin, string Valeur)[] attendus)
    {
        var temoin = _contenu.Copier();
        Appliquer(ordres);
        foreach (var (chemin, valeur) in attendus)
        {
            var avant = chemin[0] == '%' ? temoin.Joueur.Parent!.Trouver(chemin[1..]) : temoin.Joueur.Trouver(chemin);
            var apres = avant.Fabriquer(valeur);
            Assert.NotEqual(apres.ToString(), avant.ToString());
            avant.RemplacerPar(apres);
        }
        Assert.Equal(Encoding.UTF8.GetString(temoin.Octets()), Encoding.UTF8.GetString(_contenu.Octets()));
    }

    private static string Lisible(Noeud noeud)
    {
        using var sortie = new MemoryStream();
        noeud.EcrireLisible(sortie);
        return Encoding.UTF8.GetString(sortie.ToArray());
    }

    private static string Partie()
    {
        static string Creature(string graine, string nom, int naissance) =>
            $$"""{"Scale":1.0,"CreatureID":"^X","CreatureSeed":{{graine}},"ColourBaseSeed":[false,"0x0"],"BirthTime":{{naissance}},"CustomName":"{{nom}}","Trust":0.25,"Traits":[0.1,0.2,0.3],"Moods":[0.4,0.5]}""";
        static string Mot(string groupe, int peuple) =>
            $$"""{"Group":"^{{groupe}}","Races":[{{string.Join(",", Enumerable.Range(0, 9).Select(n => n == peuple ? "true" : "false"))}}]}""";
        static string Colonie(string proprietaire) =>
            $$"""{"UniverseAddress":"0x1","Name":"Hameau","Owner":{"LID":"","UID":"{{proprietaire}}","USN":""},"Stats":[1,2,3,4,5,6,7,8],"Perks":["^STARTING_NEG1","^PROC_JOB#84937"],"Population":10}""";
        const string la = "[true,\"0x5\"]", vide = "[false,\"0x0\"]";

        return $$"""
            {"Version":1,"ActiveContext":"Main","CommonStateData":{"UsedDiscoveryOwnersV2":[{"LID":"","UID":"77","USN":""}]},"BaseContext":{"PlayerStateData":{
            "UniverseAddress":{"RealityIndex":0,"GalacticAddress":{"VoxelX":1,"VoxelY":2,"VoxelZ":3,"SolarSystemIndex":4,"PlanetIndex":5} },
            "KnownTech":["^JET1","^INVENTEE"],"KnownProducts":["^NANOTUBES"],"KnownSpecials":["^DEJA"],"KnownRefinerRecipes":[],"KnownPortalRunes":1,
            "KnownWordGroups":[{{Mot("TRA_A", 0)}},{{Mot("BUI_A", -1)}},{{Mot("EXP_A", 2)}}],
            "MissionVersion":42,"MissionProgress":[{"Mission":"^ACT1_STEP6","Progress":11,"Seed":0,"Data":2729,"Stat":0}],
            "Stats":[{"GroupId":"^GLOBAL_STATS","Stats":[{"Id":"^ALIENS_MET","Value":{"IntValue":3} },{"Id":"^DIST_WALKED","Value":{"FloatValue":2.5} },{"Id":"^DEATHS","Value":{} },
            {"Id":"^TIME","Value":{} },{"Id":"^DIST_FLY","Value":{"IntValue":0,"FloatValue":1.5,"Denominator":0.0} },{"Id":"^TRA_STANDING","Value":{} }]}],
            "RedeemedSeasonRewards":[],"RedeemedTwitchRewards":[],"BannerTitleId":"^T_DEFAULT",
            "CharacterCustomisationData":[{"SelectedPreset":"^DEFAUT","CustomData":{"DescriptorGroups":["^ASTRONAUT_BASE","^ANCIENNE"],"PaletteID":"^",
            "Colours":[{"Palette":{"Palette":"Custom_Torso","ColourAlt":"Primary"},"Colour":[0.1,0.2,0.3,1.0]}],"TextureOptions":[],"BoneScales":[{"BoneName":"^BODYSHAPE","Scale":0.0}],"Scale":1.0} }],
            "UnlockedPetSlots":[true,false,true,false],"Pets":[{{Creature(la, "Un", 5)}},{{Creature(vide, "", 0)}},{{Creature(la, "", 5)}}],
            "Eggs":[{{Creature(la, "", 2000000000)}},{{Creature(vide, "", 0)}}],
            "PetAccessoryCustomisation":[{"Data":["^A"]},{"Data":[]},{"Data":["^B"]}],"PetBattleTeam":{"TeamMembers":[{"PetIndex":0},{"PetIndex":2}]},
            "SettlementStatesV2":[{{Colonie("77")}},{{Colonie("88")}}],"TimeLastSpaceBattle":900,"WarpsLastSpaceBattle":4},
            "SpawnStateData":{"LastKnownPlayerState":"OnFoot"} } }
            """.Replace("\n", "").Replace("\r", "").Replace(" }", "}");
    }
}

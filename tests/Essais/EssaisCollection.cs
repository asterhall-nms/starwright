using System.Text;
using System.Text.Json;
using Moteur;

namespace Essais;

/// <summary>Vaisseaux, multi-outils, frégates et pilotes : apparence, ajout, suppression.</summary>
public sealed class EssaisCollection
{
    private const string Vaisseaux = "MODELS/COMMON/SPACECRAFT/";
    private const string Outils = "MODELS/COMMON/WEAPONS/MULTITOOL/";
    private const string Peuples = "MODELS/COMMON/PLAYER/PLAYERCHARACTER/";
    private const string GardeUn = "Il faut garder au moins un vaisseau et un multi-outil, et en choisir un comme actuel.";
    private const string Fregate = """{"quoi":"nouvelleFregate","type":"Pirate","race":"Explorers","graine":"0xF1","classe":"A","stats":[1,2,3,4,-5,0,0,0,0,0,50],"traits":["COMBAT_PRI","","","","FUEL_BAD_1"]}""";

    private readonly Contenu _contenu = Contenu.Analyser([.. Fabrique.Coder(Partie()), 0], Fabrique.Noms);

    private Noeud Joueur => _contenu.Joueur;

    // --- Vaisseaux ---

    [Fact]
    public void Changer_de_type_efface_la_personnalisation()
    {
        Changent("""{"quoi":"vaisseau","i":0,"modele":"Royal","graine":"0xAB12"}""",
            ("ShipOwnership/0/Resource/Filename", $"\"{Vaisseaux}S-CLASS/S-CLASS_PROC.SCENE.MBIN\""),
            ("ShipOwnership/0/Resource/Seed/1", "\"0xAB12\""),
            ("CharacterCustomisationData/3", Tenue()));
    }

    [Fact]
    public void Des_pieces_changent_la_forme_et_gardent_les_couleurs()
    {
        Changent("""{"quoi":"vaisseau","i":0,"pieces":["FIGHT_COCKD","FIGHT_ENGIC","FIGHT_WINGA_FI"]}""",
            ("CharacterCustomisationData/3/CustomData/DescriptorGroups", """["^FIGHT_COCKD","^FIGHT_ENGIC","^FIGHT_WINGA_FI"]"""));
        Appliquer("""{"quoi":"vaisseau","i":0,"pieces":[]}""");
        Assert.Equal("[]", Joueur.Trouver("CharacterCustomisationData/3/CustomData/DescriptorGroups").ToString());
        Assert.Single(Joueur.Trouver("CharacterCustomisationData/3/CustomData/Colours").Enfants);
    }

    [Fact]
    public void Les_pieces_se_verifient_sur_le_nouveau_type()
    {
        Appliquer("""{"quoi":"vaisseau","i":0,"modele":"Scientific","pieces":["SCIEN_COCKAA","SCIEN_L_NONE","SCIEN_R_WINGT_A"]}""");
        Assert.Equal("""["^SCIEN_COCKAA","^SCIEN_L_NONE","^SCIEN_R_WINGT_A"]""", Joueur.Trouver("CharacterCustomisationData/3/CustomData/DescriptorGroups").ToString());
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(5, 8)]
    [InlineData(6, 17)]
    [InlineData(11, 22)]
    public void Chaque_place_a_sa_fiche(int place, int fiche)
    {
        Appliquer($$"""{"quoi":"nouveauVaisseau","i":{{place}},"modele":"Sail","graine":"0x1","pieces":["SAIL_BODYA","SAIL_SAILB","SAIL_WINGBA"]}""");
        for (var n = 0; n < 26; n++)
            Assert.Equal(n == 3 ? 1 : n == fiche ? 3 : 0, Joueur.Trouver($"CharacterCustomisationData/{n}/CustomData/DescriptorGroups").Enfants.Count);
    }

    [Fact]
    public void Une_partie_de_2024_a_une_fiche_de_moins_aux_memes_rangs()
    {
        Joueur.Trouver("CharacterCustomisationData/25").Retirer();
        Changent("""{"quoi":"vaisseau","i":0,"pieces":[]}""", ("CharacterCustomisationData/3/CustomData/DescriptorGroups", "[]"));
        Joueur.Trouver("CharacterCustomisationData/24").Retirer();
        Refuse("""{"quoi":"vaisseau","i":0,"pieces":[]}""", "Cette sauvegarde ne sait pas garder les pièces d'un vaisseau.");
    }

    [Fact]
    public void Un_vaisseau_neuf_est_vide_et_ouvert()
    {
        Changent("""{"quoi":"nouveauVaisseau","i":1,"nom":"Neuf","modele":"Shuttle","graine":"0x2","classe":"S","stats":{"SHIP_DAMAGE":12.5}}""",
            ("ShipOwnership/1/Name", "\"Neuf\""),
            ("ShipOwnership/1/Resource/Filename", $"\"{Vaisseaux}SHUTTLE/SHUTTLE_PROC.SCENE.MBIN\""),
            ("ShipOwnership/1/Resource/Seed", """[true,"0x2"]"""),
            ("ShipOwnership/1/Inventory", Inventaire("Ship", "S", 10, 12, 120, Stats("12.5"))),
            ("ShipOwnership/1/Inventory_TechOnly", Inventaire("Default", "S", 10, 6, 60, Stats("12.5"))),
            ("ShipOwnership/1/Inventory_Cargo", Inventaire("ShipCargo", "S", 7, 5, 0, Stats("0.0"))),
            ("ShipUsesLegacyColours/1", "false"));
    }

    [Theory]
    [InlineData("Alien", "BIOSHIP_PROC")]
    [InlineData("Spectre", "BIOFIGHTER")]
    public void Un_vaisseau_vivant_a_une_caracteristique_de_plus(string modele, string fichier)
    {
        Appliquer($$"""{"quoi":"nouveauVaisseau","i":1,"modele":"{{modele}}","graine":"0x2"}""");
        Assert.Equal($"{Vaisseaux}S-CLASS/BIOPARTS/{fichier}.SCENE.MBIN", Joueur.Trouver("ShipOwnership/1/Resource/Filename").LireTexte());
        foreach (var inventaire in new[] { "Inventory", "Inventory_TechOnly", "Inventory_Cargo" })
            Assert.Equal(["^SHIP_DAMAGE 0", "^SHIP_SHIELD 0", "^SHIP_HYPERDRIVE 0", "^ALIEN_SHIP 1", "^SHIP_AGILE 0"],
                Joueur.Trouver($"ShipOwnership/1/{inventaire}/BaseStatValues").Enfants.Select(s => $"{s["BaseStatID"].LireTexte()} {s["Value"].LireDecimal()}"));
    }

    [Fact]
    public void Supprimer_un_vaisseau_libere_sa_place()
    {
        Changent("""{"quoi":"supprimerVaisseau","i":0},{"quoi":"vaisseauActuel","i":2}""",
            [("PrimaryShip", "2"), .. PlaceLiberee("ShipOwnership/0"), ("CharacterCustomisationData/3", Tenue()), ("ShipUsesLegacyColours/0", "false")]);
    }

    [Fact]
    public void Le_contenu_d_un_vaisseau_supprime_peut_partir_ailleurs()
    {
        Appliquer("""
            {"quoi":"supprimerVaisseau","i":2},
            {"quoi":"inventaire","ou":"ShipOwnership.0.Inventory","ouvertes":[[0,0]],"surcharges":[],"objets":[{"dou":"ShipOwnership.2.Inventory","de":0,"en":[0,0]}]}
            """);
        Assert.Equal("^FUEL1", Joueur.Trouver("ShipOwnership/0/Inventory/Slots/0/Id").LireTexte());
        Assert.Empty(Joueur.Trouver("ShipOwnership/2/Inventory/Slots").Enfants);
    }

    [Fact]
    public void Une_place_liberee_peut_reservir_avec_son_ancien_contenu()
    {
        Appliquer("""
            {"quoi":"supprimerVaisseau","i":2},{"quoi":"nouveauVaisseau","i":2,"modele":"Fighter","graine":"0x3"},
            {"quoi":"inventaire","ou":"ShipOwnership.2.Inventory","ouvertes":[[0,0]],"surcharges":[],"objets":[{"de":0,"en":[0,0]}]}
            """);
        Assert.Equal("^FUEL1", Joueur.Trouver("ShipOwnership/2/Inventory/Slots/0/Id").LireTexte());
        Assert.Equal("0x3", Joueur.Trouver("ShipOwnership/2/Resource/Seed/1").LireTexte());
    }

    // --- Multi-outils ---

    [Fact]
    public void L_outil_en_main_suit_la_nouvelle_apparence() =>
        Changent("""{"quoi":"outil","i":0,"apparence":{"modele":"staff","graine":"0xCD","pieces":["STAFF_HEAD_5A","STAFF_CORE_1","STAFF_POLE_7"],"grand":true}}""",
            ("Multitools/0/Resource/Filename", $"\"{Outils}STAFFMULTITOOL.SCENE.MBIN\""),
            ("Multitools/0/Seed/1", "\"0xCD\""),
            ("Multitools/0/CustomisationData/DescriptorGroups", """["^STAFF_HEAD_5A","^STAFF_CORE_1","^STAFF_POLE_7"]"""),
            ("Multitools/0/IsLarge", "true"),
            ("CurrentWeapon/Filename", $"\"{Outils}STAFFMULTITOOL.SCENE.MBIN\""),
            ("CurrentWeapon/GenerationSeed/1", "\"0xCD\""));

    [Fact]
    public void Un_autre_modele_perd_les_pieces_du_baton()
    {
        Appliquer("""{"quoi":"outil","i":0,"apparence":{"modele":"staff","graine":"0xCD","pieces":["STAFF_HEAD_1","STAFF_CORE_1","STAFF_POLE_1"]}}""");
        Appliquer("""{"quoi":"outil","i":0,"apparence":{"modele":"grub","graine":"0xCD"}}""");
        Assert.Equal("[]", Joueur.Trouver("Multitools/0/CustomisationData/DescriptorGroups").ToString());
    }

    [Fact]
    public void Un_outil_neuf_est_vide_et_ouvert()
    {
        Changent("""{"quoi":"nouvelOutil","i":1,"nom":"Neuf","classe":"A","stats":{"WEAPON_SCAN":7},"apparence":{"modele":"atlas","graine":"0x9"}}""",
            ("Multitools/1/Name", "\"Neuf\""),
            ("Multitools/1/Seed", """[true,"0x9"]"""),
            ("Multitools/1/Resource/Filename", $"\"{Outils}ATLASMULTITOOL.SCENE.MBIN\""),
            ("Multitools/1/ScreenData", """{"ScreenScale":0.03}"""),
            ("Multitools/1/PrimaryMode", "5"),
            ("Multitools/1/SecondaryMode", "8"),
            ("Multitools/1/Store", Inventaire("Default", "A", 10, 6, 60, """{"BaseStatID":"^WEAPON_DAMAGE","Value":0.0},{"BaseStatID":"^WEAPON_MINING","Value":0.0},{"BaseStatID":"^WEAPON_SCAN","Value":7.0}""")));
    }

    [Fact]
    public void Supprimer_l_outil_en_main_met_le_suivant_en_main()
    {
        Appliquer("""{"quoi":"outilActuel","i":2},{"quoi":"supprimerOutil","i":0}""");
        Assert.False(Joueur.Trouver("Multitools/0/Seed/0").LireBooleen());
        Assert.Equal("", Joueur.Trouver("Multitools/0/Resource/Filename").LireTexte());
        Assert.Empty(Joueur.Trouver("Multitools/0/Store/ValidSlotIndices").Enfants);
        Assert.Equal("0xC", Joueur.Trouver("CurrentWeapon/GenerationSeed/1").LireTexte());
        Assert.Equal(Joueur.Trouver("Multitools/2/Store").ToString(), Joueur["WeaponInventory"].ToString());
    }

    // --- Frégates ---

    [Fact]
    public void Une_fregate_change_et_se_repare() =>
        Changent("""{"quoi":"fregate","i":0,"nom":"Brise","type":"Mining","race":"Warriors","graine":"0xF2","classe":"B","stats":[99,50,0,0,-10,0,0,0,0,0,0],"traits":["MINING_PRI","","","","INCONNU"],"reparer":true}""",
            ("FleetFrigates/0/CustomName", "\"Brise\""),
            ("FleetFrigates/0/FrigateClass/FrigateClass", "\"Mining\""),
            ("FleetFrigates/0/Race/AlienRace", "\"Warriors\""),
            ("FleetFrigates/0/ResourceSeed/1", "\"0xF2\""),
            ("FleetFrigates/0/InventoryClass/InventoryClass", "\"B\""),
            ("FleetFrigates/0/Stats/1", "50"),
            ("FleetFrigates/0/Stats/4", "-10"),
            ("FleetFrigates/0/TraitIDs/0", "\"^MINING_PRI\""),
            ("FleetFrigates/0/DamageTaken", "0"),
            ("FleetFrigates/0/RepairsMade", "0"));

    [Fact]
    public void Une_fregate_neuve_n_a_pas_de_passe()
    {
        var premiere = Joueur.Trouver("FleetFrigates/0").ToString();
        Appliquer(Fregate);
        Assert.Equal(premiere, Joueur.Trouver("FleetFrigates/0").ToString());
        var neuve = Joueur["FleetFrigates"].Enfants[^1];
        Assert.Equal(Brut("""
            {"ResourceSeed":[true,"0xF1"],"HomeSystemSeed":[true,"0xAA"],"ForcedTraitsSeed":[false,"0x0"],"CustomName":"","FrigateClass":{"FrigateClass":"Pirate"},"Race":{"AlienRace":"Explorers"},"InventoryClass":{"InventoryClass":"A"},"TotalNumberOfExpeditions":0,"TotalNumberOfSuccessfulEvents":0,"TotalNumberOfFailedEvents":0,"NumberOfTimesDamaged":0,"TraitIDs":["^COMBAT_PRI","^","^","^","^FUEL_BAD_1"],"Stats":[1,2,3,4,-5,0,0,0,0,0,50],"RepairsMade":0,"DamageTaken":0}
            """.Trim()), neuve.ToString());
    }

    [Fact]
    public void Les_expeditions_designent_toujours_les_memes_fregates()
    {
        // Cinq frégates ; la 1 et la 4 sont en expédition, la 0 et la 2 se retirent.
        Appliquer($"{Fregate},{Fregate}");
        Appliquer("""{"quoi":"supprimerFregate","i":0},{"quoi":"fregate","i":4,"nom":"Partie"},{"quoi":"supprimerFregate","i":2}""");
        Assert.Equal(3, Joueur["FleetFrigates"].Enfants.Count);
        Assert.Equal("Partie", Joueur.Trouver("FleetFrigates/2/CustomName").LireTexte());
        Assert.Equal(Brut("""[{"AllFrigateIndices":[0,2],"ActiveFrigateIndices":[2],"DamagedFrigateIndices":[0],"DestroyedFrigateIndices":[],"Events":[{"AffectedFrigateIndices":[2],"RepairingFrigateIndices":[0]}]}]"""),
            Joueur["FleetExpeditions"].ToString());
    }

    [Fact]
    public void Trente_fregates_au_plus_en_comptant_celles_qui_partent()
    {
        while (Joueur["FleetFrigates"].Enfants.Count < 30)
            Joueur["FleetFrigates"].Ajouter(Joueur.Trouver("FleetFrigates/0").Copier());
        Appliquer(Fregate + """,{"quoi":"supprimerFregate","i":0}""");
        Assert.Equal(30, Joueur["FleetFrigates"].Enfants.Count);
        Refuse(Fregate, "Ta flotte est complète : 30 frégates.");
    }

    [Fact]
    public void Il_reste_toujours_une_fregate()
    {
        Joueur["FleetExpeditions"].Enfants[0].Retirer();
        Joueur["FleetFrigates"].Enfants[2].Retirer();
        Refuse("""{"quoi":"supprimerFregate","i":0},{"quoi":"supprimerFregate","i":1}""", "Il faut garder au moins une frégate.");
        Joueur["FleetFrigates"].Enfants[0].Retirer();
        Refuse(Fregate, "Il faut déjà posséder une frégate.");
    }

    // --- Pilotes ---

    [Fact]
    public void Recruter_puis_renvoyer_un_pilote()
    {
        Changent("""{"quoi":"pilote","i":1,"ouvrir":true,"race":"Traders","type":"Sail","graineP":"0x7","graineV":"0x8","rang":"A","traits":9007199254740991}""",
            ("SquadronUnlockedPilotSlots/1", "true"),
            ("SquadronPilots/1/NPCResource/Filename", $"\"{Peuples}NPCGEK.SCENE.MBIN\""),
            ("SquadronPilots/1/NPCResource/Seed", """[true,"0x7"]"""),
            ("SquadronPilots/1/ShipResource/Filename", $"\"{Vaisseaux}SAILSHIP/SAILSHIP_PROC.SCENE.MBIN\""),
            ("SquadronPilots/1/ShipResource/Seed", """[true,"0x8"]"""),
            ("SquadronPilots/1/TraitsSeed", "9007199254740991"),
            ("SquadronPilots/1/PilotRank", "2"));
        Appliquer("""{"quoi":"pilote","i":1,"vide":true,"race":"Traders"}""");
        Assert.Equal(Joueur.Trouver("SquadronPilots/1/NPCResource").ToString(), Joueur.Trouver("SquadronPilots/1/ShipResource").ToString());
        Assert.Equal("""[false,"0x0"]""", Joueur.Trouver("SquadronPilots/1/NPCResource/Seed").ToString());
    }

    [Fact]
    public void Ouvrir_une_place_de_pilote_suffit() =>
        Changent("""{"quoi":"pilote","i":1,"ouvrir":true}""", ("SquadronUnlockedPilotSlots/1", "true"));

    // --- Refus ---

    [Theory]
    [InlineData("""{"quoi":"vaisseau","i":0,"modele":"Alien"}""", "Type de vaisseau inconnu.")]
    [InlineData("""{"quoi":"vaisseau","i":3,"modele":"Royal"}""", "Le type de ce vaisseau ne se change pas.")]
    [InlineData("""{"quoi":"vaisseau","i":3,"pieces":[]}""", "La forme de ce type de vaisseau ne se change pas.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"modele":"Shuttle","pieces":[]}""", "La forme de ce type de vaisseau ne se change pas.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"pieces":["FIGHT_COCKD"]}""", "Ces pièces ne vont pas sur ce vaisseau.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"pieces":["FIGHT_ENGIC","FIGHT_COCKD","FIGHT_WINGA"]}""", "Ces pièces ne vont pas sur ce vaisseau.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"pieces":"FIGHT_COCKD"}""", "Ces pièces ne vont pas sur ce vaisseau.")]
    [InlineData("""{"quoi":"nouveauVaisseau","i":0,"modele":"Sail","graine":"0x1"}""", "Cet emplacement de vaisseau est déjà pris.")]
    [InlineData("""{"quoi":"nouveauVaisseau","i":1,"modele":"Robot","graine":"0x1"}""", "Type de vaisseau inconnu.")]
    [InlineData("""{"quoi":"nouveauVaisseau","i":1,"modele":"Sail","graine":"1"}""", "Ce numéro d'apparence n'est pas valable.")]
    [InlineData("""{"quoi":"nouveauVaisseau","i":1,"modele":"Sail"}""", "Changement inconnu.")]
    [InlineData("""{"quoi":"nouveauVaisseau","i":12,"modele":"Sail","graine":"0x1"}""", "Emplacement inconnu.")]
    [InlineData("""{"quoi":"supprimerVaisseau","i":1}""", "Cet emplacement de vaisseau est vide.")]
    [InlineData("""{"quoi":"supprimerVaisseau","i":3}""", "Une corvette est aussi une base : elle ne se supprime que dans le jeu.")]
    [InlineData("""{"quoi":"supprimerVaisseau","i":0}""", GardeUn)]
    [InlineData("""{"quoi":"vaisseauActuel","i":2},{"quoi":"supprimerVaisseau","i":2}""", GardeUn)]
    [InlineData("""{"quoi":"supprimerVaisseau","i":2},{"quoi":"vaisseau","i":2,"nom":"x"}""", "Un élément est à la fois modifié et supprimé.")]
    [InlineData("""{"quoi":"supprimerVaisseau","i":2},{"quoi":"inventaire","ou":"ShipOwnership.2.Inventory","ouvertes":[],"surcharges":[],"objets":[]}""", "Un élément est à la fois modifié et supprimé.")]
    [InlineData("""{"quoi":"vaisseauActuel","i":1}""", "Cet emplacement de vaisseau est vide.")]
    [InlineData("""{"quoi":"supprimerOutil","i":0}""", GardeUn)]
    [InlineData("""{"quoi":"supprimerOutil","i":1}""", "Cet emplacement d'outil est vide.")]
    [InlineData("""{"quoi":"outilActuel","i":1}""", "Cet emplacement d'outil est vide.")]
    [InlineData("""{"quoi":"outil","i":0,"apparence":{"modele":"laser","graine":"0x1"}}""", "Modèle d'outil inconnu.")]
    [InlineData("""{"quoi":"outil","i":0,"apparence":{"modele":"staff","graine":"0x1"}}""", "Ces pièces de bâton ne vont pas ensemble.")]
    [InlineData("""{"quoi":"outil","i":0,"apparence":{"modele":"staff","graine":"0x1","pieces":["STAFF_HEAD_4","STAFF_CORE_1","STAFF_POLE_1"]}}""", "Ces pièces de bâton ne vont pas ensemble.")]
    [InlineData("""{"quoi":"outil","i":0,"apparence":{"modele":"royal","graine":"0x1","pieces":["STAFF_HEAD_1","STAFF_CORE_1","STAFF_POLE_1"]}}""", "Ces pièces de bâton ne vont pas ensemble.")]
    [InlineData("""{"quoi":"outil","i":0,"apparence":{"modele":"royal","graine":"0x1","autre":1}}""", "Changement inconnu.")]
    [InlineData("""{"quoi":"nouvelOutil","i":0,"classe":"S","stats":{},"apparence":{"modele":"royal","graine":"0x1"}}""", "Cet emplacement d'outil est déjà pris.")]
    [InlineData("""{"quoi":"nouvelOutil","i":1,"stats":{},"apparence":{"modele":"royal","graine":"0x1"}}""", "Il manque la classe ou les caractéristiques du nouvel outil.")]
    [InlineData("""{"quoi":"fregate","i":3,"nom":"x"}""", "Emplacement inconnu.")]
    [InlineData("""{"quoi":"fregate","i":0,"type":"Grand"}""", "Type de frégate inconnu.")]
    [InlineData("""{"quoi":"fregate","i":0,"race":"Robots"}""", "Équipage inconnu.")]
    [InlineData("""{"quoi":"fregate","i":0,"stats":[1]}""", "Cette frégate n'a pas la structure attendue.")]
    [InlineData("""{"quoi":"fregate","i":0,"stats":[51,0,0,0,0,0,0,0,0,0,0]}""", "Une statistique de frégate va de -10 à 50.")]
    [InlineData("""{"quoi":"fregate","i":0,"stats":[1.5,0,0,0,0,0,0,0,0,0,0]}""", "Une statistique de frégate va de -10 à 50.")]
    [InlineData("""{"quoi":"fregate","i":0,"traits":["COMBAT_PRI"]}""", "Une frégate a cinq traits.")]
    [InlineData("""{"quoi":"fregate","i":0,"traits":["COMBAT_PRI","COMBAT_PRI","","",""]}""", "Le même trait est choisi deux fois.")]
    [InlineData("""{"quoi":"fregate","i":0,"traits":["COMBAT_PRI","RAPIDE","","",""]}""", "Trait inconnu : RAPIDE")]
    [InlineData("""{"quoi":"nouvelleFregate","type":"Combat"}""", "Il manque des informations sur la nouvelle frégate.")]
    [InlineData("""{"quoi":"supprimerFregate","i":1}""", "Une frégate partie en expédition ne se supprime pas.")]
    [InlineData("""{"quoi":"supprimerFregate","i":0},{"quoi":"fregate","i":0,"nom":"x"}""", "Un élément est à la fois modifié et supprimé.")]
    [InlineData("""{"quoi":"pilote","i":1,"race":"Traders","graineP":"0x1"}""", "Il manque des informations sur ce pilote.")]
    [InlineData("""{"quoi":"pilote","i":1,"rang":"S"}""", "Il manque des informations sur ce pilote.")]
    [InlineData("""{"quoi":"pilote","i":0,"type":"Alien"}""", "Type de vaisseau inconnu.")]
    [InlineData("""{"quoi":"pilote","i":0,"traits":0}""", "Numéro de traits inconnu.")]
    [InlineData("""{"quoi":"pilote","i":0,"traits":9007199254740992}""", "Numéro de traits inconnu.")]
    [InlineData("""{"quoi":"pilote","i":4,"ouvrir":true}""", "Emplacement inconnu.")]
    public void Refus(string ordres, string message) => Refuse(ordres, message);

    // --- Outils d'essai ---

    private void Appliquer(string ordres)
    {
        using var json = JsonDocument.Parse($"[{ordres}]");
        Ordres.Appliquer(_contenu, json.RootElement, EssaisOrdres.Objets);
    }

    private void Refuse(string ordres, string message) =>
        Assert.Equal(message, Assert.Throws<ErreurSauvegarde>(() => Appliquer(ordres)).Message);

    /// <summary>Vérifie que ces ordres changent ces valeurs, et rien d'autre dans tout le contenu.</summary>
    private void Changent(string ordres, params (string Chemin, string Valeur)[] attendus)
    {
        var temoin = _contenu.Copier();
        Appliquer(ordres);
        foreach (var (chemin, valeur) in attendus)
        {
            var avant = temoin.Joueur.Trouver(chemin);
            var voulu = avant.Fabriquer(valeur);
            Assert.NotEqual(voulu.ToString(), avant.ToString());
            avant.RemplacerPar(voulu);
        }
        Assert.Equal(Encoding.UTF8.GetString(temoin.Octets()), Encoding.UTF8.GetString(_contenu.Octets()));
    }

    private static (string, string)[] PlaceLiberee(string chemin) =>
    [
        ($"{chemin}/Name", "\"\""),
        ($"{chemin}/Resource", Ressource("", "[false,\"0x0\"]")),
        .. from inventaire in new[] { "Inventory", "Inventory_TechOnly" }
           from liste in new[] { "Slots", "ValidSlotIndices", "BaseStatValues", "SpecialSlots" }
           select ($"{chemin}/{inventaire}/{liste}", "[]"),
        ($"{chemin}/Inventory_Cargo/BaseStatValues", "[]"),
    ];

    private static string Brut(string json) => Encoding.UTF8.GetString(Fabrique.Coder(json));

    private static string Stats(string degats) =>
        $$"""{"BaseStatID":"^SHIP_DAMAGE","Value":{{degats}}},{"BaseStatID":"^SHIP_SHIELD","Value":0.0},{"BaseStatID":"^SHIP_HYPERDRIVE","Value":0.0},{"BaseStatID":"^SHIP_AGILE","Value":0.0}""";

    private static string Inventaire(string groupe, string classe, int largeur, int hauteur, int ouvertes, string stats, string objets = "", string speciales = "") =>
        $$"""{"Slots":[{{objets}}],"ValidSlotIndices":[{{string.Join(",", Enumerable.Range(0, ouvertes).Select(n => $$"""{"X":{{n % largeur}},"Y":{{n / largeur}}}"""))}}],"Class":{"InventoryClass":"{{classe}}"},"StackSizeGroup":{"InventoryStackSizeGroup":"{{groupe}}"},"BaseStatValues":[{{stats}}],"SpecialSlots":[{{speciales}}],"Width":{{largeur}},"Height":{{hauteur}},"Version":1}""";

    private static string Ressource(string fichier, string graine) =>
        $$"""{"Filename":"{{fichier}}","Seed":{{graine}},"ProceduralTexture":{"Samplers":[]},"AltId":""}""";

    private static string Tenue(string preset = "^", string pieces = "", string couleurs = "") =>
        $$"""{"SelectedPreset":"{{preset}}","CustomData":{"DescriptorGroups":[{{pieces}}],"PaletteID":"^","Colours":[{{couleurs}}],"TextureOptions":[],"BoneScales":[],"Scale":1.0} }""".Replace(" }", "}");

    private static string Partie()
    {
        const string occupee = "[true,\"0xA\"]", libre = "[false,\"0x0\"]";
        const string objet = """{"Type":{"InventoryType":"Substance"},"Id":"^FUEL1","Amount":5,"MaxAmount":9999,"DamageFactor":0.0,"FullyInstalled":true,"AddedAutomatically":false,"Index":{"X":0,"Y":0}}""";
        const string speciale = """{"Type":{"InventorySpecialSlotType":"TechBonus"},"Index":{"X":1,"Y":0}}""";
        static string Plein(string groupe) => Inventaire(groupe, "B", 5, 4, 3, Stats("9.0"), objet, speciale);
        static string Vaisseau(string modele) => modele == ""
            ? $$"""{"Name":"","Resource":{{Ressource("", libre)}},"Inventory":{{Inventaire("Default", "C", 1, 1, 0, "")}},"Inventory_Cargo":{{Inventaire("Default", "C", 1, 1, 0, "")}},"Inventory_TechOnly":{{Inventaire("Default", "C", 1, 1, 0, "")}},"Location":0}"""
            : $$"""{"Name":"Ancien","Resource":{{Ressource(Vaisseaux + modele, occupee)}},"Inventory":{{Plein("Ship")}},"Inventory_Cargo":{{Inventaire("ShipCargo", "B", 7, 5, 0, Stats("1.0"))}},"Inventory_TechOnly":{{Plein("Default")}},"Location":0}""";
        static string Outil(string modele, string graine, string ecran, string contenant) =>
            $$"""{"Layout":{"Level":1},"Store":{{contenant}},"ScreenData":{"ScreenScale":{{ecran}}},"Seed":{{graine}},"CustomisationData":{"DescriptorGroups":[]},"Name":"","IsLarge":false,"PrimaryMode":0,"SecondaryMode":0,"Resource":{{Ressource(modele, libre)}}}""";
        const string statsOutil = """{"BaseStatID":"^WEAPON_SCAN","Value":1.0}""";
        static string FregateB(string nom) =>
            $$"""{"ResourceSeed":[true,"0xE"],"HomeSystemSeed":[true,"0xAA"],"ForcedTraitsSeed":[false,"0x0"],"CustomName":"{{nom}}","FrigateClass":{"FrigateClass":"Combat"},"Race":{"AlienRace":"Traders"},"InventoryClass":{"InventoryClass":"C"},"TotalNumberOfExpeditions":8,"TotalNumberOfSuccessfulEvents":7,"TotalNumberOfFailedEvents":6,"NumberOfTimesDamaged":5,"TraitIDs":["^COMBAT_PRI","^","^","^","^INCONNU"],"Stats":[99,0,0,0,9,0,0,0,0,0,0],"RepairsMade":1,"DamageTaken":2}""";
        static string Pilote(string peuple, string vaisseau, string graine) =>
            $$"""{"NPCResource":{{Ressource(peuple, graine)}},"ShipResource":{{Ressource(vaisseau, graine)}},"TraitsSeed":0,"PilotRank":0}""";

        var main = Inventaire("Default", "C", 10, 6, 1, statsOutil);
        string[] vaisseaux = ["FIGHTERS/FIGHTER_PROC.SCENE.MBIN", "", "DROPSHIPS/DROPSHIP_PROC.SCENE.MBIN", "BIGGS/BIGGS.SCENE.MBIN", "", "", "", "", "", "", "", ""];
        string[] outils =
        [
            Outil(ModeleOutil, occupee, "0.03", main),
            Outil("", libre, "1.0", Inventaire("Default", "C", 0, 0, 0, "")),
            Outil(ModeleOutil, "[true,\"0xC\"]", "0.05", Inventaire("Default", "S", 10, 6, 2, statsOutil)),
        ];
        var fiches = Enumerable.Range(0, 26).Select(n => n == 3 ? Tenue("^DEFAUT", "\"^FIGHT_COCKAA\"", "{\"Colour\":[1.0]}") : Tenue());
        return $$"""
            {"Version":1,"ActiveContext":"Main","BaseContext":{"PlayerStateData":{
            "ShipOwnership":[{{string.Join(",", vaisseaux.Select(Vaisseau))}}],"PrimaryShip":0,"ShipUsesLegacyColours":[{{string.Join(",", Enumerable.Repeat("true", 12))}}],
            "CharacterCustomisationData":[{{string.Join(",", fiches)}}],
            "Multitools":[{{string.Join(",", outils)}}],"ActiveMultioolIndex":0,"WeaponInventory":{{main}},"CurrentWeapon":{"Filename":"{{ModeleOutil}}","GenerationSeed":{{occupee}}},
            "FleetFrigates":[{{FregateB("Une")}},{{FregateB("Deux")}},{{FregateB("Trois")}}],
            "FleetExpeditions":[{"AllFrigateIndices":[1,4],"ActiveFrigateIndices":[4],"DamagedFrigateIndices":[1],"DestroyedFrigateIndices":[],"Events":[{"AffectedFrigateIndices":[4],"RepairingFrigateIndices":[1]}]}],
            "SquadronPilots":[{{Pilote(Peuples + "NPCKORVAX.SCENE.MBIN", Vaisseaux + "FIGHTERS/FIGHTER_PROC.SCENE.MBIN", occupee)}},{{Pilote("", "", libre)}}],"SquadronUnlockedPilotSlots":[true,false]
            } } }
            """.Replace("\n", "").Replace("\r", "").Replace(" }", "}");
    }

    private const string ModeleOutil = Outils + "MULTITOOL.SCENE.MBIN";
}

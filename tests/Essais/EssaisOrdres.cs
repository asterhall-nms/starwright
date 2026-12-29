using System.Text;
using System.Text.Json;
using Moteur;

namespace Essais;

/// <summary>Les ordres de la page : ce qui change, et surtout que rien d'autre ne bouge.</summary>
public sealed class EssaisOrdres
{
    private const string Maison = "4540987184068923"; // planète 1, système 34, galaxie 0, Y -8, Z 147, X -1733

    internal static readonly Catalogue Objets = Catalogue.Lire(Path.Combine(AppContext.BaseDirectory, "objets.json"),
        Progression.Lire(Path.Combine(AppContext.BaseDirectory, "progression.json")));

    private readonly Contenu _contenu = Contenu.Analyser([.. Fabrique.Coder(Partie()), 0], Fabrique.Noms);

    private Noeud Joueur => _contenu.Joueur;

    // --- Vaisseaux et multi-outils ---

    [Fact]
    public void Un_vaisseau_change_de_nom_de_classe_et_de_caracteristiques()
    {
        Changent("""{"quoi":"vaisseau","i":0,"nom":"  Éclair \"2\" ","classe":"S","stats":{"SHIP_DAMAGE":999,"SHIP_AGILE":12.5}}""",
            ("ShipOwnership/0/Name", "\"Éclair \\\"2\\\"\""),
            ("ShipOwnership/0/Inventory/Class/InventoryClass", "\"S\""),
            ("ShipOwnership/0/Inventory/BaseStatValues/0/Value", "999.0"),
            ("ShipOwnership/0/Inventory/BaseStatValues/1/Value", "12.5"),
            ("ShipOwnership/0/Inventory_TechOnly/Class/InventoryClass", "\"S\""),
            ("ShipOwnership/0/Inventory_TechOnly/BaseStatValues/0/Value", "999.0"),
            ("ShipOwnership/0/Inventory_TechOnly/BaseStatValues/1/Value", "12.5"),
            ("ShipOwnership/0/Inventory_Cargo/Class/InventoryClass", "\"S\""));
    }

    [Fact]
    public void Une_caracteristique_laissee_en_entier_redevient_decimale()
    {
        var valeur = Joueur.Trouver("ShipOwnership/0/Inventory/BaseStatValues/0/Value");
        valeur.RemplacerPar(valeur.Fabriquer("1"));
        Appliquer("""{"quoi":"vaisseau","i":0,"stats":{"SHIP_DAMAGE":1}}""");
        Assert.Equal("1", Joueur.Trouver("ShipOwnership/0/Inventory/BaseStatValues/0/Value").ToString());
        Appliquer("""{"quoi":"vaisseau","i":0,"stats":{"SHIP_DAMAGE":2}}""");
        Assert.Equal("2.0", Joueur.Trouver("ShipOwnership/0/Inventory/BaseStatValues/0/Value").ToString());
    }

    [Fact]
    public void L_outil_en_main_suit_l_outil_actuel() =>
        Changent("""{"quoi":"outil","i":1,"nom":"Pic","classe":"A","stats":{"WEAPON_SCAN":7}}""",
            ("Multitools/1/Name", "\"Pic\""),
            ("Multitools/1/Store/Class/InventoryClass", "\"A\""),
            ("Multitools/1/Store/BaseStatValues/0/Value", "7.0"),
            ("WeaponInventory/Class/InventoryClass", "\"A\""),
            ("WeaponInventory/BaseStatValues/0/Value", "7.0"));

    [Fact]
    public void Un_autre_outil_ne_touche_pas_l_outil_en_main() =>
        Changent("""{"quoi":"outil","i":0,"classe":"A"}""", ("Multitools/0/Store/Class/InventoryClass", "\"A\""));

    [Fact]
    public void Un_outil_en_main_en_desaccord_est_corrige()
    {
        Joueur.Trouver("CurrentWeapon/GenerationSeed/1").Fixer("0xF");
        Joueur.Trouver("CurrentWeapon/Filename").Fixer("AUTRE");
        Joueur.Trouver("WeaponInventory/Class/InventoryClass").Fixer("C");
        Appliquer("");
        Assert.Equal(Fabrique.Coder(Partie()), _contenu.Octets()[..^1]);
    }

    // --- Cargo et véhicules ---

    [Fact]
    public void Le_cargo_change_et_son_nom_suit_dans_les_teleporteurs() =>
        Changent("""{"quoi":"cargo","nom":"Nef","modele":"Pirate","graine":"0xAB12","race":"Explorers","classe":"S","stats":{"FREI_FLEET":100}}""",
            ("CurrentFreighter/Filename", "\"MODELS/COMMON/SPACECRAFT/INDUSTRIAL/PIRATEFREIGHTER.SCENE.MBIN\""),
            ("CurrentFreighter/Seed/0", "true"),
            ("CurrentFreighter/Seed/1", "\"0xAB12\""),
            ("CurrentFreighterNPC/Filename", "\"MODELS/COMMON/PLAYER/PLAYERCHARACTER/NPCKORVAX.SCENE.MBIN\""),
            ("PlayerFreighterName", "\"Nef\""),
            ("FreighterInventory/Class/InventoryClass", "\"S\""),
            ("FreighterInventory/BaseStatValues/0/Value", "100.0"),
            ("FreighterInventory_TechOnly/Class/InventoryClass", "\"S\""),
            ("FreighterInventory_TechOnly/BaseStatValues/0/Value", "100.0"),
            ("TeleportEndpoints/2/Name", "\"Nef\""));

    [Fact]
    public void Sans_cargo_refus()
    {
        Joueur.Trouver("CurrentFreighter/Filename").Fixer("");
        Refuse("""{"quoi":"cargo","nom":"Nef"}""", "Cette partie n'a pas de cargo.");
    }

    [Fact]
    public void Un_vehicule_change_de_nom() =>
        Changent("""{"quoi":"vehicule","i":0,"nom":"Bourdon"}""", ("VehicleOwnership/0/Name", "\"Bourdon\""));

    // --- Monnaies et réputation ---

    [Fact]
    public void Les_monnaies_s_ecrivent_comme_le_jeu() =>
        Changent("""{"quoi":"monnaies","unites":4294967295,"nanites":2147483648,"mercure":0}""",
            ("Units", "-1"), ("Nanites", "-2147483648"), ("Specials", "0"));

    [Fact]
    public void Une_reputation_nulle_n_est_pas_ecrite_par_le_jeu_on_l_ajoute()
    {
        Appliquer("""{"quoi":"reputation","valeurs":{"TRA_STANDING":150,"WAR_STANDING":-5,"EXP_STANDING":0}}""");
        Assert.Equal(Brut("""{"IntValue":150}"""), Joueur.Trouver("Stats/0/Stats/0/Value").ToString());
        Assert.Equal(Brut("""{"IntValue":-5}"""), Joueur.Trouver("Stats/0/Stats/1/Value").ToString());
        Assert.Equal("{}", Joueur.Trouver("Stats/0/Stats/2/Value").ToString());
        Assert.Equal(Brut("""{"IntValue":3}"""), Joueur.Trouver("Stats/1/Stats/0/Value").ToString());
    }

    [Fact]
    public void La_reputation_d_un_systeme_a_son_propre_groupe() =>
        Changent("""{"quoi":"reputationSysteme","i":1,"valeurs":{"TRA_STANDING":30}}""", ("Stats/1/Stats/0/Value/IntValue", "30"));

    // --- Bases et téléporteurs ---

    [Fact]
    public void Le_teleporteur_d_une_base_prend_son_nouveau_nom() =>
        Changent("""{"quoi":"base","i":0,"nom":"Phare"}""",
            ("PersistentPlayerBases/0/Name", "\"Phare\""), ("TeleportEndpoints/0/Name", "\"Phare\""));

    [Fact]
    public void Deux_bases_voisines_de_meme_nom_ne_se_melangent_pas() =>
        Changent("""{"quoi":"base","i":1,"nom":"Phare"}""",
            ("PersistentPlayerBases/1/Name", "\"Phare\""), ("TeleportEndpoints/4/Name", "\"Phare\""));

    [Fact]
    public void Une_station_de_meme_nom_garde_le_sien()
    {
        Joueur.Trouver("TeleportEndpoints/1/Name").Fixer("Maison");
        Joueur.Trouver("PersistentPlayerBases/0/Position/0").Fixer(9.5);
        Changent("""{"quoi":"base","i":0,"nom":"Phare"}""",
            ("PersistentPlayerBases/0/Name", "\"Phare\""),
            ("TeleportEndpoints/0/Name", "\"Phare\""), ("TeleportEndpoints/4/Name", "\"Phare\""));
    }

    [Fact]
    public void Une_adresse_se_lit_pareil_en_nombre_en_texte_et_en_coordonnees()
    {
        var attendue = new Adresse(0, -1733, -8, 147, 34, 1);
        Assert.Equal(attendue, Adresse.Lire(Joueur.Trouver("PersistentPlayerBases/0/GalacticAddress")));
        Assert.Equal(attendue, Adresse.Lire(Joueur.Trouver("PersistentPlayerBases/1/GalacticAddress")));
        Assert.Equal(attendue, Adresse.Lire(Joueur.Trouver("TeleportEndpoints/0/UniverseAddress")));
    }

    [Fact]
    public void Un_teleporteur_favori()
    {
        Changent("""{"quoi":"teleporteur","i":0,"favori":true}""", ("TeleportEndpoints/0/IsFavourite", "true"));
        // Une sauvegarde de 2024 n'a pas ce champ.
        Appliquer("""{"quoi":"teleporteur","i":1,"favori":false}""");
        Assert.Null(Joueur.Chercher("TeleportEndpoints/1/IsFavourite"));
        Appliquer("""{"quoi":"teleporteur","i":1,"favori":true}""");
        Assert.True(Joueur.Trouver("TeleportEndpoints/1/IsFavourite").LireBooleen());
    }

    [Fact]
    public void Les_retraits_se_font_a_la_fin_sans_decaler_les_places()
    {
        var gardes = new[] { 0, 2, 4 }.Select(i => Joueur["TeleportEndpoints"][i]).ToList();
        Appliquer("""{"quoi":"supprimerTeleporteur","i":1},{"quoi":"supprimerTeleporteur","i":3},{"quoi":"teleporteur","i":4,"favori":true}""");
        Assert.Equal(gardes, Joueur["TeleportEndpoints"].Enfants);
        Assert.True(gardes[2]["IsFavourite"].LireBooleen());
    }

    // --- Règles communes ---

    [Fact]
    public void Un_ordre_sans_changement_ne_change_rien() => Changent("""
        {"quoi":"vaisseau","i":0},{"quoi":"cargo"},{"quoi":"monnaies"},{"quoi":"reputation","valeurs":{}},
        {"quoi":"vaisseau","i":0,"nom":"Un","stats":{"SHIP_DAMAGE":1}},{"quoi":"outil","i":1,"classe":"B"},
        {"quoi":"base","i":0,"nom":"Maison"},{"quoi":"teleporteur","i":0,"favori":false}
        """);

    [Fact]
    public void Ce_qui_est_annonce_pret_est_ce_qui_est_accepte()
    {
        Assert.Contains("stats", Ordres.Prets["vaisseau"]);
        Assert.DoesNotContain("race", Ordres.Prets["vaisseau"]);
        Assert.Empty(Ordres.Prets["supprimerTeleporteur"]);
        Assert.False(Ordres.Prets.ContainsKey("inconnu"));
    }

    [Theory]
    [InlineData("""{"quoi":"inconnu"}""", "Changement inconnu.")]
    [InlineData("""{"i":0}""", "Changement inconnu.")]
    [InlineData("""3""", "Changement inconnu.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"race":"Traders"}""", "Changement inconnu.")]
    [InlineData("""{"quoi":"monnaies","i":0,"unites":1}""", "Changement inconnu.")]
    [InlineData("""{"quoi":"vaisseau","nom":"x"}""", "Emplacement inconnu.")]
    [InlineData("""{"quoi":"vaisseau","i":-1,"nom":"x"}""", "Emplacement inconnu.")]
    [InlineData("""{"quoi":"vaisseau","i":2,"nom":"x"}""", "Emplacement inconnu.")]
    [InlineData("""{"quoi":"vaisseau","i":0.5,"nom":"x"}""", "Emplacement inconnu.")]
    [InlineData("""{"quoi":"vaisseau","i":1,"nom":"x"}""", "Cet emplacement de vaisseau est vide.")]
    [InlineData("""{"quoi":"outil","i":2,"nom":"x"}""", "Cet emplacement d'outil est vide.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"nom":"  "}""", "Un nom doit avoir de 1 à 40 caractères.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"nom":"12345678901234567890123456789012345678901"}""", "Un nom doit avoir de 1 à 40 caractères.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"nom":"a\nb"}""", "Un nom doit avoir de 1 à 40 caractères.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"nom":"\ud800"}""", "Un nom doit avoir de 1 à 40 caractères.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"nom":null}""", "Un nom doit avoir de 1 à 40 caractères.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"classe":"X"}""", "Classe inconnue.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"stats":{"SHIP_DAMAGE":1000}}""", "Une caractéristique doit être comprise entre 0 et 999.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"stats":{"SHIP_DAMAGE":-1}}""", "Une caractéristique doit être comprise entre 0 et 999.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"stats":{"SHIP_DAMAGE":1e999}}""", "Une caractéristique doit être comprise entre 0 et 999.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"stats":{"SHIP_SHIELD":1}}""", "Cette caractéristique n'existe pas dans ta sauvegarde.")]
    [InlineData("""{"quoi":"vaisseau","i":0,"stats":{"ALIEN_SHIP":1}}""", "Cette caractéristique n'existe pas dans ta sauvegarde.")]
    [InlineData("""{"quoi":"cargo","modele":"Grand"}""", "Type de cargo inconnu.")]
    [InlineData("""{"quoi":"cargo","race":"Robots"}""", "Équipage inconnu.")]
    [InlineData("""{"quoi":"cargo","graine":"0x0A"}""", "Ce numéro d'apparence n'est pas valable.")]
    [InlineData("""{"quoi":"cargo","graine":"0xab"}""", "Ce numéro d'apparence n'est pas valable.")]
    [InlineData("""{"quoi":"cargo","graine":"0x"}""", "Ce numéro d'apparence n'est pas valable.")]
    [InlineData("""{"quoi":"cargo","graine":"0x11112222333344445"}""", "Ce numéro d'apparence n'est pas valable.")]
    [InlineData("""{"quoi":"monnaies","unites":-1}""", "Un montant doit être un nombre entier entre 0 et 4 294 967 295.")]
    [InlineData("""{"quoi":"monnaies","unites":4294967296}""", "Un montant doit être un nombre entier entre 0 et 4 294 967 295.")]
    [InlineData("""{"quoi":"monnaies","unites":1.5}""", "Un montant doit être un nombre entier entre 0 et 4 294 967 295.")]
    [InlineData("""{"quoi":"reputation","valeurs":{"TRA_STANDING":151}}""", "Une réputation doit être comprise entre -5 et 150.")]
    [InlineData("""{"quoi":"reputation","valeurs":{"SP_POI_MISSIONS":1}}""", "Faction inconnue.")]
    [InlineData("""{"quoi":"reputation","valeurs":{"PIRATE_STAND":1}}""", "Cette partie ne connaît pas encore cette faction.")]
    [InlineData("""{"quoi":"reputationSysteme","i":0,"valeurs":{"TRA_STANDING":1}}""", "Système inconnu.")]
    [InlineData("""{"quoi":"base","i":2,"nom":"x"}""", "Cette base ne se renomme pas ici.")]
    [InlineData("""{"quoi":"supprimerTeleporteur","i":0}""", "Seule une station spatiale se retire des destinations.")]
    [InlineData("""{"quoi":"supprimerTeleporteur","i":9}""", "Emplacement inconnu.")]
    [InlineData("""{"quoi":"supprimerTeleporteur","i":1},{"quoi":"supprimerTeleporteur","i":1}""", "Emplacement inconnu.")]
    [InlineData("""{"quoi":"supprimerTeleporteur","i":1},{"quoi":"teleporteur","i":1,"favori":true}""", "Un élément est à la fois modifié et supprimé.")]
    public void Refus(string ordres, string message) => Refuse(ordres, message);

    // --- Outils d'essai ---

    private void Appliquer(string ordres)
    {
        using var json = JsonDocument.Parse($"[{ordres}]");
        Ordres.Appliquer(_contenu, json.RootElement, Objets);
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
            Assert.NotEqual(valeur, avant.ToString() == "true" && chemin.EndsWith("Seed/0") ? "" : avant.ToString());
            avant.RemplacerPar(avant.Fabriquer(valeur));
        }
        Assert.Equal(Encoding.UTF8.GetString(temoin.Octets()), Encoding.UTF8.GetString(_contenu.Octets()));
    }

    private static string Brut(string json) => Encoding.UTF8.GetString(Fabrique.Coder(json));

    private static string Partie()
    {
        static string Inventaire(string classe, params string[] stats) =>
            $$"""{"Slots":[],"Class":{"InventoryClass":"{{classe}}"},"BaseStatValues":[{{string.Join(",", stats.Select(s => $$"""{"BaseStatID":"^{{s}}","Value":1.0}"""))}}]}""";
        static string Vaisseau(string nom, string graine) =>
            $$"""{"Name":"{{nom}}","Resource":{"Filename":"A","Seed":{{graine}}},"Inventory":{{Inventaire("C", "SHIP_DAMAGE", "SHIP_AGILE")}},"Inventory_Cargo":{{Inventaire("B", "SHIP_DAMAGE")}},"Inventory_TechOnly":{{Inventaire("C", "SHIP_DAMAGE", "SHIP_AGILE")}} }""";
        static string Outil(string graine) =>
            $$"""{"Store":{{Inventaire("B", "WEAPON_SCAN")}},"Seed":{{graine}},"Name":"","Resource":{"Filename":"OUTIL","Seed":[false,"0x0"]} }""";
        static string Arrivee(string type, string nom, int position, string suite = "") =>
            $$"""{"UniverseAddress":{"RealityIndex":0,"GalacticAddress":{"VoxelX":-1733,"VoxelY":-8,"VoxelZ":147,"SolarSystemIndex":34,"PlanetIndex":1} },"Position":[{{position}}.5,0.0,0.0],"TeleporterType":"{{type}}","Name":"{{nom}}"{{suite}} }""";
        static string Base(string adresse, string type, int position) =>
            $$"""{"GalacticAddress":{{adresse}},"Position":[{{position}}.5,0.0,0.0],"Name":"Maison","BaseType":{"PersistentBaseTypes":"{{type}}"} }""";
        // Les accolades qui se suivent sont séparées par une espace, retirée à la fin : C# les prendrait pour les siennes.
        const string favori = ",\"IsFavourite\":false";

        return $$"""
            {"Version":1,"ActiveContext":"Main","BaseContext":{"PlayerStateData":{"Units":1,"Nanites":2,"Specials":3,
            "ShipOwnership":[{{Vaisseau("Un", "[true,\"0xA\"]")}},{{Vaisseau("", "[false,\"0x0\"]")}}],
            "Multitools":[{{Outil("[true,\"0xB\"]")}},{{Outil("[true,\"0xC\"]")}},{{Outil("[false,\"0x0\"]")}}],"ActiveMultioolIndex":1,
            "WeaponInventory":{{Inventaire("B", "WEAPON_SCAN")}},"CurrentWeapon":{"Filename":"OUTIL","GenerationSeed":[true,"0xC"]},
            "CurrentFreighter":{"Filename":"CARGO","Seed":[true,"0xD"]},"CurrentFreighterNPC":{"Filename":"CAPITAINE","Seed":[true,"0xE"]},"PlayerFreighterName":"",
            "FreighterInventory":{{Inventaire("C", "FREI_FLEET")}},"FreighterInventory_TechOnly":{{Inventaire("C", "FREI_FLEET")}},"FreighterInventory_Cargo":{{Inventaire("B", "FREI_FLEET")}},
            "VehicleOwnership":[{"Name":""}],
            "Stats":[{"GroupId":"^GLOBAL_STATS","Address":0,"Stats":[{"Id":"^TRA_STANDING","Value":{} },{"Id":"^WAR_STANDING","Value":{"IntValue":3} },{"Id":"^EXP_STANDING","Value":{} }]},
            {"GroupId":"^SYSTEM_STATS","Address":5,"Stats":[{"Id":"^TRA_STANDING","Value":{"IntValue":3} }]}],
            "TeleportEndpoints":[{{Arrivee("Base", "Maison", 1, favori)}},{{Arrivee("Spacestation", "Gare", 0)}},{{Arrivee("Freighter", "", 0, favori)}},{{Arrivee("Spacestation", "Quai", 0, favori)}},{{Arrivee("Base", "Maison", 2, favori)}}],
            "PersistentPlayerBases":[{{Base(Maison, "HomePlanetBase", 1)}},{{Base("\"0x102200F809393B\"", "HomePlanetBase", 2)}},{{Base(Maison, "FreighterBase", 1)}}]} } }
            """.Replace("\n", "").Replace("\r", "").Replace(" }", "}");
    }
}

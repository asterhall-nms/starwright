using System.Text;
using System.Text.Json;
using Moteur;

namespace Essais;

/// <summary>L'ordre « inventaire » : le contenu voulu est exact, et rien d'autre ne bouge.</summary>
public sealed class EssaisInventaire
{
    // La soute de départ : 3 colonnes, 2 lignes, la dernière case est fermée.
    private const string OuvertesSoute = "[0,0],[1,0],[2,0],[0,1],[1,1]";
    private const string OuvertesTech = "[0,0],[1,0],[2,0]";

    private readonly Contenu _contenu = Contenu.Analyser([.. Fabrique.Coder(Partie()), 0], Fabrique.Noms);

    private Noeud Joueur => _contenu.Joueur;

    // --- Les objets ---

    [Fact]
    public void Redire_le_contenu_ne_change_rien()
    {
        var avant = _contenu.Octets();
        Appliquer(Soute("""{"de":0,"en":[0,0]},{"de":1,"en":[1,0]},{"de":2,"en":[2,1]}"""),
            Tech("""{"de":0,"en":[0,0]},{"de":1,"en":[1,0]}""", surcharges: "[0,0]"));
        Assert.Equal(avant, _contenu.Octets());
    }

    [Fact]
    public void Deplacer_echanger_retirer_garde_toutes_les_donnees()
    {
        Appliquer(Soute("""{"de":1,"en":[0,0]},{"de":0,"en":[1,1],"q":7}"""));
        Assert.Equal(Brut($"[{Objet("Product", "CASING", 4, 20, "0,0", "1.0", "false")},{Objet("Substance", "FUEL1", 7, 9999, "1,1")}]"),
            Joueur.Trouver("Inventory/Slots").ToString());
    }

    [Fact]
    public void Un_objet_peut_rester_ou_arriver_sur_une_case_fermee()
    {
        Appliquer(Soute("""{"de":0,"en":[2,1]}"""));
        Assert.Equal("^FUEL1", Joueur.Trouver("Inventory/Slots/0/Id").LireTexte());
        Assert.Single(Joueur["Inventory"]["Slots"].Enfants);
    }

    [Fact]
    public void Une_pile_trop_grande_est_gardee_et_se_reduit_sans_jamais_grandir()
    {
        Appliquer(Soute("""{"de":2,"en":[2,1]}"""));
        Assert.Equal(50, Joueur.Trouver("Inventory/Slots/0/Amount").LireEntier());
        Appliquer(Soute("""{"de":0,"en":[2,1],"q":49}"""));
        Assert.Equal((49, 10), (Joueur.Trouver("Inventory/Slots/0/Amount").LireEntier(), Joueur.Trouver("Inventory/Slots/0/MaxAmount").LireEntier()));
        Refuse("Quantité hors limites.", Soute("""{"de":0,"en":[2,1],"q":50}"""));
    }

    [Fact]
    public void Des_objets_neufs()
    {
        Appliquer(Soute("""{"id":"CASING","en":[0,0],"q":20},{"id":"FUEL1","en":[1,0]}"""),
            Tech("""{"id":"PROTECT","en":[0,0],"auto":true},{"id":"UP_JET1","num":"00042","en":[1,0]},{"id":"JET1","num":"1","en":[2,0]}"""));
        Assert.Equal(Brut($"[{Objet("Product", "CASING", 20, 20, "0,0")},{Objet("Substance", "FUEL1", 1, 9999, "1,0")}]"),
            Joueur.Trouver("Inventory/Slots").ToString());
        Assert.Equal(Brut($"[{Objet("Technology", "PROTECT", 80, 80, "0,0", auto: "true")},{Objet("Technology", "UP_JET1#00042", 100, 100, "1,0")},"
            + $"{Objet("Technology", "JET1", 100, 100, "2,0")}]"), Joueur.Trouver("Inventory_TechOnly/Slots").ToString());
    }

    [Theory]
    [InlineData("", 5)]
    [InlineData("\"num\":\"R2\",", 5)]
    [InlineData("\"num\":\"815\",", 3)]
    public void Un_module_neuf_a_toujours_un_numero(string num, int chiffres)
    {
        Appliquer(Tech($$"""{"id":"UP_JET1",{{num}}"en":[0,0]}"""));
        Assert.Matches($"^\\^UP_JET1#[0-9]{{{chiffres}}}$", Joueur.Trouver("Inventory_TechOnly/Slots/0/Id").LireTexte());
    }

    [Fact]
    public void Reparer_libere_les_cases_bloquees_sans_changer_la_charge()
    {
        Appliquer(Tech("""{"de":0,"en":[0,0]},{"de":1,"en":[1,0],"reparer":true}""", surcharges: "[0,0]"));
        Assert.Equal(Brut(Objet("Technology", "UP_JET1#7", -1, 100, "1,0")), Joueur.Trouver("Inventory_TechOnly/Slots/1").ToString());
        Assert.Equal(["TechBonus", "TechBonus"], Speciales());
    }

    // --- D'un inventaire à un autre ---

    [Fact]
    public void Un_objet_envoye_ailleurs_garde_ses_donnees_et_prend_la_pile_du_lieu()
    {
        Appliquer(Soute("""{"de":1,"en":[1,0]}"""), Inventaire("Chest1Inventory", """{"dou":"Inventory","de":0,"en":[0,0]},{"dou":"Inventory","de":2,"en":[1,0]}""", "[0,0],[1,0]"),
            Inventaire("ShipOwnership.0.Inventory", """{"id":"CASING","en":[0,0],"q":20}""", "[0,0]"));
        Assert.Single(Joueur["Inventory"]["Slots"].Enfants);
        // FER : inconnu du catalogue, il garde sa propre pile.
        Assert.Equal(Brut($"[{Objet("Substance", "FUEL1", 250, 9999, "0,0")},{Objet("Product", "FER", 50, 10, "1,0")}]"), Joueur.Trouver("Chest1Inventory/Slots").ToString());
    }

    [Fact]
    public void La_pile_suit_le_reglage_de_difficulte()
    {
        Joueur.Trouver("DifficultyState/Settings/InventoryStackLimits/InventoryStackLimitsDifficulty").Fixer("Low");
        var vers = Inventaire("ShipOwnership.0.Inventory", """{"dou":"Inventory","de":0,"en":[0,0]}""", "[0,0]");
        Appliquer(Soute(""), vers); // 250, pour 300 au plus
        Assert.Equal(300, Joueur.Trouver("ShipOwnership/0/Inventory/Slots/0/MaxAmount").LireEntier());
        Refuse("Quantité hors limites.", Soute("""{"id":"FUEL1","en":[0,0],"q":301}"""));
        // Un réglage inconnu vaut « High ».
        Joueur.Trouver("DifficultyState/Settings/InventoryStackLimits/InventoryStackLimitsDifficulty").Fixer("Autre");
        Appliquer(Soute("""{"id":"FUEL1","en":[0,0],"q":9999}"""));
    }

    [Fact]
    public void Une_pile_trop_grande_pour_le_nouvel_inventaire_est_refusee()
    {
        Joueur.Trouver("Inventory/Slots/1/Amount").Fixer(21);
        Refuse("Cette pile est trop grande pour cet inventaire.", Soute(""),
            Inventaire("ShipOwnership.0.Inventory", """{"dou":"Inventory","de":1,"en":[0,0]}""", "[0,0]"));
    }

    [Fact]
    public void Une_technologie_change_d_inventaire_avec_son_numero()
    {
        Appliquer(Tech(""), Inventaire("Multitools.0.Store", """{"dou":"Inventory_TechOnly","de":1,"en":[0,0]}""", "[0,0]"));
        Assert.Equal(Brut($"[{Objet("Technology", "UP_JET1#7", -1, 100, "0,0", "1.0", "false")}]"), Joueur.Trouver("Multitools/0/Store/Slots").ToString());
        // L'outil en main suit l'outil actuel.
        Assert.Equal(Joueur.Trouver("Multitools/0/Store").ToString(), Joueur["WeaponInventory"].ToString());
    }

    // --- La grille ---

    [Fact]
    public void Ouvrir_fermer_agrandir()
    {
        Appliquer(Soute("", ouvertes: "[9,11],[0,1],[3,0],[0,0]", taille: "[10,12]"));
        Assert.Equal(Brut("""[{"X":0,"Y":0},{"X":0,"Y":1},{"X":3,"Y":0},{"X":9,"Y":11}]"""), Joueur.Trouver("Inventory/ValidSlotIndices").ToString());
        Assert.Equal((10, 12), (Joueur.Trouver("Inventory/Width").LireEntier(), Joueur.Trouver("Inventory/Height").LireEntier()));
    }

    [Fact]
    public void Surcharger_garde_les_autres_cases_speciales()
    {
        Appliquer(Tech("", surcharges: "[2,0],[1,0]"));
        Assert.Equal(["BlockedByBrokenTech", "TechBonus", "TechBonus"], Speciales());
        Assert.Equal(Brut("""{"Type":{"InventorySpecialSlotType":"TechBonus"},"Index":{"X":1,"Y":0}}"""), Joueur.Trouver("Inventory_TechOnly/SpecialSlots/1").ToString());
        Appliquer(Tech(""));
        Assert.Equal(["BlockedByBrokenTech"], Speciales());
    }

    // --- Refus ---

    [Theory]
    [InlineData("""{"de":0,"en":[0,0]},{"de":1,"en":[0,0]}""", "Deux objets sont sur la même case.")]
    [InlineData("""{"de":0,"en":[0,0]},{"de":0,"en":[1,0]}""", "Objet d'origine introuvable.")]
    [InlineData("""{"de":3,"en":[0,0]}""", "Objet d'origine introuvable.")]
    [InlineData("""{"de":-1,"en":[0,0]}""", "Objet d'origine introuvable.")]
    [InlineData("""{"de":0,"dou":"Chest1Inventory","en":[0,0]}""", "Objet d'origine introuvable.")]
    [InlineData("""{"de":0,"en":[3,0]}""", "Une case dépasse la taille de l'inventaire.")]
    [InlineData("""{"de":0,"en":[0,-1]}""", "Une case dépasse la taille de l'inventaire.")]
    [InlineData("""{"de":0,"en":[0,0],"q":0}""", "Quantité hors limites.")]
    [InlineData("""{"de":0,"en":[0,0],"q":10000}""", "Quantité hors limites.")]
    [InlineData("""{"de":0,"en":[0,0],"q":1.5}""", "Quantité hors limites.")]
    [InlineData("""{"de":0,"en":[0,0],"id":"FUEL1"}""", "Changement inconnu.")]
    [InlineData("""{"de":0}""", "Changement inconnu.")]
    [InlineData("""{"de":0,"en":[0,0],"reparer":1}""", "Changement inconnu.")]
    [InlineData("""{"id":"CASING","en":[2,1]}""", "Un objet est ajouté sur une case fermée.")]
    [InlineData("""{"id":"CASING","en":[0,0],"q":21}""", "Quantité hors limites.")]
    [InlineData("""{"id":"RIEN","en":[0,0]}""", "Objet inconnu : RIEN")]
    [InlineData("""{"id":"PROC_LOOT","en":[0,0]}""", "Cet objet ne peut pas être créé, seulement déplacé.")]
    [InlineData("""{"id":"JET1","en":[0,0]}""", "Cet objet ne va pas dans cet inventaire.")]
    [InlineData("""{"id":"T_SHIPJUMP","en":[0,0]}""", "Objet inconnu : T_SHIPJUMP")]
    public void Refus_d_un_objet(string objets, string message) => Refuse(message, Soute(objets));

    [Fact]
    public void Refus_d_un_inventaire()
    {
        Refuse("Inventaire inconnu.", Inventaire("WeaponInventory", "", ""));
        Refuse("Inventaire inconnu.", Inventaire("ShipOwnership.9.Inventory", "", ""));
        Refuse("Inventaire inconnu.", Inventaire("ShipOwnership.00.Inventory", "", ""));
        Refuse("Inventaire inconnu.", Inventaire("Multitools.0.Inventory", "", ""));
        Refuse("Le même inventaire est modifié deux fois.", Soute(""), Soute(""));
        Refuse("Cet inventaire n'accepte pas de case surchargée.", Inventaire("Inventory", "", OuvertesSoute, "[0,0]"));
        Refuse("Cet objet ne va pas dans cet inventaire.", Tech(""), Soute("""{"dou":"Inventory_TechOnly","de":0,"en":[0,0]}"""));
        Refuse("Cet objet ne va pas dans cet inventaire.", Soute(""), Tech("""{"dou":"Inventory","de":0,"en":[0,0]}"""));
        Refuse("Changement inconnu.", """{"quoi":"inventaire","ou":"Inventory","objets":[],"ouvertes":[]}""");
    }

    [Theory]
    [InlineData("Inventory", "[2,2]")]
    [InlineData("Inventory", "[11,12]")]
    [InlineData("Inventory", "[10,13]")]
    [InlineData("Inventory", "[10]")]
    [InlineData("Inventory_TechOnly", "[10,7]")]
    [InlineData("Chest1Inventory", "[3,2]")]
    [InlineData("FreighterInventory", "[10,12]")]
    public void Refus_d_une_taille(string ou, string taille) =>
        Refuse("Cette taille d'inventaire n'est pas possible.", Inventaire(ou, "", "", taille: taille));

    [Fact]
    public void Une_forme_inconnue_n_est_pas_reecrite()
    {
        Joueur.Trouver("Inventory/Slots/2/Index/X").Fixer(5);
        Refuse("Cette sauvegarde n'a pas la structure attendue.", Soute(""));
    }

    // --- Outils d'essai ---

    private void Appliquer(params string[] ordres)
    {
        using var json = JsonDocument.Parse($"[{string.Join(",", ordres)}]");
        Ordres.Appliquer(_contenu, json.RootElement, EssaisOrdres.Objets);
    }

    private void Refuse(string message, params string[] ordres) =>
        Assert.Equal(message, Assert.Throws<ErreurSauvegarde>(() => Appliquer(ordres)).Message);

    private IEnumerable<string> Speciales() =>
        Joueur.Trouver("Inventory_TechOnly/SpecialSlots").Enfants.Select(c => c.Trouver("Type/InventorySpecialSlotType").LireTexte());

    private static string Soute(string objets, string ouvertes = OuvertesSoute, string? taille = null) => Inventaire("Inventory", objets, ouvertes, "", taille);

    private static string Tech(string objets, string surcharges = "") => Inventaire("Inventory_TechOnly", objets, OuvertesTech, surcharges);

    private static string Inventaire(string ou, string objets, string ouvertes, string surcharges = "", string? taille = null) =>
        $$"""{"quoi":"inventaire","ou":"{{ou}}","objets":[{{objets}}],"ouvertes":[{{ouvertes}}],"surcharges":[{{surcharges}}]{{(taille is null ? "" : $",\"taille\":{taille}")}}}""";

    private static string Brut(string json) => Encoding.UTF8.GetString(Fabrique.Coder(json));

    private static string Objet(string type, string id, int quantite, int maximum, string xy, string degats = "0.0", string installe = "true", string auto = "false") =>
        $$$"""{"Type":{"InventoryType":"{{{type}}}"},"Id":"^{{{id}}}","Amount":{{{quantite}}},"MaxAmount":{{{maximum}}},"DamageFactor":{{{degats}}},"FullyInstalled":{{{installe}}},"AddedAutomatically":{{{auto}}},"Index":{{{Xy(xy)}}}}""";

    private static string Xy(string xy) => $$"""{"X":{{xy.Split(',')[0]}},"Y":{{xy.Split(',')[1]}}}""";

    private static string Partie()
    {
        static string Grille(string groupe, int largeur, int hauteur, string objets, string ouvertes, string speciales = "") =>
            $$"""{"Slots":[{{objets}}],"ValidSlotIndices":[{{string.Join(",", ouvertes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Xy))}}],"StackSizeGroup":{"InventoryStackSizeGroup":"{{groupe}}"},"SpecialSlots":[{{speciales}}],"Width":{{largeur}},"Height":{{hauteur}},"NumSlotsFromTech":0}""";
        static string Speciale(string type, string xy) => $$$"""{"Type":{"InventorySpecialSlotType":"{{{type}}}"},"Index":{{{Xy(xy)}}}}""";
        var soute = Grille("Personal", 3, 2, string.Join(",",
            Objet("Substance", "FUEL1", 250, 9999, "0,0"), Objet("Product", "CASING", 4, 20, "1,0", "1.0", "false"), Objet("Product", "FER", 50, 10, "2,1")), "0,0 1,0 2,0 0,1 1,1");
        // La même case surchargée est inscrite deux fois, comme dans de vraies parties.
        var technologies = Grille("Default", 3, 1, string.Join(",",
            Objet("Technology", "JET1", 100, 100, "0,0"), Objet("Technology", "UP_JET1#7", -1, 100, "1,0", "1.0", "false")), "0,0 1,0 2,0",
            string.Join(",", Speciale("TechBonus", "0,0"), Speciale("BlockedByBrokenTech", "2,0"), Speciale("TechBonus", "0,0")));
        var vide = Grille("Default", 2, 1, "", "0,0 1,0");
        return $$"""
            {"Version":1,"ActiveContext":"Main","BaseContext":{"PlayerStateData":{"DifficultyState":{"Settings":{"InventoryStackLimits":{"InventoryStackLimitsDifficulty":"High"} } },
            "Inventory":{{soute}},"Inventory_TechOnly":{{technologies}},"Chest1Inventory":{{Grille("Chest", 2, 1, "", "0,0 1,0")}},"FreighterInventory":{{vide}},
            "ShipOwnership":[{"Inventory":{{vide}},"Inventory_TechOnly":{{vide}},"Inventory_Cargo":{{vide}} }],
            "Multitools":[{"Store":{{vide}},"Seed":[true,"0xB"]}],"ActiveMultioolIndex":0,"WeaponInventory":{{vide}} } } }
            """.Replace("\n", "").Replace("\r", "").Replace(" }", "}");
    }
}

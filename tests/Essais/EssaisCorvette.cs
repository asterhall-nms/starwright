using System.Text;
using System.Text.Json;
using Moteur;

namespace Essais;

/// <summary>L'atelier de corvettes : la base garde ses pièces, dans l'ordre demandé, et rien d'autre ne bouge.</summary>
public sealed class EssaisCorvette
{
    private const string Repere = """{"de":0}""";
    private const string Cockpit = """{"de":1}""";
    private const string Meuble = """{"de":2}""";

    private readonly Contenu _contenu = Contenu.Analyser([.. Fabrique.Coder(Partie()), 0], Fabrique.Noms);

    private Noeud Joueur => _contenu.Joueur;

    private Noeud Pieces => Joueur.Trouver("PersistentPlayerBases/1/Objects");

    // --- Les pièces ---

    [Fact]
    public void Sans_changement_seule_la_date_de_la_base_suit()
    {
        var temoin = _contenu.Copier();
        Appliquer(Corvette(Repere, Cockpit, Meuble));
        MemeDate(temoin, "PersistentPlayerBases/1/LastUpdateTimestamp");
        Assert.Equal(Lisible(temoin), Lisible(_contenu));
    }

    [Fact]
    public void Une_piece_deplacee_prend_la_date_et_garde_ses_autres_champs()
    {
        var temoin = _contenu.Copier();
        Appliquer(Corvette(Repere, """{"de":1,"p":[0,3,9],"u":[0,1,0],"a":[0,0,1]}""", Meuble));
        temoin.Joueur.Trouver("PersistentPlayerBases/1/Objects/1/Position/2").Fixer(9.0);
        MemeDate(temoin, "PersistentPlayerBases/1/Objects/1/Timestamp");
        MemeDate(temoin, "PersistentPlayerBases/1/LastUpdateTimestamp");
        Assert.Equal(Lisible(temoin), Lisible(_contenu));
    }

    [Fact]
    public void Une_piece_repeinte_garde_sa_place_et_sa_date()
    {
        var temoin = _contenu.Copier();
        Appliquer(Corvette(Repere, """{"de":1,"c":33554532}""", Meuble));
        temoin.Joueur.Trouver("PersistentPlayerBases/1/Objects/1/UserData").Fixer(33554532);
        MemeDate(temoin, "PersistentPlayerBases/1/LastUpdateTimestamp");
        Assert.Equal(Lisible(temoin), Lisible(_contenu));
    }

    [Fact]
    public void L_ordre_est_celui_de_la_demande_et_une_piece_absente_est_retiree()
    {
        Noeud[] gardees = [Pieces[1], Pieces[0]];
        Appliquer(Corvette(Cockpit, """{"id":"B_HAB_A","p":[0,3,-3.25],"u":[0,1,0],"a":[-1,0,0],"c":16777316}""", Repere));
        Assert.Equal(gardees[0], Pieces[0]);
        Assert.Equal(gardees[1], Pieces[2]);
        Assert.Equal(3, Pieces.Enfants.Count);
        var neuve = Pieces[1];
        Assert.Equal(["Timestamp", "ObjectID", "UserData", "Position", "Up", "At"], neuve.Enfants.Select(e => e.Nom));
        Assert.Equal("\"^B_HAB_A\"", neuve["ObjectID"].ToString());
        Assert.Equal("16777316", neuve["UserData"].ToString());
        Assert.Equal("[0.0,3.0,-3.25]", neuve["Position"].ToString());
        Assert.Equal("[-1.0,0.0,0.0]", neuve["At"].ToString());
        Assert.Equal(neuve["Timestamp"].LireEntier(), Joueur.Trouver("PersistentPlayerBases/1/LastUpdateTimestamp").LireEntier());
    }

    [Theory]
    [InlineData("""{"de":1},{"de":2}""", "Le repère central d'une corvette ne se retire pas.")]
    [InlineData("""{"de":0},{"de":2}""", "Il faut un cockpit.")]
    [InlineData("""{"de":0},{"de":1},{"de":1}""", "Une pièce est utilisée deux fois.")]
    [InlineData("", "Cette corvette a trop, ou trop peu, de pièces.")]
    [InlineData("""{"de":0},{"de":1,"p":[0,200.5,0],"u":[0,1,0],"a":[0,0,1]}""", "Une pièce est mal placée.")]
    [InlineData("""{"de":0},{"de":1,"p":[0,0],"u":[0,1,0],"a":[0,0,1]}""", "Une pièce est mal placée.")]
    [InlineData("""{"de":0},{"de":1,"p":[0,3,6.5],"u":[0,1.02,0],"a":[0,0,1]}""", "Une pièce est mal placée.")]
    [InlineData("""{"de":0},{"de":1,"p":[0,3,9]}""", "Changement inconnu.")]
    [InlineData("""{"de":0},{"de":3}""", "Une pièce est utilisée deux fois.")]
    [InlineData("""{"de":0},{"de":1,"c":151}""", "Couleur inconnue.")]
    [InlineData("""{"de":0},{"de":1,"c":67108864}""", "Couleur inconnue.")]
    [InlineData("""{"de":0},{"de":1,"c":256}""", "Couleur inconnue.")]
    [InlineData("""{"de":0},{"de":1,"c":-1}""", "Couleur inconnue.")]
    [InlineData("""{"de":0},{"de":1},{"id":"FUEL1","p":[0,0,0],"u":[0,1,0],"a":[0,0,1],"c":0}""", "Pièce inconnue : FUEL1")]
    [InlineData("""{"de":0},{"de":1},{"id":"B_RIEN","p":[0,0,0],"u":[0,1,0],"a":[0,0,1],"c":0}""", "Pièce inconnue : B_RIEN")]
    public void Refus(string pieces, string message) => Refuse(Corvette(pieces), message);

    [Fact]
    public void Au_plus_600_pieces()
    {
        const string coque = """{"id":"B_HAB_A","p":[0,3,0],"u":[0,1,0],"a":[0,0,1],"c":0}""";
        Refuse(Corvette([Repere, Cockpit, .. Enumerable.Repeat(coque, 599)]), "Cette corvette a trop, ou trop peu, de pièces.");
        Appliquer(Corvette([Repere, Cockpit, .. Enumerable.Repeat(coque, 598)]));
        Assert.Equal(600, Pieces.Enfants.Count);
    }

    [Fact]
    public void Un_autre_vaisseau_ou_une_base_introuvable()
    {
        Refuse("""{"quoi":"corvette","i":0,"pieces":[{"de":0}]}""", "Ce vaisseau n'est pas une corvette.");
        Joueur.Trouver("PersistentPlayerBases/1/UserData").Fixer(5);
        Refuse(Corvette(Repere, Cockpit), "Les pièces de cette corvette n'ont pas été retrouvées.");
        Joueur.Trouver("PersistentPlayerBases/1/UserData").Fixer(1);
        Joueur["PersistentPlayerBases"].Ajouter(Joueur.Trouver("PersistentPlayerBases/1").Copier());
        Refuse(Corvette(Repere, Cockpit), "Les pièces de cette corvette n'ont pas été retrouvées.");
    }

    // --- Une corvette neuve ---

    [Fact]
    public void Une_corvette_neuve_a_son_vaisseau_et_sa_base()
    {
        // Une vieille base de la place 2 traînait : elle disparaît.
        var vieille = Joueur.Trouver("PersistentPlayerBases/1").Copier();
        vieille["UserData"].Fixer(2);
        Joueur["PersistentPlayerBases"].Inserer(0, vieille);
        Appliquer("""{"quoi":"nouvelleCorvette","i":2,"nom":"Pinasse","classe":"B","stats":{"SHIP_SHIELD":19.03}}""");

        var vaisseau = Joueur.Trouver("ShipOwnership/2");
        Assert.Equal("Pinasse", vaisseau["Name"].LireTexte());
        Assert.Equal("MODELS/COMMON/SPACECRAFT/BIGGS/BIGGS.SCENE.MBIN", vaisseau.Trouver("Resource/Filename").LireTexte());
        Assert.Equal(120, vaisseau.Trouver("Inventory/ValidSlotIndices").Enfants.Count);
        Assert.Empty(vaisseau.Trouver("Inventory_Cargo/ValidSlotIndices").Enfants);
        Assert.Equal("8", vaisseau.Trouver("Inventory_Cargo/Width").ToString());

        Assert.Equal(3, Joueur["PersistentPlayerBases"].Enfants.Count);
        var base_ = Joueur.Trouver("PersistentPlayerBases/2");
        Assert.Equal("2", base_["UserData"].ToString());
        Assert.Equal("4588262225432064", base_["GalacticAddress"].ToString());
        Assert.Equal("Moi", base_.Trouver("Owner/USN").LireTexte());
        Assert.Equal("^U_PARAGON", Assert.Single(base_["Objects"].Enfants)["ObjectID"].LireTexte());
        Assert.Equal($"0x{base_["LastUpdateTimestamp"].LireEntier():X}", vaisseau.Trouver("Resource/Seed/1").LireTexte());
    }

    [Fact]
    public void Creee_puis_assemblee_dans_la_meme_demande()
    {
        Appliquer("""
            {"quoi":"nouvelleCorvette","i":2},
            {"quoi":"corvette","i":2,"pieces":[{"de":0},{"id":"B_COK_A","p":[0,3,6],"u":[0,1,0],"a":[0,0,1],"c":99}]}
            """);
        Assert.Equal(2, Joueur.Trouver("PersistentPlayerBases/2/Objects").Enfants.Count);
    }

    [Fact]
    public void Une_place_prise_est_refusee() =>
        Refuse("""{"quoi":"nouvelleCorvette","i":1}""", "Cet emplacement de vaisseau est déjà pris.");

    // --- Outils ---

    /// <summary>Reprend dans le témoin une date écrite à l'instant.</summary>
    private void MemeDate(Contenu temoin, string chemin)
    {
        var date = Joueur.Trouver(chemin).LireEntier();
        Assert.InRange(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - date, 0, 60);
        temoin.Joueur.Trouver(chemin).Fixer(date);
    }


    private static string Corvette(params string[] pieces) => $$"""{"quoi":"corvette","i":1,"pieces":[{{string.Join(",", pieces)}}]}""";

    private static string Lisible(Contenu contenu) => Encoding.UTF8.GetString(contenu.Octets());

    private void Appliquer(string ordres)
    {
        using var json = JsonDocument.Parse($"[{ordres}]");
        Ordres.Appliquer(_contenu, json.RootElement, EssaisOrdres.Objets);
    }

    private void Refuse(string ordres, string message)
    {
        using var json = JsonDocument.Parse($"[{ordres}]");
        Assert.Equal(message, Assert.Throws<ErreurSauvegarde>(() =>
            Ordres.Appliquer(_contenu.Copier(), json.RootElement, EssaisOrdres.Objets)).Message);
    }

    private static string Partie()
    {
        static string Piece(string id, string position, string couleur) =>
            $$"""{"Timestamp":1700000000,"ObjectID":"^{{id}}","UserData":{{couleur}},"Position":{{position}},"Up":[0.0,1.0,0.0],"At":[0.0,0.0,1.0]}""";
        const string inventaire = """{"Slots":[],"ValidSlotIndices":[],"Class":{"InventoryClass":"C"},"StackSizeGroup":{"InventoryStackSizeGroup":"Default"},"BaseStatValues":[],"SpecialSlots":[],"Width":1,"Height":1,"Version":1}""";
        static string Vaisseau(string modele, string graine) =>
            $$"""{"Name":"","Resource":{"Filename":"{{modele}}","Seed":{{graine}},"ProceduralTexture":{"Samplers":[]},"AltId":""},"Inventory":{{inventaire}},"Inventory_Cargo":{{inventaire}},"Inventory_TechOnly":{{inventaire}} }""";
        var pieces = string.Join(",", Piece("U_PARAGON", "[0.0,0.0,0.0]", "4294967296000000"), Piece("B_COK_A", "[0.0,3.0,6.5]", "99"),
            Piece("WEAPONRACK", "[1.0,3.0,0.0]", "0"));
        // Un contenu n'a ni retour à la ligne ni espace entre ses signes.
        return $$"""
            {"ActiveContext":"Main","BaseContext":{"PlayerStateData":{
            "UniverseAddress":{"RealityIndex":0,"GalacticAddress":{"VoxelX":-512,"VoxelY":12,"VoxelZ":340,"SolarSystemIndex":77,"PlanetIndex":1} },
            "ShipOwnership":[{{Vaisseau("A", "[true,\"0x1\"]")}},{{Vaisseau("MODELS/COMMON/SPACECRAFT/BIGGS/BIGGS.SCENE.MBIN", "[true,\"0x2\"]")}},{{Vaisseau("", "[false,\"0x0\"]")}}],
            "PersistentPlayerBases":[{"UserData":1,"Owner":{"LID":"","UID":"","USN":"Moi","PTK":"ST","TS":1},"BaseType":{"PersistentBaseTypes":"HomePlanetBase"} },
            {"UserData":1,"LastUpdateTimestamp":1700000000,"Objects":[{{pieces}}],"BaseType":{"PersistentBaseTypes":"PlayerShipBase"} }]
            } } }
            """.Replace("\n", "").Replace("\r", "").Replace("} }", "}}").Replace("} }", "}}");
    }
}

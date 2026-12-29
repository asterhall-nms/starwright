using System.Text;
using System.Text.Json;
using Moteur;

namespace Essais;

public sealed class EssaisContenu
{
    private readonly Contenu _contenu = Contenu.Analyser(Fabrique.Exemple(), Fabrique.Noms);

    private static string Texte(Contenu contenu) => Encoding.Latin1.GetString(contenu.Octets());

    private static string C(string nom) => Fabrique.Noms.Code(nom)!;

    /// <summary>Vérifie que le contenu est celui de départ, à ce seul remplacement près.</summary>
    private void SeulChange(string avant, string apres)
    {
        var depart = Encoding.Latin1.GetString(Fabrique.Exemple());
        var place = depart.IndexOf(avant, StringComparison.Ordinal);
        Assert.True(place >= 0 && depart.IndexOf(avant, place + 1, StringComparison.Ordinal) < 0);
        Assert.Equal(depart.Replace(avant, apres), Texte(_contenu));
    }

    [Fact]
    public void Sans_changement_les_octets_sont_identiques() => Assert.Equal(Fabrique.Exemple(), _contenu.Octets());

    [Fact]
    public void Un_code_a_deux_noms_prend_celui_de_la_sauvegarde()
    {
        Assert.Equal("ShipShield", Fabrique.Noms.Nom("NE3"));
        Assert.Equal("V86", Fabrique.Noms.Code("RocketLockerInventory"));
        Assert.Null(Fabrique.Noms.Code("FireteamSessionCount"));
    }

    [Fact]
    public void Fixer_la_meme_valeur_ne_change_rien()
    {
        var joueur = _contenu.Joueur;
        joueur["Nanites"].Fixer(1234);
        joueur["SaveSummary"].Fixer("Dans l'espace");
        joueur["Position"][0].Fixer(-0.0000076283313319436278);
        joueur["Units"].FixerSansSigne(3299030831);
        Assert.Equal(Fabrique.Exemple(), _contenu.Octets());
    }

    [Fact]
    public void Changer_un_entier()
    {
        _contenu.Joueur["Nanites"].Fixer(99999);
        SeulChange($"\"{C("Nanites")}\":1234,", $"\"{C("Nanites")}\":99999,");
    }

    [Fact]
    public void Les_grandes_quantites_s_ecrivent_en_negatif()
    {
        Assert.Equal(3299030831, _contenu.Joueur["Units"].LireEntierSansSigne());
        _contenu.Joueur["Units"].FixerSansSigne(uint.MaxValue);
        SeulChange("-995936465", "-1");
    }

    [Fact]
    public void Changer_un_texte()
    {
        _contenu.Racine.Trouver("CommonStateData/SaveName").Fixer("Été \"A\"\\\n\u000e/");
        SeulChange("\"Essai\"", Encoding.Latin1.GetString(Encoding.UTF8.GetBytes("\"Été \\\"A\\\"\\\\\\n\\u000E/\"")));
        Assert.Equal("Été \"A\"\\\n\u000e/", _contenu.Racine.Trouver("CommonStateData/SaveName").LireTexte());
    }

    [Theory]
    [InlineData(1, "1.0")]
    [InlineData(0, "0.0")]
    [InlineData(-2.5, "-2.5")]
    [InlineData(1234567, "1234567.0")]
    [InlineData(0.000001, "0.000001")]
    [InlineData(5.960464477539063e-8, "5.960464477539063e-8")]
    [InlineData(-0.0000076283313319436278, "-0.0000076283313319436274")]
    [InlineData(1e21, "1e21")]
    [InlineData(2.98023223876953125e-8, "2.9802322387695312e-8")]
    public void Un_decimal_s_ecrit_comme_dans_le_jeu(double valeur, string attendu)
    {
        var noeud = _contenu.Joueur["Position"][2];
        noeud.Fixer(7.5);
        noeud.Fixer(valeur);
        Assert.Equal(attendu, noeud.ToString());
        Assert.Equal(valeur, noeud.LireDecimal());
    }

    [Fact]
    public void Un_genre_ne_se_change_pas()
    {
        Assert.Throws<ErreurSauvegarde>(() => _contenu.Joueur["Nanites"].Fixer("5"));
        Assert.Throws<ErreurSauvegarde>(() => _contenu.Joueur["Nanites"].Fixer(1.5));
        Assert.Throws<ErreurSauvegarde>(() => _contenu.Joueur["Position"][2].Fixer(1L));
        Assert.Throws<ErreurSauvegarde>(() => _contenu.Joueur["Position"][2].Fixer(double.NaN));
        Assert.Equal(Fabrique.Exemple(), _contenu.Octets());
    }

    [Fact]
    public void Ajouter_inserer_retirer_dans_une_liste()
    {
        var position = _contenu.Joueur["Position"];
        position.Ajouter(position.Fabriquer("2.0"));
        position.Inserer(0, position.Fabriquer("9.0"));
        position[1].Retirer();
        SeulChange("[-0.0000076283313319436278,5.960464477539063e-8,1.0,-3]", "[9.0,5.960464477539063e-8,1.0,-3,2.0]");
    }

    [Fact]
    public void Dupliquer_garde_les_octets_hors_utf8_et_les_champs_inconnus()
    {
        var liste = _contenu.Racine["DiscoveryManagerData"];
        liste.Inserer(1, liste[0].Copier());
        var bloc = "{\"???\":\"Ã©\\u000E\\\"\u0080\u0080¬ë¿\"}";
        SeulChange(bloc, bloc + "," + bloc);
    }

    [Fact]
    public void Une_copie_est_independante_de_l_original()
    {
        var vaisseaux = _contenu.Joueur["ShipOwnership"];
        var copie = vaisseaux[0].Copier();
        copie["Name"].Fixer("Deux");
        Assert.Equal("Un", vaisseaux[0]["Name"].LireTexte());
        vaisseaux[1].RemplacerPar(copie);
        Assert.Equal(["Un", "Deux"], vaisseaux.Enfants.Select(v => v["Name"].LireTexte()));
    }

    [Fact]
    public void Un_bloc_neuf_est_ecrit_avec_les_codes()
    {
        var joueur = _contenu.Joueur;
        joueur["DifficultyState"].RemplacerPar(joueur.Fabriquer("""{ "Name": "é", "Seed": [true, 1.50] }"""));
        Assert.Equal($$"""{"{{C("Name")}}":"é","{{C("Seed")}}":[true,1.50]}""", joueur["DifficultyState"].ToString());
        joueur.AjouterChamp("Health", joueur.Fabriquer("60"));
        Assert.Equal(60, joueur["Health"].LireEntier());
        Assert.Equal(joueur["Health"].LireEntier(),
            Contenu.Analyser(_contenu.Octets(), Fabrique.Noms).Joueur["Health"].LireEntier());
    }

    [Fact]
    public void Les_structures_impossibles_sont_refusees()
    {
        var joueur = _contenu.Joueur;
        Assert.Throws<ErreurSauvegarde>(() => joueur.Fabriquer("""{ "ChampInvente": 1 }"""));
        Assert.Throws<ErreurSauvegarde>(() => joueur.Fabriquer("""{ "Name": 1, "Name": 2 }"""));
        Assert.Throws<ErreurSauvegarde>(() => joueur.Fabriquer("{"));
        Assert.Throws<ErreurSauvegarde>(() => joueur.AjouterChamp("Units", joueur.Fabriquer("1")));
        Assert.Throws<ErreurSauvegarde>(() => joueur["Position"].Ajouter(joueur["Units"]));
        Assert.Throws<ErreurSauvegarde>(() => _contenu.Racine.Retirer());
        var liste = joueur["Position"].Copier();
        Assert.Throws<ErreurSauvegarde>(() => liste.Ajouter(liste));
        Assert.Throws<ErreurSauvegarde>(() => joueur["Absent"]);
        Assert.Null(joueur.Chercher("Absent/Encore"));
        Assert.Equal(Fabrique.Exemple(), _contenu.Octets());
    }

    [Fact]
    public void Copier_le_contenu_isole_les_essais()
    {
        var essai = _contenu.Copier();
        essai.Joueur["Nanites"].Fixer(1);
        Assert.Equal(Fabrique.Exemple(), _contenu.Octets());
        Assert.NotEqual(Fabrique.Exemple(), essai.Octets());
    }

    [Fact]
    public void La_version_lisible_est_un_json_valable()
    {
        using var flux = new MemoryStream();
        _contenu.Racine.EcrireLisible(flux);
        using var json = JsonDocument.Parse(flux.ToArray());
        Assert.Equal("Essai", json.RootElement.GetProperty("CommonStateData").GetProperty("SaveName").GetString());
        Assert.StartsWith("é\u000e\"", json.RootElement.GetProperty("DiscoveryManagerData")[0].GetProperty("???").GetString());
    }
}

using System.Buffers.Binary;
using Moteur;

namespace Essais;

public sealed class EssaisFormat
{
    [Fact]
    public void Decompresser_puis_recompresser_garde_le_contenu()
    {
        var contenu = Fabrique.Exemple();
        Assert.True(contenu.Length > Conteneur.TailleMaxBloc);
        Assert.Equal(contenu, Conteneur.Decompresser(Conteneur.Compresser(contenu)));
    }

    [Theory]
    [InlineData(Accompagnement.Taille)]
    [InlineData(Accompagnement.Taille2024)]
    public void Le_compagnon_rechiffre_est_identique(int taille)
    {
        var fichier = Fabrique.CompagnonNeuf(10, 20, taille: taille);
        Assert.Equal(fichier, Accompagnement.Dechiffrer(fichier, 2).Chiffrer(2));
    }

    [Theory]
    [InlineData("tronque")]
    [InlineData("tronque-entre-blocs")]
    [InlineData("marque")]
    [InlineData("quatrieme-nombre")]
    [InlineData("vide")]
    public void Un_fichier_abime_ne_s_ouvre_pas(string cas)
    {
        using var f = new Fabrique();
        var octets = File.ReadAllBytes(f.Principal);
        var premierBloc = Conteneur.TailleEntete + (int)BinaryPrimitives.ReadUInt32LittleEndian(octets.AsSpan(4));
        File.WriteAllBytes(f.Principal, cas switch
        {
            "tronque" => octets[..^10],
            "tronque-entre-blocs" => octets[..premierBloc],
            "marque" => [0, .. octets[1..]],
            "quatrieme-nombre" => [.. octets[..12], 1, .. octets[13..]],
            _ => [],
        });

        var erreur = Assert.Throws<ErreurSauvegarde>(() => f.Parties.Ouvrir(f.Partie));
        Assert.StartsWith("Ce fichier n'a pas pu être lu : ", erreur.Message);
        Assert.Equal(erreur.Message, f.Parties.Apercevoir(f.Partie).Probleme);
    }

    [Theory]
    [InlineData("{\"a\":1}")]
    [InlineData("{\"a\":1,}\0")]
    [InlineData("{\"a\":01}\0")]
    [InlineData("{\"a\":1}x\0")]
    [InlineData("{\"a\":\"\\x\"}\0")]
    [InlineData("{\"a\":1\0}\0")]
    [InlineData("[1]\0")]
    public void Un_contenu_mal_forme_est_refuse(string contenu) =>
        Assert.Throws<ErreurSauvegarde>(() => Contenu.Analyser(System.Text.Encoding.UTF8.GetBytes(contenu), Fabrique.Noms));
}

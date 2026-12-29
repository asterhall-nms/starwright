using Moteur;

namespace Essais;

public sealed class EssaisEnregistrement : IDisposable
{
    private readonly Fabrique _f = new();

    public void Dispose() => _f.Dispose();

    private static void Rien(Contenu contenu)
    {
    }

    private string Empreinte => _f.Parties.Ouvrir(_f.Partie).Empreinte;

    private byte[] ContenuActuel => Conteneur.Decompresser(File.ReadAllBytes(_f.Principal));

    private void Refuse(string message, Action action)
    {
        var avant = _f.Photo();
        Assert.StartsWith(message, Assert.Throws<ErreurSauvegarde>(action).Message);
        Assert.Equal(avant, _f.Photo());
    }

    [Fact]
    public void Lister_met_la_plus_recente_d_abord_et_lit_le_resume()
    {
        _f.Poser("save4.hg", 5, Fabrique.Exemple("Autre"));
        File.WriteAllText(Path.Combine(_f.Compte, "accountdata.hg"), "x");
        File.WriteAllText(Path.Combine(_f.Compte, "save99.hg"), "x");
        File.SetLastWriteTimeUtc(_f.Principal, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        var parties = _f.Parties.Lister();

        Assert.Equal(["save4.hg", "save.hg"], parties.Select(p => p.Fichier.Fichier));
        Assert.Equal([2, 1], parties.Select(p => p.Fichier.NumeroPartie));
        Assert.Equal(parties[0], _f.Parties.Trouver(parties[0].Id));
        var resume = _f.Parties.Apercevoir(parties[0]).Resume!;
        Assert.Equal(("Autre", "Custom", TimeSpan.FromHours(1), 3299030831, 1, 1),
            (resume.Nom, resume.Mode, resume.TempsDeJeu, resume.Unites, resume.Vaisseaux.Count, resume.Outils.Count));
    }

    [Fact]
    public void Enregistrer_sans_changement_garde_le_contenu_a_l_octet()
    {
        var copie = _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, Rien);
        Assert.Equal(Fabrique.Exemple(), ContenuActuel);
        Assert.Equal("2026-03-14 21-05-09 save", Path.GetFileName(copie));
        Assert.Equal(2, Directory.GetFiles(_f.Compte).Length);
    }

    [Fact]
    public void Enregistrer_garde_l_original_dans_la_copie()
    {
        var avant = _f.Photo();
        var dossier = _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, c => c.Joueur["Nanites"].Fixer(7));

        Assert.Equal(7, _f.Parties.Ouvrir(_f.Partie).Contenu.Joueur["Nanites"].LireEntier());
        Assert.Equal(avant[_f.Principal], Convert.ToHexString(File.ReadAllBytes(Path.Combine(dossier, "save.hg"))));
        Assert.Equal(avant[_f.Compagnon], Convert.ToHexString(File.ReadAllBytes(Path.Combine(dossier, "mf_save.hg"))));
        Assert.Equal(_f.Compte, File.ReadAllText(Path.Combine(dossier, "origine.txt")));
        // Le nouveau compagnon va avec le nouveau fichier : un second enregistrement est accepté.
        _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, Rien);
        Assert.Equal(["2026-03-14 21-05-09 save (2)", "2026-03-14 21-05-09 save"], _f.Copies.Lister().Select(c => c.Nom));
    }

    [Fact]
    public void Un_changement_refuse_n_ecrit_rien()
    {
        Refuse("Non.", () => _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, c =>
        {
            c.Joueur["Nanites"].Fixer(7);
            throw new ErreurSauvegarde("Non.");
        }));
        Assert.Empty(_f.Copies.Lister());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Jeu_ouvert_est_refuse_sans_option_et_confirmation(bool permis, bool confirme)
    {
        var enregistreur = _f.Enregistreur(() => true);
        enregistreur.EcranTitrePermis = permis;
        Refuse("No Man's Sky est ouvert. Ferme le jeu, puis enregistre.",
            () => enregistreur.Enregistrer(_f.Partie, Empreinte, Rien, confirme));
    }

    [Fact]
    public void Jeu_ouvert_est_accepte_avec_option_et_confirmation()
    {
        var enregistreur = _f.Enregistreur(() => true);
        enregistreur.EcranTitrePermis = true;
        enregistreur.Enregistrer(_f.Partie, Empreinte, Rien, ecranTitre: true);
    }

    [Fact]
    public void Un_fichier_change_depuis_l_ouverture_est_refuse()
    {
        var empreinte = Empreinte;
        _f.Poser("save.hg", 2, Fabrique.Exemple(unites: 5));
        Refuse("Le jeu a modifié cette sauvegarde depuis son ouverture.",
            () => _f.Enregistreur().Enregistrer(_f.Partie, empreinte, Rien));
    }

    [Fact]
    public void Un_fichier_change_pendant_l_ecriture_est_garde()
    {
        // Le deuxième contrôle « jeu ouvert » a lieu juste avant le remplacement.
        var nouveau = Fabrique.Exemple(unites: 5);
        var appels = 0;
        var enregistreur = _f.Enregistreur(() =>
        {
            if (++appels == 2)
                _f.Poser("save.hg", 2, nouveau);
            return false;
        });
        var erreur = Assert.Throws<ErreurSauvegarde>(() => enregistreur.Enregistrer(_f.Partie, Empreinte, Rien));
        Assert.StartsWith("La sauvegarde a changé pendant ce temps.", erreur.Message);
        Assert.Equal(nouveau, ContenuActuel);
        Assert.Equal(2, Directory.GetFiles(_f.Compte).Length);
    }

    [Fact]
    public void Un_compagnon_absent_est_refuse()
    {
        File.Delete(_f.Compagnon);
        Refuse("Le fichier d'accompagnement mf_save.hg est introuvable.",
            () => _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, Rien));
    }

    [Fact]
    public void Une_partie_de_2024_garde_son_format_de_compagnon()
    {
        File.WriteAllBytes(_f.Compagnon, Fabrique.CompagnonNeuf(Fabrique.Exemple().Length,
            (int)new FileInfo(_f.Principal).Length, taille: Accompagnement.Taille2024));
        _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, c => c.Joueur["Nanites"].Fixer(7));
        Assert.Equal(Accompagnement.Taille2024, new FileInfo(_f.Compagnon).Length);
        _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, Rien);
    }

    [Theory]
    [InlineData("ancien", "Cette sauvegarde vient d'une ancienne version du jeu.")]
    [InlineData("taille", "Le format de cette sauvegarde n'est pas reconnu.")]
    [InlineData("marque", "Le format de cette sauvegarde n'est pas reconnu.")]
    [InlineData("format", "Le format de cette sauvegarde n'est pas reconnu.")]
    [InlineData("autre-rang", "Le format de cette sauvegarde n'est pas reconnu.")]
    [InlineData("taille-annoncee", "Cette sauvegarde n'a pas la structure attendue.")]
    public void Un_compagnon_inattendu_se_lit_mais_ne_s_ecrit_pas(string cas, string message)
    {
        var contenu = Fabrique.Exemple().Length;
        var fichier = (int)new FileInfo(_f.Principal).Length;
        File.WriteAllBytes(_f.Compagnon, cas switch
        {
            "ancien" => new byte[360],
            "taille" => new byte[500],
            "marque" => Fabrique.CompagnonNeuf(contenu, fichier, marque: 1),
            "format" => Fabrique.CompagnonNeuf(contenu, fichier, format: 2005),
            "autre-rang" => Fabrique.CompagnonNeuf(contenu, fichier, rang: 3),
            _ => Fabrique.CompagnonNeuf(contenu, fichier + 1),
        });
        Assert.NotNull(_f.Parties.Apercevoir(_f.Partie).Resume);
        Refuse(message, () => _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, Rien));
        Assert.Empty(_f.Copies.Lister());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Une_panne_pendant_le_remplacement_remet_l_original(int panneAu)
    {
        var appels = 0;
        var enregistreur = _f.Enregistreur(deplacer: (de, vers) =>
        {
            if (++appels == panneAu)
                throw new IOException("Panne simulée.");
            File.Move(de, vers, overwrite: true);
        });
        Refuse("L'écriture a échoué, ta sauvegarde d'origine a été remise en place. Panne simulée.",
            () => enregistreur.Enregistrer(_f.Partie, Empreinte, c => c.Joueur["Nanites"].Fixer(7)));
        Assert.Single(_f.Copies.Lister());
    }

    [Fact]
    public void Une_copie_impossible_arrete_tout()
    {
        File.WriteAllText(_f.DossierCopies, "un fichier à la place du dossier");
        Refuse("La copie de sécurité est incomplète. Rien n'a été modifié.",
            () => _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, Rien));
    }

    [Fact]
    public void Restaurer_remet_la_partie_et_copie_d_abord_l_actuelle()
    {
        var avant = _f.Photo();
        _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, c => c.Joueur["Nanites"].Fixer(7));
        var copie = _f.Copies.Lister().Single();
        Assert.Equal(1234u, _f.Copies.Apercevoir(copie).Resume!.Nanites);
        Assert.Equal(7u, _f.Parties.Apercevoir(_f.Partie).Resume!.Nanites);

        var restauree = _f.Enregistreur().Restaurer(copie);

        Assert.Equal(_f.Partie.Id, restauree.Id);
        Assert.Equal(avant, _f.Photo());
        var derniere = _f.Copies.Lister()[0];
        Assert.Equal(7u, _f.Copies.Apercevoir(derniere).Resume!.Nanites);
    }

    [Fact]
    public void Restaurer_une_partie_effacee_ou_abimee()
    {
        var avant = _f.Photo();
        _f.Enregistreur().Enregistrer(_f.Partie, Empreinte, Rien);
        var copie = _f.Copies.Lister().Single();

        File.WriteAllText(_f.Principal, "abîmée");
        _f.Enregistreur().Restaurer(copie);
        Assert.Equal(avant, _f.Photo());
        Assert.NotNull(_f.Copies.Apercevoir(_f.Copies.Lister()[0]).Probleme);

        File.Delete(_f.Principal);
        File.Delete(_f.Compagnon);
        _f.Enregistreur().Restaurer(copie);
        Assert.Equal(avant, _f.Photo());
    }

    [Fact]
    public void Une_restauration_impossible_ne_change_rien()
    {
        var enregistreur = _f.Enregistreur();
        var dossier = enregistreur.Enregistrer(_f.Partie, Empreinte, Rien);
        var copie = _f.Copies.Lister().Single();

        Refuse("No Man's Sky est ouvert. Ferme le jeu, puis réessaie.", () => _f.Enregistreur(() => true).Restaurer(copie));

        Directory.CreateDirectory(_f.Ailleurs);
        File.WriteAllText(Path.Combine(dossier, "origine.txt"), _f.Ailleurs);
        Refuse("Le dossier d'origine de cette copie est introuvable.", () => enregistreur.Restaurer(copie));

        File.WriteAllText(Path.Combine(dossier, "origine.txt"), "  " + _f.Compte + "/\r\n");
        File.Delete(Path.Combine(dossier, "mf_save.hg"));
        Refuse("La copie de sécurité est incomplète.", () => enregistreur.Restaurer(copie));

        File.WriteAllText(Path.Combine(dossier, "save.hg"), "abîmée");
        Refuse("Ce fichier n'a pas pu être lu : ", () => enregistreur.Restaurer(copie));
        Assert.Throws<ErreurSauvegarde>(() => _f.Copies.Trouver("../NMS"));
    }

    [Fact]
    public void Une_copie_de_la_premiere_version_est_reconnue()
    {
        var dossier = Path.Combine(_f.DossierCopies, "2026-02-01 08-00-00 save2");
        Directory.CreateDirectory(dossier);
        Directory.CreateDirectory(Path.Combine(_f.DossierCopies, "sans rapport"));
        _f.Poser("save2.hg", 3, Fabrique.Exemple("Ancienne"));
        File.Move(Path.Combine(_f.Compte, "save2.hg"), Path.Combine(dossier, "save2.hg"));
        File.Move(Path.Combine(_f.Compte, "mf_save2.hg"), Path.Combine(dossier, "mf_save2.hg"));
        File.WriteAllText(Path.Combine(dossier, "origine.txt"), _f.Compte);

        var copie = _f.Copies.Lister().Single();
        Assert.Equal("Ancienne", _f.Copies.Apercevoir(copie).Resume!.Nom);
        Assert.Equal("save2.hg", _f.Enregistreur().Restaurer(copie).Fichier.Fichier);
        Assert.True(File.Exists(Path.Combine(_f.Compte, "mf_save2.hg")));
    }

    [Fact]
    public void La_copie_de_travail_refuse_le_dossier_du_jeu_et_les_fichiers_existants()
    {
        var contenu = CopieDeTravail.Lire(_f.Principal, Fabrique.Noms);
        CopieDeTravail.Ecrire(_f.Principal, contenu, _f.Ailleurs);
        Assert.Throws<ErreurSauvegarde>(() => CopieDeTravail.Ecrire(_f.Principal, contenu, _f.Ailleurs));
        var jeu = Path.Combine(_f.Ailleurs, "hellogames", "nms", "st_0");
        Assert.Throws<ErreurSauvegarde>(() => CopieDeTravail.Ecrire(_f.Principal, contenu, jeu));
        Assert.False(Directory.Exists(jeu));
    }
}

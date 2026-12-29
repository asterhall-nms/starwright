using System.Globalization;
using Moteur;

const string Aide = """
    Lecture seule :
      Outil parties  [dossier HelloGames/NMS]
      Outil copies   [dossier des copies de sécurité]
      Outil valeur   <saveN.hg> <chemin>
      Outil exporter <saveN.hg> <contenu.json>
      Outil lisible  <saveN.hg> <lisible.json>
    Écriture dans un autre dossier, jamais celui du jeu :
      Outil reecrire <saveN.hg> <dossier de sortie>
      Outil modifier <saveN.hg> <dossier de sortie> <chemin> <valeur>

    Exemple de chemin : BaseContext/PlayerStateData/Units
    """;

try
{
    var noms = TableNoms.Lire(Path.Combine(AppContext.BaseDirectory, "mapping.json"));
    switch (args)
    {
        case ["parties", .. var reste] when reste.Length <= 1:
        {
            var parties = new Parties(reste.FirstOrDefault() ?? Parties.RacineParDefaut, noms);
            foreach (var partie in parties.Lister())
                Console.WriteLine($"Partie {partie.Fichier.NumeroPartie,-2} {partie.Fichier.Fichier,-10} "
                    + $"{partie.DateUtc.ToLocalTime():yyyy-MM-dd HH:mm}  {Decrire(parties.Apercevoir(partie))}");
            break;
        }
        case ["copies", .. var reste] when reste.Length <= 1:
        {
            var copies = new Copies(reste.FirstOrDefault() ?? Copies.RacineParDefaut, noms);
            foreach (var copie in copies.Lister())
                Console.WriteLine($"{copie.Nom}  {Decrire(copies.Apercevoir(copie))}");
            break;
        }
        case ["valeur", var fichier, var chemin]:
            Console.WriteLine(CopieDeTravail.Lire(fichier, noms).Racine.Trouver(chemin));
            break;
        case ["exporter", var fichier, var sortie]:
        {
            var octets = CopieDeTravail.Lire(fichier, noms).Octets();
            using var flux = new FileStream(sortie, FileMode.CreateNew, FileAccess.Write);
            flux.Write(octets.AsSpan(..^1));
            break;
        }
        case ["lisible", var fichier, var sortie]:
        {
            var contenu = CopieDeTravail.Lire(fichier, noms);
            using var flux = new BufferedStream(new FileStream(sortie, FileMode.CreateNew, FileAccess.Write));
            contenu.Racine.EcrireLisible(flux);
            break;
        }
        case ["reecrire", var fichier, var dossier]:
            CopieDeTravail.Ecrire(fichier, CopieDeTravail.Lire(fichier, noms), dossier);
            Console.WriteLine("Copie réécrite et relue.");
            break;
        case ["modifier", var fichier, var dossier, var chemin, var valeur]:
        {
            var contenu = CopieDeTravail.Lire(fichier, noms);
            var noeud = contenu.Racine.Trouver(chemin);
            var avant = noeud.ToString();
            Fixer(noeud, valeur);
            CopieDeTravail.Ecrire(fichier, contenu, dossier);
            Console.WriteLine($"{chemin} : {avant} devient {noeud}. Copie écrite et relue.");
            break;
        }
        default:
            Console.Error.WriteLine(Aide);
            return 2;
    }
    return 0;
}
catch (Exception e) when (e is ErreurSauvegarde or IOException or UnauthorizedAccessException or FormatException or OverflowException)
{
    Console.Error.WriteLine($"Refusé : {e.Message}");
    return 1;
}

static void Fixer(Noeud noeud, string valeur)
{
    switch (noeud.Genre)
    {
        case Genre.Texte: noeud.Fixer(valeur); break;
        case Genre.Entier: noeud.Fixer(long.Parse(valeur, CultureInfo.InvariantCulture)); break;
        case Genre.Decimal: noeud.Fixer(double.Parse(valeur, CultureInfo.InvariantCulture)); break;
        case Genre.Booleen: noeud.Fixer(bool.Parse(valeur)); break;
        default: throw new ErreurSauvegarde("Cette commande ne change que des valeurs simples.");
    }
}

static string Decrire(Apercu apercu) => apercu.Resume is { } r
    ? $"{(r.Nom.Length > 0 ? r.Nom : "(sans nom)")} · {r.Mode} · {r.TempsDeJeu.TotalHours:0.0} h · {r.Lieu} · "
      + $"{r.Unites} unités · {r.Vaisseaux.Count} vaisseaux · {r.Outils.Count} outils"
    : apercu.Probleme!;

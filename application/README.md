# Application Starwright V2

L'interface de Starwright 1.2.0, branchée sur le moteur de ce dépôt et sur des données tirées des fichiers du jeu.

**État : complète.** Toutes les fonctions de la V1 sont branchées.

## Dossiers

| Dossier | Contenu |
|---|---|
| `src/` | Le programme : serveur local (`Serveur.cs`), lien avec le moteur (`Partages.cs`), réglages, fenêtre Windows |
| `ui/` | La page, reprise de la V1 |
| `genere/` | Données de la page, produites par `outils/convertir.py` et `outils/modules.py`. Ne pas modifier à la main |
| `modeles/` | Modèles 3D et textures |
| `essais/` | Essais de page. `v2.js`, `simples.js`, `rangement.js` (inventaires), `collection.js` (vaisseaux, outils, flotte), `assemblage.js` (corvettes), `progression.js`, `bonus.js` (glissières au-delà des limites, bonus des modules) et `bandeau.js` (bandeau rétractable) couvrent ce qui est prêt ; les autres sont ceux de la V1 |

## Construire

    dotnet build application/src -c Release                                  # pour les essais, sur n'importe quel système
    dotnet publish application/src -c Release -r win-x64 -o sortie           # l'application Windows

## Essayer

Aucune vraie sauvegarde dans ce dépôt : les essais partent d'une partie inventée.

    dotnet build application/essais/fabriquer -c Release
    node application/essais/partie-inventee.js partie.json
    dotnet application/essais/fabriquer/bin/Release/net10.0/Essais.dll partie.json dossier
    APPLI=<programme> node application/essais/v2.js dossier
    APPLI=<programme> node application/essais/simples.js dossier
    APPLI=<programme> node application/essais/rangement.js dossier
    APPLI=<programme> node application/essais/collection.js dossier
    APPLI=<programme> node application/essais/assemblage.js dossier
    APPLI=<programme> node application/essais/progression.js dossier
    APPLI=<programme> node application/essais/bonus.js dossier

## Brancher un nouvel ordre du moteur

Un ordre ajouté à `Ordres` dans le moteur (`src/Moteur/Ordres.cs`) suffit côté programme : le serveur passe au moteur la liste reçue de la page, qui l'écrit dans `ui/partie.js`.

## Refaire les données après une mise à jour du jeu

    python3 application/outils/convertir.py <donnees-v2> <donnees> application/ui/langues application/genere
    python3 outils/catalogue.py <donnees-v2> donnees/objets.json             # le catalogue du moteur
    python3 outils/apparences.py <donnees-v2> donnees/apparences.json         # pièces et frégates, pour le moteur
    python3 outils/progression.py <donnees-v2> application/genere donnees/progression.json   # après convertir.py
    python3 application/outils/modules.py <donnees> <pi> application/genere     # bonus des modules, si zencq/pi a suivi la mise à jour

`genere/corvette.json` réunit les règles de pose (`outils/corvette-regles.json`, tirées des scènes du jeu) et la liste des pièces. Le convertisseur s'arrête si le module d'une pièce a changé dans le jeu : il faut alors refaire les règles.

Nos images des pièces que le jeu a laissées sans icône sont dans `outils/nos-icones`. Pour les redessiner à partir des modèles 3D, puis relancer `convertir.py` :

    APPLI=<programme> node application/outils/dessiner-icones.js dossier

## Changements faits à la page de la V1

- Taille de pile : suit le réglage de difficulté de la partie. La V1 appliquait toujours « Élevé ».
- Modules de corvette : nommés par leur rôle, sans dépendre d'un nom anglais.
- Trois textes déjà changés dans la copie nettoyée, traduits en 15 langues.

- Spiderbrain : le jeu ne le décrit pas. La description est la nôtre et le dit (`outils/nos-descriptions.json`, 16 langues).

## Caractéristiques au-delà des limites, et bonus des modules (2.1)

**Les glissières.** Un trait marque la limite du jeu ; au-delà, la couleur va du vert au rouge. **Pour changer un maximum : la table `BOUTS`, dans `ui/app.js`.** La case à côté accepte toujours jusqu'à 999, le plafond du moteur (`FixerStats`). « Mettre au max » s'arrête à la limite du jeu.

Outils et vaisseaux : ces maximums sont les plus grandes valeurs vues dans une partie enregistrée par la version actuelle du jeu. Leur effet en jeu n'a pas été essayé. Cargo : aucune valeur vue au-delà de la limite, 200 % est un choix prudent.

**Les bonus.** La sauvegarde ne garde que le numéro d'un module ; le jeu en tire les bonus. `outils/modules.py` prépare la table des 100 000 numéros de chaque module à partir de zencq/pi, après avoir contrôlé ses bornes avec celles du jeu. Les modules de même forme font les mêmes tirages : ils partagent un fichier de `genere/tirages`, ce qui divise le poids par deux sans rien perdre. La page ne lit que ceux dont elle a besoin (`ui/bonus.js`). Changer les bonus, c'est remplacer le module par le même avec un autre numéro : aucun ordre nouveau pour le moteur.

- 31 modules de corvette manquent dans pi. Leurs bonus sont déduits de modules qui font les mêmes tirages ; la règle est contrôlée à chaque passage sur les modules que pi connaît. Où rien ne permet de déduire, la page montre les bornes. Aucun n'a été comparé au jeu.
- Les modules `CV_` sont montrés sans pouvoir être réglés : ils viennent des pièces, et aucune sauvegarde lue n'en contient avec un numéro.
- Deux modules identiques ne reçoivent jamais le même numéro. Nous ne savons pas si le jeu l'accepterait.
- Le total affiché par le jeu n'est pas calculé : la règle des cases voisines et surchargées n'est pas connue.

## Inventaires : là où le moteur est plus strict que la V1

La page n'envoie jamais ces demandes ; le moteur les refuse quand même.

- Une technologie neuve dans une soute, ou un produit neuf dans les technologies.
- Une case surchargée neuve hors des technologies.
- Un inventaire qui a déjà des objets hors de la grille ou deux objets sur la même case : la page le montre sans permettre de le modifier.
- Une clé inconnue ou une liste manquante.

Le numéro d'un module (`#` puis 1 à 5 chiffres) est gardé tel quel : les vraies parties en ont de 3 ou 4 chiffres, que la V1 remplaçait.

## Vaisseaux, outils et flotte : différences voulues avec la V1

Visibles par le joueur :

- Une partie de 2024 (25 fiches d'apparence au lieu de 26) accepte les pièces de vaisseau. La V1 les refusait.
- Une frégate en expédition ne peut pas être retirée, dans quelque liste de l'expédition qu'elle figure.
- À 30 frégates, on peut en retirer une et en ajouter une dans le même enregistrement.

Dans le fichier seulement :

- La graine de traits imposés d'une frégate neuve est vide. La V1 recopiait celle de la première.
- Une place libérée (vaisseau, outil, pilote) ne garde rien du modèle retiré.
- La même chose supprimée deux fois, ou modifiée et supprimée, dans une seule demande est refusée. La page ne l'envoie jamais.

## Progression : là où le moteur diffère de la V1

- Une palette `Custom_…` inconnue du jeu est refusée.
- Un compagnon modifié puis relâché dans la même demande est refusé. La page ne l'envoie jamais.
- Une mission n'avance que sur les étapes de `outils/etapes-passables.json`, et seulement avec la version 42 des missions.

## Corvettes : différences voulues avec la V1

- Les pièces dont le jeu n'a qu'une image provisoire (croix rouge, « Needs an Icon ») ont une image propre, faite par nous. Quatre habitacles sans modèle 3D ont une simple silhouette.
- Une clé absente ou inconnue est refusée avec « Changement inconnu. ». La page n'en envoie jamais.

## Écarts connus avec la V1

- **Compteurs** (Étapes du voyage) : tous ceux que le jeu suit sont montrés, donc plus que dans la V1. Le jeu n'en nomme que quelques-uns ; les autres noms sont les nôtres (`outils/noms-des-compteurs.json`, 16 langues), déduits de l'identifiant. Le sens exact de certains compteurs internes n'est pas vérifié en jeu.

Au premier lancement, les réglages de la V1 (langue, thème, raccourcis, favoris...) sont copiés une fois dans `%LOCALAPPDATA%\StarwrightV2\Réglages`. Ceux de la V1 ne sont jamais modifiés.

## Mises à jour et sortie

- `src/Identite.cs` : le dépôt où l'application cherche ses versions, et le nom sous lequel les autres outils la trouvent. 
- `outils/paquet.js` fait l'archive à publier. Le programme s'y appelle `Starwright.exe` : c'est un nom que la V1 et Asterhall acceptent. Sur le PC, il garde le nom choisi par le joueur.
- `.github/workflows/publier.yml` se lance à la main seulement, sur un dépôt public, après `outils/verifier-sortie.js`. Il refait tous les essais, atteste l'archive essayée, puis la publie, par défaut comme version d'essai.
- L'application interroge le seul dépôt `Depot` de `Identite.cs`. Elle n'accepte d'archive que des dépôts de la liste `Depots` : nouvelle et ancienne adresses. La 2.0.0 et les versions d'avant n'acceptent que `clement669/nms-save-editor` : après le déménagement, il faut télécharger la 2.1 à la main une fois. Si le dépôt change de nom : `Depot`, les deux modes d'emploi des joueurs (contrôlés par `verifier-sortie.js`), et `AUTRE` et `SUITE` dans `ui/app.js` pour les autres outils.
- Essais : `essais/maj.js` (faux GitHub), `essais/reglages.js`, `essais/windows.js` (vraie fenêtre, autres outils). Hors de Windows, `maj.js` demande un programme en un seul fichier :

      dotnet publish application/src -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o pub
      dotnet publish application/src -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -p:Version=9.9.9 -o suivante
      APPLI=$PWD/pub/StarwrightV2 SUIVANTE=$PWD/suivante node application/essais/maj.js dossier

Différences voulues avec la V1 : quand GitHub ne donne pas de réponse utile (rien de publié, ou une version plus récente sans archive), la page dit que la recherche a échoué. La V1 disait « L'éditeur est à jour ».

## Bandeau rétractable (2.1)

`ui/bandeau.js` et `ui/bandeau.css` sont communs à nos logiciels : le modèle et son mode d'emploi sont dans les fichiers du projet, `charte-graphique/bandeau/`. Une correction se fait ici puis se recopie là-bas. Ce qui est propre à Starwright est ailleurs : `decrireMenu` dans `ui/app.js` et la fin de `ui/style.css`. Le choix du joueur est gardé dans le réglage `bandeau`.

## Cohabitation avec la V1

Programme, dossiers, réglages et fichier de liaison ont leurs propres noms. Seul le dossier des copies de sécurité est commun, au même format : chaque version voit et restaure les copies de l'autre.

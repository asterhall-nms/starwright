# Moteur de sauvegarde de Starwright V2

Bibliothèque C# / .NET 10 qui lit et modifie une sauvegarde Steam de No Man's Sky, écrite à partir de
zéro. État : lot 1 (le socle, fonctions S1 à S8 du cahier des charges), lot 4 (modifications simples), lot 5
(inventaires), lot 6 (vaisseaux, multi-outils et flotte), lot 7 (progression, compagnons, colonies, voyages) et lot 8
(corvettes). Elle sert à l'application du dossier `application/`. Licence : PolyForm Noncommercial 1.0.0 (`LICENSE`).

## Contenu

| Dossier | Rôle |
|---|---|
| `src/Moteur` | la bibliothèque, sans aucune interface |
| `src/Outil` | l'outil en ligne de commande, qui n'écrit jamais dans le dossier du jeu |
| `tests/Essais` | essais automatiques, sur une sauvegarde inventée |
| `tests/lecteur-independant` | relecture par `nms-save`, un paquet Rust écrit par d'autres |
| `donnees/objets.json` | sorte et taille de pile de chaque objet, produit par `outils/catalogue.py` depuis les données du jeu |
| `donnees/apparences.json` | pièces de vaisseau et de bâton, types et traits de frégate, produit par `outils/apparences.py` |
| `donnees/progression.json` | ce que le moteur accepte pour la progression, produit par `outils/progression.py` depuis les données de la page |
| `noms/` | table des noms de champs de MBINCompiler (LGPL), non modifiée, avec sa licence |

## Points d'entrée

```csharp
var noms = TableNoms.Lire("mapping.json");
var parties = new Parties(Parties.RacineParDefaut, noms);           // trouver, résumer, ouvrir
var copies = new Copies(Copies.RacineParDefaut, noms);              // lister, résumer les copies
var enregistreur = new Enregistreur(parties, copies, noms);         // seul à écrire dans le dossier du jeu

var partie = parties.Lister()[0];                                   // la plus récente
var ouverte = parties.Ouvrir(partie);
enregistreur.Enregistrer(partie, ouverte.Empreinte, contenu =>      // tout ou rien
{
    contenu.Joueur["Nanites"].FixerSansSigne(5000);
    contenu.Joueur.Trouver("ShipOwnership/0/Name").Fixer("Nouveau nom");
});
enregistreur.Restaurer(copies.Lister()[0]);
```

`Ordres.Appliquer(contenu, changements, Catalogue.Lire("objets.json", Progression.Lire("progression.json")))` applique la liste de changements envoyée par la page, et `Ordres.Prets` dit
lesquels sont écrits. Un ordre, une clé ou une valeur que le moteur ne connaît pas est refusé, jamais ignoré.

`Noeud` est une valeur du contenu : `Fixer` change une valeur simple ; `Copier`, `Fabriquer`, `Ajouter`,
`Inserer`, `Retirer` et `RemplacerPar` changent la structure. Tout refus est une `ErreurSauvegarde` dont le
message peut être affiché tel quel.

## Règles de sûreté

- Ce qui n'est pas modifié garde ses octets d'origine, champs inconnus compris.
- Avant d'écrire : jeu fermé (ou écran titre permis et confirmé), empreinte identique à l'ouverture,
  compagnon présent et reconnu, copie de sécurité relue.
- L'écriture passe par des fichiers provisoires relus, puis les deux fichiers sont remplacés et relus. En
  cas d'échec, l'original est remis en place.
- Un format non reconnu se lit si possible, mais ne s'écrit jamais.
- Les copies ont le même rangement que dans la première version de Starwright, et ne sont jamais effacées.

## Limites

- Écriture : seulement le format compagnon 2004, de 432 octets (jeu actuel) ou 384 (versions de 2024). Une
  sauvegarde plus ancienne se lit, mais doit d'abord être réenregistrée par le jeu.
- Une partie de 2024 garde son compagnon de 384 octets. Son chargement en jeu n'est pas encore vérifié.
- Le fichier compagnon répète des informations du contenu (nom de la partie, résumé, temps de jeu). Elles ne
  sont pas mises à jour si on modifie le champ correspondant.
- Les essais tournent sous Linux et sous Windows, sur une partie inventée.
- Ordres écrits : noms, classes, caractéristiques, cargo, monnaies, réputations, bases, téléporteurs,
  inventaires, vaisseaux, multi-outils, frégates, pilotes, corvettes, progression, apparence, compagnons, colonies et
  voyages : tous ceux du contrat.

## Essais

```
dotnet test tests/Essais
cargo run --manifest-path tests/lecteur-independant/Cargo.toml -- copie/save.hg 2 > contenu.json
```

Après une mise à jour du jeu : `python3 outils/catalogue.py <donnees-v2> donnees/objets.json`, puis `outils/apparences.py`
et `outils/progression.py` (voir `application/README.md`).

Aucune sauvegarde, aucun numéro Steam ni nom tiré d'une partie ne doit entrer dans ce dépôt.

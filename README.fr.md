<img src="application/icone/icone.svg" width="96" alt="">

# Starwright

**L'éditeur de sauvegarde de No Man's Sky**

[English](README.md) | **Français**

Modifie ta partie depuis une interface claire, avec une copie de sécurité avant chaque enregistrement.

**[Télécharger la dernière version](https://github.com/asterhall-nms/starwright/releases/latest)** (Windows, gratuit, sans installation)

## Ce qu'il fait

- **Inventaires** : ajouter, déplacer, trier et réparer des objets, ouvrir des cases, placer les modules au mieux.
- **Vaisseaux et multi-outils** : nom, classe, caractéristiques, bonus des modules, forme. Construis-en un pièce par pièce, avec un aperçu en 3D.
- **Corvettes** : un atelier en 3D pour les assembler, les peindre et les aménager.
- **Cargo, frégates et escadron** : tout ce qui compose ta flotte.
- **Progression** : monnaies, réputations, technologies, recettes, mots, récompenses, missions bloquées.
- **Personnage, compagnons, colonies, bases et voyages.**

L'application existe en 16 langues.

## Pour commencer

1. Ferme No Man's Sky.
2. Télécharge `Starwright.zip` et décompresse-le où tu veux.
3. Ouvre `Starwright.exe`. Si Windows affiche un avertissement, choisis « Informations complémentaires », puis « Exécuter quand même » : le programme n'est pas signé.
4. Fais tes changements, relis le résumé, enregistre, puis lance le jeu.

## Tes sauvegardes

- Rien n'est écrit sans ton accord : un résumé montre d'abord ce qui va changer.
- Une copie de sécurité est faite avant chaque enregistrement. Pour revenir en arrière : jeu fermé, page « Copies de sécurité », puis « Restaurer ».
- Si quelque chose d'anormal est détecté, l'enregistrement est refusé et ta partie reste telle quelle.
- Ta partie ne quitte jamais ton PC. L'application demande seulement à GitHub s'il existe une version plus récente.

## Bon à savoir

- Seule la version Steam du jeu est prise en charge.
- Tu utilisais déjà Starwright 1 ? Tes réglages sont repris au premier lancement, et tes copies de sécurité restent utilisables.
- Starwright marche seul. Avec [Asterhall](https://github.com/asterhall-nms/asterhall), il s'ouvre à côté de nos autres outils et partage ton pseudo et ton avatar.

## Vérifier ton téléchargement

Chaque version porte une **attestation GitHub**. C'est une preuve d'origine : elle montre que GitHub a fabriqué le fichier à partir du code de cette page, et que personne ne l'a modifié depuis. Elle ne dit pas que le programme est sans défaut ni sans danger.

C'est facultatif. Installe [GitHub CLI](https://cli.github.com), connecte-toi avec `gh auth login`, ouvre un terminal dans le dossier du téléchargement et tape :

```
gh attestation verify Starwright.zip --repo asterhall-nms/starwright
```

Si le fichier est bien celui d'origine, la commande affiche `Verification succeeded!`. Elle marche aussi avec `Starwright.exe`.

## Licence

Tu peux utiliser, étudier, modifier et partager Starwright pour tout usage non commercial, sous la licence [PolyForm Noncommercial 1.0.0](LICENSE). Vendre Starwright, ou un programme qui en est tiré, n'est pas permis. Les versions 1.x gardent leur licence, l'AGPL 3.

Cette licence ne couvre pas ce qui appartient à d'autres : le contenu de No Man's Sky et les éléments cités dans [LICENCES-TIERS.md](LICENCES-TIERS.md).

## Merci

Le premier moteur de Starwright était celui de [NMSE](https://github.com/vectorcmdr/NMSE), le travail de vectorcmdr. Les bibliothèques et polices utilisées sont citées dans [LICENCES-TIERS.md](LICENCES-TIERS.md).

Projet non officiel. No Man's Sky, ses icônes et ses modèles appartiennent à Hello Games, qui n'est pas lié à ce projet.

Pour le code : [le moteur](docs/MOTEUR.md), [l'application](application/README.md).

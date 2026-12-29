#!/usr/bin/env python3
"""Tire des données de la page et de donnees-v2/ ce que le moteur doit savoir de la progression.

    python3 outils/progression.py <donnees-v2> application/genere donnees/progression.json

À relancer après application/outils/convertir.py. La page et le moteur partent ainsi des mêmes listes : ce que la page
propose est exactement ce que le moteur accepte.

- plans : ce qui s'apprend. Ceux de « boutique » se trouvent aussi dans la boutique de vif-argent : le jeu les note dans deux listes.
- constructibles : les récompenses qui se construisent, notées aussi avec les plans.
- mots : chaque groupe de mots et le rang de son peuple.
- etapes : pour chaque mission, les étapes qu'on peut passer sans danger.
- compteurs : I pour un nombre entier, F pour un décimal.
- pieces : l'objet qui débloque chaque pièce d'apparence, ou rien.
- titres : l'objet de la boutique de vif-argent qui débloque chaque titre, ou rien.
- atouts : les particularités de colonie qu'on peut ajouter ; les variables (« PROC_… ») n'existent qu'avec un numéro choisi par le jeu.
"""
import json
import sys
from pathlib import Path


def lire(chemin):
    return json.loads(chemin.read_text(encoding="utf-8"))


source, page, sortie = map(Path, sys.argv[1:])
objets, progression = lire(source / "objets.json"), lire(source / "progression.json")
savoirs, parcours, missions, donnees = (lire(page / f"{n}.json") for n in ("savoirs", "parcours", "missions", "donnees"))
# Quatre récompenses que la première version de Starwright notait aussi avec les plans (E37).
AUSSI_DES_PLANS = {"MYSTERY_TRACKER", "SPEC_BB_TRACK01", "SPEC_BB_TRACK02", "SPEC_BB_TRACK03"}


def en_boutique(ident):
    return objets.get(ident, {}).get("TradeCategory") == "SpecialShop"


def se_construit(ident):
    o = objets[ident]
    return ident in AUSSI_DES_PLANS or o.get("Type") == "BuildingPart" and bool(o.get("IsCraftable"))


etapes = {}
for mission, (_, _, debut, suite) in missions["m"].items():
    sauts, p = {}, debut
    for nombre, _, saut in suite:
        for _ in range(nombre):
            if saut:
                sauts[p] = saut
            p += 1
    for p, saut in sauts.items():
        if any(q not in sauts for q in range(p, p + saut)):
            sys.exit(f"{mission} : l'étape {p} en franchit une qui ne se passe pas")
    if sauts:
        etapes[mission] = list(sauts)

recompenses = {sorte: {r[0]: r[1] for r in liste} for sorte, liste in parcours["rec"].items()}
communes = [z for z in parcours["communs"]]
zones = [z for race in parcours["races"] for z in race[1]] + communes
couleurs = {c[0] for z in zones for c in z[3]} | {c[0] for z in zones for p in z[2] for c in p[4]}
resultat = {
    "version": missions["version"],
    "technologies": savoirs["t"],
    "plans": savoirs["f"] + savoirs["c"],
    "boutique": [i for i in savoirs["f"] + savoirs["c"] if en_boutique(i)],
    "recettes": [r[0] for r in savoirs["r"]],
    "mots": {groupe: m[0] for groupe, m in savoirs["m"].items()},
    "etapes": etapes,
    "compteurs": {i: progression["compteurs"][i][0] for i in progression["groupes_de_compteurs"]["GLOBAL_STATS"]["TrackedStats"]},
    "recompenses": recompenses,
    "constructibles": sorted({i for l in recompenses.values() for i in l.values() if se_construit(i)}),
    "peuples": [r[0] for r in parcours["races"]],
    "pieces": {p[0]: p[2] for z in zones for p in z[2]},
    "motifs": {groupe: [m[0] for m in liste] for groupe, liste in parcours["tex"].items()},
    "couleurs": sorted(couleurs),
    "titres": {i: objet if en_boutique(objet := progression["titres"][i].get("UnlockedByProductRecipe", "")) else "" for i, *_ in parcours["titres"]},
    "atouts": [i for i, a in donnees["perks"].items() if not a[3]],
}
lignes = ",\n".join(f"{json.dumps(cle)}:{json.dumps(valeur, separators=(',', ':'))}" for cle, valeur in resultat.items())
sortie.write_text("{" + lignes + "}\n", encoding="utf-8", newline="\n")
print({cle: valeur if isinstance(valeur, int) else len(valeur) for cle, valeur in resultat.items()})

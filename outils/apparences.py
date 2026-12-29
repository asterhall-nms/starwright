#!/usr/bin/env python3
"""Tire de donnees-v2/ ce que le moteur doit savoir des pièces de vaisseau, des pièces de bâton et des frégates.

    python3 outils/apparences.py <donnees-v2> donnees/apparences.json

vaisseaux : pour chaque type qui se compose de pièces, les pièces permises à chacun de ses trois emplacements.
baton : de même pour la tête, le cœur et le manche. fregates : les types et les traits que le jeu connaît.
Le type « Swarm » n'y est pas : ni la page ni la V1 ne le proposent.
Le réacteur (…CORE) n'y est pas : il fixe la classe, pas la forme.
"""
import json
import sys
from pathlib import Path

source, sortie = map(Path, sys.argv[1:])
modeles, fregates = (json.loads((source / f"{n}.json").read_text(encoding="utf-8")) for n in ("modeles", "fregates"))


def emplacements(modele):
    listes = [[g for piece in e["pieces"] for g in piece["groupes"]] for e in modeles[modele]]
    return [pieces for pieces in listes if pieces]


donnees = {
    "vaisseaux": {m: emplacements(m) for m in ("Fighter", "Dropship", "Scientific", "Sail")},
    "baton": emplacements("MultiToolStaff"),
    "fregates": {"types": [t for t in fregates["statistiques_de_depart"] if t != "Swarm"], "traits": list(fregates["traits"])},
}
sortie.write_text(json.dumps(donnees, indent=1) + "\n", encoding="utf-8", newline="\n")

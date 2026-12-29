#!/usr/bin/env python3
"""Tire de donnees-v2/ ce que le moteur doit savoir des objets : leur sorte et leur taille de pile.

    python3 outils/catalogue.py <donnees-v2> donnees/objets.json

Chaque objet : [sorte, nombre]. Sorte : S substance, P produit, T technologie, M module à rang (avec un numéro).
Nombre : le multiplicateur de pile d'une substance ou d'un produit (-1 : tiré au sort par le jeu, donc inconnu),
la charge complète d'une technologie. Celle d'un module est la charge de la technologie qui lui sert de modèle.
Les modèles eux-mêmes n'y sont pas : le jeu ne les installe jamais.
"""
import json
import sys
from pathlib import Path

SORTES = {"substance": "S", "produit": "P", "produit_procedural": "P", "technologie": "T", "technologie_procedurale": "M"}


def nombre(o, objets):
    if o["sorte"] == "technologie":
        return o["ChargeAmount"]
    if o["sorte"] == "technologie_procedurale":
        modele = o["Template"]
        return (objets.get(modele) or objets[modele.removeprefix("T_")])["ChargeAmount"]
    return -1 if o["sorte"] == "produit_procedural" else max(1, o.get("StackMultiplier", 0))


source, sortie = map(Path, sys.argv[1:])
objets = json.loads((source / "objets.json").read_text(encoding="utf-8"))
piles = json.loads((source / "inventaires.json").read_text(encoding="utf-8"))["piles"]
lignes = ",\n".join(f'"{i}":{json.dumps([SORTES[o["sorte"]], nombre(o, objets)], separators=(",", ":"))}' for i, o in objets.items()
                    if not o.get("IsTemplate"))
sortie.write_text(f'{{"piles":{json.dumps(piles, separators=(",", ":"))},\n"objets":{{\n{lignes}\n}}}}\n', encoding="utf-8", newline="\n")

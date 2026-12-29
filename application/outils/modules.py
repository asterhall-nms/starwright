"""Prépare ce que la page sait des bonus des modules numérotés (« ^UP_LASER4#12345 »).

    python application/outils/modules.py <donnees> <pi> application/genere

<donnees> : le dossier de l'extracteur (objets.json, complements/noms-des-bonus.json).
<pi>      : une copie de https://github.com/zencq/pi, données sous licence CC BY 4.0 de zencq (voir LICENCES-TIERS.md).
Demande numpy et pyarrow. À relancer après une mise à jour du jeu, si pi l'a suivie : une différence avec
les bornes du jeu arrête le programme.

La sauvegarde ne garde que le numéro, de 0 à 99 999 ; le jeu en tire les bonus. Écrit :
  genere/modules.json      les bonus de chaque module et leurs bornes
  genere/tirages/<n>.bin   ce que donnent les 100 000 numéros, compressé par gzip. Un tirage sert à tous les modules de même forme :
                           une table dit, pour chaque module, à quelle valeur correspond chaque résultat. Rien n'est arrondi de plus.
  genere/langues/bonus-<langue>.json  les noms que le jeu donne aux bonus
"""
import gzip
import json
import shutil
import sys
from collections import defaultdict
from multiprocessing import Pool
from pathlib import Path

import numpy as np
import pyarrow.parquet as parquet

N = 100_000
# Comment le jeu montre une valeur : écart à 1 en pour cent, part en pour cent, ou telle quelle.
CENT = {"Weapon_Scan_Discovery_Creature", "Weapon_Scan_Discovery_Flora", "Weapon_Scan_Discovery_Mineral", "Weapon_Grenade_Speed",
        "Suit_Energy", "Suit_Jetpack_Tank", "Suit_Stamina_Strength", "Suit_Armour_Shield_Strength", "Ship_Hyperdrive_JumpsPerCell",
        "Vehicle_BoostSpeed", "Vehicle_BoostTanks", "Vehicle_SubBoostSpeed", "Freighter_Hyperdrive_JumpsPerCell",
        "Ship_Armour_Shield_Strength", "Ship_Weapons_ShieldLeech"}
ANNEES = {"Ship_Hyperdrive_JumpDistance", "Freighter_Hyperdrive_JumpDistance"}
OUI = {"Ship_Launcher_AutoCharge", "Ship_TractorBeam"}
BRUT = {"Weapon_Projectile_Damage", "Weapon_Projectile_ClipSize", "Weapon_Projectile_BurstCap", "Weapon_Grenade_Damage",
        "Weapon_Grenade_Bounce", "Weapon_Laser_Damage", "Weapon_Projectile_MaximumCharge", "Weapon_ChargedProjectile_ExtraSpeed",
        "Suit_Armour_Health", "Suit_Underwater", "Suit_Protection_Radiation", "Suit_Protection_Toxic", "Suit_Protection_Cold",
        "Suit_Protection_Heat", "Ship_Weapons_Guns_Damage", "Ship_Weapons_Lasers_Damage", "Vehicle_GunDamage", "Vehicle_LaserDamage",
        "Ship_Cargo_Slots", "Ship_Maneuverability"}
# Ici, un bonus est une baisse : la page met « − » devant.
BAISSE = {"Ship_Launcher_TakeOffCost", "Weapon_Laser_ReloadTime", "Weapon_Laser_ChargeTime", "Weapon_Projectile_BurstCooldown",
          "Weapon_Projectile_ReloadTime", "Vehicle_EngineFuelUse"}
# Même nom dans le jeu que Ship_BoostManeuverability, pour une valeur fixe d'un demi pour cent : laissée de côté.
SANS = {"Ship_Maneuverability"}
# pi garde ces deux-là en part, sans les mettre en pour cent.
PART = {"Ship_Armour_Shield_Strength", "Ship_Weapons_ShieldLeech"}


def montre(stat, v):
    """La valeur des tables du jeu, telle que le joueur la lit."""
    if stat in CENT:
        return v * 100
    return v if stat in ANNEES | OUI | BRUT else abs(v - 1) * 100


def tirage(t, s):
    """Le nombre tiré par le jeu, retrouvé depuis la place t de la valeur entre ses bornes."""
    c = s["WeightingCurve"]
    y = np.clip(1 - t if c.startswith("Min") else t, 0, 1)
    x = 1 + np.log2(np.maximum(y, 2 ** -10)) / 10 if c.endswith("SuperRare") else y ** (1 / PUISSANCE.get(c[5:], 1))
    return 1 - x if c.startswith("Min") else x


def place(r, s):
    c = s["WeightingCurve"]
    x = 1 - r if c.startswith("Min") else r
    y = 2 ** (10 * (x - 1)) if c.endswith("SuperRare") else x ** PUISSANCE.get(c[5:], 1)
    return 1 - y if c.startswith("Min") else y


PUISSANCE = {"Uncommon": 2, "Rare": 4}


def lire_pi(tache):
    """{bonus: valeurs montrées, NaN quand le numéro ne donne pas ce bonus}, après contrôle des bornes du jeu."""
    ident, fichier, stats = tache
    t = parquet.read_table(fichier, columns=["Seed"] + [s["Stat"] for s in stats])
    if t.num_rows != N or not np.array_equal(t["Seed"].to_numpy(), np.arange(N)):
        raise ValueError(f"{ident} : les numéros de pi ne vont pas de 0 à 99 999")
    r = {}
    for s in stats:
        v = t[s["Stat"]].to_numpy(zero_copy_only=False).astype(float) * (100 if s["Stat"] in PART else 1)
        a, b = sorted((montre(s["Stat"], s["ValueMin"]), montre(s["Stat"], s["ValueMax"])))
        marge = max(.02 * (b - a), 1e-3 * max(1, b))
        if np.nanmin(v) < a - marge or np.nanmax(v) > b + marge or np.nanmax(v) < b - max(marge, .1 * (b - a)):
            raise ValueError(f"{ident} {s['Stat']} : pi {np.nanmin(v)} à {np.nanmax(v)}, le jeu {a} à {b}")
        r[s["Stat"]] = v
    return ident, r


def forme(m):
    """Deux modules de même forme tirent les mêmes nombres : vérifié sur tous ceux de pi."""
    return m["NumStatsMin"], m["NumStatsMax"], m["WeightingCurve"], tuple(s["AlwaysChoose"] for s in m["StatLevels"])


def ordinaire(ident, m):
    return ident[-1] not in "0X" and m["Quality"] not in ("Illegal", "SeaTrash") and not ident.startswith("UP_FR")


def deduire(m, jumeaux, valeurs, procs):
    """Les bonus d'un module absent de pi, depuis ceux de même forme. None pour un bonus que rien ne permet de déduire."""
    r = {}
    for i, s in enumerate(m["StatLevels"]):
        present, tirages = None, []
        for j in jumeaux:
            t = procs[j]["StatLevels"][i]
            v = valeurs[j][t["Stat"]]
            present = ~np.isnan(v) if present is None else present
            a, b = montre(t["Stat"], t["ValueMin"]), montre(t["Stat"], t["ValueMax"])
            if t["ValueMin"] < t["ValueMax"] and abs(b - a) > .5:
                courbe = t["WeightingCurve"]
                tirages.append((-10 if courbe.endswith("SuperRare") else -PUISSANCE.get(courbe[5:], 1), abs(b - a), tirage((v - a) / (b - a), t)))
        a, b = montre(s["Stat"], s["ValueMin"]), montre(s["Stat"], s["ValueMax"])
        if a == b:
            r[s["Stat"]] = np.where(present, a, np.nan)
        elif tirages:
            # Le jumeau à la courbe la plus douce, puis aux bornes les plus écartées, est le plus précis.
            r[s["Stat"]] = a + place(max(tirages, key=lambda x: x[:2])[2], s) * (b - a)
        else:
            r[s["Stat"]] = None
    return r if jumeaux else {}


def colonne(stat, s, v):
    """(ligne de modules.json, rang de la valeur pour chaque numéro ou None). 0 = pas de bonus, 1 = la borne basse, puis de pas en pas."""
    a, b = sorted((montre(stat, s["ValueMin"]), montre(stat, s["ValueMax"])))
    pas = 1 if b - a >= 5 or a == b == round(a) else .1
    bas, haut = round(a / pas + 1e-6), round(b / pas + 1e-6)
    ligne = [bas, haut, 0 if pas == 1 else 1]
    if v is None:
        return ligne + [-1 if a != b else 0], None   # les bornes seulement
    rangs = np.where(np.isnan(v), 0, np.clip(np.rint(np.nan_to_num(v) / pas), bas, haut) - bas + 1).astype(np.int64)
    if rangs.min() == rangs.max() == 1:
        return ligne + [0], None                      # toujours là, toujours la même
    return ligne + [1], rangs


def reunir(colonnes):
    """Un tirage pour plusieurs colonnes : [nombre de résultats, nombre de colonnes] en u4, les tables en u2, puis le résultat de
    chaque numéro, octets bas puis octets hauts (absents si 256 résultats suffisent)."""
    cle = np.zeros(N, np.int64)
    for c in colonnes:
        cle = np.unique(cle * 70000 + c, return_inverse=True)[1]
    n = int(cle.max()) + 1
    tables = np.zeros((len(colonnes), n), "<u2")
    for t, c in zip(tables, colonnes):
        t[cle] = c
        assert np.array_equal(t[cle], c)
    corps = (cle & 255).astype("u1").tobytes() + ((cle >> 8).astype("u1").tobytes() if n > 256 else b"")
    return np.array([n, len(colonnes)], "<u4").tobytes() + tables.tobytes() + corps


def compresser(tache):
    fichier, octets = tache
    fichier.write_bytes(gzip.compress(octets, 9, mtime=0))


def principal(donnees, pi, sortie):
    objets = json.loads((donnees / "objets.json").read_text("utf-8"))
    noms = json.loads((donnees / "complements" / "noms-des-bonus.json").read_text("utf-8"))
    procs = {i: o for i, o in objets.items() if o["sorte"] == "technologie_procedurale" and o["StatLevels"]}
    fichiers = {f.stem: f for f in pi.glob("*/*.parquet")}
    with Pool(4) as pool:
        valeurs = dict(pool.imap_unordered(lire_pi, [(i, fichiers[i], m["StatLevels"]) for i, m in procs.items() if i in fichiers]))
        formes = defaultdict(list)
        for i in valeurs:
            if ordinaire(i, procs[i]):
                formes[forme(procs[i])].append(i)

        # La déduction, essayée sur les modules que pi connaît.
        ecarts = []
        for i in valeurs:
            autres = [j for j in formes.get(forme(procs[i]), ()) if j != i]
            if ordinaire(i, procs[i]) and autres and (d := deduire(procs[i], autres, valeurs, procs)):
                for t in procs[i]["StatLevels"]:
                    s, v, w = t["Stat"], d[t["Stat"]], valeurs[i][t["Stat"]]
                    if v is None or t["ValueMin"] > t["ValueMax"]:
                        continue
                    if not np.array_equal(np.isnan(v), np.isnan(w)):
                        sys.exit(f"{i} {s} : la déduction ne trouve pas les mêmes bonus que pi")
                    ecarts.append((float(np.nanmax(np.abs(v - w))) / max(1e-9, np.nanmax(w) - np.nanmin(w)) if np.nanmax(w) - np.nanmin(w) > .01 else 0, i, s))
        ecarts.sort(reverse=True)
        print(f"déduction essayée sur {len({e[1] for e in ecarts})} modules ; plus grands écarts, en part des bornes : "
              + ", ".join(f"{i} {s} {e:.3f}" for e, i, s in ecarts[:6]))

        stats = sorted({s["Stat"] for m in procs.values() for s in m["StatLevels"]} - SANS)
        unite = lambda s: 3 if s in OUI else 2 if s in ANNEES else 0 if s in BRUT else 1
        dossier = sortie / "tirages"
        shutil.rmtree(dossier, ignore_errors=True)
        dossier.mkdir(parents=True)
        modules, bornes, tirages = {}, [], defaultdict(list)
        for i, m in sorted(procs.items()):
            v = valeurs.get(i) or deduire(m, formes.get(forme(m), ()), valeurs, procs) or {}
            bornes += [f"{i} {s}" for s in (x["Stat"] for x in m["StatLevels"]) if s not in SANS and v.get(s) is None]
            modules[i] = []
            genre = "" if ordinaire(i, m) else "F" if i.startswith("UP_FR") else i[-1]
            for rang, s in enumerate(m["StatLevels"]):
                if s["Stat"] not in SANS:
                    ligne, c = colonne(s["Stat"], s, v.get(s["Stat"]))
                    modules[i].append([stats.index(s["Stat"])] + ligne)
                    if c is not None:
                        tirages[forme(m), genre, rang].append((modules[i][-1], c))
        taches = []
        for n, groupe in enumerate(tirages.values()):
            for k, (ligne, _) in enumerate(groupe):
                ligne += [n, k]                       # le tirage, et la table de ce module dedans
            taches.append((dossier / f"{n}.bin", reunir([c for _, c in groupe])))
        pool.map(compresser, taches)
    (sortie / "modules.json").write_text(json.dumps(
        {"bonus": [[s, unite(s), int(s in BAISSE)] for s in stats], "modules": modules}, separators=(",", ":")) + "\n", "utf-8")
    for langue, n in noms.items():
        (sortie / "langues" / f"bonus-{langue}.json").write_text(
            json.dumps([n[s] for s in stats], ensure_ascii=False, separators=(",", ":")) + "\n", "utf-8")
    poids = sum(f.stat().st_size for f in dossier.iterdir())
    print(f"{len(modules)} modules, dont {len(valeurs)} de pi et {len(modules) - len(valeurs)} déduits ; "
          f"bornes seules : {', '.join(bornes) or 'aucune'} ; {len(taches)} fichiers, {poids / 1e6:.1f} Mo")


if __name__ == "__main__":
    if len(sys.argv) != 4:
        sys.exit(__doc__)
    principal(*map(Path, sys.argv[1:]))

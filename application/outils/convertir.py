#!/usr/bin/env python3
"""Convertit nos données (donnees-v2/) vers les fichiers que lit la page de Starwright.

    python3 convertir.py <donnees-v2> <donnees> <interface/langues> <sortie>

donnees/ sert aux mots extraterrestres, aux descriptions dont donnees-v2/ a retiré une phrase, et à quelques champs
du jeu absents de donnees-v2/ (WikiCategory, WikiEnabled, LinkColour).
À côté de ce programme : noms-des-compteurs.json et nos-descriptions.json (nos textes, le jeu
n'en donne pas) et etapes-passables.json.
Tout ce qui est écrit dans <sortie> est refait à chaque passage : ne rien y modifier à la main.
"""
import io
import json
import re
import sys
import zipfile
from collections import Counter
from pathlib import Path

from PIL import Image

# Certains objets ont deux noms dans le jeu. « nom » : celui de la fiche de l'objet (« Système de survie »).
# « nom_court » : l'autre (« Survie »). Changer ce mot, puis relancer.
NOMS_D_OBJETS = "nom"

# Langue de la page -> langue de nos textes.
LANGUES = {
    "fr": "fr", "en-GB": "en", "en-US": "en-US", "de-DE": "de", "es-ES": "es", "es-419": "es-419",
    "it-IT": "it", "nl-NL": "nl", "pl-PL": "pl", "pt-BR": "pt-BR", "pt-PT": "pt-PT", "ru-RU": "ru",
    "ja-JP": "ja", "ko-KR": "ko", "zh-CN": "zh-Hans", "zh-TW": "zh-Hant",
}
COTE = 80  # côté d'une icône dans une planche, en pixels

# Famille du jeu -> groupe de la page.
VAISSEAU = {
    "Ship_Armour_Shield": "shield", "Ship_PulseDrive": "pulse", "Ship_Hyperdrive": "hyper",
    "Ship_Launcher": "launch", "Ship_Weapons_Guns": "gun", "Ship_Weapons_MiniGun": "mini",
    "Ship_Weapons_Plasma": "plasma", "Ship_Weapons_Lasers": "laser", "Ship_Weapons_Shotgun": "shot",
    "Ship_Weapons_Rockets": "rocket",
}
OUTIL = {
    "Weapon_Laser": "wlaser", "Weapon_Scan": "wscan", "Weapon_Projectile": "wbolt", "Weapon_Cannon": "wcannon",
    "Weapon_Burst": "wsmg", "Weapon_Rail": "wrail", "Weapon_Shotgun": "wshot", "Weapon_Grenade": "wgren",
    "Weapon_MineGrenade": "wtgren",
}
CATEGORIES_VAISSEAU = ("Ship", "AllShips", "AllShipsExceptAlien")

TYPES = {"Component": 0, "Consumable": 1, "Tradeable": 2, "Curiosity": 3}
RARETES = {"Common": 0, "Uncommon": 1, "Rare": 2}

# Types de vaisseaux et d'outils dans nos données -> noms de la page.
LIMITES_VAISSEAU = {
    "Fighter": "Fighter", "Dropship": "Dropship", "Scientific": "Scientific", "Sail": "Sail", "Shuttle": "Shuttle",
    "Royal": "Royal", "Alien": "Alien", "Robot": "Robot", "Freighter": "Freighter",
}
LIMITES_OUTIL = {
    "Pistol": "pistol", "Rifle": "rifle", "Pristine": "experimental", "Alien": "alien", "Royal": "royal",
    "Robot": "sentinel", "Atlas": "atlas", "Staff": "staff",
}

STATS_FREGATE = ["Combat", "Exploration", "Mining", "Diplomatic", "FuelBurnRate", "FuelCapacity", "Speed",
                 "ExtraLoot", "Repair", "Invulnerable", "Stealth"]
POIDS_FORCE = {"Primary": 9, "SecondaryLarge": 6, "SecondaryMedium": 5, "SecondarySmall": 4,
               "TertiaryLarge": 3, "TertiaryMedium": 2, "TertiarySmall": 1}

CLIMATS = {
    "Lush": "LUSH", "Toxic": "TOXIC", "Scorched": "HOT", "Radioactive": "RADIO", "Frozen": "FROZEN",
    "Barren": "DUST", "Dead": "DEAD", "Weird": "WEIRD", "Red": "WEIRD", "Green": "WEIRD", "Blue": "WEIRD",
    "Swamp": "SWAMP", "Lava": "LAVA", "Waterworld": "WATER", "GasGiant": "GAS",
}

# Catégorie des pièces de corvette -> titre dans la page (le titre est une clé de traduction).
GROUPES_CORVETTE = [
    ("Cockpit", ("Cockpit",)), ("Habitacles", ("Hab",)), ("Coque", ("Hull",)), ("Ailes", ("Wing",)),
    ("Liaisons", ("Connector",)), ("Moteurs", ("Engine",)), ("Réacteurs", ("Reactor",)), ("Boucliers", ("Shield",)),
    ("Armes", ("Gun",)), ("Trains d’atterrissage", ("Gear",)), ("Accès", ("Access",)),
    ("Aménagement intérieur", ("Interior",)), ("Décoration", ("Decor", "TractorBeam")),
]
# Les 42 teintes de la V1, dans son ordre.
TEINTES_V1 = [*range(11), *range(12, 16), 100, *range(102, 115), 125, *range(128, 131), 135, 137, 139, 140,
              *range(143, 147), 148]

RACES_MOTS = {"Traders": 0, "Warriors": 1, "Explorers": 2, "Atlas": 4, "Builders": 8}

# Compteurs. Le jeu ne donne un titre qu'à quelques-uns ; ceux des peuples et des guildes se lisent par leur groupe.
# Les neuf étapes du voyage portent le titre que le jeu leur donne.
ETAPES = [("Étapes d’exploration", ["ALIENS_MET", "WORDS_LEARNT", "DIST_WARP", "DISC_ALL_CREATU"]),
          ("Étapes de survie", ["DIST_WALKED", "LONGEST_LIFE_EX", "SENTINEL_KILLS", "MONEY", "ENEMIES_KILLED"])]
COMPTEURS_GROUPES = [
    (1, "UI_GEK_NAME_U", [("TWORDS_LEARNT", "Mots"),
                          ("TSEEN_SYSTEMS", "@systemes"), ("TDONE_MISSIONS", "Missions")]),
    (1, "UI_VYKEEN_NAME_U", [("WWORDS_LEARNT", "Mots"),
                             ("WSEEN_SYSTEMS", "@systemes"), ("WDONE_MISSIONS", "Missions")]),
    (1, "UI_KORVAX_NAME_U", [("EWORDS_LEARNT", "Mots"),
                             ("ESEEN_SYSTEMS", "@systemes"), ("EDONE_MISSIONS", "Missions")]),
    (1, "UI_BUILDERS_NAME_U", [("BWORDS_LEARNT", "Mots"),
                               ("BDONE_MISSIONS", "Missions")]),
    (2, "TRA_GUILD_NAME_L", [("TGDONE_MISSIONS", "Missions"),
                             ("PLANTS_PLANTED", None), ("SMUGGLE_VALUE", None), ("MONEY_EVER", None)]),
    (2, "WAR_GUILD_NAME_L", [("WGDONE_MISSIONS", "Missions"),
                             ("PIRATES_KILLED", None), ("WALKERS_KILLED", None), ("BOUNTIES", None)]),
    (2, "EXP_GUILD_NAME_L", [("EGDONE_MISSIONS", "Missions"),
                             ("RARE_SCANNED", None), ("DISC_FLORA", None)]),
    (2, "=Hors-la-loi", [("PIRATE_MISSIONS", "Missions"),
                         ("TRADERS_KILLED", None)]),
    (2, "=Anomalie spatiale", [("NEXUS_STAND", "Réputation"), ("NEXUS_MISSIONS", "Missions")]),
]
# Nos propres textes, absents du jeu.
SYSTEMES_VISITES = {
    "fr": "Systèmes visités", "en-GB": "Systems visited", "en-US": "Systems visited", "de-DE": "Besuchte Systeme",
    "es-ES": "Sistemas visitados", "es-419": "Sistemas visitados", "it-IT": "Sistemi visitati",
    "nl-NL": "Bezochte stelsels", "pl-PL": "Odwiedzone układy", "pt-BR": "Sistemas visitados",
    "pt-PT": "Sistemas visitados", "ru-RU": "Посещённые системы", "ja-JP": "訪れた星系", "ko-KR": "방문한 항성계",
    "zh-CN": "访问过的星系", "zh-TW": "造訪過的星系",
}

ZONES = ["HEAD", "TORSO", "ARMOUR", "HANDS", "LEGS", "FEET", "BACKPACK"]


def lire(chemin):
    return json.loads(Path(chemin).read_text(encoding="utf-8"))


def ecrire(chemin, valeur):
    chemin.parent.mkdir(parents=True, exist_ok=True)
    chemin.write_text(json.dumps(valeur, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")


def sans_balises(texte):
    return re.sub(r"<[^<>]*>", "", texte)


CODE_DU_JEU = re.compile(r"<IMG>\w+<>|%\w+%")


def lisible(texte):
    """Un texte du jeu sans balises. Une touche ou une valeur que seul le jeu connaît devient « … »."""
    texte = sans_balises(CODE_DU_JEU.sub("…", texte))
    return re.sub(r"…(?:[\s/]*…)+", "…", texte).replace("….", "…")


def capitale(texte):
    return texte[:1].upper() + texte[1:]


# Un objet que le jeu ne décrit pas : notre texte, signalé au joueur comme tel.
NOS_DESCRIPTIONS = lire(Path(__file__).with_name("nos-descriptions.json"))
FINS_GARDEES = {"SCANBINOC1", "VEHICLE_SCOPE", "ROGUE_KEY", "BIOSHIP_EGG5"}


class Textes:
    """Les textes du jeu et ceux de la page, dans une langue."""

    def __init__(self, code, v2, donnees, langues):
        self.code = code
        brut = lire(v2 / "textes" / f"{LANGUES[code]}.json")
        self.objets, self.textes = brut["objets"], brut["textes"]
        self.hasard = brut["noms_au_hasard"]
        entier = lire(donnees / "textes" / f"{LANGUES[code]}.json")
        self.bruts, self.mots = entier["objets"], entier["complements"]["mots-extraterrestres"]
        self.repete = None  # le paragraphe commun aux pièces de corvette
        self.page = {} if code == "fr" else lire(langues / f"{code}.json")["ui"]

    def cle(self, cle):
        """Une clé X peut désigner X_1, X_2... : la première suffit pour un titre."""
        for c in (cle, f"{cle}_1", cle.replace("%d", "1")):
            if c in self.textes:
                return self.textes[c]
        return None

    def titre(self, cle):
        """Un titre du jeu, dans sa forme en minuscules s'il en a une. La page remplace %NAME%."""
        return re.sub(r"%\w+%", lambda m: m[0].upper(), self._titre(cle) or "") or None

    def _titre(self, cle):
        bas = self.cle(cle + "_L") or (self.cle(cle[:-2] + "_L") if cle.endswith("_U") else None)
        if bas:
            return capitale(bas)
        texte = self.cle(cle)
        if texte and len(texte) > 1 and texte == texte.upper():
            texte = capitale(texte.lower())
        return texte

    def maison(self, francais):
        return self.page.get(francais, francais)

    def description(self, ident):
        """donnees-v2/ a déjà retiré les phrases qui citent une touche ou un lieu ; ces quatre-là en gardent la fin."""
        if ident in NOS_DESCRIPTIONS:
            return "\n\n".join(NOS_DESCRIPTIONS[x][self.code] for x in (ident, "signature"))
        if ident in FINS_GARDEES:
            return sans_balises(self.bruts[ident]["description"].replace("<IMG>SLASH<>", "/")).strip()
        return self.objets[ident].get("description", "")

    def description_atelier(self, ident):
        """Dans la liste de l'atelier, sans le paragraphe commun aux pièces de corvette."""
        return "\n\n".join(p for p in self.description(ident).split("\n\n") if p != self.repete)

    def nom(self, ident):
        o = self.objets[ident]
        nom = o.get(NOMS_D_OBJETS) or o["nom"]
        nom = sans_balises(nom)
        if "%" in nom:  # un mot que le jeu tire au sort ou complète pendant la partie
            nom = re.sub(r"\s*%[A-Z]+%\s*", " ", nom).strip(" ,:\u00a0：，") or sans_balises(o.get("sous_titre", "")) or ident
        elif len(nom) > 3 and nom == nom.upper():
            nom = nom.lower()
        return capitale(nom)


class Table:
    """Une liste de textes numérotés, la même dans toutes les langues."""

    def __init__(self):
        self.places, self.lecteurs = {}, []

    def __call__(self, cle, lecteur):
        if cle not in self.places:
            self.places[cle] = len(self.lecteurs)
            self.lecteurs.append(lecteur)
        return self.places[cle]

    def dans(self, t):
        return [lecteur(t) or "" for lecteur in self.lecteurs]


# Nos images remplacent celles que le jeu a laissées en attente (« Needs an Icon », croix rouge, fond uni) : dessiner-icones.js.
NOS_ICONES = Path(__file__).with_name("nos-icones")
# Ici, une image du jeu convient déjà : la même sans l'inscription, ou celle d'un objet jumeau.
MEME_IMAGE = {"WORLDSMB_SOUL": "S10_SOUL", "B_WALL_WIND3": "B_WALL_WIND0", "B_WALL_CANT0": "B_WALL_WIND0",
              **{f"UP_FR{x}": f"UP_FR{x}1" for x in ("HYP", "SPE", "FUE", "TRA", "COM", "MIN", "EXP")}}


def planches(v2, noms, sortie):
    """Range les icônes par planches de 32 x 32 et rend leur numéro."""
    numeros = {}
    with zipfile.ZipFile(v2 / "icones.zip") as archive:
        liste = sorted(noms)
        for debut in range(0, len(liste), 1024):
            planche = Image.new("RGBA", (32 * COTE, 32 * COTE))
            for k, nom in enumerate(liste[debut:debut + 1024]):
                image = Image.open(NOS_ICONES / nom if (NOS_ICONES / nom).exists() else io.BytesIO(archive.read(nom))).convert("RGBA")
                image.thumbnail((COTE, COTE), Image.LANCZOS)
                x, y = k % 32 * COTE, k // 32 * COTE
                planche.paste(image, (x + (COTE - image.width) // 2, y + (COTE - image.height) // 2))
                numeros[nom] = debut + k
            planche.save(sortie / f"icones-{debut // 1024}.webp", quality=88, method=4)
        glyphes = Image.new("RGBA", (16 * 128, 128))
        for k, c in enumerate("0123456789abcdef"):
            image = Image.open(io.BytesIO(archive.read(f"update3_portalsymbol.{c}.webp"))).convert("RGBA")
            image = image.resize((128, 128), Image.LANCZOS)
            glyphes.paste(image, (k * 128, 0))
        glyphes.save(sortie / "glyphes.webp", quality=90, method=4)
    return numeros


# Les groupes de la page ne réunissent que ces catégories. Ailleurs (vaisseau vivant, sentinelle, corvette), et pour les
# exceptions ci-dessous, une technologie garde sa famille du jeu.
CATEGORIES_GROUPEES = {*CATEGORIES_VAISSEAU, "Weapon"}
SANS_GROUPE = {"Unspecified", "Weapon_Stun", "Weapon_SunLaser", "Weapon_SoulLaser", "Ship_LifeSupport"}
HORS_GROUPE = {"PHOTONIX_CORE", "SHIPJUMP_SPEC", "HYPERDRIVE_SPEC", "SOLAR_SAIL", "UT_S10_SCAN", "BOLT_SM", "UP_SENGUN",
               "SENT_LASER", "ATLAS_LASER", "UT_SURVEY", "S15_FISHLASER"}
# Celles-là, le bouton « Équiper au mieux » ne doit jamais les installer.
JAMAIS_INSTALLEES = {"SHIPJUMP_SPEC", "HYPERDRIVE_SPEC", "PHOTONIX_CORE", "UT_SURVEY"}
# Et celles-là en font partie, même si les règles ci-dessous (boutique, rareté) les écarteraient.
TOUJOURS_AVEC = {"wscan": ["UT_BUI_SCAN", "UT_BUI_SCAN2"], "wmisc": ["FLAME", "FISHLASER", "GRAVITYGUN"]}
# Améliorations proposées à la main seulement. Rien dans les données du jeu ne la sépare de LASER_XO, qui reste.
AJOUT_A_LA_MAIN = {"BOLT_SM"}
# Quand la place manque, le téléporteur du vaisseau passe avant le reste ; il donne aussi son nom à la famille.
EN_PREMIER = "SHIP_TELEPORT"


def groupe_de(ident, o, categorie):
    """La famille d'une technologie : le groupe de la page, sinon celle du jeu."""
    famille = o.get("famille", "")
    if (categorie not in CATEGORIES_GROUPEES or famille in SANS_GROUPE or ident in HORS_GROUPE
            or ident.startswith("T_SHIP_")):
        return "" if famille == "None" else famille
    if famille in VAISSEAU:
        return VAISSEAU[famille]
    if famille in OUTIL:
        return OUTIL[famille]
    return "wmisc" if categorie == "Weapon" else "misc"


def categories_des_modules(objets, objets_en):
    """Nos données ne disent pas où s'installe un module à rang : sa famille le dit, sauf pour les vaisseaux vivants."""
    def categorie(ident, o):
        f = o.get("famille", "")
        if ident.startswith("CV_"):
            return "Corvette"
        if ident.startswith("UA_"):
            return "AlienShip"
        for debut, cat in (("Suit_", "Suit"), ("Weapon_", "Weapon"), ("Freighter_", "Freighter"),
                           ("Ship_", "AllShipsExceptAlien")):
            if f.startswith(debut):
                return cat
        for debut, cat in (("UP_MC", "Mech"), ("UP_SU", "Submarine"), ("UP_EXSUB", "Submarine")):
            if ident.startswith(debut):
                return cat
        return "Exocraft"
    return {i: categorie(i, o) for i, o in objets.items() if o["sorte"] == "technologie_procedurale"}


def classe_affichee(o):
    """La classe qu'une technologie d'amélioration montre dans le jeu : le plus haut niveau de ses bonus."""
    niveaux = [b.get("Level", 0) for b in o.get("StatBonuses", [])] if o.get("Upgrade") else []
    return {1: "C", 2: "B", 3: "A", 4: "S", 6: "?"}.get(max(niveaux, default=0), "")


def catalogue(objets, recettes, modeles, t, numeros):
    categories = categories_des_modules(objets, t)
    fabrication, recharge, raffinage = set(), set(), set()
    for o in objets.values():
        if o.get("IsCraftable") or o["sorte"].startswith("technologie"):
            fabrication |= {x["ID"] for x in o.get("Requirements", [])}
        recharge |= set(o.get("ChargeBy", []))
    for r in recettes:
        if not r.get("cuisine"):
            raffinage |= {x["id"] for x in r["ingredients"]}
    pieces = {p["objet"] for groupes in modeles.values() for g in groupes for p in g["pieces"]}

    cat = {}
    for ident, o in objets.items():
        sorte, icone = o["sorte"], numeros[o["Icon"]]
        rarete = RARETES.get(o.get("Rarity"), 0)
        usages = (ident in fabrication) + 2 * (ident in recharge) + 4 * (ident in raffinage)
        nom = t.nom(ident)
        if sorte == "substance":
            cat[ident] = [nom, icone, "", "S", max(1, o.get("StackMultiplier", 0)), 0, "", "", 4, rarete, usages]
        elif sorte == "technologie_procedurale":
            classe = o.get("classe", "")
            cat[ident] = [nom, icone, "" if classe == "None" else classe, "T", 0, int(classe in ("", "None")),
                          categories[ident], groupe_de(ident, o, categories[ident]), "", 0, 0]
        elif sorte == "technologie":
            cat[ident] = [nom, icone, "", "T", 0, int(bool(o.get("IsTemplate"))),
                          # Une figurine se pose dans un cockpit : un vaisseau vivant n'en a pas.
                          "AllShipsExceptAlien" if ident.startswith("T_BOBBLE_") else o["Category"],
                          groupe_de(ident, o, o["Category"]), classe_affichee(o), 0, 0]
        else:
            genre = TYPES.get(o.get("Type"), 7)
            if ident.startswith("U_"):
                genre = 6
            elif sorte == "produit_procedural":
                genre = 3
            elif ident in pieces and o.get("Type") == "CustomisationPart":
                genre = 5
            pile = -1 if sorte == "produit_procedural" else max(1, o.get("StackMultiplier", 0))
            cat[ident] = [nom, icone, "", "P", pile, 0, "", "", genre, rarete, usages]
    return cat, pieces


def couleurs_de_liaison(objets, brut):
    """La couleur d'une famille : la plus fréquente parmi ses technologies."""
    vues = {}
    for ident, o in objets.items():
        if o["sorte"] == "technologie" and brut[ident].get("LinkColour"):
            vues.setdefault(o.get("famille", ""), Counter())[brut[ident]["LinkColour"]] += 1
    couleurs = {f: c.most_common(1)[0][0] for f, c in vues.items()}
    couleurs["Unspecified"] = "#be131a"  # les emplacements abîmés
    return couleurs


def familles(objets, cat, couleurs):
    """Pour les vaisseaux et les multi-outils : technologies de base, améliorations et modules de chaque groupe."""
    resultat = {}
    for table, cats in ((VAISSEAU, CATEGORIES_VAISSEAU), (OUTIL, ("Weapon",))):
        for famille, g in table.items():
            membres = {i: o for i, o in objets.items() if o.get("famille") == famille}
            techs = {i: o for i, o in membres.items()
                     if o["sorte"] == "technologie" and o["Category"] in cats and not o.get("IsTemplate")
                     and i not in JAMAIS_INSTALLEES}
            base = [i for i, o in techs.items() if not o.get("Upgrade")]
            base.sort(key=lambda i: (not techs[i].get("PrimaryItem"), not techs[i].get("Core")))
            if table is OUTIL:  # la page installe toute la liste d'un outil : les lasers réservés à certains modèles n'en sont pas
                base = base[:1]
            # Une amélioration qu'on ne peut ni acheter ni trouver appartient à un modèle précis (la voile d'un solaire...).
            unites = [i for i, o in techs.items() if o.get("Upgrade") and i not in AJOUT_A_LA_MAIN and
                      not (o["TechShopRarity"] == "Impossible" and o.get("FragmentCost", 0) <= 1)]
            modules = {i[:-1] for i, o in membres.items() if o["sorte"] == "technologie_procedurale"
                       and o.get("classe") == "S" and i.startswith("UP_")}
            unites += TOUJOURS_AVEC.get(g, [])
            resultat[g] = {"n": cat[base[0]][0], "core": base, "unit": unites,
                           "mod": sorted(modules)[0] if modules else "", "c": couleurs[famille]}
            if len(modules) > 1:
                print("  plusieurs modules pour", g, sorted(modules))
    table_complete = {**VAISSEAU, **OUTIL}
    for g, cats in (("misc", CATEGORIES_VAISSEAU), ("wmisc", ("Weapon",))):
        reste = [i for i, o in objets.items() if o["sorte"] == "technologie" and o["Category"] in cats and o.get("Teach")
                 and o.get("famille") not in table_complete and i not in JAMAIS_INSTALLEES and (o["TechShopRarity"] == "Common" or i == "SCANBINOC1")]
        reste.sort(key=lambda i: i != EN_PREMIER)
        resultat[g] = {"n": cat[reste[0]][0], "core": reste + TOUJOURS_AVEC.get(g, []), "unit": [], "mod": "", "c": ""}
    return resultat


def limites(inventaires):
    resultat = {}
    for source, noms in ((inventaires["caracteristiques_vaisseaux"], LIMITES_VAISSEAU),
                         (inventaires["caracteristiques_outils"], LIMITES_OUTIL)):
        for jeu, page in noms.items():
            if jeu not in source:
                print("  limites absentes :", jeu, "parmi", list(source))
                continue
            stats = {}
            for k, classe in enumerate("CBAS"):  # un vaisseau vivant n'existe qu'en classe S
                for stat, bornes in source[jeu].get(classe, {}).items():
                    stats.setdefault(stat, [None] * 4)[k] = bornes
            resultat[page] = stats
    return resultat


def fregates(f, t):
    traits = {}
    for ident, x in f["traits"].items():
        stat, force = x["FrigateStatType"], x["Strength"]
        valeur = f["forces"][stat]["StatAlteration"].get(force, 0)
        traits[ident] = [t.cle(x["DisplayName"]) or ident, STATS_FREGATE.index(stat), valeur,
                         0 if force.startswith("Negative") else 1, list(x.get("ChanceOfBeingOffered", {})),
                         POIDS_FORCE.get(force, 0)]
    fixes = {"Normandy": f["traits_fixes"]["NormandyTraits"], "GhostShip": f["traits_fixes"]["GhostShipFrigateTraits"],
             "DeepSpace": f["traits_fixes"]["DeepSpaceFrigateTraits"]}
    depart = {}
    # Les types courants d'abord, puis les frégates uniques.
    uniques = ("Normandy", "DeepSpace", "DeepSpaceCommon", "GhostShip")
    for genre, x in sorted(f["statistiques_de_depart"].items(), key=lambda g: g[0] in uniques):
        principal = x.get("InitialTrait")
        if genre == "DeepSpaceCommon":  # le jeu tire sa spécialité dans une liste : la première
            principal = f["traits_fixes"]["DeepSpaceCommonPrimaryTraits"][0]
        if principal:
            depart[genre] = [principal, [[x["Stats"][s]["Minimum"], x["Stats"][s]["Maximum"]] for s in STATS_FREGATE]]
    return {"min": f["statistique_min"], "max": f["statistique_max"], "traits": traits, "depart": depart, "fixes": fixes}


def atouts(colonies, t):
    resultat = {}
    for ident, a in colonies["atouts"].items():
        nom, detail = t.cle(a["Name"]) or ident, t.cle(a["Description"]) or ""
        resultat[ident] = [capitale(sans_balises(nom)), sans_balises(detail), int(not a.get("IsNegative")),
                           int(bool(a.get("IsProc") or a.get("IsJob")))]
    return resultat


def climats(t):
    return {b: t.cle("UI_PET_CLIMATE_" + c) or b for b, c in CLIMATS.items()}


# De vrais objets, que les règles ci-dessous écarteraient à tort.
PROPOSES = ("BOBBLE_", "SHIP_", "BUGMECH_", "TRUCK_", "EXPD_SHIPMAT13", "EXPD_SHIPMAT17", "EXPD_SHIP_METAL",
            "EXPD_S15_LASER", "WORLDSMB_SOUL", "CHART_BUILDER", "CORRIDOR_WINDOW", "SPIDERBRAIN")


def ecartes(objets, pieces, textes_en):
    """Les entrées du jeu qui ne sont pas de vrais objets : la recherche ne les propose pas."""
    resultat = []
    for ident, o in objets.items():
        x = textes_en.objets[ident]
        if ident in PROPOSES or ident.startswith(tuple(p for p in PROPOSES if p.endswith("_"))):
            continue
        if (x.get("nom_de_secours") == "identifiant"
                or x.get("sous_titre") in ("Reward Item", "Ingredient Category")
                or "currency." in o["Icon"]
                or o.get("Type") == "Emote"
                or o.get("Type") == "CustomisationPart" and ident not in pieces
                or re.search(r"(SLOT|SENT|EASY)_DMG\d|^DUMMY_", ident)
                # Sans numéro, le jeu ne sait pas lire ces objets tirés au hasard. Les figurines installées : à essayer en jeu.
                or o["sorte"] == "produit_procedural" or ident.startswith("T_BOBBLE_") or re.fullmatch(r"UP_FR[A-Z]{3}", ident)
                or o.get("Category") == "Maintenance" or o.get("IsTemplate")):
            resultat.append(ident)
    return resultat


def categorie_corvette(ident, objets):
    """La catégorie d'une pièce de corvette, ou une chaîne vide. Le jeu la laisse vide pour la baie d'atterrissage interne."""
    return "Access" if ident.startswith("B_ALK_") else objets[ident].get("CorvettePartCategory", "").split(", ")[0]


# Atelier : sous-groupe du menu de construction du jeu -> catégorie. Trois sous-groupes se séparent d'après la pièce.
SOUS_GROUPES = {"BIGGS_STRUCT": "Coque", "BIGGS_WINGS": "Ailes", "BIGGS_CONNECTOR": "Liaisons", "BIGGS_ENGINES": "Moteurs",
                "BIGGS_GENERATOR": "Réacteurs", "BIGGS_DECO": "Décoration"}
CATEGORIES_ATELIER = ["Cockpit", "Habitacles", "Coque", "Ailes", "Liaisons", "Moteurs", "Réacteurs", "Boucliers", "Armes",
                      "Trains d’atterrissage", "Accès", "Décoration", "Aménagement intérieur"]
AMENAGEMENT = ["B_WALL_WIND0", "B_WALL_WIND1", "B_WALL_WIND2", "B_STAIRS0", "B_WALL_BUNK0", "B_WALL_KITC0", "B_WALL_MED0",
               "B_WALL_TECH0", "B_WALL_TECH1", "B_WALL_PLAN0", *(f"B_WALL_CARG{n}" for n in range(10))]


def categorie_atelier(ident, objets, pieces):
    groupe = pieces[ident]["Groups"][0]["SubGroupName"]
    cat = objets[ident].get("CorvettePartCategory", "")
    if groupe == "BIGGS_HAB":
        return "Cockpit" if cat == "Cockpit" else "Habitacles"
    if groupe == "BIGGS_GUNS":
        return "Boucliers" if cat == "Shield" else "Armes"
    if groupe == "BIGGS_EXTRA":
        return "Trains d’atterrissage" if cat.startswith("Gear") else "Accès"
    return SOUS_GROUPES[groupe]


def atelier(objets, corvettes, t):
    """Les règles de pose, tirées des scènes du jeu (corvette-regles.json), et la liste des pièces proposées. Les pièces de même
    nom sont les orientations d'une seule."""
    regles, pieces = lire(Path(__file__).with_name("corvette-regles.json")), corvettes["pieces"]
    listes = {c: {} for c in CATEGORIES_ATELIER}
    for i in objets:
        if i in regles["o"] and not i.startswith(("B_WALL_", "B_STAIRS")):
            listes[categorie_atelier(i, objets, pieces)].setdefault(t.nom(i), []).append(i)
    # Six cockpits que le jeu cache restent proposés, comme en V1.
    catalogue = [[c, [g for g in groupes.values() if c == "Cockpit" or any(pieces[i].get("ShowInBuildMenu") for i in g)]]
                 for c, groupes in listes.items()]
    catalogue[-1][1] = [[i] for i in AMENAGEMENT]
    for i, (_, module, _) in regles["o"].items():
        if module != objets[i].get("BuildableShipTechID", ""):
            raise SystemExit(f"{i} : son module a changé dans le jeu, refaire corvette-regles.json")
    return {**regles, "k": catalogue}


def paragraphe_repete(objets, t):
    """« Assemblez une Corvette à l'atelier… » : le même paragraphe termine presque toutes les pièces de corvette."""
    vus = Counter(t.description(i).split("\n\n")[-1] for i in objets if categorie_corvette(i, objets))
    return vus.most_common(1)[0][0]


def descriptions_corvette(objets, corvettes, t):
    """Les textes des pièces de corvette se répètent : une liste, et la place de chacun."""
    ids = [i for i in objets if categorie_corvette(i, objets)]
    francais, places, premiers = {}, {}, []
    for i in ids:
        d = t.description_atelier(i)
        if d not in francais:
            francais[d] = len(premiers)
            premiers.append(i)
        places[i] = francais[d]
    return premiers, places


# Aucune technologie de véhicule ne porte la marque « Teach », alors que le jeu les enseigne toutes.
VEHICULES = {"Exocraft", "AllVehicles", "Colossus", "Submarine", "Mech"}
# Cadeaux et essais que le jeu marque comme des technologies ordinaires, mais ne laisse pas apprendre.
JAMAIS_APPRISES = {"EXO_PLOUGH", "GRAVITYGUN", "S15_FISHLASER", "S22_LINK", "SPIDERBRAIN", "SPOOK_PACK", "UT_S10_SCAN",
                   "VEHICLE_SCOPE"}


def savoirs(objets, brut, recettes, hors, table):
    techs = [i for i, o in objets.items() if o["sorte"] == "technologie" and not o.get("IsTemplate")
             and o["Category"] != "Maintenance" and (o.get("Teach") or o["Category"] in VEHICULES)
             and brut[i].get("WikiEnabled") is not False and i not in JAMAIS_APPRISES]
    # Un plan que le jeu ne montre pas, ou une pièce de corvette, ne s'apprend pas.
    plans = [i for i, o in objets.items() if o["sorte"] == "produit" and i not in hors and not o.get("CorvettePartCategory")
             and brut[i].get("WikiCategory") != "NotEnabled"]
    construction = [i for i in plans if objets[i].get("Type") == "BuildingPart"]
    fabrication = [i for i in plans if objets[i].get("IsCraftable") and objets[i].get("Type") != "BuildingPart"]
    r = [[x["id"], x["resultat"]["id"], x["resultat"]["quantite"], [[y["id"], y["quantite"]] for y in x["ingredients"]],
          int(bool(x.get("cuisine")))] for x in recettes]
    groupes = {}
    for groupe, mots in table["groupes"].items():
        race = RACES_MOTS.get(mots[0]["Race"])
        if race is not None:
            groupes[groupe] = [race, [table["index"](m["Text"], lambda t, c=m["Text"]: t.mots.get(c)) for m in mots]]
    return {"t": techs, "f": fabrication, "c": construction, "r": r, "m": groupes}


def parcours(progression, personnage, objets, fr, plans):
    table = Table()
    nos_noms = lire(Path(__file__).with_name("noms-des-compteurs.json"))

    def jeu(cle):
        return table(cle, lambda t: t.titre(cle))

    def maison(texte):
        return table("=" + texte, lambda t: t.maison(texte))

    stats, vus = [], set()

    def compteur(ident, page, groupe, nom):
        # Un compteur que ni le jeu ni nous ne nommons n'est pas montré.
        if nom is None or ident in vus or ident not in progression["compteurs"]:
            return
        vus.add(ident)
        stats.append([ident, page, groupe, nom])

    def nom_de(ident):
        if ident in nos_noms:
            return table("#" + ident, lambda t: nos_noms[ident][t.code])
        titre = progression["paliers"].get(ident, {}).get("StatTitle")
        if titre and fr.titre(titre):
            return jeu(titre)
        return None

    for groupe, liste in ETAPES:
        for ident in liste:
            compteur(ident, 0, maison(groupe), jeu(progression["paliers"][ident]["StatTitle"]))
    for page, titre, liste in COMPTEURS_GROUPES:
        groupe = maison(titre[1:]) if titre[0] == "=" else jeu(titre)
        for ident, nom in liste:
            place = (nom_de(ident) if nom is None else table(nom, lambda t: SYSTEMES_VISITES[t.code])
                     if nom[0] == "@" else maison(nom))
            compteur(ident, page, groupe, place)
    for ident in sorted(progression["groupes_de_compteurs"]["GLOBAL_STATS"]["TrackedStats"]):
        compteur(ident, 3, maison("Autres compteurs"), nom_de(ident))

    niveaux = {}
    for ident, p in progression["paliers"].items():
        genre = "FloatValue" if progression["compteurs"].get(ident) == "Float" else "IntValue"
        seuils = [round(x["Value"][genre] or x["Value"]["IntValue"] or x["Value"]["FloatValue"]) for x in p["StatLevels"]]
        noms = [x.get("LevelName") for x in p["StatLevels"]]
        if not any(seuils):
            continue
        niveaux[ident] = [seuils, [jeu(n) for n in noms] if all(n and fr.titre(n) for n in noms) else 0]

    rec = progression["recompenses"]
    saisons = {}
    for x in progression["expeditions"]:
        saisons[x["SeasonNumber"]] = x["DisplayNumber"]
    connus = lambda l: [x for x in l if x[1] in objets]
    ailleurs = {*rec["expeditions"], *(x["ProductId"] for x in rec["twitch"])}
    recompenses = {
        "s": connus([[i, i, 0, x["SeasonIds"][0]] for i, x in rec["expeditions"].items()]),
        "t": connus([[x["TwitchId"], x["ProductId"], 0, 0] for x in rec["twitch"]]),
        # Une récompense ne figure qu'à un endroit, et ce qui se consomme ne se débloque pas.
        "q": connus([[i, i, 0, 0] for i, x in rec["vif_argent"].items()
                     if i not in ailleurs and i not in plans and not x.get("IsConsumable")]),
        "a": connus([[i if isinstance(i, str) else i["id"]] * 2 + [0, 0] for i in rec["autres"]]),
    }

    # Apparence. Une pièce se débloque par un objet du même nom, ou celui que la table indique.
    fiches = {g["GroupID"]: g for groupe in personnage["pieces"].values() for g in groupe.get("DescriptorGroups", [])}
    motifs, motifs_connus = {}, {}
    for m in personnage["motifs"]["TextureOptions"]:
        motifs_connus.setdefault(m["TextureOptionsID"], m)

    def couleurs(liste):
        return [[c["Palette"]["Palette"] + " " + c["Palette"]["ColourAlt"], jeu(c["Title"])] for c in liste]

    def piece(x):
        ident = x["DescriptorOption"]
        fiche = fiches.get(ident, {})
        tip = fiche.get("Tip")
        vide = re.search(r"(NULL|NONE)$", ident)
        nom = -1 if vide else jeu(tip) if tip and fr.titre(tip) else table("#" + ident, lambda t: ident)
        produit = fiche.get("LinkedProductOrSpecialID", "") or (ident if ident in objets else "")
        groupes = []
        for g in x.get("TextureGroups", []):
            k = g.get("TextureOptionGroup", "")
            if not k:
                continue
            if len(motifs_connus.get(k, {}).get("Options") or []) < 2:  # un seul choix : rien à montrer
                print("  motif sans choix", k)
                continue
            m = motifs_connus[k]
            tips = m.get("Tips", [])
            motifs[k] = [[str(o), jeu(tips[j]) if j < len(tips) and tips[j] and fr.titre(tips[j]) else -1]
                         for j, o in enumerate(m["Options"])]
            groupes.append(k)
        return [ident, nom, produit, groupes, couleurs(x.get("ColourGroups", []))]

    def zones(groupe):
        liste = []
        for k, options in enumerate(groupe.get("DescriptorOptions", [])):
            nom = groupe["GroupID"] + ("2" if k else "")
            commun = couleurs(groupe.get("ColourGroups", [])) if not k else []
            liste.append([nom, jeu(options.get("GroupTitle", groupe["GroupTitle"])),
                          [piece(x) for x in options["DescriptorGroupOptions"]
                           if not fiches.get(x["DescriptorOption"], {}).get("HiddenInCustomiser")
                           or x["DescriptorOption"] == "ARMOUR_NULL"], commun])
        return liste

    ecran = personnage["ecran"]
    races = [[r["DescriptorGroupOption"], [z for g in r["CustomisationGroups"] for z in zones(g)],
              int(any(b.get("ScaleBoneName") == "HEADPOSE" for g in r["CustomisationGroups"] for b in g.get("BoneScales", [])))]
             for r in ecran["Races"]]
    communs = [z for g in ecran["Common"]["CustomisationGroups"] if g["GroupID"] in ZONES for z in zones(g)]

    tenues = {x["Name"]: x["Data"] for x in personnage["tenues"]}

    def rvb(c):
        return [round(c.get(x, 0), 6) for x in "RGB"]

    def tenue(d):
        return {"g": d["DescriptorGroups"],
                "t": {x["TextureOptionGroupName"]: str(x.get("TextureOptionName", 0)) for x in d.get("TextureOptions", [])},
                "c": {x["Palette"]["Palette"] + " " + x["Palette"]["ColourAlt"]: rvb(x["Colour"]) for x in d.get("Colours", [])},
                "o": {x["BoneName"]: x.get("Scale", 0) for x in d.get("BoneScales", [])}, "s": d.get("Scale", 1)}

    looks = {r["DescriptorGroupOption"]: [tenue(tenues[n]) for n in r["Presets"]] for r in ecran["Races"]}
    # Les quatre tenues d'un début de partie ne sont dans la liste d'aucun peuple.
    looks["ASTRONAUT_BASE"] = [tenue(tenues[f"START_0{n}"]) for n in range(1, 5)] + looks["ASTRONAUT_BASE"]
    palette = next(p for p in personnage["palettes"]["Palettes"] if p["ID"] == "PLAYER")["PaletteData"]["Colours"][:20]
    titres = []
    for ident, x in progression["titres"].items():
        titre = x["Title"]
        titres.append([ident, -1 if titre == "%NAME%" else jeu(titre) if fr.titre(titre) else table("#" + ident, lambda t, i=ident: i)])
    return {"stats": stats, "niveaux": niveaux, "rec": recompenses, "races": races, "communs": communs, "tex": motifs,
            "looks": looks, "pal": [rvb(c) for c in palette], "titres": titres}, table


def missions(source, fr):
    """Titre et objectif de chaque étape, et le nombre d'étapes à franchir quand on peut la passer sans danger."""
    table, passables = Table(), lire(Path(__file__).with_name("etapes-passables.json"))

    def objectif(cle):
        texte = fr.cle(cle) if cle else None
        if not texte:
            return -1
        return table(cle, lambda t: lisible(t.cle(cle) or texte).replace("\n", " "))

    resultat = {}
    for ident, m in source.items():
        titre = m["MissionTitles"].get("Format")
        if not titre or not fr.cle(titre):
            continue
        feuilles = {}

        def parcourir(etapes, courant):
            for e in etapes:
                o = objectif(e.get("ObjectiveID", ""))
                o = o if o >= 0 else courant
                versions = e.get("versions")
                if versions:
                    place = versions[max(versions, key=int)]
                    # Un ancien rang ne compte que s'il est encore celui de la dernière version.
                    if int(max(versions, key=int)) >= derniere:
                        feuilles[place] = o
                parcourir(e.get("etapes", []), o)

        derniere = max((int(v) for v in m.get("FinalStageVersions", {})), default=0)
        parcourir(m.get("etapes", []), -1)
        if not feuilles:
            continue
        suite, o, sauts = [], -1, dict(passables.get(ident, []))
        for k in range(max(feuilles) + 1):
            o = feuilles.get(k, o)
            saut = sauts.pop(k, 0)
            if suite and suite[-1][1:] == [o, saut]:
                suite[-1][0] += 1
            else:
                suite.append([1, o, saut])
        if sauts:
            print("  étapes passables hors de la mission", ident, sauts)
        repli = objectif(m.get("MissionObjective", ""))
        if repli < 0:
            repli = objectif(m.get("MissionSubtitles", {}).get("Format", ""))
        resultat[ident] = [table(titre, lambda t, c=titre: lisible(t.cle(c) or fr.cle(c))),
                           # Une étape sans objectif montre celui de la mission, ou à défaut son sous-titre.
                           repli, 0, suite]
    return {"version": 42, "m": resultat}, table


def noms_au_hasard(t):
    def liste(debut):
        return [v.strip() for k, v in t.hasard.items() if re.fullmatch(re.escape(debut) + r"_?\d+", k)]

    vaisseau = {"NOUN": liste("NAMEGEN_SHIP_NOUN"), "ADJECTIVE": liste("NAMEGEN_SHIP_ADJ"),
                "PROPERTY": liste("NAMEGEN_SHIP_PROPERTY"), "VERB": liste("NAMEGEN_SHIP_VERB"),
                "POSSESSION": liste("NAMEGEN_SHIP_POSESSION")}
    return {
        "vaisseau": {"f": liste("NAMEGEN_SHIP_FORMAT"), **vaisseau},
        "vivant": {"f": liste("NAMEGEN_WEIRDSHIP_FORMAT"), "PREFIX": liste("PREFIXGEN_WEIRDSHIP_PREFIX")},
        "sentinelle": {"f": liste("NAMEGEN_ROBOTSHIP_FORMAT"), "NAME": liste("NAMEGEN_ROBOTSHIP_NAME")},
        "outil": {"f": liste("NAMEGEN_WEAP_FORMAT"), "NOUN": liste("NAMEGEN_WEAP_NOUN"),
                  "ADJECTIVE": liste("NAMEGEN_WEAP_ADJ"), "PROPERTY": liste("NAMEGEN_WEAP_PROPERTY"),
                  "WEAP1": liste("NAMEGEN_WEAP_COMP1"), "WEAP2": liste("NAMEGEN_WEAP_COMP2")},
        "baton": {"f": liste("NAMEGEN_STAFF_FORMAT"), "ADJECTIVE": liste("NAMEGEN_STAFF_ADJ")},
        "cargo": {"f": liste("FREIGHTER_NAME")},
        "fregate": {"f": liste("FRIGATE_NAME_FORMAT"), "CODE": liste("NAMEGEN_FRIGATE_CODE"), **vaisseau},
    }


def principal(v2, donnees, langues, sortie):
    sortie.mkdir(parents=True, exist_ok=True)
    d = {n: lire(v2 / f"{n}.json") for n in ("objets", "recettes", "inventaires", "modeles", "fregates", "colonies",
                                             "corvettes", "personnage", "progression", "missions", "galaxies")}
    textes = {code: Textes(code, v2, donnees, langues) for code in LANGUES}
    fr, objets, brut = textes["fr"], d["objets"], lire(donnees / "objets.json")
    for t in textes.values():
        t.repete = paragraphe_repete(objets, t)

    for ident, jumeau in MEME_IMAGE.items():
        objets[ident]["Icon"] = objets[jumeau]["Icon"]
    numeros = planches(v2, {o["Icon"] for o in objets.values()}, sortie)
    cat, pieces = catalogue(objets, d["recettes"], d["modeles"], fr, numeros)
    hors = ecartes(objets, pieces, textes["en-GB"])
    ecrire(sortie / "catalogue.json", cat)
    ecrire(sortie / "objets.json", list(range(len(cat))))
    ecrire(sortie / "tri.json", {"valeurs": [o.get("BaseValue", 0) for o in objets.values()],
                                 "couleurs": [o["Colour"].lstrip("#") for o in objets.values()]})

    # DROPS_WINGCDD est écartée, comme dans la V1.
    listes = {k: [[p["objet"] for p in g["pieces"] if p["objet"] != "DROPS_WINGCDD"]
                  for g in d["modeles"][k] if not g["id"].endswith("CORE")]
              for k in ("Fighter", "Dropship", "Scientific", "Sail")}
    premiers, places = descriptions_corvette(objets, d["corvettes"], fr)
    corvette = {titre: [i for i in objets if categorie_corvette(i, objets) in cats]
                for titre, cats in GROUPES_CORVETTE}
    liaison = couleurs_de_liaison(objets, brut)
    pages_familles = familles(objets, cat, liaison)
    ecrire(sortie / "donnees.json", {
        "familles": pages_familles,
        # Une famille hors groupe garde sa couleur, sauf les traînées de vaisseau et le dispositif de sondage.
        "couleurs": {o["famille"]: liaison[o["famille"]] for i, o in objets.items()
                     if o.get("famille") in liaison and cat[i][7] == o["famille"]
                     and o["famille"] not in ("Ship_Scan", "Weapon_Scan_Surveying")},
        "limites": limites(d["inventaires"]),
        "piles": d["inventaires"]["piles"],
        "pieces": listes,
        "fregates": fregates(d["fregates"], fr),
        "perks": atouts(d["colonies"], fr),
        "climats": climats(fr),
        "galaxies": [g["nom"] for g in d["galaxies"]["galaxies"]],
        "hors": hors,
        "corvette": corvette,
        "descC": [fr.description_atelier(i) for i in premiers],
        "descDe": places,
        "teintes": [x["couleurs"] for x in d["corvettes"]["teintes"]],
        "teintesJeu": TEINTES_V1,
    })

    ecrire(sortie / "corvette.json", atelier(objets, d["corvettes"], fr))

    mots = {"groupes": {}, "index": Table()}
    for m in lire(donnees / "complements" / "mots-extraterrestres.json")["Table"]:
        mots["groupes"].setdefault(m["Group"], []).append(m)
    sav = savoirs(objets, brut, d["recettes"], set(hors), mots)
    ecrire(sortie / "savoirs.json", sav)
    par, table_parcours = parcours(d["progression"], d["personnage"], objets, fr, {*sav["f"], *sav["c"]})
    ecrire(sortie / "parcours.json", par)
    mis, table_missions = missions(d["missions"], fr)
    ecrire(sortie / "missions.json", mis)

    traits = {i: x["DisplayName"] for i, x in d["fregates"]["traits"].items()}
    for code, t in textes.items():
        l = sortie / "langues"
        ecrire(l / f"objets-{code}.json", [t.description(i) for i in cat])
        ecrire(l / f"mots-{code}.json", mots["index"].dans(t))
        ecrire(l / f"parcours-{code}.json", table_parcours.dans(t))
        ecrire(l / f"missions-{code}.json", table_missions.dans(t))
        ecrire(l / f"tirage-{code}.json", noms_au_hasard(t))
        if code != "fr":
            ecrire(l / f"{code}.json", {
                "ui": t.page, "noms": [t.nom(i) for i in cat],
                "traits": {i: t.cle(n) or i for i, n in traits.items()},
                "perks": {i: x[:2] for i, x in atouts(d["colonies"], t).items()}, "climats": climats(t),
                "descC": [t.description_atelier(i) for i in premiers]})
        vides = [n for n, table in (("mots", mots["index"]), ("parcours", table_parcours), ("missions", table_missions))
                 for x in table.dans(t) if not x]
        if vides:
            print(f"  {code} : {len(vides)} textes vides, {sorted(set(vides))}")
    print(f"{len(cat)} objets, dont {len(hors)} écartés de la recherche ; {len(par['stats'])} compteurs ; "
          f"{len(mis['m'])} missions ; {len(mots['groupes'])} groupes de mots")


if __name__ == "__main__":
    if len(sys.argv) != 5:
        sys.exit(__doc__)
    principal(*map(Path, sys.argv[1:]))

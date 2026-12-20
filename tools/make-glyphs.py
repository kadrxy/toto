"""Builds the modifier symbol data for TOTO's island from lucide-static (ISC): the id -> glyph/tint/level table and each
glyph's WPF path data (24 x 24 grid, stroke 2, round caps and joins, no fill). Writes JSON and a Markdown table to the
output folder. Usage: python -I make-glyphs.py <lucide-static dir> <out dir>

Rerun against lucide-static 1.85.0: `npm pack lucide-static@1.85.0` in an empty folder, unpack the tarball, pass the unpacked `package` folder (it holds `icons`)
as <lucide-static dir>, then copy the written modifier-glyphs.json over tools/modifier-glyphs.json and regenerate
src/TrialsOverlay.Core/ModifierIcons.cs and ModifierGlyphs.cs from it (the tests pin both files to the JSON). The JSON is the
source of truth for the data; this script is how it was made."""
import json
import os
import re
import sys
import xml.etree.ElementTree as ET

# id -> (glyph, tint). Tints: none fire cold psy toxic deadly prime off. Level comes from LEVELS.
MAP = {
    "EasyMode": ("armchair", "none"),
    "Ultimate": ("star", "prime"), "Ultimate2": ("star", "prime"), "Ultimate3": ("star", "prime"),
    "Insane1": ("brain", "deadly"), "Insane_TrialMaker": ("brain", "deadly"),
    "MirrorWorld": ("flip-horizontal-2", "none"),
    "LargeGiftsSecondaryObj": ("gift", "none"), "CollectGifts": ("gift", "none"),
    "CollectPosters": ("image", "none"), "CollectPendants": ("gem", "none"),
    "CollectGenericSchematics": ("scroll-text", "none"), "CollectRats": ("rat", "none"),
    "CollectFromCorpses": ("heart", "deadly"), "CollectFromCorpsesHUNT": ("heart", "deadly"),
    "BloodDonations": ("droplets", "deadly"),
    "GenericCollectBoxesSecondaryObjective": ("package", "none"),
    "GenericFrequencyMatchSecondaryObjective": ("audio-waveform", "none"),
    "FindTheRadio": ("radio", "none"), "FindTheTelevision": ("tv", "none"), "BreakTVs": ("monitor-x", "none"),
    "BurningBarrelSecondaryObjective": ("flame-kindling", "fire"), "ShutTheValves": ("circle-gauge", "none"),
    "DualRandomSecondaryObjective": ("list-todo", "none"), "MandatorySecondaryObjective": ("list-checks", "none"),
    "HighDoorVariators": ("door-open", "none"), "BlockedDoors": ("door-closed", "none"),
    "TrappedDoors": ("door-closed-locked", "deadly"), "PadlockedDoors": ("lock-keyhole", "none"),
    "PadLockedDoors": ("lock-keyhole", "none"), "BarricadedDoors": ("fence", "none"), "BlockedPaths": ("construction", "none"),
    "RollingGates_CloseAfterPassage": ("arrow-down-to-line", "none"), "RollingGates_Unlockable": ("radio-receiver", "none"),
    "BlockedRollingGates": ("square-x", "none"), "RollingGates_Toaster": ("zap", "fire"),
    "RollingGates_Sound": ("volume-2", "none"), "RollingGates_Timed": ("timer", "none"),
    "ExplosiveMines": ("bomb", "none"), "FireMines": ("bomb", "fire"), "ColdMines": ("bomb", "cold"),
    "PsychosisMines": ("bomb", "psy"), "PermanentMines": ("bomb", "deadly"),
    "FireTraps": ("triangle-alert", "fire"), "ColdTraps": ("triangle-alert", "cold"), "NauseaTraps": ("triangle-alert", "toxic"),
    "SoundTraps": ("volume-2", "deadly"), "DeadlyTraps": ("skull", "deadly"), "MoreTraps": ("triangle-alert", "none"),
    "MoreTraps2": ("triangle-alert", "none"), "PrimeAssetTraps": ("triangle-alert", "prime"), "NPCTraps": ("triangle-alert", "prime"),
    "FlameThrowerTraps": ("flame", "fire"), "DeepBurn": ("flame", "fire"),
    "ColdTrial": ("thermometer-snowflake", "cold"), "ColdSnap": ("cloud-snow", "cold"),
    "PsychosisDamage": ("brain", "psy"), "Psychosis_Hard": ("brain", "psy"), "PermanentHallucinations": ("ghost", "psy"),
    "BadTrip1": ("pill", "psy"), "BadTrip2": ("pill", "psy"),
    "StrongerEnemies1": ("biceps-flexed", "none"), "StrongerEnemies2": ("biceps-flexed", "none"),
    "EnragedEnemies": ("angry", "deadly"), "DeadlyPrimeAsset": ("crown", "deadly"),
    "HighEnemyDensity": ("users-round", "none"), "LowEnemyDensity": ("user-round", "none"),
    "MorePushers": ("hand", "none"), "MorePitchers": ("target", "none"), "MoreImposters": ("drama", "none"),
    "Jaeger": ("crosshair", "deadly"), "NoJaeger": ("crosshair", "off"), "NOJaeger": ("crosshair", "off"),
    "PrimeTime": ("crown", "prime"), "PrimeRoulette": ("dices", "prime"),
    "KressTime": ("crown", "prime"), "FrancoTime": ("crown", "prime"), "LiliyaTime": ("crown", "prime"),
    "HealthSickness": ("heart-crack", "deadly"), "PermanentDamage": ("heart-off", "deadly"),
    "Bleeding": ("droplet", "deadly"), "GlassDamage": ("slice", "deadly"),
    "SanitizationProcess": ("biohazard", "toxic"), "ChemicalShock": ("biohazard", "toxic"),
    "LimitedItems": ("package-minus", "none"), "LimitedItems2": ("package-minus", "none"),
    "LockedItems": ("lock", "none"), "NoItems": ("package-x", "none"), "NoTechItems": ("cpu", "off"),
    "Inventory_Minus1": ("backpack", "none"), "Inventory_Minus2": ("backpack", "none"),
    "Rigs_ExtendedCooldown": ("timer", "none"), "Rigs_InfiniteCooldown": ("timer-off", "none"),
    "NoRigs": ("wrench", "off"), "NoRigUpgrades": ("wrench", "none"), "DamageDisableRigs": ("zap-off", "none"),
    "DamageRestartRigs": ("rotate-ccw", "none"), "RigsOnCorpses": ("bone", "none"),
    "NoPlayerUpgrades": ("scroll", "off"), "NoPerks": ("circle-slash", "off"),
    "NoPlaceToHide": ("eye", "none"), "NoPlaceToHide2": ("eye", "none"), "NoRunning": ("footprints", "off"),
    "NoRadio": ("mic-off", "none"), "NoRadio_Escalation": ("mic-off", "none"),
    "NoIntel": ("eye-off", "none"), "LimitedIntel": ("eye-off", "none"), "DontMakeNoise": ("volume-x", "none"),
    "VoiceDisturbance": ("ear-off", "psy"), "VoiceDisturbance_Escalation": ("ear-off", "psy"),
    "HudImmersion": ("user-x", "none"), "SecurityCameras": ("cctv", "none"),
    "ExitRush": ("siren", "deadly"), "BombStrapped": ("alarm-clock", "deadly"),
    "TogetherWeAreStronger": ("handshake", "none"), "LevelOne": ("gauge", "none"), "Hunt": ("swords", "deadly"),
}
LEVELS = {"Ultimate2": 2, "Ultimate3": 3, "MoreTraps2": 2, "BadTrip2": 2, "StrongerEnemies2": 2, "LimitedItems2": 2,
          "Inventory_Minus2": 2, "NoPlaceToHide2": 2}
FALLBACK = "circle-help"
TINTS = {  # name: (on the dark pill, on paper)
    "none": ("#E8E8E8", "#232220"), "fire": ("#FB923C", "#B45309"), "cold": ("#67E8F9", "#0E7490"),
    "psy": ("#C4B5FD", "#6D28D9"), "toxic": ("#86EFAC", "#15803D"), "deadly": ("#F87171", "#B91C1C"),
    "prime": ("#F5A524", "#92400E"), "off": ("#9CA3AF", "#6B7280"),
}

NUM = re.compile(r"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?")
ARGS = {"M": 2, "L": 2, "H": 1, "V": 1, "C": 6, "S": 4, "Q": 4, "T": 2, "A": 7, "Z": 0}


def fmt(v):
    s = f"{v:.3f}".rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def tokens(d):
    i, out = 0, []
    while i < len(d):
        c = d[i]
        if c.isalpha():
            out.append(c)
            i += 1
        elif c in " ,\t\n\r":
            i += 1
        else:
            m = NUM.match(d, i)
            if not m:
                raise ValueError(f"bad path at {i}: {d}")
            out.append(m.group(0))
            i = m.end()
    return out


def norm_path(d):
    """Re-emits an SVG path with every number written out and every command explicit (WPF's parser takes this form)."""
    toks, out, i, cmd = tokens(d), [], 0, None
    while i < len(toks):
        if toks[i].isalpha():
            cmd = toks[i]
            i += 1
            if cmd.upper() == "Z":
                out.append(cmd)
                continue
        n = ARGS[cmd.upper()]
        if cmd.upper() == "A":
            # Arc flags may be written together with what follows ("01", "1.5"): split each flag off as one digit.
            vals = []
            while len(vals) < 7:
                t = toks[i]
                if len(vals) in (3, 4) and len(t) > 1 and t[0] in "01":
                    vals.append(t[0])
                    toks[i] = t[1:]
                    continue
                vals.append(t)
                i += 1
            v = [float(x) for x in vals]
            out.append(f"{cmd} {fmt(v[0])},{fmt(v[1])} {fmt(v[2])} {int(v[3])} {int(v[4])} {fmt(v[5])},{fmt(v[6])}")
        else:
            v = [float(toks[i + k]) for k in range(n)]
            i += n
            body = " ".join(f"{fmt(v[k])},{fmt(v[k + 1])}" for k in range(0, n - 1, 2)) if n > 1 else fmt(v[0])
            out.append(f"{cmd} {body}")
        if cmd == "M":
            cmd = "L"
        elif cmd == "m":
            cmd = "l"
    return " ".join(out)


def ellipse(cx, cy, rx, ry):
    return (f"M {fmt(cx - rx)},{fmt(cy)} A {fmt(rx)},{fmt(ry)} 0 1 0 {fmt(cx + rx)},{fmt(cy)} "
            f"A {fmt(rx)},{fmt(ry)} 0 1 0 {fmt(cx - rx)},{fmt(cy)} Z")


def rect(x, y, w, h, rx, ry):
    if rx == 0 and ry == 0:
        return f"M {fmt(x)},{fmt(y)} H {fmt(x + w)} V {fmt(y + h)} H {fmt(x)} Z"
    rx = min(rx or ry, w / 2)
    ry = min(ry or rx, h / 2)
    return (f"M {fmt(x + rx)},{fmt(y)} H {fmt(x + w - rx)} A {fmt(rx)},{fmt(ry)} 0 0 1 {fmt(x + w)},{fmt(y + ry)} "
            f"V {fmt(y + h - ry)} A {fmt(rx)},{fmt(ry)} 0 0 1 {fmt(x + w - rx)},{fmt(y + h)} H {fmt(x + rx)} "
            f"A {fmt(rx)},{fmt(ry)} 0 0 1 {fmt(x)},{fmt(y + h - ry)} V {fmt(y + ry)} A {fmt(rx)},{fmt(ry)} 0 0 1 {fmt(x + rx)},{fmt(y)} Z")


def figures(svg_path):
    root = ET.parse(svg_path).getroot()
    out = []
    for el in root.iter():
        tag = el.tag.split("}")[-1]
        a = dict(el.attrib)
        f = lambda k: float(a.get(k, 0))
        if tag == "path":
            out.append(norm_path(a["d"]))
        elif tag == "circle":
            out.append(ellipse(f("cx"), f("cy"), f("r"), f("r")))
        elif tag == "ellipse":
            out.append(ellipse(f("cx"), f("cy"), f("rx"), f("ry")))
        elif tag == "rect":
            out.append(rect(f("x"), f("y"), f("width"), f("height"), f("rx"), f("ry")))
        elif tag == "line":
            out.append(f"M {fmt(f('x1'))},{fmt(f('y1'))} L {fmt(f('x2'))},{fmt(f('y2'))}")
        elif tag in ("polyline", "polygon"):
            p = [float(v) for v in NUM.findall(a["points"])]
            s = "M " + " L ".join(f"{fmt(p[k])},{fmt(p[k + 1])}" for k in range(0, len(p), 2))
            out.append(s + (" Z" if tag == "polygon" else ""))
        elif tag != "svg":
            raise ValueError(f"{svg_path}: unhandled <{tag}>")
    return out


def main(src, dst):
    icons = os.path.join(src, "icons")
    names = sorted({g for g, _ in MAP.values()} | {FALLBACK})
    missing = [n for n in names if not os.path.isfile(os.path.join(icons, n + ".svg"))]
    if missing:
        sys.exit(f"missing glyphs: {missing}")
    glyphs = {n: figures(os.path.join(icons, n + ".svg")) for n in names}
    os.makedirs(dst, exist_ok=True)
    data = {
        "source": "lucide-static 1.85.0 (ISC)",
        "grid": 24, "strokeWidth": 2, "lineCap": "round", "lineJoin": "round", "fill": "none",
        "fallback": FALLBACK,
        "tints": {k: {"dark": v[0], "paper": v[1]} for k, v in TINTS.items()},
        "modifiers": {k: {"glyph": g, "tint": t, **({"level": LEVELS[k]} if k in LEVELS else {})} for k, (g, t) in sorted(MAP.items())},
        "glyphs": glyphs,
    }
    with open(os.path.join(dst, "modifier-glyphs.json"), "w", encoding="utf-8", newline="\n") as fh:
        json.dump(data, fh, indent=1, ensure_ascii=True)
    with open(os.path.join(dst, "modifier-glyphs.md"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write("| Modifier id | Glyph | Tint | Level |\n|---|---|---|---|\n")
        for k, (g, t) in sorted(MAP.items()):
            fh.write(f"| {k} | {g} | {t} | {LEVELS.get(k, '')} |\n")
    with open(os.path.join(src, "LICENSE"), encoding="utf-8") as fh:
        lic = fh.read()
    with open(os.path.join(dst, "lucide-LICENSE.txt"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write(lic)
    print(f"{len(MAP)} modifiers, {len(glyphs)} glyphs, {sum(len(v) for v in glyphs.values())} figures")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])

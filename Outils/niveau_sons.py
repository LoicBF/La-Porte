#!/usr/bin/env python3
"""
niveau_sons.py — monte (ou baisse) le volume de sons déjà passés dans ps1_crush.py,
pour qu'on les entende par-dessus l'ambiance.

  1. Mesure la sonie du son : le RMS des 50 ms les plus fortes (ce que l'oreille retient d'un bruit court).
  2. Applique le gain qui l'amène à la cible (--cible, en dBFS).
  3. Si des crêtes dépassent le plafond (--plafond, -1 dBFS par défaut), un limiteur les rabaisse
     (anticipation 1,5 ms, relâchement 60 ms) : pas de saturation, le grain PS1 reste le même.

À faire APRÈS ps1_crush.py (qui coupe net tout ce qui dépasse) : le style PS1 ne change pas, seulement le volume.
Les fichiers sont modifiés sur place (WAV 16 bits mono ou stéréo).

Utilisation :
    python niveau_sons.py --cible -15 "pas-1.wav" "pas-2.wav"
    python niveau_sons.py --mesurer "dossier"          (affiche seulement les niveaux)

Repères pour La Porte (RMS 50 ms) : ambiance corridor environ -13,5, ambiance chambre environ -17,5.
  Feedbacks (FB) -12, sons d'objets et pas -14 à -15, boucles discrètes (respiration, vêtements) -18 à -19.

Python standard seulement.
"""

import argparse
import math
import os
import struct
from collections import deque


def lire(chemin):
    with open(chemin, "rb") as f:
        d = f.read()
    if d[:4] != b"RIFF" or d[8:12] != b"WAVE":
        raise ValueError("pas un WAV")
    i, canaux, bits, taux, donnees = 12, None, None, None, None
    while i + 8 <= len(d):
        cid = d[i:i + 4]
        taille = struct.unpack("<I", d[i + 4:i + 8])[0]
        if cid == b"fmt ":
            fmt, canaux, taux = struct.unpack("<HHI", d[i + 8:i + 16])
            bits = struct.unpack("<H", d[i + 22:i + 24])[0]
            if fmt != 1 or bits != 16:
                raise ValueError("seulement les WAV 16 bits (la sortie de ps1_crush.py)")
        elif cid == b"data":
            donnees = d[i + 8:i + 8 + taille]
        i += 8 + taille + (taille & 1)
    ech = struct.unpack("<%dh" % (len(donnees) // 2), donnees)
    return [list(ech[c::canaux]) for c in range(canaux)], taux


def ecrire(chemin, voies, taux):
    n, ch = len(voies[0]), len(voies)
    inter = [0] * (n * ch)
    for c, v in enumerate(voies):
        for k in range(n):
            inter[k * ch + c] = max(-32768, min(32767, int(round(v[k]))))
    donnees = struct.pack("<%dh" % len(inter), *inter)
    with open(chemin, "wb") as f:
        f.write(b"RIFF" + struct.pack("<I", 36 + len(donnees)) + b"WAVE")
        f.write(b"fmt " + struct.pack("<IHHIIHH", 16, 1, ch, taux, taux * ch * 2, ch * 2, 16))
        f.write(b"data" + struct.pack("<I", len(donnees)) + donnees)


def db(x):
    return 20 * math.log10(max(x, 1e-9))


def mesurer(voies, taux):
    """(crête, RMS des 50 ms les plus fortes), en dBFS."""
    mono = [sum(c[k] for c in voies) / len(voies) for k in range(len(voies[0]))]
    crete = max(abs(s) for v in voies for s in v) / 32768
    fen = max(1, int(taux * 0.05))
    meilleur = 0.0
    for k in range(0, max(1, len(mono) - fen + 1), fen // 2 or 1):
        bloc = mono[k:k + fen]
        meilleur = max(meilleur, sum(s * s for s in bloc) / len(bloc))
    return db(crete), db(math.sqrt(meilleur) / 32768)


def limiter(voies, taux, plafond):
    """Limiteur à anticipation (gain commun à toutes les voies)."""
    lim = 32767 * 10 ** (plafond / 20)
    n = len(voies[0])
    besoin = [1.0] * n
    for k in range(n):
        pic = max(abs(c[k]) for c in voies)
        if pic > lim:
            besoin[k] = lim / pic
    avance = max(1, int(taux * 0.0015))
    rel = math.exp(-1.0 / (taux * 0.06))
    # minimum glissant sur [k, k + avance] (file monotone)
    mins, file = [1.0] * n, deque()
    for k in range(n + avance - 1, -1, -1):
        if k < n:
            while file and besoin[file[-1]] >= besoin[k]:
                file.pop()
            file.append(k)
        while file and file[0] > k + avance:
            file.popleft()
        if k < n:
            mins[k] = besoin[file[0]]
    g = 1.0
    for k in range(n):
        g = mins[k] if mins[k] < g else 1.0 - (1.0 - g) * rel
        if g > mins[k]:
            g = mins[k]
        for c in voies:
            c[k] *= g
    return voies


def main():
    ap = argparse.ArgumentParser(description="Monte le volume de sons PS1 jusqu'à une sonie cible, sans saturer.")
    ap.add_argument("fichiers", nargs="+", help="fichiers .wav ou dossiers")
    ap.add_argument("--cible", type=float, help="sonie voulue (RMS 50 ms, en dBFS), ex. -15")
    ap.add_argument("--plafond", type=float, default=-1.0, help="crête maximum en dBFS (défaut -1)")
    ap.add_argument("--gain-max", type=float, default=24.0, help="jamais plus que ce gain (dB)")
    ap.add_argument("--mesurer", action="store_true", help="afficher les niveaux sans rien modifier")
    o = ap.parse_args()
    if not o.mesurer and o.cible is None:
        ap.error("--cible ou --mesurer")

    chemins = []
    for p in o.fichiers:
        if os.path.isdir(p):
            for racine, _, noms in os.walk(p):
                chemins += [os.path.join(racine, x) for x in sorted(noms) if x.lower().endswith(".wav")]
        else:
            chemins.append(p)

    for p in chemins:
        voies, taux = lire(p)
        crete, sonie = mesurer(voies, taux)
        if o.mesurer:
            print(f"crête {crete:6.1f}  sonie {sonie:6.1f}  {p}")
            continue
        gain = min(o.cible - sonie, o.gain_max)
        f = 10 ** (gain / 20)
        voies = [[s * f for s in v] for v in voies]
        voies = limiter(voies, taux, o.plafond)
        ecrire(p, voies, taux)
        c2, s2 = mesurer(voies, taux)
        print(f"{gain:+5.1f} dB  sonie {sonie:6.1f} -> {s2:6.1f}  crête {crete:6.1f} -> {c2:6.1f}  {os.path.basename(p)}")


if __name__ == "__main__":
    main()

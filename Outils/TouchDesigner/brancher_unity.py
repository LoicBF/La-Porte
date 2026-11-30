# =====================================================================================
# La Porte — brancher TouchDesigner à Unity (les deux sur le MÊME Mac)
#
# Dans TouchDesigner : menu Dialogs → Textport and DATs (ou Alt+T), coller CETTE ligne, puis Entrée :
#
#   exec(open('/Users/fanto/Documents/La-Porte/Outils/TouchDesigner/brancher_unity.py', encoding='utf-8').read())
#
# Ce que le script fait (et écrit dans le Textport) :
#   1. trouve tous les OSC Out / OSC In du projet et affiche leurs réglages AVANT (pour pouvoir revenir en arrière);
#   2. envoie vers Unity : l'OSC Out qui va au port 7000 (ou le seul OSC Out) → 127.0.0.1, port 7000, actif;
#   3. reçoit de Unity : crée un OSC In DAT sur le port 7001 (le code de la partie, /code_attendu), s'il n'y en a pas;
#   4. vérifie les noms des canaux (/rotation, /sonette, /vibration, /switch, /code) et le port 7000
#      (aucun OSC In de TouchDesigner ne doit écouter le 7000 : c'est celui de Unity).
# On peut le relancer sans danger : il ne crée rien en double.
# =====================================================================================

IP_UNITY = '127.0.0.1'      # Unity est sur le même Mac
PORT_VERS_UNITY = 7000      # Unity écoute ici (Jeu → OSCReceiver)
PORT_DEPUIS_UNITY = 7001    # Unity envoie /code_attendu ici (Jeu → Capteurs → Port Touch Designer)
NOM_OSC_IN = 'osc_depuis_unity'
ADRESSES = ['rotation', 'sonette', 'vibration', 'switch', 'code']


def _par(o, nom):
    """La valeur d'un paramètre, ou '?' s'il n'existe pas sur cet opérateur."""
    p = getattr(o.par, nom, None)
    return p.eval() if p is not None else '?'


def _regler(o, nom, valeur):
    p = getattr(o.par, nom, None)
    if p is None:
        print('   ! paramètre « %s » introuvable sur %s : le régler à la main' % (nom, o.path))
        return
    p.val = valeur


def _canaux(o):
    """Les noms des canaux qui entrent dans un OSC Out CHOP."""
    try:
        if o.inputs:
            return [c.name for c in o.inputs[0].chans()]
    except Exception:
        pass
    return []


print('')
print('================ La Porte : TouchDesigner <-> Unity ================')

outs_chop = root.findChildren(type=oscoutCHOP)
outs_dat = root.findChildren(type=oscoutDAT)
ins_chop = root.findChildren(type=oscinCHOP)
ins_dat = root.findChildren(type=oscinDAT)
outs = list(outs_chop) + list(outs_dat)

print('')
print('--- AVANT (pour revenir en arrière au besoin) ---')
for o in outs:
    print('OSC Out  %-45s adresse %-15s port %-6s actif %s' % (o.path, _par(o, 'netaddress'), _par(o, 'port'), _par(o, 'active')))
for o in list(ins_chop) + list(ins_dat):
    print('OSC In   %-45s port %-6s actif %s' % (o.path, _par(o, 'port'), _par(o, 'active')))
if not outs and not ins_chop and not ins_dat:
    print('(aucun OSC In ni OSC Out dans le projet)')

# ---------- 1. TouchDesigner → Unity ----------
print('')
print('--- 1. Envoi vers Unity (%s, port %d) ---' % (IP_UNITY, PORT_VERS_UNITY))
vers_unity = [o for o in outs if str(_par(o, 'port')) == str(PORT_VERS_UNITY)]
if not vers_unity and len(outs) == 1:
    vers_unity = outs   # un seul OSC Out : c'est forcément celui-là

if not vers_unity:
    if not outs:
        print('!! Aucun OSC Out : en ajouter un (OSC Out CHOP) branché sur les valeurs des capteurs, puis relancer ce script.')
    else:
        print('!! Plusieurs OSC Out et aucun sur le port %d : je ne devine pas lequel va à Unity.' % PORT_VERS_UNITY)
        print('   Mettre son « Network Port » à %d (une seule fois, à la main), puis relancer ce script.' % PORT_VERS_UNITY)
for o in vers_unity:
    _regler(o, 'netaddress', IP_UNITY)
    _regler(o, 'port', PORT_VERS_UNITY)
    _regler(o, 'active', True)
    print('OK  %s → %s : %s' % (o.path, _par(o, 'netaddress'), _par(o, 'port')))

    if o.isCHOP:
        noms = [n.lstrip('/') for n in _canaux(o)]
        print('    canaux envoyés : %s' % (', '.join(_canaux(o)) or '(aucun : rien n\'est branché à son entrée)'))
        manquants = [a for a in ADRESSES if a not in noms]
        inconnus = [n for n in noms if n not in ADRESSES]
        if manquants:
            print('    ! Unity attend aussi : %s' % ', '.join('/' + a for a in manquants))
        if inconnus:
            print('    ! Unity ne connaît pas : %s (renommer le canal, ou changer l\'adresse sur Jeu → Capteurs)' % ', '.join(inconnus))
    else:
        print('    (OSC Out DAT : les adresses sont celles écrites dans les scripts qui appellent sendOSC)')

# ---------- 2. Unity → TouchDesigner ----------
print('')
print('--- 2. Réception depuis Unity (port %d : /code_attendu) ---' % PORT_DEPUIS_UNITY)
depuis_unity = [o for o in list(ins_chop) + list(ins_dat) if str(_par(o, 'port')) == str(PORT_DEPUIS_UNITY)]
if depuis_unity:
    for o in depuis_unity:
        _regler(o, 'active', True)
        print('OK  déjà là : %s (port %s)' % (o.path, _par(o, 'port')))
else:
    parent_op = vers_unity[0].parent() if vers_unity else (op('/project1') or root)
    nouveau = parent_op.create(oscinDAT, NOM_OSC_IN)
    _regler(nouveau, 'port', PORT_DEPUIS_UNITY)
    _regler(nouveau, 'active', True)
    if vers_unity:
        nouveau.nodeX = vers_unity[0].nodeX
        nouveau.nodeY = vers_unity[0].nodeY - 150
    print('OK  créé : %s (port %s). Il recevra /code_attendu à l\'étape 3 du jeu.' % (nouveau.path, _par(nouveau, 'port')))

# ---------- 3. Le port de Unity doit rester libre ----------
print('')
print('--- 3. Vérifications ---')
conflits = [o for o in list(ins_chop) + list(ins_dat) if str(_par(o, 'port')) == str(PORT_VERS_UNITY)]
for o in conflits:
    print('!! %s écoute le port %d : c\'est celui de Unity (sur le même Mac, un seul programme peut l\'écouter).' % (o.path, PORT_VERS_UNITY))
    print('   Changer son port (ex. 7002) ou le désactiver.')
if not conflits:
    print('OK  aucun OSC In de TouchDesigner sur le port %d.' % PORT_VERS_UNITY)

print('')
print('Fini. Dans Unity (Play), le moniteur OSC du panneau doit afficher les adresses en VERT, « de 127.0.0.1 ».')
print('Puis, à l\'étape 3, %s doit recevoir /code_attendu.' % (NOM_OSC_IN if not depuis_unity else depuis_unity[0].path))
print('Sauvegarder le projet TouchDesigner (Ctrl+S) pour garder ces réglages.')
print('=====================================================================')

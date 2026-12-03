#!/bin/bash
# =====================================================================
#  LA PORTE — tout lancer en un double-clic
#    1. ferme l'Arduino IDE s'il est ouvert (il bloque le port de l'Arduino)
#    2. ouvre TouchDesigner avec le DERNIER arduino_touch_final*.toe de Téléchargements
#    3. attend que TouchDesigner soit prêt, puis lance le jeu (La Porte.app)
#  Le mettre sur le Bureau ou dans le Dock : glisser ce fichier (ou un alias) où on veut.
# =====================================================================

TELECHARGEMENTS="$HOME/Downloads"
JEU="$TELECHARGEMENTS/La-Porte-Build/La Porte.app"
ATTENTE_TOUCHDESIGNER=15   # secondes avant de lancer le jeu

echo ""
echo "================  LA PORTE  ================"

# 1. L'Arduino IDE (son Moniteur série) empêche TouchDesigner de lire l'Arduino.
if [ "$(osascript -e 'application "Arduino IDE" is running' 2>/dev/null)" = "true" ]; then
    echo "• Fermeture de l'Arduino IDE (il bloque le port de l'Arduino)…"
    osascript -e 'quit app "Arduino IDE"' 2>/dev/null
    sleep 3
fi

# 2. TouchDesigner : le .toe le plus récent.
TOE=$(ls -t "$TELECHARGEMENTS"/arduino_touch_final*.toe 2>/dev/null | head -1)
if [ "$(osascript -e 'application id "ca.derivative.TouchDesigner" is running' 2>/dev/null)" = "true" ]; then
    echo "• TouchDesigner est déjà ouvert : on le garde tel quel."
    ATTENTE_TOUCHDESIGNER=3
elif [ -z "$TOE" ]; then
    echo "!! Aucun fichier arduino_touch_final*.toe dans Téléchargements : ouvre TouchDesigner à la main."
else
    echo "• TouchDesigner : $(basename "$TOE")"
    open -b ca.derivative.TouchDesigner "$TOE"
fi

# 3. Le jeu.
if [ ! -d "$JEU" ]; then
    echo "!! Le jeu est introuvable : $JEU"
    echo "   Dans Unity : menu La Porte → Build Mac (Téléchargements)."
    read -n 1 -s -r -p "Appuie sur une touche pour fermer…"
    exit 1
fi
echo "• Lancement du jeu dans $ATTENTE_TOUCHDESIGNER s (le temps que TouchDesigner se connecte à l'Arduino)…"
sleep "$ATTENTE_TOUCHDESIGNER"
open "$JEU"

echo ""
echo "C'est parti! Dans le jeu : Ctrl+I identifie les écrans, Ctrl+Q deux fois pour quitter."
echo "(Tu peux fermer cette fenêtre du Terminal.)"
exit 0

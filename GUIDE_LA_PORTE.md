# La Porte — guide du projet Unity

> Ce guide décrit **ce que fait le projet en ce moment** (scène `Assets/Scenes/Couloir.unity`).
> Si le jeu et ce guide ne disent pas la même chose, c'est le jeu qui a raison : corrigez le guide.

---

## 1. Démarrer

La scène `Couloir` est **déjà installée** (objet `Jeu` + placeholders de test).

1. Ouvrir `Assets/Scenes/Couloir.unity`.
2. Play.
3. Le panneau opérateur est **toujours affiché sur l'écran debug** (*Display 3* de la fenêtre Game). **Ctrl + O** (ou F1) l'affiche aussi sur l'écran de la chambre (*Display 1*).

Dans l'éditeur, choisir *Display 1* (la pièce), *Display 2* (le corridor) ou *Display 3* (le debug) en haut de la fenêtre Game. Pour tout voir en même temps : clic droit sur l'onglet Game → *Add Tab → Game*, une fenêtre Game par écran. Pour l'exposition (3 vrais écrans), voir la section 7.

### Installer dans une autre scène (seulement si on repart de zéro)

1. Faire un commit git avant.
2. Menu **La Porte → Installer dans la scène ouverte** : crée l'objet `Jeu` avec ses 5 étapes et branche le récepteur OSC. Les lumières `Lights`, la lampe sur pied et les couleurs sont branchées seulement si l'ancien script `OSCObjectController` est dans la scène (il a été retiré de `Couloir`) : sinon, le rapport dit quoi brancher à la main. Annulable avec Ctrl+Z.
3. Menu **La Porte → Ajouter les placeholders de test** (voir section 8).
4. Menu **La Porte → Brancher les têtes (Head_01 à Head_05)** (voir section 8).
5. Menu **La Porte → Brancher les journaux** (voir section 8, « Les journaux »).
6. Menu **La Porte → Ajouter les étincelles à la prise** (voir section 3). Ensuite, menu **La Porte → Rendre les étincelles plus visibles**.
7. Menu **La Porte → Brancher les sons** (voir section 7, « Le son »).
8. Menu **La Porte → Ajouter le reflet sur la clé** (voir section 3, « Le reflet de la clé »).
8. Menu **La Porte → Ajouter le reflet sur la clé de la chambre** (voir section 3, « Le reflet de la clé de la chambre »).
9. Menu **La Porte → Tableau phosphorescent** (voir section 3, « Le tableau phosphorescent »).
9. Menu **La Porte → Faire la guirlande**, le fil sélectionné (voir section 3, « La guirlande »).
10. Ctrl+S.

Ces menus ne font rien si la scène contient déjà ce qu'ils ajoutent (`Jeu`, `Placeholders (à remplacer)`, `EtincellesPrise`, le reflet de la clé). Le fil de la lampe, lui, demande d'abord s'il faut le refaire.

---

## 2. Ce qu'il y a dans la scène

```
Jeu                      Capteurs · ReglagesJeu · GestionnaireEtapes · PanneauOperateur · ActiverEcrans
├── 0 - Attente des joueurs        EtapeAttente
├── 1 - Énigme des couleurs        EtapeEnigmeCouleurs
├── 2 - Indices (têtes + journal)  EtapeTimeline
├── 3 - Code du numpad             EtapeCodeNumpad
└── 4 - Porte ouverte              EtapeFin

OSCReceiver              reçoit l'OSC de TouchDesigner (port 7000)
Lights                   LumieresCorridor (light 3, light 2, light 1 : les 3 couleurs du code, au hasard)
light lefside            CopyLightIntensity : copie l'intensité de light 3
light middle             CopyLightIntensity : copie l'intensité de light 3
light rightside          CopyLightIntensity : copie l'intensité de light 3
Light (la lampe sur pied)           LampeSurPied
Point Light (7)          LumiereInterrupteur (Inverser coché)
Étincelles de la prise   Particle System + EtincellesPrise (à la racine, sur le dessus de la lampe, gerbe en cône qui monte)
Guirlande                FilElectrique + Guirlande, le fil au-dessus du rideau et ses ampoules (retour de l'énigme des couleurs)
Reflet (Clé du concierge) RefletIndice : le petit reflet qui flashe sur la clé pendue (suit « Clé du concierge »)
Reflet (Clé de la chambre) RefletIndice, le reflet de la clé sur la table de la chambre (suit « Key »)
Room Camera              la pièce (VISITEUR) : Display 1 dans la scène, l'écran choisi quand le jeu roule (section 7)
Corridor Camera          le corridor (LOCATAIRE) : Display 2 dans la scène, l'écran choisi quand le jeu roule (section 7)
Placeholders (à remplacer)          bips seulement (plus de texte : menu « Retirer les textes placeholder »)
Head_01 à Head_05        les 5 têtes : 2 tombent au hasard à chaque partie (TetesQuiTombent)
Journaux qui tombent     les 5 journaux de la bibliothèque (une affiche par tête) + 4 arrivées sur la table (JournauxQuiTombent)
Sons                     ReglagesSons · SonsInteractions, avec un enfant par pièce : Chambre (gauche), Corridor (droite), Les deux
Monstre                  MonstreDirecteur · PorteQuiSouvre : le monstre de Loïc (intro, avancées, victoire, jumpscare), section 4 « Le monstre »
```

**L'ordre des enfants de `Jeu` = l'ordre de l'expérience.** Glisser pour réordonner, décocher une étape pour la retirer.

---

## 3. Les deux sortes de scripts

| | Rôle | Scripts |
|---|---|---|
| **Mécaniques** | Réagissent **toujours** aux objets, peu importe l'étape. | `LumieresCorridor`, `LampeSurPied`, `LumiereInterrupteur`, `JournalPersonnages`, `CopyLightIntensity`, `EtincellesPrise`, `SonsInteractions`, `AmbianceContinue`, `RefletIndice`, `FilElectrique`, `LueurDansLeNoir` |
| **Étapes** | Une seule active à la fois. Elles vérifient si l'énigme est réussie. | `EtapeAttente`, `EtapeEnigmeCouleurs`, `EtapeTimeline`, `EtapeCodeNumpad`, `EtapeFin` |

Comme dans une escape room : les objets répondent tout le temps, et le « maître du jeu » (`GestionnaireEtapes`) surveille la progression. **Seule exception : l'écran titre** (étape 0, section 4) met les objets en pause jusqu'à ce que la scène soit entièrement visible.

### Ce que font les mécaniques (à toutes les étapes)

| Objet physique | Effet dans Unity |
|---|---|
| **Poignée** (locataire) | **Seulement quand l'interrupteur est allumé.** Au repos : la lumière du plafond la plus proche de la caméra du corridor est allumée. Tournée vers le haut **ou** vers le bas : la zone éclairée glisse vers le fond du corridor. `light lefside`, `light middle` et `light rightside` (juste au-dessus de la caméra) suivent l'intensité de `light 3`, la plus proche. **Interrupteur fermé** (tout le corridor allumé) : tourner la poignée fait **scintiller** les lumières à sa position, avec le même scintillement que la lampe sur pied. Ça montre au locataire que la poignée fait quelque chose (réglages *Scintillement* sur `Lights → LumieresCorridor`). |
| **Interrupteur** (locataire) | **Fermé** : **toutes les lumières du corridor sont allumées**, en blanc. **Allumé** : le corridor s'assombrit et seule la zone de la poignée reste éclairée; `light 3`, `light 2`, `light 1` prennent les couleurs de la solution, dans l'ordre (tiré au hasard à chaque partie). Les autres (`light middle`, et `light lefside` / `light rightside` qui la suivent) sont **éteintes**, plafonnier compris : leur blanc passait pour une couleur de la combinaison (*Eteindre Hors Code*). Poignée au repos, le corridor est donc noir : il faut la tourner pour voir la 1re couleur. Dans ce mode, les 3 lumières du code éclairent plus loin et plus fort (*Portee Couleurs* : 7,5 au lieu de 5; *Intensite Couleurs* : × 1,5); elles reprennent leurs valeurs en mode lumières. Pour des couleurs plus franches dans le corridor seulement (la lampe de la chambre garde celles de `ReglagesJeu`) : *Saturation Couleurs* (1 = telles quelles, 2 = deux fois plus saturées) et *Couleurs A Pleine Luminosite* sur `Lights → LumieresCorridor`. Le passage d'un mode à l'autre est progressif (*Vitesse* sur `Lights → LumieresCorridor`). La lampe sur pied s'allume. `Point Light (7)` s'éteint. **Fermé** : tout l'inverse (corridor tout allumé en blanc, lampe éteinte, `Point Light (7)` allumée). **Au début de l'étape 2**, le jeu passe tout seul en **mode lumières** (plafond de la pièce allumé, lampe éteinte, corridor en blanc) et **y reste** jusqu'à ce que quelqu'un bascule l'interrupteur. L'interrupteur physique est alors encore levé : à partir de là, **chaque bascule change de mode**, peu importe sa position (`Capteurs.ForcerModeLumieres`, case *Passer En Mode Lumieres* sur `2 - Indices`). Le corridor reste tout en blanc jusqu'à la fin. **À partir de l'étape 3**, une bascule passe en **mode couleurs** : `Point Light (7)` éteinte, lampe sur pied allumée, et les **chiffres phosphorescents** des journaux tombés brillent en vert. Une autre bascule revient en **mode lumières** : on voit les visages, les chiffres sont invisibles. |
| **Heurtoir** (visiteur) | La lampe sur pied tremble (animation `Lamp_interact`). **Allumée** : elle passe à la couleur suivante (en boucle). **Éteinte** : elle tremble ET sa lumière scintille un instant, puis redevient éteinte (pour montrer qu'on peut interagir avec elle; décocher *Scintiller Si Eteinte* sur `LampeSurPied` pour qu'elle tremble seulement). |
| **Sonnette** (visiteur) | **Lampe éteinte** : des **étincelles** sortent du dessus de la lampe, à chaque coup (la prise est cachée par l'œillet, on ne la voit jamais). **Lampe allumée** : pas d'étincelles. À l'étape 1, elle sert aussi à sélectionner la couleur (lampe allumée). |

La lampe sur pied commence sur la couleur de la LED de l'Arduino (`/couleur`). Sans Arduino : la **première couleur qui ne fait pas partie de la solution**; avec 3 couleurs, la solution les utilise toutes, donc la lampe commence sur la première (Bleu).

### Le tableau phosphorescent

Le tableau du corridor (matériau `Cadre.mat`) **brille seulement dans le noir**, comme de la peinture « glow in the dark » : la lampe, la flèche rouge et les 3 plafonniers peints (texture `Assets/Textures/Lamp-hint_Emission.png`). Quand une lumière l'éclaire, il n'a **aucune** lueur : on voit la peinture normale. Dans le noir, la lueur baisse doucement jusqu'à un minimum, et se recharge à la lumière.

1. Menu **La Porte → Tableau phosphorescent**, puis Ctrl+S (crée l'objet `Tableau phosphorescent`, composant `LueurDansLeNoir`).
2. **Régler le noir** : en Play, sélectionner `Tableau phosphorescent` et lire *Lumiere Mesuree* corridor allumé, puis corridor sombre. Mettre *Seuil Noir* un peu au-dessus de la valeur « sombre » et *Seuil Eclaire* un peu en dessous de la valeur « allumé ». Recopier les valeurs après le Play.

| Réglage | Effet |
|---|---|
| Teinte / Intensite | La couleur de la lueur est l'**Emission Color de `Cadre.mat`** (le vert); *Teinte* la multiplie en plus (blanc = telle quelle). *Intensite* = la force dans le noir |
| Seuil Noir / Seuil Eclaire | En dessous de *Seuil Noir* : lueur à fond. Au-dessus de *Seuil Eclaire* : aucune lueur. Entre les deux : fondu |
| Lueur Minimum / Duree Declin / Duree Recharge | Comme les chiffres des journaux : la lueur baisse dans le noir, se recharge à la lumière |

La lumière est mesurée au centre du tableau, à partir de toutes les lumières Point et Spot allumées assez proches (intensité, portée, distance), peu importe ce qui les allume. Les murs ne la bloquent pas.

### Le reflet de la clé

Une **étoile lumineuse** flashe sur la **clé pendue à sa corde** (`Clé du concierge`, étape « 4 - Porte ouverte »). Elle flashe seulement quand la clé se voit : à partir de 1,5 s après sa chute, jusqu'à ce que le concierge l'attrape.

1. Menu **La Porte → Ajouter le reflet sur la clé**, puis Ctrl+S. Le menu vise la clé pendue tout seul. S'il reste l'ancien reflet de la clé du décor (`Reflet (Key)`, qui suivait `Key`, cachée), il est **déplacé** sur la clé pendue avec ses réglages et renommé `Reflet (Clé du concierge)`.
2. Au besoin, déplacer l'objet du reflet à l'endroit voulu sur la clé (l'étoile jaune dans la vue Scene; la clé est cachée en dehors du Play : l'afficher un instant pour viser, puis la recacher).

Réglages sur `Reflet (Clé du concierge)` :

| Réglage | Effet |
|---|---|
| Actif | Décoché : plus de flashs |
| Vitesse | 1 = normal, 2 = deux fois plus rapide, 0,5 = deux fois plus lent |
| Repetitions | Nombre de flashs à la suite (1 = « tching », 2 = « tching-tching ») |
| Intervalle | Secondes entre deux séries de flashs |
| Taille Etoile | La taille de l'étoile en mètres (0,35 par défaut) |
| Couleur / Brillance | La couleur, et à quel point elle éclate (5 par défaut, jusqu'à 10) |

**Tester** : Play, aller à l'étape 4 (**Ctrl + N** / Page Down), regarder le corridor : premier flash 1,5 s après la chute de la clé. Pour un flash tout de suite : clic droit sur le titre du composant → **Flasher maintenant**.

### Le reflet de la clé de la chambre

La clé posée sur la table de la chambre (`Key`, celle que le monstre vient prendre au début de « 2 - Indices ») a aussi son étoile. Elle flashe tout le temps que la clé se voit, y compris dans la main du monstre. Elle s'arrête quand il est reparti avec la clé.

1. Menu **La Porte → Ajouter le reflet sur la clé de la chambre**, puis Ctrl+S. Le menu vise la clé tout seul, sans regarder la sélection. Il prend la clé du champ *Cle De La Scene* de `MonstreDirecteur` (rempli par « Brancher le monstre »), ou à défaut l'objet `Key`.
2. Le reflet s'appelle `Reflet (Clé de la chambre)`. Il prend les mêmes réglages que celui du concierge.
3. Si la scène contient déjà un reflet dont le nom contient « chambre » mais qui suit une autre clé, le menu le **répare** (il le rebranche sur `Key`). Il le laisse à sa place s'il est déjà sur la clé, sinon il le met sur le dessus.
4. Au besoin, déplacer l'étoile jaune sur la clé dans la vue Scene, puis Ctrl+S.

Le menu « Ajouter le reflet sur la clé » (celui du concierge) ne touche jamais à ce reflet.

**Tester.** Play, regarder la vue de la chambre. Premier flash 1,5 s après l'écran titre, puis environ toutes les 4 s. Ça continue quand le monstre tient la clé et ça s'arrête quand il est reparti.

### La guirlande

La guirlande est accrochée au-dessus du rideau de la chambre. Elle montre au visiteur où il en est dans l'énigme des couleurs. Chaque bonne couleur confirmée à la sonnette **s'allume sur la guirlande**, dans l'ordre du code.

C'est un fil (`FilElectrique`, le même que l'ancien fil de la lampe) avec le script `Guirlande`, qui accroche les ampoules dessous. Les ampoules sont fabriquées par le script. Elles ne sont pas enregistrées dans la scène et il n'y a rien à modéliser.

1. Sélectionner le fil dans la Hierarchy, puis menu **La Porte → Faire la guirlande**, puis Ctrl+S. Le menu ajoute le script, crée le matériau `Assets/Materials/Guirlande verre.mat`, renomme l'objet `Guirlande` et le branche sur `1 - Énigme des couleurs` (champ *Guirlande*).
2. Pour changer le trajet, déplacer `Point 1`, `Point 2`… dans la vue Scene. Les ampoules suivent tout de suite, sans Play.
3. Pour voir les couleurs sans Play, cocher *Apercu Allumees*.

| Ce qui se passe | La guirlande |
|---|---|
| Début de l'étape 1 | Tout est éteint |
| Bonne couleur | Ses ampoules s'allument de cette couleur |
| Mauvaise couleur | Les ampoules allumées clignotent avec la lampe, puis s'éteignent (on recommence du début) |
| Combinaison réussie | Tout clignote 4 fois avec la lampe, puis s'éteint pour le reste de la partie |
| Étape sautée (opérateur) | Tout s'éteint d'un coup |
| Coupure de courant du monstre | Les ampoules baissent avec les autres lumières |

Réglages sur `Guirlande` (script Guirlande).

| Réglage | Effet |
|---|---|
| Nombre Ampoules | Combien d'ampoules. Au moins le nombre de couleurs du code (3) |
| Repartition | *Par Groupes*, chaque couleur allume un morceau du fil (6 ampoules = 2 par couleur). *Une Par Couleur*, une ampoule par couleur au début du fil, les autres restent éteintes |
| Marge Aux Bouts | L'espace sans ampoule à chaque bout du fil |
| Taille Ampoule / Cotes | La taille d'une ampoule (douille comprise) et son nombre de côtés |
| Materiau Verre / Materiau Douille | Vide pour la douille = le matériau du fil |
| Couleur Eteinte / Brillance | Le verre éteint, et à quel point les couleurs éclatent |
| Duree Fondu | Le temps pour qu'une ampoule s'allume ou s'éteigne |
| Lumieres / Portee / Intensite | Chaque ampoule allumée éclaire un peu autour d'elle, de sa couleur |

Les réglages du trajet (Rayon, Cotes, Morceaux Par Point, Fiche) sont sur le script `FilElectrique`, sur le même objet. Décocher *Fiche* pour enlever la petite boîte au premier point.

**Tester.** Play, étape 1, allumer la lampe, choisir la bonne couleur au heurtoir puis sonner (S). La première ampoule doit s'allumer de cette couleur.

### Le fil de la lampe (plus utilisé)

Le jeu n'utilise plus ce fil. Son objet est devenu la guirlande. « Réparer la scène » ne le recrée plus, et les menus du fil ne touchent jamais à la guirlande.

Un fil électrique relie la prise (`Outlet`) au pied de la lampe sur pied. La fiche est dans la prise du bas. Le fil descend devant la plinthe, puis fait une petite courbe sur le plancher et entre dans le pied de la lampe. Pas de modèle Blender : le script `FilElectrique` fabrique le tube lui-même.

1. Menu **La Porte → Brancher le fil de la lampe**, puis Ctrl+S.
2. Pour changer le trajet : dans la Hierarchy, ouvrir `Fil de la lampe` et déplacer `Point 1`, `Point 2`… dans la vue Scene. Le fil suit tout de suite, sans Play. Les points sont les cercles jaunes quand `Fil de la lampe` est sélectionné.
3. Le **bout** du fil (`Bout du fil (dans le pied de la lampe)`) est un enfant de `Lamp`. Quand la lampe tremble (heurtoir), le bout suit.

Réglages sur `Fil de la lampe` :

| Réglage | Effet |
|---|---|
| Points | Le trajet, dans l'ordre : la fiche, les points, puis le bout dans la lampe |
| Rayon | L'épaisseur du fil, en mètres (0,005 = un fil de 1 cm de large) |
| Cotes | Le nombre de côtés du tube (5 = look PSX) |
| Morceaux Par Point | Plus = des courbes plus douces |
| Fiche / Taille Fiche | Dessine la fiche dans la prise; sa taille en mètres (largeur, hauteur, épaisseur hors du mur) |

La couleur se change dans le matériau `Assets/Materials/Fil.mat` (**Main Color**, presque noir au départ).

Relancer le menu **recalcule le trajet** (par exemple après avoir déplacé la lampe). Il demande d'abord une confirmation, car les points déplacés à la main sont perdus.

---

## 4. Comment se joue l'expérience

| # | Étape | Ce qui se passe | On passe à la suite quand… | Si l'opérateur saute l'étape |
|---|---|---|---|---|
| 0 | Attente des joueurs | Tout est remis à neuf. **Écran titre** sur les deux écrans (voir plus bas). **Les objets sont en pause** jusqu'à la fin du fondu : rien ne change dans le décor, aucun son d'objet. | Le locataire **bascule l'interrupteur** et le visiteur **sonne**, **en même temps** (moins de 1,5 s d'écart, peu importe qui commence). Ou Ctrl + N (Page Down). Les deux écrans font alors un fondu vers la scène. | — |
| 1 | Énigme des couleurs | **Le monstre arrive** (coupure de courant, il apparaît, puis il avance toutes les 30 s, ou 60 s en 4 minutes : voir « Le monstre » plus bas). **Locataire** : interrupteur → révèle l'ordre des couleurs et allume la lampe; poignée → promène la zone éclairée pour voir chaque couleur. **Visiteur** : heurtoir → couleur suivante; sonnette → sélectionne la couleur affichée (seulement si la lampe est allumée). | Les 3 couleurs (Bleu, Rouge, Vert) sont sélectionnées dans l'ordre de la partie (**tiré au hasard**, affiché dans le panneau opérateur). | Rien à remettre |
| 2 | Indices | **Dès le début, la chambre et le corridor s'allument**, peu importe l'interrupteur, pour qu'on voie le bras du monstre, les têtes et les journaux. **D'abord, le monstre prend la clé** : il passe le bras par la porte de la chambre et emporte la clé posée sur la table, encore vide (environ 3 s; voir « Le monstre »). **Ensuite**, Timeline `Indices` (2,1 s) : **2 têtes choisies au hasard** parmi les 5 tombent de la ventilation du corridor, l'une après l'autre, dans un ordre au hasard, et restent pendues à une corde élastique (le heurtoir les fait bouger); **en même temps**, le journal de chaque tête tombe de la bibliothèque sur la table de la pièce, avec un leurre (le journal d'une autre tête) : 4 journaux sur la table, à des places au hasard (JournauxQuiTombent). **À la fin**, l'étape attend que la dernière tête soit tombée et les journaux posés, plus 1 s (le premier rebond de la corde), puis la chambre suit de nouveau l'interrupteur. Le balancement des têtes n'est pas attendu. Le corridor reste allumé. Réglages sur `2 - Indices`, *Allumer Pendant L Etape*, *Secondes Apres La Chute*, *Attente Max Animations* (une sécurité, 5 s). | La Timeline est finie, et les têtes et les journaux sont tombés | La Timeline est mise à sa dernière image (têtes pendues, journaux sur la table) |
| 3 | Code du numpad | Le locataire décrit les têtes, dans l'ordre où elles sont tombées. Le visiteur trouve leurs numéros sur les journaux tombés : à la lumière il reconnaît les visages, dans le noir (interrupteur levé) il lit le numéro phosphorescent peint sur chaque visage. Il entre le code. **Le code change à chaque partie** : Unity l'envoie à TouchDesigner, qui le vérifie. Aucun texte n'est affiché : seulement des bips (bon / mauvais code). | TouchDesigner envoie « bon code » | Rien à remettre |
| 4 | Porte ouverte | **Coupure de courant : le monstre disparaît** (si le bon code arrive avant la fin du temps du monstre). Puis les têtes remontent dans la ventilation, la clé tombe et le concierge vient la glisser dans la fente de la porte (voir « Les têtes » et « Le son »). Bips de fin. Envoi OSC de la serrure si une adresse est remplie (vide pour l'instant). Quand le concierge est reparti : l'**écran de fin** « Utilisez la clé pour ouvrir la porte et finir l'expérience » (voir « L'écran de fin ») | **15 s** après l'écran de fin, l'expérience recommence à l'écran titre | — |

**Le temps est limité** : si le bon code n'est pas entré avant la fin du temps du monstre (**2 ou 4 minutes** après son intro, au choix de l'opérateur : voir « La durée de l'expérience » plus bas), **jumpscare** sur les deux écrans, puis l'expérience recommence au début (voir « Le monstre »). L'**horloge de la chambre** et celle **du corridor** montrent ce temps (section 10, « L'horloge de la chambre » et « L'horloge du corridor »).

### La durée de l'expérience (2 ou 4 minutes)

Dans le panneau debug, sous l'étape en cours : **Durée de l'expérience** « 2 minutes » / « 4 minutes » (vert = la durée choisie). On la choisit **pendant l'attente des joueurs** (écran titre), avant le coup de sonnette. Pendant la partie, les boutons sont verrouillés (gris).

| | 2 minutes | 4 minutes |
|---|---|---|
| Le monstre | une avancée toutes les **30 s** | une avancée toutes les **60 s** |
| L'horloge de la chambre | **02:00** → 00:00 | **04:00** → 00:00 |
| La trame sonore (au coup de sonnette) | `ambiance-appart` / `ambiance-corridor` (130 s) | `ambiance-appart-tres-long` / `ambiance-corridor-tres-long` (260 s) |

Le choix est **retenu** pour les groupes suivants, et au prochain lancement du jeu (par défaut : 2 minutes). La console écrit `[Durée] L'expérience durera 4 minutes`, puis au coup de sonnette `[Ambiance] … la partie commence, « Ambiance-appart-tres-long » (260 s, expérience de 4 min)`.

### Le monstre

Le monstre de Loïc (`Assets/Model/Monstre.fbx`) joue sur les deux écrans en même temps : un dans le corridor (vu par le locataire), un dans la chambre (vu par le visiteur). Ses animations ont été faites **dans le décor**, devant les vraies caméras : on ne le déplace jamais dans Unity, chaque animation le met elle-même au bon endroit.

| Moment | Ce qui se passe |
|---|---|
| **Intro** | L'écran titre est passé : la scène reste visible *Secondes Avant Intro* (3 s). **Toute l'intro se joue en mode lumières** (plafond de la chambre allumé, lampe éteinte, corridor en blanc), **peu importe la position de l'interrupteur** : on doit voir le monstre. Juste après l'intro, les lumières suivent l'interrupteur (`Capteurs.ModeCouleursAffiche`). Les lumières **clignotent et s'éteignent** (les vraies lumières de la scène : voir « La coupure de courant » plus bas). Dans le noir, la porte de la chambre s'ouvre et le monstre apparaît. Les lumières se rallument : il est là, immobile 1 s, puis il fait son intro : dans le corridor, il est juste devant la porte (tout près de l'œilleton) puis repart au fond du corridor (`Porte_Repart`); dans la chambre, il marche puis sort par la porte (`Debut_Piece`). Sons `intro-monstre-corridor` et `intro-monstre-chambre` |
| **Avancées** | Ensuite, **toutes les 30 s** (60 s en 4 minutes), il avance d'un cran (4 avancées) : 1. il réapparaît au fond du corridor; 2. il s'approche; 3. il sort au coin du corridor avec son os, et dans la chambre sa tête passe par la porte (`Piece_Etape3`); 4. il est juste devant l'œilleton, et sa tête reste dans la porte de la chambre |
| **La clé** (après l'énigme des couleurs) | Au début de l'étape « 2 - Indices », **avant** que les têtes et les journaux tombent : il passe le bras par la porte de la chambre et prend **la clé de la scène** (`Couloir/Key`, sur la table encore vide), puis repart avec elle (`Cles_Table`, son `cle-prendre`). Sa propre clé (celle du FBX de Loïc) est toujours cachée. Sa tête n'apparaît dans la porte de la chambre (avancées 3 et 4) qu'**après** : si les joueurs sont lents, elle arrive juste après la prise de la clé. Le menu a placé la clé là où sa main se referme (la clé suit l'os de sa main) |
| **Victoire** (bon code avant la fin) | Les lumières clignotent et s'éteignent **3 s**; elles se rallument : **le monstre a disparu**, et **les journaux de la table aussi** (l'énigme est finie; ceux de l'étagère restent). Puis la fin habituelle (têtes, clé, concierge) |
| **Temps fini** (une avancée après la 4e : 2 min, ou 4 min) | Les lumières **clignotent et s'éteignent, et ne se rallument pas**. **3 s** plus tard, dans le noir : **jumpscare** sur les deux écrans (le monstre surgit dans une boîte noire, son `jumpscare`, les deux enceintes), puis l'expérience recommence au début |

**La coupure de courant** (intro, victoire, temps fini, marqueurs `evt_lumiere` de Loïc) se passe **dans la scène** (`Coupure`, créé tout seul) : toutes les lumières (Light) clignotent et s'éteignent pour vrai, les plafonniers, l'ampoule de la lampe et celle du ventilateur aussi. Les horloges (chambre et corridor) restent allumées, et le tableau phosphorescent se met à briller dans le noir. Les **aperçus du panneau debug** montrent donc la même chose que les écrans des joueurs, **jumpscare compris** (ils suivent les caméras du jumpscare quand elles remplacent celles des joueurs). Les lumières sont baissées seulement au moment du rendu : dans l'Inspector, leur *Intensity* ne bouge pas pendant une coupure.

**L'intro ne joue qu'au début de l'expérience** (après l'écran titre). Quand l'opérateur change d'étape :

- **Ctrl + N** (étape suivante) : rien ne change pour le monstre (la scène n'est pas rechargée).
- **Liste des étapes, Ctrl + P, Ctrl + E** (la scène est rechargée) : **pas d'intro, pas de coupure**. Le monstre **reprend où il en était** : même avancée, même temps restant, clé prise ou pas, porte de la chambre dans le même état (fermée, ouverte pour sa main ou pour sa tête).
- Pas de progression à reprendre (ex. : on saute de l'écran titre directement à l'étape 2) : il commence directement ses avancées (avancée 1, toute la durée choisie), sans intro.
- **Ctrl + R**, la fin de l'expérience et le jumpscare recommencent tout, intro comprise.
- Sauter directement à l'étape 4 avec la liste : pas de monstre (la fin habituelle).

**Tester** : Play, Ctrl + N (passer l'écran titre), regarder les deux écrans. **Ctrl + M** : le monstre avance tout de suite (avant l'intro : l'intro tout de suite). **Ctrl + J** : temps fini tout de suite (jumpscare, puis on recommence). Le panneau opérateur affiche l'avancée du monstre et le temps restant.

Réglages sur `Monstre → MonstreDirecteur` (on peut les changer pendant le Play pour essayer, puis les recopier) :

| Réglage | Effet |
|---|---|
| Distance Plein Volume / Distance Max | **Ses sons sortent de lui** (voir « Ses sons » plus bas). Plus près de l'œilleton que *Distance Plein Volume* (2 m) : plein volume; plus loin, deux fois plus loin = deux fois moins fort (−6 dB), jusqu'à *Distance Max* (12 m : au plus −15,6 dB). Plus grand = on l'entend fort de plus loin. Se règle pendant le Play |
| Secondes Avant Intro | Combien de temps la scène est visible avant la coupure de l'intro (3 à 5 s) |
| Duree Clignotement / Duree Noir Intro | Le clignotement avant le noir, puis le noir complet (le monstre apparaît pendant le noir) |
| Secondes Immobile | Les lumières reviennent : il reste immobile ce temps-là avant son intro |
| Pas Des Marqueurs De Loic | Coché (par défaut) : les pas que Loïc a marqués dans ses animations. Pour l'instant, seulement l'intro de la chambre (`Debut_Piece` : 7 pas, toutes les 0,5 s de 2,5 à 5,5 s). Décocher si on les entend en double avec `intro-monstre-chambre`. Les events `Pas` ajoutés à la main jouent toujours |
| Avancees | Pour chaque avancée : l'animation du corridor et celle qui suit en boucle, pareil pour la chambre (vide = rien ne change). Les noms sont ceux de Loïc |
| Chambre Apres La Cle | Coché : sa tête dans la porte de la chambre (avancées 3 et 4) attend qu'il ait pris la clé |
| Cle De La Scene | La clé qu'il prend (`Couloir/Key`). **Ne plus la déplacer** : elle est là où sa main se referme dans l'animation de Loïc (refaire le menu la remet à sa place) |
| Secondes Avant Le Bras / Secondes Apres La Cle | Les petites pauses : réussite des couleurs → son bras arrive, et son départ → les têtes et les journaux tombent (0,5 s) |
| Moment Prise Cle | Quand sa main attrape la clé dans `Cles_Table` (calculé par le menu : 1,83 s) |
| Son Prise Cle / Avance Son Prise Cle | Le son `cle-prendre` quand il l'attrape, dans la chambre (vide = pas de son) |
| Duree Noir Victoire | Le noir de la victoire (3 s) |
| Jumpscare Quand Temps Fini | Décoché : quand le temps est fini, il ne se passe rien (le monstre reste devant l'œilleton) |
| Duree Clignotement Fin | Temps fini : le clignotement des lumières avant le noir (1,2 s) |
| Secondes Noir Avant Jumpscare | Temps fini : le noir complet avant que le monstre surgisse (3 s) |
| Secondes Apres Jumpscare | Pause sur la fin du jumpscare avant de recommencer |

#### Ses sons : ils sortent de lui

**Tous les sons du monstre sortent d'AudioSources posées sur lui** : ses pas, son intro (`intro-monstre-*`), la prise de la clé (`cle-prendre`), ses marqueurs `son_xxx` et le jumpscare. Ce sont des enfants de `Monstre (couloir)`, `Monstre (chambre)` et `Monstre (jumpscare)`, avec un `SonDuMonstre` (l'ancien objet `Sons du monstre`, immobile au centre de la scène, n'existe plus : le menu **Brancher le monstre** déplace ses sons sur les monstres, réglages gardés).

- **Ils le suivent** : pendant ses animations, chaque source se place sur son **bassin** (l'os `Bassin` du rig de Loïc).
- **Ils baissent quand il s'éloigne** de l'œilleton (la caméra de la pièce : `Room Camera` pour la chambre, `Corridor Camera` pour le corridor), comme un vrai son 3D : ses pas s'éloignent avec lui au fond du corridor, ou quand il sort par la porte de la chambre. Réglages : *Distance Plein Volume* et *Distance Max* sur `MonstreDirecteur`.
- **Chaque pièce garde son enceinte** : le monstre du corridor s'entend seulement à **droite**, celui de la chambre seulement à **gauche**. (C'est pour ça qu'on n'utilise pas le son 3D de Unity : avec un seul AudioListener pour deux pièces, il mélangerait les enceintes.)
- **Le jumpscare** reste à plein volume (*Plein Volume* coché sur ses sons) : il surgit droit sur la caméra.
- **Quand il disparaît** (victoire, temps fini), ses sons s'arrêtent avec lui.

Pour régler : Play, sélectionner un son sous un monstre (ex. `Monstre (couloir) / Pas (corridor)`) : *En direct* montre sa **distance** à l'œilleton et son **volume dû à la distance** (1 = plein). Le *Volume* du `SortieSon` règle ce son-là en plus.

#### Les pas des avancées (comme le concierge)

Les pas du monstre sont des **Animation Events `Pas`** placés à la main sur ses animations, comme les 4 pas du concierge sur *Marche*. Chaque event joue un pas (`monstre-pas-1` à `4` de Gabriel, au hasard) **qui sort de lui** (il baisse quand il s'éloigne, voir « Ses sons » plus haut), dans la pièce où il est : corridor = enceinte de **droite**, chambre = enceinte de **gauche**.

Loïc a mis des marqueurs de pas **seulement dans l'intro de la chambre** (`Debut_Piece` : ils jouent tout seuls, case *Pas Des Marqueurs De Loic*). Les avancées n'en ont **aucun** : soit on les place soi-même (ci-dessous), soit on demande à Loïc d'ajouter des marqueurs `son_pas` dans Blender sur ces animations, comme dans `Debut_Piece`. Après sa livraison et le menu *Brancher le monstre*, ils jouent tout seuls.

1. Dans le Project, cliquer sur **`Assets/Model/Monstre.fbx`** → dans l'Inspector, onglet **Animation**.
2. Dans la liste des clips, choisir l'animation : **`Couloir_Etape1`** à **`Couloir_Etape4`** (les avancées dans le corridor), **`Piece_Etape3`**, **`Piece_Etape4`** (la chambre).
3. Descendre à **Events**. Déplacer la barre de temps jusqu'à l'image où son pied touche le sol (l'aperçu en bas montre le monstre), puis **Add Event** → **Function : `Pas`**. Un event par pas.
4. **Apply** (en bas de l'Inspector).
5. Tester : Play, **Ctrl + N**, puis **Ctrl + M** quand la scène apparaît (l'intro tout de suite). Après l'intro, l'avancée 1 joue : fenêtre Game sur **Display 2** pour voir le corridor. **Ctrl + M** : l'avancée suivante.

Pour décaler un pas : déplacer son event, puis **Apply** (hors du Play). Au moins 0,2 s entre deux pas, sinon le 2e est ignoré (*Ecart Minimum* sur le `SonsDePas` du monstre). Pour vérifier qu'un pas arrive : cocher *Journal* sur le `SonsDePas` de `Monstre (couloir)` (ou `Monstre (chambre)`) : chaque pas s'écrit dans la Console. Si l'aperçu ne montre pas bien le monstre, dézoomer avec la molette de la souris dans l'aperçu.

Le menu *Brancher le monstre* garde ces events. Ça marche aussi sur ses autres animations (ex. l'intro `Porte_Repart`).

On peut aussi **déplacer les marqueurs de Loïc** dans l'import (les events `Marqueur`, ex. les pas de `Debut_Piece` remis sur ses pieds) : le menu garde les marqueurs déplacés, et le dit dans son rapport. Ceux que personne n'a touchés suivent les livraisons de Loïc. Pour revenir aux siens : supprimer ces events dans l'import, puis refaire le menu.

**Le jumpscare** est dans `Monstre → Jumpscare (boîte noire)`, loin du décor (X = −20) : la boîte noire de Loïc (6 × 4 × 6 m, avec un plancher qui cache ses jambes), une lumière Spot derrière la caméra (*Intensity* à régler), et deux caméras (une par écran, 90° comme dans le fichier de Loïc). Elles remplacent les caméras des joueurs seulement pendant le jumpscare.

**La porte de la chambre** (`Door` du modèle Couloir, `PorteQuiSouvre` sur `Monstre` : la charnière est le cercle jaune) :

| Moment | La porte | Event « Porte » (texte) |
|---|---|---|
| Noir de l'intro | s'ouvre en grand d'un coup | — |
| Il sort par la porte (`Debut_Piece`) | se ferme derrière lui | `fermer` |
| La clé (`Cles_Table`) | s'ouvre en grand pour son bras (95°), puis se referme | `ouvrir`, puis `fermer` |
| Avancée 3, sa main (`Piece_Etape3`) | s'entrouvre (25°) | `ouvrir` |
| Avancée 4, sa tête (`Piece_Etape4`) | s'ouvre un peu plus (45°) | `ouvrir` |

Les moments exacts viennent des **Animation Events** : `Monstre.fbx` → Inspector → onglet *Animation* → choisir l'animation → *Events* → placer la barre de temps → **Add Event** → *Function* : `Porte`, *String* : le texte → **Apply**. Le menu « Brancher le monstre » les garde (il ne refait que les events `Marqueur`). `ouvrir` va à l'angle prévu pour l'animation (clé, main ou tête). Sans event, la porte bouge quand même : elle s'ouvre au début de l'animation (en 0,3 s, avant que le monstre arrive), et se ferme à la fin. Angles et vitesses : *Angle Cle*, *Angle Main*, *Angle Tete*, *Secondes Ouverture*, *Secondes Fermeture* sur `PorteQuiSouvre`. Si le monstre passe dans la porte : agrandir l'angle de ce moment.

**La lumière de l'autre pièce** (`Chambre door light`, trouvée par son nom, ou glissée dans *Lumiere Autre Piece*) : éteinte quand la porte est fermée (HauntedPSX n'a pas d'ombres : sinon elle éclairerait la chambre à travers la porte), et en mode couleurs. Elle suit aussi les coupures de courant. La scène est rechargée au recommencement : la porte redevient fermée.

**Nouvelle livraison de Loïc** : remplacer `Assets/Model/Monstre.fbx` et `Assets/Model/Monstre_animations.json` (ses fichiers, **sans les modifier**), puis menu **La Porte → Brancher le monstre** et Ctrl+S. Le menu règle l'import à partir du JSON (une animation par action de Blender, les boucles, les marqueurs → sons), refait `Assets/Animation/Monstre/Monstre.controller`, et crée ce qui manque dans la scène sans rien déplacer; les réglages de `MonstreDirecteur` sont gardés, comme les Animation Events **`Pas`** ajoutés à la main dans l'import et les marqueurs de Loïc déplacés à la main. Si Loïc change le rythme d'une animation, revérifier ses pas. Ses marqueurs `son_xxx` jouent le fichier `xxx` de `Assets/Audio` (ex. `son_jumpscare` → `jumpscare`), `evt_lumiere` fait clignoter les lumières. **Sa texture** : `Assets/Textures/Monstre.png` (pas encore livrée : le monstre est gris), puis refaire le menu. Le kit de Loïc (règles, scripts d'export) : `La Porte/Models/Monstre_Instructions`.

### L'écran titre (étape 0)

- **Sur les deux écrans** : fond noir, le **logo** au centre qui grossit et rapetisse comme un **cœur qui bat lentement** (boum-boum… pause), et en bas le texte « Appuyez sur l'interrupteur et interagissez avec la sonnette en même temps pour commencer l'expérience ».
- **Les objets sont en pause** tant que l'écran titre est là, **fondu compris** (jusqu'à ce que la scène soit entièrement visible) : l'interrupteur ne change pas les lumières ni la lampe, la sonnette ne fait pas d'étincelles, le heurtoir ne fait pas trembler la lampe, la poignée et le numpad ne font rien, et **aucun son d'objet** ne joue. La trame sonore (les ambiances) est éteinte : elle part au coup de sonnette. Les joueurs découvrent donc toujours la scène dans son état de départ : **mode lumières**, lampe éteinte, poignée droite. La bascule de l'interrupteur faite pour démarrer ne compte pas : la **prochaine** bascule passera en mode couleurs.
- **Un seul joueur agit** : le logo fait un battement plus fort (« ça a compté, il manque l'autre »).
- **Les deux ensemble** : les deux écrans font un **fondu** de 2,5 s vers la scène, l'étape 1 commence et **la trame sonore part** (version 2 ou 4 minutes). Les objets se réveillent à la fin du fondu.
- **Ctrl + N** (Page Down) : même fondu (la trame sonore part aussi). **Sauter directement à une autre étape** (liste du panneau, Ctrl + E sur une autre étape) : pas d'écran titre.
- Il revient tout seul à chaque retour au début (après l'écran de fin, Ctrl+R, retour automatique).
- Au clavier : **L** puis **S** (moins de 1,5 s entre les deux).

**Le logo** : mettre le fichier dans **`Assets/Resources/Logo.png`** (PNG avec transparence) : il est trouvé tout seul. Ou le glisser dans *Ecran Titre → Logo* sur `0 - Attente des joueurs`. Sans logo, l'écran affiche « LA PORTE » en texte.

Réglages sur `Jeu → 0 - Attente des joueurs` :

| Réglage | Effet |
|---|---|
| Demarrer Au Premier Contact | Décoché : seul l'opérateur peut démarrer (Ctrl + N ou Page Down) |
| Fenetre Secondes | L'écart maximum entre l'interrupteur et la sonnette pour que ça compte « en même temps » (1,5 s) |
| Afficher Ecran Titre | Décoché : pas d'écran titre ni de pause (la scène est visible pendant l'attente et les objets y réagissent; au démarrage, le jeu revient en mode lumières) |
| Ecran Titre → Logo / Taille Logo | Le logo, et sa hauteur en % de l'écran |
| Ecran Titre → Zone Oeillet | La partie visible à travers l'œillet, un cercle au centre (son diamètre en fraction de la hauteur de l'écran, 0,5 par défaut). Le logo et le texte sont réduits pour tenir entièrement dedans. Plus petit = plus petit. 1 = pas de limite. Le même réglage existe pour l'écran de fin, sur `4 - Porte ouverte` (*Ecran Fin → Zone Oeillet*) |
| Ecran Titre → Marge Oeillet | Le vide gardé entre le contenu et le bord du cercle, en fraction du diamètre (0,1 par défaut). Plus grand = tout reste plus loin du bord. Dans l'aperçu, c'est le cercle pâle. Existe aussi pour l'écran de fin |
| Ecran Titre → Largeur Lignes | La longueur des lignes du texte, en fraction de la place utile du cercle (0,8 par défaut). Plus petit = lignes plus courtes, le texte passe plus souvent à la ligne. Si le texte reste sur une seule ligne trop longue, baisser cette valeur. Existe aussi pour l'écran de fin |
| Apercu Ecran Titre / Texte De L Apercu | Cocher pour voir l'écran titre dans la vue Game, **hors Play**. Il change tout de suite quand on modifie un réglage (taille, texte, Zone Oeillet…). Le cercle rouge montre ce qu'on voit par l'œillet, le cercle pâle montre la marge, et le reste est assombri. Décocher la case retire l'aperçu en moins d'une demi-seconde, quoi qu'il arrive. En dernier recours, le menu *La Porte → Retirer les aperçus des écrans* les enlève tous. *Texte De L Apercu* choisit le texte montré (celui du départ, ou celui de l'interrupteur vers le bas). Décocher pour revoir la scène. L'aperçu n'est jamais enregistré et disparaît au Play. Sur `4 - Porte ouverte`, la même case s'appelle *Apercu Ecran Fin* |
| Ecran Titre → Texte / Taille Texte / Couleur Texte | Le petit texte en bas |
| Ecran Titre → Battements Par Minute | 40 = lent (par défaut). Plus haut = plus rapide |
| Ecran Titre → Amplitude | De combien le logo grossit (0,08 = 8 %) |
| Ecran Titre → Double Battement | Décoché : un seul gonflement doux au lieu du « boum-boum » |
| Ecran Titre → Duree Fondu | La durée du fondu vers la scène (secondes) |

### L'écran de fin (étape 4)

Le même écran que l'écran titre (fond noir, le logo qui bat), avec le texte **« Utilisez la clé pour ouvrir la porte et finir l'expérience »**, sur les deux écrans.

1. Le bon code : le monstre disparaît dans une coupure de courant, puis des **confettis** tombent du plafond de la chambre. Les têtes remontent, la clé tombe, le concierge la glisse dans la fente de la porte, puis **repart**.
2. **1 s** après son départ, l'écran de fin arrive en **fondu** (2,5 s) par-dessus la scène.
3. **15 s** plus tard, l'expérience recommence à l'**écran titre** : seul le texte change, le logo reste à sa place.

Les objets sont en pause pendant l'écran de fin (comme pendant l'écran titre). Le panneau opérateur affiche le temps avant le retour à l'écran titre. Si le concierge reste bloqué, l'écran de fin arrive quand même 60 s après le bon code.

**Les confettis (chambre).** L'objet `Confettis de la chambre`, juste au-dessus du plafond de la chambre (`ConfettisFin`) : 0,5 s après la coupure de courant (*Attente*), environ 400 confettis de couleur sortent du plafond **petit à petit** pendant 3 s (*Etalement* : quelques-uns, puis de plus en plus, puis ça se calme). Ils tournoient en tombant (la rotation suit leur vitesse : posés, ils ne bougent plus), se posent **sur la table** et sur le sol, et **restent jusqu'à la fin de l'expérience** (case *Disparaitre* : cochée, ils disparaissent après *Duree*, 9 à 14 s). La chambre n'a pas de colliders : le script crée deux boîtes invisibles pour eux (`Collisions des confettis` : le sol et la table; réglages *Centre Table*, *Taille Table*, *Rotation Table*, la boîte rose quand l'objet est sélectionné). Le script construit les particules lui-même. Autres réglages : *Nombre*, *Zone* (largeur × profondeur), *Taille*, *Gravite* (plus petit = ils flottent plus longtemps), *Hauteur Sol*, *Duree*, *Couleurs*. Le matériau `Assets/Materials/Confettis` est un PSXLit opaque, sans éclairage, visible des deux côtés. Si on les voit apparaître dans l'air : monter l'objet (Y) au-dessus du plafond.

**Le concierge arrive avec la clé.** Ses points `depart` et `sortie` sont juste hors de l'image (X = 3,8) : il n'apparaît pas d'un coup. Il se met à marcher dès que la clé tombe (*Attente Avant D Entrer* = 0), à 1,5 m/s (*Vitesse Marche*), et arrive devant la clé environ 2 s plus tard. S'il apparaît encore d'un coup : `depart` un peu plus à droite (X plus grand). S'il arrive trop tard : un peu plus à gauche (mais pas dans l'image).

Réglages sur `Jeu → 4 - Porte ouverte` :

| Réglage | Effet |
|---|---|
| Afficher Ecran Fin | Décoché : pas d'écran de fin (l'expérience recommence quand même *Secondes Ecran Fin* après le départ du concierge) |
| Ecran Fin → Texte / Taille Texte / Couleur Texte, Logo, Battements… | Comme l'écran titre. *Duree Fondu* = la durée du fondu d'apparition |
| Pause Avant Ecran Fin | Secondes entre le départ du concierge et l'écran de fin (1 s) |
| Secondes Ecran Fin | Combien de temps l'écran de fin reste, avant l'écran titre (15 s) |
| Secondes Max Avant Ecran Fin | Filet de sécurité : l'écran de fin arrive au plus tard ces secondes après le bon code (60 s) |

L'écran titre est créé par le script (`EcranTitre`) : **il n'y a rien à mettre dans la scène**. Il se dessine par-dessus les deux caméras des joueurs (un Canvas par écran, jamais sur l'écran debug), et suit les écrans si on les change (section 7). Le panneau opérateur dit « Objets en pause » pendant la pause. La pause est dans `Capteurs` (`Capteurs.EnPause`) : un nouveau script d'objet qui écoute `Capteurs` est donc en pause tout seul.

### Détails de l'énigme des couleurs (étape 1)

- **Bonne couleur** : la lampe clignote 1 fois + bip aigu.
- **Mauvaise couleur** : la lampe clignote 3 fois + bip grave, et on recommence la combinaison **depuis la première couleur**.
- **Combinaison réussie** : la lampe clignote 4 fois vite + 3 bips qui montent → étape 2.
- **Après l'énigme** (réussie ou sautée) : la lampe continue de suivre la LED de l'Arduino (*Couleur Apres Reussite* est vide sur `1 - Énigme des couleurs` : le mauve n'existe plus avec 3 couleurs). Sans Arduino, on peut y mettre le nom d'une couleur de `ReglagesJeu` pour que la lampe la garde.
- **Sonnette avec la lampe éteinte** : ne compte pas.
- **Pas d'indice automatique.** La lampe tremble seulement quand on cogne avec le heurtoir. Elle ne bouge jamais toute seule.

### Détails du numpad (étape 3)

- **Bon code** : 3 bips qui montent → étape 4.
- **Mauvais code** : 2 bips graves (pas de texte). On peut réessayer autant qu'on veut.

### Recommencer

« Recommencer » = **la scène est rechargée et TOUT est remis à zéro**, y compris l'interrupteur (**mode lumières** : lampe éteinte, même si l'interrupteur physique est resté levé) et la poignée (droite). C'est le cas peu importe comment on revient à l'étape 0 : Ctrl+R, bouton, fin de l'expérience, retour automatique, ou Ctrl + P (Page Up) depuis l'étape 1.

Aller directement à une autre étape (ou la rejouer) = recharger la scène, appliquer l'état final des étapes d'avant (ex. : têtes déjà tombées), puis démarrer l'étape choisie. Là, l'interrupteur et la poignée **gardent** leur état.

> **Avec le vrai matériel :** seul un **changement de position** de l'interrupteur compte (TouchDesigner peut envoyer `/switch` en continu). Si l'interrupteur est resté levé, le jeu repart quand même en mode lumières, et la prochaine bascule (vers le haut ou vers le bas) passe en mode couleurs.

**Retour automatique** : si personne ne touche à rien pendant **10 minutes** (et que l'étape dure depuis 10 minutes), l'expérience recommence au début. Ne s'applique pas à l'étape 0. Réglable sur `Jeu → GestionnaireEtapes` (0 = jamais). « Toucher » = sonnette, heurtoir, interrupteur, numpad, ou poignée qui bouge (plus que *Seuil Bruit Poignee*, sur `Jeu → Capteurs` : l'augmenter si le capteur tremble et que le retour automatique n'arrive jamais).

### Les solutions (`Jeu → ReglagesJeu`)

| Réglage | Valeur actuelle |
|---|---|
| Couleurs de la lampe | Bleu, Rouge, Vert (dans l'ordre du heurtoir; *Couleurs Hex*, les mêmes que `colors[]` dans `arduino_colors.ino`) |
| Ordre des couleurs | **Au hasard à chaque partie** (*Couleurs Au Hasard* coché) : les 3 couleurs dans un ordre différent. Décoché : `0, 2, 1` = Bleu → Vert → Rouge |
| Têtes (*Tetes*) et leur numéro | Moustachu **4**, Chauve **7**, Afro **2**, Lunettes **9**, Rousse **5** |
| Code du numpad | Les numéros des 3 têtes tombées, **dans l'ordre de chute**. Ex. : Lunettes → Afro → Moustachu = `924` |

**Le code change à chaque partie.** Avec l'Arduino, c'est son code (reçu sur `/code`), gardé tant qu'il n'en envoie pas un autre. Sans l'Arduino (et *Tetes Fixes* décoché), les têtes sont tirées au hasard **une fois par partie** : **Ctrl+R** (ou la fin, le jumpscare, l'inactivité) = nouvelles têtes, nouveau code; **rejouer une étape (Ctrl+E), revenir en arrière (Ctrl+P) ou sauter à une étape** = la même partie, le même code. Le code de la partie est affiché dans le panneau opérateur (étape 3) et dans la Console.

**C'est toujours TouchDesigner qui vérifie le code**, mais il le reçoit maintenant de Unity sur `/code_attendu` (voir section 5). Les numéros des têtes ne changent pas : le vrai journal peut donc être une image fixe.

---

## 5. Contrat OSC (pour l'équipe TouchDesigner)

Unity écoute sur le **port 7000**, sur toutes les cartes réseau du Mac. **Toutes** les IP du Mac (Wi-Fi, câble…) sont affichées dans le panneau opérateur (moniteur OSC) : TouchDesigner doit envoyer à celle qui est **sur le même réseau que lui**.

Unity **répond** à TouchDesigner (le code de la partie, `/code_attendu`) **sans rien brancher** : il trouve l'IP de l'ordi de TouchDesigner dans son premier message, et envoie sur le **port 7001** (son OSC In DAT). Le moniteur OSC affiche d'où vient chaque message et où Unity envoie.
Les valeurs peuvent être des float, des int, des booléens ou du texte (« 1 »).

| Objet | Adresse | Valeur | À noter |
|---|---|---|---|
| Poignée | `/rotation` | -1 à 1 | En continu. 0 = au repos. |
| Sonnette | `/sonette` | 1 appuyée, 0 relâchée | En continu ou seulement à l'appui : les deux marchent. Anti-rebond 0,3 s. |
| Heurtoir | `/vibration` | 1 = coup détecté | Anti-rebond 0,25 s. |
| Interrupteur | `/switch` | 1 allumé, 0 fermé | Seul un **changement** compte. |
| Numpad | `/code` | **0** = rien, **1** = bon code, **-1** = mauvais code | **TouchDesigner vérifie le code** (celui reçu sur `/code_attendu`) et envoie **en continu**. Un essai compte quand la valeur **change** (0 → 1 ou 0 → -1) : **revenir à 0 entre deux essais**. La toute première valeur reçue après un (re)chargement de la scène est ignorée (c'est l'état actuel, pas un essai). |
| Code de la partie | `/code_attendu` | un nombre, ex. `924` | **Unity → TD.** Le code à vérifier : il change à chaque partie. Envoyé au début de l'étape 3, puis chaque seconde pendant l'étape, vers **l'IP de TouchDesigner (trouvée toute seule), port 7001**. Adresse modifiable sur `3 - Code du numpad`. |
| *(optionnel)* Serrure | au choix (ex. `/porte`) | 1 ouvrir, 0 verrouiller | Unity → TD. Remplir `Adresse Osc Porte` sur les étapes 0 et 4 (envoyé à la même IP et au même port que `/code_attendu`). **Pas utilisé pour l'instant.** |

Les adresses, les anti-rebonds et le seuil de bruit de la poignée se changent dans l'Inspector (`Jeu → Capteurs`), sans toucher au code.

Réglages de l'envoi, sur `Jeu → Capteurs` :

| Réglage | Effet |
|---|---|
| Transmetteur | Vide (normal) : créé tout seul quand le jeu roule. Rempli : on garde ses réglages, seule son IP suit la case du dessous |
| Trouver Ip Touch Designer | Coché (normal) : Unity répond à l'ordi qui lui envoie l'OSC. Décoché : il envoie à « Ip Touch Designer » |
| Ip Touch Designer | L'IP de l'ordi de TouchDesigner. Seulement si la case du dessus est décochée, ou pour envoyer avant son 1er message |
| Port Touch Designer | Le port de l'OSC In DAT de TouchDesigner (7001) |

### Brancher TouchDesigner, pas à pas

**TouchDesigner sur le même Mac que Unity (notre cas).** Pas de réseau, pas de Wi-Fi : tout passe par `127.0.0.1`.

1. Ouvrir le projet TouchDesigner, puis **Dialogs → Textport and DATs** (Alt+T).
2. Coller cette ligne et faire Entrée :

   ```
   exec(open('/Users/fanto/Documents/La-Porte/Outils/TouchDesigner/brancher_unity.py', encoding='utf-8').read())
   ```

   Le script (`Outils/TouchDesigner/brancher_unity.py`) affiche les réglages d'avant, envoie l'OSC Out vers `127.0.0.1`, port 7000, crée l'OSC In DAT `osc_depuis_unity` sur le port 7001, vérifie les noms des canaux et qu'aucun OSC In de TouchDesigner n'écoute le port 7000 (sur le même Mac, un seul programme peut écouter un port). On peut le relancer sans danger.
3. Lire ce qu'il écrit (les « ! » sont à corriger), puis **Ctrl+S** dans TouchDesigner.
4. Unity : Play. Le moniteur OSC du panneau doit afficher les adresses en vert, « de 127.0.0.1 », et « Envoi vers TouchDesigner : 127.0.0.1:7001 ».

**TouchDesigner sur un autre ordi.** Mêmes réglages, mais avec l'IP du Mac à la place de `127.0.0.1` :

**Le réseau.** Le Mac (Unity) et le PC (TouchDesigner) doivent être sur le **même réseau**. Le Wi-Fi du cégep bloque souvent les messages entre deux ordis : le plus sûr est un **câble Ethernet** entre les deux (ou un petit routeur, ou le partage de connexion d'un téléphone).

**Dans Unity (Mac).**

1. Lancer le jeu. Le panneau opérateur affiche, dans le moniteur OSC : `Réception : port 7000 · IP de cet ordi : …`. Noter l'IP qui est sur le même réseau que le PC (ex. `192.168.2.10 (en5)` pour le câble).
2. La 1re fois, macOS peut demander d'**autoriser les connexions entrantes** pour Unity (ou le build) : **Autoriser**. (Réglages Système → Réseau → Coupe-feu → Options, si on a cliqué Refuser.)

**Dans TouchDesigner (PC).**

1. **Envoyer à Unity** : un **OSC Out CHOP** (ou OSC Out DAT).
   - *Network Address* : l'IP du Mac (étape 1 ci-dessus). *Network Port* : **7000**. *Protocol* : Messaging (UDP).
   - Un canal par capteur, nommé avec l'adresse : `rotation`, `sonette`, `vibration`, `switch`, `code` (voir le tableau plus haut).
2. **Recevoir le code de la partie** : un **OSC In DAT** (ou CHOP), *Network Port* : **7001**. À l'étape 3, il reçoit `/code_attendu` chaque seconde.
3. Le Coupe-feu Windows peut bloquer TouchDesigner : l'autoriser sur les réseaux **privés ET publics**.

**Vérifier (dans le panneau opérateur).**

- Chaque adresse reçue s'affiche en **vert**, avec l'IP du PC (« de 192.168.2.20 »). **Rien ne s'affiche** : le problème est le réseau, l'IP ou le port dans TouchDesigner, ou un coupe-feu, pas Unity.
- Une adresse s'affiche mais **le jeu ne réagit pas** : elle n'a pas le bon nom (ex. `/chan1/rotation` au lieu de `/rotation`). Corriger le nom du canal dans TouchDesigner, ou l'adresse sur `Jeu → Capteurs`.
- La ligne **Envoi vers TouchDesigner** montre l'IP du PC et le port 7001 (« trouvée toute seule ») : à l'étape 3, l'OSC In DAT de TouchDesigner doit recevoir `/code_attendu`.

---

## 6. Fiche opérateur (à imprimer et coller à côté du clavier)

Le clavier de l'opérateur est celui de l'**iPad** (Magic Keyboard, en Sidecar) : il n'a **pas de touches F ni de Page Up / Down**, et **Cmd** est gardé par l'iPad (Cmd+Tab change d'app sur l'iPad, pas sur le Mac). Tout se fait donc avec **control**. Les touches F marchent encore avec un clavier de Mac.

| Clavier de l'iPad | Clavier du Mac | Action |
|---|---|---|
| **Ctrl + N** | Page Down | Étape suivante (force la réussite) |
| **Ctrl + P** | Page Up | Étape précédente |
| **Ctrl + E** | F5 | Rejouer l'étape en cours depuis son début |
| **Ctrl + R** | Ctrl + R | Recommencer toute l'expérience |
| **Ctrl + O** | F1 | Ouvrir / fermer le panneau **sur l'écran de la chambre**. Sur l'écran debug (iPad), il est toujours là |
| **Ctrl + T** | F9 | **La liste de toutes les touches**, par-dessus le panneau (aussi le bouton *Toutes les touches*, en haut à droite). **Échap** la ferme aussi |
| **Ctrl + Q** (2 fois) | Ctrl + Q (2 fois) | **Quitter le jeu.** 1re fois : le bouton Quitter devient « Confirmer »; 2e fois dans les 3 s : le jeu se ferme (dans l'éditeur : arrête le Play). Aussi le bouton rouge **QUITTER LE JEU** du panneau (2 clics) |
| **Ctrl + I** | F2 | Identifier les écrans : gros numéro + rôle sur chaque écran, 4 s |
| **Ctrl + X** | F3 | Échanger les écrans de la chambre et du corridor |
| **Ctrl + D** | F4 | Envoyer le debug à l'écran suivant |
| **Ctrl + A** | F6 | Aperçus en direct de la chambre et du corridor dans le panneau : oui / non |
| **Ctrl + 0** | Ctrl + 0 | Écrans par défaut : chambre 1, corridor 2, debug 3 |
| **Ctrl + M** | F7 | Le monstre avance tout de suite (avant son intro : l'intro tout de suite) |
| **Ctrl + J** | F8 | Temps fini tout de suite : jumpscare, puis l'expérience recommence |
| **S** | S | Simuler la sonnette |
| **H** | H | Simuler le heurtoir |
| **L** | L | Basculer l'interrupteur (mode lumières ↔ mode couleurs) |
| **L** puis **S** | L puis S | Démarrer l'expérience depuis l'écran titre (interrupteur + sonnette ensemble) |
| **← →** | ← → | Tourner la poignée |
| **B** | B | Simuler un bon code au numpad |
| **M** | M | Simuler un mauvais code au numpad |

**Ne pas utiliser Ctrl + les flèches** : macOS s'en sert pour changer de bureau (Spaces). Le build Unity doit être l'app active sur le Mac pour recevoir les touches : cliquer une fois dedans avec le trackpad de l'iPad au besoin.

**Toutes les touches marchent, panneau ouvert OU fermé.** Pour couper les touches de simulation (S, H, L, ← →, B, M), décocher *Simulation Clavier* sur `Jeu → PanneauOperateur`. Les raccourcis avec Control (et les touches F) marchent toujours. Quand **control** est enfoncé, les lettres ne simulent **pas** les capteurs (Ctrl + une lettre = un raccourci de l'opérateur).

> Sur un clavier de Mac, les touches F1 à F9 s'utilisent avec **fn** (fn + F1…), sauf si l'option « Utiliser les touches F1, F2, etc. comme touches de fonction standard » est cochée dans Réglages Système → Clavier.

Dans le panneau (écran debug, ou Ctrl + O) :

- boutons Précédente / Rejouer l'étape / Suivante / Recommencer toute l'expérience;
- la liste des étapes : un clic pour y aller directement;
- l'étape en cours : depuis combien de temps, sa note, et sa progression (solution des couleurs, état de la lampe, code attendu, mauvais essais, temps de la Timeline, compte à rebours de la fin);
- **Durée de l'expérience** : « 2 minutes » / « 4 minutes » (vert = la durée choisie). Se choisit **pendant l'attente des joueurs** (écran titre), avant le coup de sonnette; verrouillée pendant la partie. Voir « La durée de l'expérience » (section 4);
- des boutons pour simuler les capteurs, et un curseur pour la poignée;
- **Test des enceintes** : « Bip CHAMBRE » / « Bip CORRIDOR » joue 3 bips dans une seule pièce (pour vérifier le câblage);
- le **moniteur OSC** : chaque adresse reçue, sa valeur et il y a combien de temps. Vert = reçu il y a moins de 2 s. Si rien n'arrive, le problème est côté TouchDesigner, Arduino ou réseau, pas dans Unity;
- **Écrans** : quel écran affiche quoi, et les boutons Identifier (Ctrl+I), Chambre ↔ Corridor (Ctrl+X), Debug → écran suivant (Ctrl+D), Par défaut (Ctrl+0), Aperçus (Ctrl+A);
- en bas à droite : les **aperçus en direct** de la chambre et du corridor (ce que voient les joueurs), dans les deux panneaux (écran debug, et Ctrl + O sur la chambre). Dans l'éditeur : *Display 3* de la fenêtre Game, ou Ctrl + O sur le *Display 1*;
- en haut à droite : le bouton **Toutes les touches (Ctrl+T)** : la liste de toutes les touches, par-dessus le panneau. Pour la fermer : *Fermer*, Ctrl + T ou Échap.

Le panneau s'adapte à la forme de l'écran : rien ne dépasse, même dans une fenêtre Game étirée en largeur (l'iPad, plus haut, donne plus de place au moniteur OSC).

Le panneau est fait de Canvas (comme l'écran titre) : il est créé par le script, il n'y a rien à mettre dans la scène. Le clavier marche toujours. **La souris est toujours visible**, aussi dans le build : on peut cliquer sur les boutons avec le trackpad de l'iPad (à tester : macOS doit laisser Unity recevoir les clics sur cet écran). Attention : si on la promène sur l'écran d'une pièce, les joueurs la voient. Le doigt sur l'écran de l'iPad ne clique pas dans Unity.

---

## 7. Les écrans et le son

| Rôle | Ce qui s'affiche | Qui le voit | Écran par défaut |
|---|---|---|---|
| **Chambre** | `Room Camera` | Le **visiteur** (la pièce). Le panneau s'y affiche aussi avec Ctrl + O. | écran 1 |
| **Corridor** | `Corridor Camera` | Le **locataire** (le corridor) | écran 2 |
| **Debug** | Le panneau opérateur, **toujours ouvert**, et les aperçus | L'opérateur (l'**iPad**) | écran 3 |

`Jeu → ActiverEcrans` allume les écrans et y envoie les caméras au démarrage. Le build s'ouvre en plein écran et continue de tourner même si la fenêtre n'a pas le focus.

**La scène n'est jamais modifiée** : `Room Camera` reste sur le Display 1 et `Corridor Camera` sur le Display 2 (les menus « La Porte → … » s'en servent). Les caméras changent d'écran seulement quand le jeu roule.

### Installer les 3 écrans (exposition)

Le MacBook est **fermé** : macOS voit les 2 écrans des pièces et l'iPad.

1. **Avant de lancer le build** : brancher les 2 écrans, puis connecter l'iPad (Centre de contrôle → Recopie de l'écran → l'iPad, en mode **écran séparé**, pas en recopie). Unity compte les écrans au lancement seulement : un écran branché après ne sera pas vu, il faut relancer le build.
2. Lancer le build.
3. **Ctrl + I** : chaque écran affiche son numéro et son rôle pendant 4 s.
4. Pas au bon endroit?
   - **Ctrl + D** : le debug passe à l'écran suivant (l'écran qui y était prend l'ancienne place du debug). Appuyer jusqu'à ce que le debug soit sur l'iPad;
   - **Ctrl + X** : la chambre et le corridor échangent leurs écrans;
   - **Ctrl + 0** : retour à chambre 1, corridor 2, debug 3.

   Chaque changement réaffiche les numéros (comme Ctrl + I).
5. C'est tout : **le choix est retenu** pour les prochains lancements (si macOS ne renumérote pas les écrans).

macOS numérote les écrans lui-même : l'écran principal (celui avec la barre de menus, à choisir dans Réglages Système → Moniteurs) est l'écran 1. L'ordre peut changer quand on rebranche un écran ou l'iPad : dans ce cas, refaire Ctrl + I, Ctrl + D et Ctrl + X.

**Moins de 3 écrans** (ex. : l'iPad n'est pas connecté) : pas d'écran debug; le panneau revient sur l'écran de la chambre avec Ctrl + O (ou F1), comme avant. Le choix retenu pour l'iPad est gardé pour la prochaine fois.

**Les aperçus** (Ctrl + A, ou le bouton dans le panneau) : deux petites caméras copient la `Room Camera` et la `Corridor Camera` et affichent ce que voient les joueurs dans le panneau (l'écran debug, et l'écran de la chambre quand le panneau y est ouvert avec Ctrl + O). Elles font travailler l'ordi un peu plus : les couper (Ctrl + A) si le jeu ralentit. Chaque aperçu prend la forme de l'écran de son joueur (16:9, 16:10, 4:3...), avec des bandes noires dans le panneau si besoin : même cadrage que sur l'écran. Leur taille maximum se règle sur `Jeu → ActiverEcrans → Taille Apercus`. Le choix (oui / non) est retenu. Ils montrent **exactement** ce que les joueurs voient : la caméra du jumpscare quand elle prend l'écran, l'écran titre, l'écran de fin et les étiquettes de Ctrl + I (une copie de chaque est dessinée dans l'aperçu).

> **Si un écran reste noir ou qu'une fenêtre passe derrière les autres :** dans Réglages Système → Bureau et Dock, vérifier que « Les écrans disposent de Spaces distincts » est coché, puis relancer le build.

> **À savoir :** la pièce est filmée par `Room Camera` (dans la scène). `Couloir.fbx` n'importe plus de caméra de Blender (voir section 10).

### Le son : chambre à gauche, corridor à droite

Unity n'accepte qu'**un seul AudioListener** (avec deux, un seul entend). Les deux pièces sont donc séparées par la stéréo :

| Pièce | Sortie de l'ordi | Enceinte |
|---|---|---|
| **Chambre** (visiteur) | **Gauche** | celle de la chambre |
| **Corridor** (locataire) | **Droite** | celle du corridor |
| Les deux (bon code, porte ouverte) | gauche + droite | les deux |

Chaque son a un `SortieSon` qui dit dans quelle pièce on l'entend. Les sons sont en **2D** : la position des objets et des caméras ne change rien. **Sauf ceux du monstre** : ils sortent de lui et baissent quand il s'éloigne de l'œilleton (`SonDuMonstre`, section 4, « Ses sons »), toujours dans l'enceinte de leur pièce. Les fichiers sont importés en **mono** (une seule enceinte par pièce).

Réglages sur `Sons → ReglagesSons` (aussi pendant que le jeu roule) :

| Réglage | Effet |
|---|---|
| Inverser Gauche Droite | On entend la chambre dans le corridor? Cocher (ou inverser les câbles) |
| Volume Chambre / Volume Corridor | Le volume de chaque pièce |
| Muet Chambre / Muet Corridor | Pour les tests : écouter une seule pièce |

Le volume d'**un** son : `Volume` sur son `SortieSon`.

**Les fichiers de Gabriel** vont dans `Assets/Audio` (ses sous-dossiers peuvent rester comme ils sont). Le menu **La Porte → Brancher les sons** les trouve **par leur nom de fichier** :

| Fichier | Quand | Pièce |
|---|---|---|
| `bonne-couleur` | Étape 1 : bonne couleur | Chambre |
| `mauvaise-couleur` | Étape 1 : erreur au 1er choix. C'est le `error2.wav` de Gabriel (décembre) | Chambre |
| `mauvaise-combinaison` | Étape 1 : erreur après au moins une bonne couleur (on perd sa progression). C'est le `error.wav` de Gabriel (décembre), plus fort que les autres feedbacks pour passer par-dessus l'ambiance | Chambre |
| `bonne-combinaison` | Étape 1 : combinaison réussie | Chambre |
| `spark` | Les étincelles de la prise (sonnette, lampe éteinte) | Chambre |
| `lamp-moving` | Chaque coup de heurtoir (la lampe tremble) | Chambre |
| `lamp-on` / `lamp-off` | Interrupteur levé / baissé (la lampe s'allume / s'éteint) | Chambre |
| `lum-corridor-eteint` / `lum-corridor-allume` | Interrupteur levé (le corridor s'assombrit) / baissé (tout se rallume). Plus joués à partir de l'étape 2 : le corridor reste tout allumé | Corridor |
| `vent-tete-tombe` | Étape 2 : **une seule fois**, en même temps que l'animation de la vent (coups, charnière, corde). Pour le décaler : *Decalage Son* sur `Têtes qui tombent` | Corridor |
| `journal-tombe` | Chaque journal qui glisse de l'étagère | Chambre |
| `ambiance-appart` / `ambiance-corridor` | La trame sonore en **2 minutes** : du coup de sonnette à la fin, sans coupure (`AmbianceContinue`, voir plus bas) | Chambre / Corridor |
| `ambiance-appart-tres-long` / `ambiance-corridor-tres-long` | La même trame en **4 minutes** (260 s) : jouée à la place quand l'opérateur choisit 4 minutes | Chambre / Corridor |
| `bon-code` / `porte-ouverte` | Étape 3 : bon code au numpad (`bon-code-numpad.wav` de Gabriel, dans `Interactions/Appart/Numpad`) / étape 4 : la porte s'ouvre | Les deux |
| `mauvais-code` | Étape 3 : mauvais code au numpad (`mauvais-code-numpad.wav` de Gabriel) | Chambre |
| `pop-confettis` | Étape 4 : les confettis tombent dans la chambre (`ConfettisFin`, avec le 1er confetti) | Chambre |
| `apparition-monstre` | L'intro du monstre : les lumières se rallument et on le voit (`jumpscare-apparition-monstre.wav` de Gabriel, renommé pour ne pas être pris pour le jumpscare de la fin). *Son Apparition* sur `MonstreDirecteur` | Les deux |
| `concierge-pas-1`, `-2`… | Étape 4 : chaque pas du concierge (voir plus bas) | Corridor |
| `cle-prendre` | Étape 4 : le concierge attrape la clé, puis la glisse dans la fente de la porte (calé sur *Moment Main Sur Cle* / *Moment Main Dans Fente*; les *Avance Son…* = le silence au début du fichier). Aussi au début de l'étape 2 : le monstre prend la clé de la table (menu **Brancher le monstre**) | Corridor (concierge) / Chambre (monstre) |
| `intro-monstre-corridor` / `intro-monstre-chambre` | L'intro du monstre, en même temps que son animation (menu **Brancher le monstre**, section 4) | Corridor / Chambre |
| `jumpscare` | Le jumpscare (temps fini), par le marqueur `son_jumpscare` de l'animation (s'il ne l'a pas lancé, `MonstreDirecteur` le lance). La console / le `Player.log` du build écrit « Son du jumpscare : … joue : True » | Les deux |
| `monstre-pas-N` | Les pas du monstre : les marqueurs `son_pas` de Loïc (pour l'instant, l'intro de la chambre; case *Pas Des Marqueurs De Loic* sur `MonstreDirecteur`), et les Animation Events `Pas` placés à la main sur ses animations (section 4, « Les pas des avancées ») | Là où il est (corridor ou chambre) |
| `jumpscare-monstre-2` | Pas utilisé (une autre version du jumpscare) | — |
| `creepy-1`, `creepy-2`… | Pendant la partie, à des moments au hasard (`SonsCreepy`, voir plus bas) | Chambre **ou** corridor, au hasard |

**Les ambiances** (`AmbianceContinue`, sur `Ambiance chambre` et `Ambiance corridor`) : c'est la **trame sonore** de l'expérience. Elle est **éteinte pendant l'attente des joueurs** et **part au coup de sonnette** (ou quand l'opérateur passe l'écran titre), depuis le début. Deux versions selon la durée choisie dans le panneau debug : **2 minutes** = le son de l'AudioSource (`ambiance-appart` / `ambiance-corridor`, 130 s), **4 minutes** = *Clip Quatre Minutes* (`…-tres-long`, 260 s), branché par **Brancher les sons**. Les fichiers de Gabriel **montent** du début à la fin (presque silencieux au début, forts à la fin). Ils ne sont donc pas faits pour boucler : reprendre au début ferait tomber le son d'un coup (−20 dB → −47 dB, on entendait une coupure vers la fin). Arrivée au bout, l'ambiance reboucle plutôt sur ses **20 dernières secondes**, en fondu enchaîné : elle reste au niveau de la fin aussi longtemps qu'il faut. Elle continue quand l'opérateur change d'étape; quand l'expérience **revient à l'écran titre** (Ctrl + R, la fin, le jumpscare), elle s'éteint en 2 s, puis attend le prochain coup de sonnette pour repartir du début : chaque groupe entend la montée en entier. Réglages sur l'objet : *Secondes De Fin En Boucle* (20 s) et *Duree Fondu* (2 s). Si Gabriel fait un jour une version qui boucle, elle marchera telle quelle.

**Les pas (au hasard, comme dans House Breach).** Chaque pas joue une variante au hasard, avec un pitch (hauteur et vitesse) et un volume au hasard. C'est le script `AudioEvent` de House Breach : le menu crée `Concierge_Pas.asset` et `Monstre_Pas.asset` à côté des fichiers. **Pour régler** : sélectionner l'asset → *Pitch Range* (ex. 0,9 à 1,1) et *Volume Range*. Le menu ne touche plus jamais à ces réglages; il ajoute seulement les nouvelles variantes (`concierge-pas-5`…). Le concierge a un `SonsDePas` : ses pas viennent de **4 Animation Events `Pas`** placés à la main sur le clip *Marche* (`Concierge_Walk.fbx` → onglet Animation → Events), *Detecter Les Pieds* décoché. Pour décaler un pas : déplacer son event, puis **Apply**. La case *Journal* écrit chaque pas dans la Console (diagnostic). Le monstre : pareil, des Animation Events `Pas` sur ses animations dans `Monstre.fbx` (section 4, « Les pas des avancées »).

**Les sons creepy** (`SonsCreepy`, sur `Sons / Corridor (droite) / Sons creepy (au hasard)`) : pendant l'**attente des joueurs (écran titre)** et pendant la partie (jamais pendant l'intro du monstre : un son de l'écran titre est coupé quand elle commence; ni **après le bon code** : à la victoire, un son creepy en cours est coupé, pour ne pas mêler la peur à la fin heureuse), un des fichiers `creepy-N` joue à un moment au hasard, jamais le même deux fois de suite, avec un pitch un peu différent. Réglages : *Attente* (20 à 60 s entre deux sons, comptées à partir de la fin du précédent), *Pitch* (0,9 à 1,05), *Piece Au Hasard* (coché : chambre **ou** corridor au hasard; décoché : la pièce du `SortieSon`), *Journal* (écrit chaque son dans la Console). Le volume : sur le `SortieSon`. Pour en ajouter : `creepy-3.wav` dans `Assets/Audio/Creepy`, puis refaire **Brancher les sons**.

**Le style PS1 des fichiers** : avant de les mettre dans `Assets/Audio`, tous les fichiers de Gabriel passent par `Outils/ps1_crush.py` avec **exactement** ces réglages (ceux de tous les sons du jeu) :

```
python Outils/ps1_crush.py "dossier des sons" --rate 11025 --resample brut
```

Les originaux ne sont pas modifiés : le résultat va dans `<dossier>_PS1`.

**Le volume** : ensuite, `Outils/niveau_sons.py` monte les sons trop faibles pour qu'on les entende par-dessus l'ambiance (un limiteur empêche de saturer; le style PS1 ne change pas). Il modifie les fichiers sur place. Cibles utilisées (sonie RMS 50 ms, en dBFS; ambiance corridor ≈ −13,5, chambre ≈ −17,5) :

| Cible | Sons |
|---|---|
| −9 | `mauvaise-combinaison`, `mauvaise-couleur` (−10, limité par sa crête), `bon-code`, `mauvais-code` (l'ambiance 4 minutes de la chambre monte jusqu'à −11,3 : à −12, ces feedbacks étaient couverts) |
| −8,6 | `apparition-monstre` (limité par sa crête) |
| −12,3 | `pop-confettis` (limité par sa crête) |
| −12 | `bonne-couleur`, `bonne-combinaison`, `cle-prendre`, `creepy-N` |
| −13 | `monstre-pas-N` |
| −14 | `lum-corridor-allume`, `lum-corridor-eteint` |
| −15 | `concierge-pas-N`, `lamp-on`, `lamp-off`, `journal-tombe`, `intro-monstre-*` |

```
python Outils/niveau_sons.py --cible -15 "concierge-pas-1.wav" "concierge-pas-2.wav"
python Outils/niveau_sons.py --mesurer "Assets/Audio"
```

Les noms doivent être uniques dans tout `Assets/Audio` (d'où `concierge-pas-1` et `monstre-pas-1`, et non `pas-1` deux fois).

Un son sans fichier garde son **bip** placeholder. Pour ajouter ou changer un son : mettre le fichier dans `Assets/Audio` **avec ce nom exact**, puis refaire le menu (on peut le refaire sans danger). Le rapport du menu liste aussi les fichiers qu'il ne connaît pas. Deux sons se superposent (deux coups de heurtoir rapides = on entend les deux).

---

## 8. Placeholders de test (à remplacer)

Tout est rangé sous **`Placeholders (à remplacer)`**, pour que le jeu se teste du début à la fin. **Il n'y a plus aucun texte placeholder à l'écran** : le menu **La Porte → Retirer les textes placeholder** supprime « PORTE OUVERTE », l'afficheur du numpad (« CODE FAUX ») et l'ancien journal placeholder (cube + pages), et les retire de l'étape « 4 - Porte ouverte » (annulable avec Ctrl+Z, puis Ctrl+S).

| Ce qui manque | Placeholder | Comment tester |
|---|---|---|
| Sons | Bips générés par le code, seulement pour les sons qui n'ont pas encore de fichier (pour l'instant : bon / mauvais code, porte ouverte). Rangés sous `Sons` par le menu « Brancher les sons » | **B** / **M** au numpad, étape 4 |

### Les têtes

Les 5 têtes sont dans `ReglagesJeu → Tetes` : ce qui les distingue (le nom écrit dans le journal), leur numéro et leur prefab (`Assets/Prefabs/Tetes`). À chaque partie, 3 sont tirées au hasard; les 2 autres ne sont pas créées. Le menu **La Porte → Finaliser les têtes** branche les prefabs et les emplacements (on peut le refaire sans danger).

- **Corde élastique** : chaque tête tombe de son emplacement (objet vide sous `Cinématique des indices / Têtes qui tombent`) et reste **pendue au bout d'une corde** : elle rebondit un peu, puis se balance et se calme.
- **Heurtoir** : chaque coup **pousse les têtes et les fait tourner sur elles-mêmes**, pour que le locataire voie leurs détails.
- **Toujours face à la caméra** : les têtes regardent la caméra du corridor et ne tournent **jamais de plus de 45° de chaque côté** (on ne les voit jamais de dos). Arrivée à 45°, la tête repart un peu dans l'autre sens, puis revient doucement face à la caméra. Réglages sur `TetesQuiTombent` : *Rotation Max* (45°; 180 = aucune limite), *Rappel Vers Camera* (3; 0 = elle reste tournée), *Rebond A La Limite* (0,3).
- **Déplacer un emplacement** = choisir où la corde est attachée. Sélectionner `Têtes qui tombent` pour voir, en jaune, la corde et la tête au repos (en rouge : la tête toucherait le sol, la corde est trop longue).
- Si on saute l'étape, les têtes sont mises directement au bout de leur corde, immobiles.
- **Corde invisible par moments?** Le style PS1 « aimante » les sommets sur une grille grossière (`SampleSceneProfile` → *Precision* → *Geometry* 0,7) : une corde plus fine qu'une case (environ 1,5 cm par mètre de distance) devient plate et disparaît. Le matériau `Assets/Materials/Rope.mat` (cordes des têtes et de la clé) a donc *Precision Geometry Override* = **Disabled** : ne pas le remettre. Si une corde paraît encore trop fine ou pointillée, monter *Epaisseur Corde* sur `TetesQuiTombent` (0,015 m) ou sur la clé.
- **À l'étape « 4 - Porte ouverte »**, les têtes **remontent doucement dans la ventilation**, tirées par leur corde (en ligne droite, sans tourner, l'une après l'autre), puis disparaissent. **Ensuite seulement**, la clé tombe et le concierge arrive. Réglages : *Duree Remontee* (4 s) et *Decalage Remontee* (0,4 s entre deux têtes) sur `TetesQuiTombent`; *Remonter Les Tetes* (décocher = tout apparaît tout de suite) et *Pause Avant La Cle* (0,5 s) sur `4 - Porte ouverte`.

Réglages sur `Têtes qui tombent → TetesQuiTombent` :

| Réglage | Effet |
|---|---|
| Longueur Corde | 1,6 m = la tête pend à hauteur des yeux de la caméra du corridor |
| Raideur | Plus petit = plus élastique (la tête descend plus bas et rebondit plus) |
| Amortissement | Plus grand = moins de rebonds |
| Freinage Balancement / Rotation | Plus grand = la tête se calme plus vite après la chute ou un coup de heurtoir |
| Poussée Heurtoir / Rotation Heurtoir | La force d'un coup de heurtoir (m/s et tours/s). 0 = le heurtoir ne bouge pas les têtes |
| Épaisseur Corde / Materiau Corde | L'apparence de la corde (par défaut `Assets/Resources/CordeTete`) |

### Les journaux

Un journal par tête dans la bibliothèque, avec sur la couverture l'affiche « HELP WANTED » de la tête : un très grand portrait, **sans numéro imprimé** (« APPLICANT REF. No. ____ » est laissé en blanc). Le numéro est griffonné à la main par-dessus le visage, en peinture phosphorescente : invisible à la lumière, il brille en vert quand `Point Light (7)` est éteinte (interrupteur levé), seulement sur les journaux tombés. Dans le noir, la lueur baisse doucement (comme de la vraie peinture phosphorescente) et se recharge à la lumière.

À l'étape 2, **4 journaux** glissent hors de l'étagère et tombent sur la table, couverture en haut (`ReglagesJeu.NombreDeJournauxSurLaTable`) :

- **les 2 bons** : ceux des 2 têtes tombées, **chacun en même temps que sa tête** dans le corridor;
- **2 leurres** : les journaux de 2 autres têtes, tirées au hasard à chaque partie. Chaque leurre tombe en même temps qu'un bon journal (petit écart au hasard, jusqu'à 0,3 s, pour qu'on ne devine pas lequel est le bon).

Chaque journal atterrit sur une des 4 arrivées **au hasard** : leur place ne dit pas lesquels sont les bons. Les visiteurs doivent comparer les visages avec les têtes du corridor. Le 5e journal reste rangé. Si on saute l'étape, les 4 sont posés directement sur la table. La console Unity écrit les leurres de la partie (`[Journaux] Leurres sur la table : ...`).

Les journaux sont **plus grands** que celui du modèle (`Agrandissement` en haut de `Assets/Scripts/Editor/JournauxLaPorte.cs`, 1,35 voulu) : le menu le limite tout seul pour que le journal debout ne touche pas la planche du dessus (environ x1,15 avec l'étagère actuelle : 38,7 cm entre les planches). Sur la table, les journaux sont en 2 rangées de 2, sans se chevaucher : la rangée du haut (plus loin de la caméra) est glissée de côté pour rester sur la table.

Le menu **La Porte → Brancher les journaux** fait tout (on peut le refaire sans danger) :

- crée les matériaux `Assets/Materials/Journal/Journal_<numéro>_<nom>.mat` (copie du matériau de la couverture du journal du décor, avec l'affiche `Assets/Textures/Journal/Affiche_<numéro>_<nom>.png`) et `Journal_tranche.mat` (les côtés, couleur papier);
- range 5 copies du journal du décor (modèle `Couloir`, caché ensuite) à côté de lui sur l'étagère, dans l'ordre de `ReglagesJeu → Tetes`, sous `Journaux qui tombent`;
- crée les 4 `Arrivée journal` sur la table, tournées pour que l'affiche se lise à l'endroit depuis la Room Camera. **Celles qui existent déjà ne bougent pas** : les manquantes sont ajoutées au-dessus des premières (même rotation), glissées de côté juste assez pour rester à 3 cm du bord sans toucher un autre journal ni un objet sur la table (ex. `Key`). Le rapport prévient (⚠) si une arrivée placée à la main fait dépasser son journal de la table ou toucher la clé;
- met le chiffre phosphorescent (`Assets/Textures/Journal/Chiffre_<numéro>_<nom>.png`, blanc sur noir) en texture d'émission de chaque couverture;
- branche l'étape « 2 - Indices » (Au Debut → Lacher, Etat Final → PoserSurLaTable), le corridor (Au Debut et Etat Final → `Lights` → `ToutAllumer`) et la pièce **pendant l'étape seulement** (Au Debut → `Point Light (7)` → `ToutAllumer`, A La Fin → `SuivreInterrupteur`), et désactive le journal placeholder.

Les journaux partent toujours de la place du journal **dans le modèle Couloir** (sur l'étagère), même si le journal du décor a été déplacé dans la scène. Les journaux et les arrivées déjà créés ne sont pas déplacés (on peut les ajuster à la main), sauf si les journaux ne sont plus dans la bibliothèque ou pas à la bonne taille : refaire le menu les range à nouveau et recalcule les arrivées. **Changer un numéro ou une affiche** : regénérer les affiches (`La Porte/Textures/Journal/generer_affiches_phospho.py`), copier `Proposition_phospho/Affiche_*.png` et `Chiffre_*.png` dans `Assets/Textures/Journal`, puis refaire le menu.

- **Déplacer / tourner une arrivée** = choisir où un journal atterrit. La flèche bleue (avant) = le haut de l'affiche. Sélectionner `Journaux qui tombent` pour voir, en jaune, les 4 journaux posés : les rectangles jaunes ne doivent pas se toucher.

Réglages sur `Journaux qui tombent → JournauxQuiTombent` :

| Réglage | Effet |
|---|---|
| Places Au Hasard | Coché (par défaut) : chaque journal reçoit une arrivée au hasard. Décoché : les bons journaux vont sur `Arrivée journal 1` et `2` (ordre de chute), les leurres sur `3` et `4` |
| Ecart Dans La Paire | Le bon journal et son leurre partent chacun avec un retard au hasard, de 0 à ce nombre de secondes (0 = exactement ensemble) |
| En Meme Temps Que Les Tetes | Coché (par défaut) : chaque journal tombe en même temps que sa tête (mêmes délais que `Têtes qui tombent`) |
| Délai Avant Le Premier / Entre Les Journaux | Seulement si la case du dessus est décochée : quand les journaux tombent (secondes après le début de l'étape) |
| Durée Sortie / Distance Sortie / Bascule | Le journal glisse hors de l'étagère en penchant vers la pièce |
| Élan / Gravité | Petit saut vers le haut au départ, puis la chute (plus de gravité = plus rapide) |
| Rebond / Durée Rebond | Le petit rebond sur la table (0 = aucun) |
| Agrandissement | Les journaux qui tombent grossissent un peu pendant la chute (1,15 = 15 % plus grands sur la table). 1 = même taille que sur l'étagère. Trop grand, ils peuvent se toucher sur la table |
| Lumiere Piece | La lumière qui commande les chiffres (vide = `Point Light (7)`, trouvée toute seule) : éteinte = les chiffres brillent |
| Couleur Lueur / Intensite Lueur | Le vert des chiffres et leur force dans le noir |
| Lueur Minimum / Duree Declin / Duree Recharge | Dans le noir, la lueur baisse jusqu'à ce minimum en « Durée Déclin » secondes; à la lumière, elle se recharge en « Durée Recharge » secondes |

### Remplacer un placeholder

- **Têtes et journal** : refaire l'animation dans la Timeline `Assets/Placeholders/Indices.playable` (ou en créer une nouvelle) et l'assigner à l'étape « 2 - Indices ». Comme les têtes changent à chaque partie, **animer 3 emplacements (des objets vides), jamais les têtes elles-mêmes**, puis les mettre dans `TetesQuiTombent → Emplacements`, dans l'ordre de chute. Supprimer les cubes ensuite. Sur le PlayableDirector, décocher *Play On Awake*.
- **Sons** : mettre le fichier dans `Assets/Audio` avec le bon nom (section 7, « Le son ») et refaire **La Porte → Brancher les sons**. Le bip est retiré tout seul.
- **Porte ouverte** : remplacer les objets dans `4 - Porte ouverte → Objets A Afficher` (ou mettre une Timeline de fin dans *Timeline Fin*).

Quand tout est remplacé, supprimer `Placeholders (à remplacer)`, `Assets/Placeholders` et `Assets/Scripts/Placeholders`.

---

## 9. Ajouter une étape

1. Créer un script qui hérite de `Etape` et remplir seulement ce qu'il faut :

```csharp
public class EtapeExemple : Etape
{
    public AudioSource voix;

    protected override void Entrer()             { JouerSon(voix); }
    public override void QuandSonnette()         { Terminer(); }   // → étape suivante
    public override void AppliquerEtatFinal()    { /* état du monde si on saute l'étape */ }
    public override string InfoOperateur()       => "Texte affiché dans le panneau opérateur";
}
```

Aussi disponibles : `Sortir()`, `QuandHeurtoir()`, `QuandInterrupteur(bool allume)`, `QuandCodeNumpad(bool bonCode)`.

2. Créer un GameObject enfant de `Jeu`, à la bonne place, et y mettre le script.

**Règles d'or :**

- Pour attendre, utiliser des **coroutines** (`StartCoroutine`) plutôt que `async` / `Task.Delay`. Elles s'arrêtent toutes seules quand on saute ou recommence une étape.
- Un script qui écoute `Capteurs` s'abonne dans `OnEnable` et se **désabonne dans `OnDisable`**.
- Les animations scriptées (têtes, journal, porte) se font dans une **Timeline**, avec *Play On Awake* décoché. Le système peut alors sauter directement à la fin.

---

## 10. Modifier le décor dans Blender (`Couloir.fbx`)

Fichier Blender : `La Porte/Blender/Blender 5.1.2/Couloir (réparé).blend` (le Journal y est dans le bon format).
Fichier exporté : `Assets/Model/Couloir.fbx`, toujours **le même nom** (on l'écrase : la scène garde ses réglages).

### Avant

- Faire un **commit git** (ou une copie de `Assets/Model/Couloir.fbx`) : on peut toujours revenir en arrière.

### Dans Blender : les règles

| OK | Dangereux pour les objets qui existent déjà |
|---|---|
| Ajouter des objets (portes, meubles…) | **Ctrl+A (appliquer l'échelle ou la rotation)** : c'est ce qui a cassé Fan, Outlet, Alarm… |
| Modifier la forme en Edit Mode (ex. trous dans le corridor) | **Renommer ou supprimer** `Fan`, `Fan_blade`, `Lamp`, `Outlet`, `Corridor`, `Vent_corridor`, `Journal` : Unity y accroche des choses par leur nom |
| Changer un matériau | **Renommer** les matériaux `Light`, `Light 1`, `Light 2`, `Light 3` : les plafonniers ne changeraient plus de couleur |

Déplacer un de ces objets est permis, mais ce qui y est accroché dans Unity bouge avec (Unity le signale, voir plus bas).

### Les réglages d'export (préréglage « La Porte - Couloir »)

**File → Export → FBX (.fbx)**, en haut à droite **Operator Presets → La Porte - Couloir**, puis enregistrer par-dessus `Assets/Model/Couloir.fbx`.

Si le préréglage a disparu (autre ordi, nouvelle version de Blender) : copier `Outils/Blender/La Porte - Couloir.py` dans
`%APPDATA%\Blender Foundation\Blender\5.1\scripts\presets\operator\export_scene.fbx\` (remplacer `5.1` par la version de Blender),
ou cocher à la main les réglages ci-dessous. **Les 3 lignes en gras sont celles qui comptent** : les autres sont les valeurs par défaut.

| Panneau | Réglage | Valeur |
|---|---|---|
| Include | Limit to : Selected Objects / Visible Objects / Active Collection | ☐ / ☐ / ☐ |
| Include | **Object Types** | **Mesh seulement** (pas Empty, Camera, Lamp, Armature, Other) |
| Include | Custom Properties | ☐ |
| Transform | Scale | 1.00 |
| Transform | Apply Scalings | All Local |
| Transform | Forward / Up | -Z Forward / Y Up |
| Transform | Apply Unit | ☑ |
| Transform | Use Space Transform | ☑ |
| Transform | **Apply Transform** | **☑** (marqué « expérimental » : c'est normal) |
| Geometry | Smoothing | Normals Only |
| Geometry | Export Subdivision Surface | ☐ |
| Geometry | **Apply Modifiers** | **☑** |
| Geometry | Loose Edges / Tangent Space / Triangulate Faces | ☐ / ☐ / ☐ |
| Geometry | Vertex Colors | sRGB (Prioritize Active Color ☐) |
| Armature | Primary / Secondary Bone Axis | Y Axis / X Axis |
| Armature | Armature FBXNode Type | Null |
| Armature | Only Deform Bones / Add Leaf Bones | ☐ / ☑ |
| Bake Animation | Bake Animation | ☑ (Key All Bones ☑, NLA Strips ☑, All Actions ☑, Force Start/End Keying ☑, Sampling Rate 1.00, Simplify 1.00) |
| Path Mode | Path Mode / Embed Textures | Auto / ☐ |
| Batch | Batch Mode | Off |

Ces réglages redonnent **exactement** le `Couloir.fbx` d'origine (vérifié objet par objet dans Unity). Avec « Apply Transform » décoché
ou un autre « Apply Scalings », les objets dont l'échelle n'est pas 1 (Fan, Outlet, Alarm, Switch…) changent de taille ou de place dans Unity.

### Dans Unity

1. Cliquer dans Unity : le FBX est importé **et vérifié tout seul** (`Assets/Scripts/Editor/CouloirImport.cs`) :
   - les lumières et caméras de Blender ne sont jamais importées (elles rendaient tout blanc);
   - les objets dont le nom contient « reference » (ex. `Cegep corridor reference`) sont retirés;
   - chaque objet est comparé à la référence `Assets/Model/Detaches/Couloir.reference.json`.
2. **« ✔ Couloir.fbx conforme à la référence »** dans la Console : c'est bon.
3. **Une fenêtre d'avertissement** (objets qui ont bougé, changé d'échelle ou disparu) :
   - pas voulu → presque toujours les réglages d'export : réexporter avec le préréglage;
   - voulu → menu **La Porte → Accepter Couloir.fbx comme référence**.
4. Tester en Play, **Ctrl+S**, commit.

### Si quelque chose semble cassé

Menu **La Porte → Tout rebrancher (après un export du Couloir)** : vérifie le FBX, rouvre la scène **telle qu'enregistrée**
(les changements pas enregistrés sont d'abord copiés dans `Assets/Scenes/Sauvegardes`), remet ce qui manque (caméra de la chambre,
vent animée, étincelles, sons, fil de la lampe…), remesure les journaux, cherche les références cassées. Rapport complet dans la Console.

### L'horloge de la chambre (le temps du monstre)

Une horloge à DEL rouge, comme une vraie : elle montre le temps qui reste avant le jumpscare (**02:00 → 00:00**, ou **04:00 → 00:00** en 4 minutes). Dans Blender, on fait **seulement le boîtier** : les chiffres sont dessinés par Unity (`HorlogeCompteARebours`, 7 segments rouges émissifs, aucune image).

**Dans Blender** (`Couloir (réparé).blend`, après un commit) :

1. **Le mur** : clic sur `Camera Room` → **Ctrl+Numpad 0** (la vue du visiteur). La mettre **près de la caméra** : c'est un œilleton très grand angle (125° en hauteur), au centre tout paraît petit. Largeur de l'horloge ≈ **0,55 × sa distance à la caméra** (à 1 m : 55 cm; à 2 m : 1,1 m). Pas sur la porte de la chambre (elle s'ouvre pendant l'intro).
2. **Le cadre** : Shift+A → Mesh → Cube. N → Item → Dimensions **0,50 × 0,05 × 0,22 m** (le 0,05 = l'épaisseur, sur l'axe qui va dans le mur). Le coller au mur. **Ctrl+A → Scale** (seulement sur l'horloge). F2 → **`Horloge_Cadre`**. Coins arrondis : modificateur **Bevel**, 0,015 m, 3 segments (ne pas l'appliquer).
3. **L'écran** : cadre sélectionné, **Shift+D** puis **Esc**. Enlever le Bevel de la copie. Dimensions **0,44 × 0,01 × 0,16 m**. L'avancer pour qu'il **dépasse d'environ 3 mm** devant le cadre (vue de côté : Numpad 1 ou 3). **Ctrl+A → Scale**. F2 → **`Horloge_Ecran`**. Un **plan** marche aussi (ex. dans un creux à l'avant du cadre) : les chiffres se posent dessus, du côté de la caméra de la chambre.
4. **Pas de chiffres.** Matériaux : n'importe lesquels (Unity les remplace). Les deux noms ne doivent plus changer.
5. Exporter avec le préréglage **La Porte - Couloir** (plus haut). La Console de Unity dit « ℹ 2 nouvel(s) objet(s) » : c'est normal.

**Dans Unity** : menu **La Porte → Brancher l'horloge**, puis **Ctrl+S**. Le menu met des matériaux PSX (`Assets/Materials/Horloge` : cadre gris clair, écran noir, chiffres rouges émissifs), ajoute `HorlogeCompteARebours` sur l'écran, et **mesure si l'horloge se lit** dans la vue de la chambre : 8 % de la largeur de l'écran et plus = bien lisible; moins de 5 % = trop petite (la rapprocher ou l'agrandir dans Blender, réexporter, refaire le menu).

Ce qu'elle affiche :

- avant que le monstre commence (écran titre, intro) : **02:00** ou **04:00** (la durée choisie dans le panneau), fixe;
- pendant ses avancées : le compte à rebours, les deux points clignotent;
- victoire : elle s'arrête sur le temps qui restait et **clignote** (tout l'affichage, 2 fois par seconde : *Clignoter A La Victoire*, *Vitesse Clignotement*), jusqu'à l'écran de fin; temps fini : **00:00**;
- changement d'étape par l'opérateur : elle reprend au bon temps (comme le monstre).

Réglages sur `Horloge_Ecran → HorlogeCompteARebours` (aussi pendant le Play) : *Couleur*, *Intensite Lueur* (la force du rouge émissif), *Segments Eteints* (0 = invisibles, 0,1 = on les devine), *Marge*, *Epaisseur*, *Largeur Chiffre*, *Inclinaison* (chiffres penchés), *Zero Devant* (02:00 ou « 2:00 »), *Deux Points Clignotent*. Les chiffres suivent la taille de l'écran noir.

### L'horloge du corridor (le même temps, pour le locataire)

Une 2e horloge, **le même compte à rebours** que celle de la chambre, pour que le locataire voie aussi le temps qui reste. Elle est fixée au **mur de gauche du corridor** par un support (comme une horloge de corridor d'école), **au-dessus des portes**, et **tournée vers la caméra du corridor** (sinon on la verrait de côté).

Elle est **dans la scène** : l'objet `Horloge du corridor` (des cubes, avec les matériaux de l'horloge de la chambre; pas de Blender). Elle est à **2,4 m devant la caméra**, juste sous le plafond (de 2,37 m à 2,71 m du sol : au-dessus des cadres de porte, qui montent à 2,36 m), décollée du mur par un bras (`Horloge_Corridor_Plaque` et `Horloge_Corridor_Bras`).

- **La déplacer ou l'agrandir** : bouger ou *Scale* l'objet `Horloge du corridor` (tout suit). Si on la déplace le long du mur, la retourner vers la caméra (rotation Y) et vérifier que le bras touche encore le mur.
- La caméra du corridor est encore plus grand angle (135° en hauteur) que celle de la chambre : à 2,4 m, l'horloge fait environ 3,5 % de la largeur de l'écran.
- Ses chiffres : `Horloge_Corridor_Ecran → HorlogeCompteARebours`, mêmes réglages que celle de la chambre. *Camera Qui Regarde* = `Corridor Camera` (les chiffres vont de son côté). Ils apparaissent seulement en Play.

### Ce qui ne dépend plus de Blender

- **Les 5 journaux qui tombent** utilisent leur propre maillage (`Assets/Model/Detaches/Journal.asset`) : modifier le Journal dans Blender ne les change pas.
- **La caméra de la chambre** est `Room Camera`, dans la scène (plus la caméra de Blender).
- **La vent animée** a son propre fichier (`Vent_corridor.fbx`) et son menu (**La Porte → Brancher la vent animée**).
- Ne pas relancer **La Porte → Brancher les journaux** sans raison : il recalcule la place des journaux à partir du Journal de Blender.

### Les livres de couleur (une texture, plusieurs couleurs)

`Assets/Textures/Livre/Livre_generique.png` est une couverture de livre dépliée (4e de couverture à gauche, dos au milieu, couverture à droite), en **gris clair**, sans dessin ni étiquette. C'est la couleur du matériau qui donne la couleur du livre : couleur du livre = **Main Color × texture**. `Livre_generique_orne.png` est pareille, avec des cadres à fleurs sur la couverture.

1. Dans Blender, déplier (UV) le livre sur l'image : la même place que `Livre_original.png` (516 × 516 pixels, fond transparent).
2. Dans Unity, créer un matériau avec le shader **PSXLit** (comme les autres) : **Main Tex** = `Livre_generique`, **Main Color** = la couleur du livre.
3. Une couleur = un matériau : dupliquer le matériau (Ctrl+D) et changer seulement **Main Color**.

La texture vient de `La Porte/Textures/Livre/generer_livre_generique.py` (à partir de `Livre_original.png`; `Apercu_teintes.png` montre quelques couleurs).

---

## 11. Ce qui reste à décider ou à faire

- [ ] **TD** : envoyer l'interrupteur sur `/switch` (sinon, utiliser la touche **L**).
- [ ] **TD** : recevoir le code de la partie sur `/code_attendu`, le comparer à ce qui est tapé, et envoyer `/code` **en continu** (0 / 1 / -1).
- [x] L'envoi vers TD (`/code_attendu`) : plus rien à brancher, Unity trouve l'IP de TD toute seule et envoie au port 7001 (section 5).
- [ ] **TD** : un OSC In DAT sur le port **7001** pour recevoir `/code_attendu`.
- [x] Le **nombre de couleurs** : 3 (Bleu, Rouge, Vert), dans un ordre au hasard à chaque partie, sur light 3, light 2, light 1 (de la plus proche à la plus loin de la caméra du corridor).
- [ ] **Arduino** : passer `colors[]` à 3 couleurs (Bleu, Rouge, Vert, dans cet ordre) et le `% 5` de `ChangeLED()` à `% 3` dans `arduino_colors.ino`, puis téléverser. Tant que l'Arduino a 5 couleurs, la lampe de Unity ne suit plus la LED quand elle passe au jaune ou au mauve.
- [ ] Ce qui se passe quand le visiteur se **trompe de couleur** (pour l'instant : 3 clignotements et on recommence au début de la combinaison).
- [x] Modéliser les **têtes** (3 tombent au hasard à la place des cubes).
- [x] Le **journal** : une affiche par tête, les journaux des têtes tombées tombent sur la table (menu **La Porte → Brancher les journaux**, section 8).
- [x] L'interrupteur et les journaux : remplace l'idée « page floue A / B » (`JournalPersonnages`, plus utilisé) par les chiffres phosphorescents (lumière = visages, noir = numéros).
- [ ] La **porte qui s'ouvre**.
- [x] Le **monstre** de Loïc : intro avec coupure de courant, une avancée toutes les 30 s (60 s en 4 minutes), disparition à la victoire, jumpscare quand le temps est fini (section 4, « Le monstre »).
- [ ] **Loïc** : la texture du monstre (`Monstre.png`). Pour l'instant il est gris.
- [x] Les **sons** de Gabriel : branchés (menu **La Porte → Brancher les sons**, section 7).
- [ ] **Gabriel** : les sons qui manquent, `bon-code`, `mauvais-code`, `porte-ouverte` (et, si on veut, la poignée et la corde des têtes).
- [x] La caméra de la pièce : `Room Camera` (dans la scène), avec les réglages de l'ancienne `Camera Room` de Blender (section 10).
- [ ] Une **serrure électrique**? Si oui, donner l'adresse OSC.
- [x] L'**écran titre** (logo qui bat, interrupteur + sonnette ensemble pour commencer, fondu sur les deux écrans).
- [ ] Le **logo** : le mettre dans `Assets/Resources/Logo.png` (pour l'instant, l'écran titre affiche « LA PORTE » en texte).
- [x] **3 écrans** : chambre, corridor et debug (l'iPad), le panneau toujours ouvert sur le debug, les écrans choisis avec Ctrl + I / D / X et retenus (section 7). Tout se fait au clavier de l'iPad (control), sans touches F.
- [ ] Tester les **3 écrans sur le Mac de l'exposition** (build, MacBook fermé, iPad en Sidecar) : section 7, « Installer les 3 écrans ».

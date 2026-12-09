using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Panneau pour l'opérateur, hors de la porte. Invisible pour le public.
///
/// Il est affiché à deux endroits :
///   • l'écran DEBUG (l'iPad) : TOUJOURS, sans rien faire (voir ActiverEcrans);
///   • l'écran de la CHAMBRE : seulement avec Ctrl+O / F1 (secours si l'iPad lâche, ou s'il n'y a pas d'écran debug).
///
/// Deux claviers : celui de l'iPad (Magic Keyboard en Sidecar : PAS de touches F, PAS de Page Up / Down,
/// et Cmd est gardé par l'iPad) → tout se fait avec CONTROL. Les touches F marchent encore sur un clavier de Mac.
///
///   Clavier iPad   Clavier Mac
///   Ctrl + N       Page Down   étape suivante (force la réussite de l'étape actuelle)
///   Ctrl + P       Page Up     étape précédente
///   Ctrl + E       F5          rejouer l'étape actuelle depuis son début
///   Ctrl + R       Ctrl + R    recommencer toute l'expérience
///   Ctrl + O       F1          panneau sur l'écran de la chambre : ouvrir / fermer
///   Ctrl + T       F9          la liste de TOUTES les touches (aussi le bouton en haut à droite; Échap la ferme)
///   Ctrl + Q       Ctrl + Q    QUITTER le jeu (appuyer 2 fois en moins de 3 s; dans l'éditeur : arrête le Play)
///   Ctrl + M       F7          le monstre avance tout de suite (avant l'intro : l'intro tout de suite)
///   Ctrl + J       F8          temps fini tout de suite : jumpscare, puis on recommence
///
/// La souris est TOUJOURS visible (aussi dans le build), pour cliquer sur le panneau avec le trackpad de l'iPad.
///
/// Les écrans (voir ActiverEcrans) :
///   Ctrl + I  (F2)  identifier · Ctrl + X  (F3)  chambre ↔ corridor · Ctrl + D  (F4)  debug → écran suivant
///   Ctrl + A  (F6)  aperçus    · Ctrl + 0  écrans par défaut
///
/// Simuler les capteurs (panneau ouvert OU fermé, SANS control) :
///   S sonnette · H heurtoir · L interrupteur · ← → poignée · B bon code · M mauvais code
/// Pour l'exposition, décocher « Simulation Clavier » si le clavier est à portée du public.
///
/// Le panneau est fait de Canvas (comme l'écran titre) : Unity ne dessine « OnGUI » que sur l'écran principal
/// de macOS, alors qu'un Canvas peut aller sur n'importe quel écran.
/// </summary>
public class PanneauOperateur : MonoBehaviour
{
    [Tooltip("Permet de simuler les capteurs avec le clavier (S, H, L, flèches, B, M), que le panneau soit ouvert ou non.\n" +
             "Décocher pour l'exposition si le clavier est à portée du public.")]
    public bool simulationClavier = true;

    [Tooltip("Vitesse de la poignée simulée avec les flèches ← →.")]
    public float vitessePoignee = 1.5f;

    [Tooltip("De combien un clic sur « ← » ou « → » (dans le panneau) tourne la poignée. La poignée va de -1 à 1.")]
    public float pasPoignee = 0.25f;

    static bool ouvert;   // « static » : le panneau de la chambre (Ctrl+O / F1) reste ouvert quand la scène se recharge
    static bool touchesVisibles;   // la liste de toutes les touches (Ctrl+T / F9, ou le bouton « Toutes les touches »)

    /// <summary>true quand le panneau est ouvert sur l'écran de la chambre (Ctrl+O / F1) : ActiverEcrans allume alors les aperçus.</summary>
    public static bool OuvertSurLaChambre => ouvert;
    static float heureDemandeQuitter = -100f;   // Ctrl+Q / bouton Quitter : il faut confirmer dans les 3 s
    const float DelaiConfirmerQuitter = 3f;
    static Font police;

    VuePanneau vueDebug;   // l'écran debug (iPad) : toujours affiché
    VuePanneau vueF1;      // l'écran de la chambre : seulement avec Ctrl+O (ou F1)


    // ======================= CLAVIER =======================

    void Start()
    {
        GestionnaireEtapes jeu = GestionnaireEtapes.Instance;
        if (jeu != null && jeu.Etapes != null) Construire(jeu);
    }

    void Update()
    {
        // La souris toujours visible et libre (rien d'autre dans le projet ne la cache).
        if (!Cursor.visible) Cursor.visible = true;
        if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;

        Keyboard clavier = Keyboard.current;
        GestionnaireEtapes jeu = GestionnaireEtapes.Instance;
        if (jeu == null) return;

        if (clavier != null) LireClavier(clavier, jeu);
        if (jeu.Etapes != null) MettreAJourVues(jeu);
    }

    void LireClavier(Keyboard clavier, GestionnaireEtapes jeu)
    {
        bool ctrl = clavier.ctrlKey.isPressed;

        // Chaque action : avec Control (clavier de l'iPad) OU sa touche F (clavier du Mac).
        if (Appui(clavier, ctrl, Key.O, Key.F1)) ouvert = !ouvert;
        if (Appui(clavier, ctrl, Key.T, Key.F9)) BasculerTouches();
        if (touchesVisibles && clavier.escapeKey.wasPressedThisFrame) touchesVisibles = false;
        if (ctrl && clavier.qKey.wasPressedThisFrame) Quitter();

        if (Appui(clavier, ctrl, Key.N, Key.PageDown)) jeu.Suivante();
        if (Appui(clavier, ctrl, Key.P, Key.PageUp)) jeu.Precedente();
        if (Appui(clavier, ctrl, Key.E, Key.F5)) jeu.RejouerEtape();
        if (ctrl && clavier.rKey.wasPressedThisFrame) jeu.Recommencer();

        // Le monstre (MonstreDirecteur).
        if (Appui(clavier, ctrl, Key.M, Key.F7)) MonstreDirecteur.AvancerMaintenant();
        if (Appui(clavier, ctrl, Key.J, Key.F8)) MonstreDirecteur.TempsFiniMaintenant();

        // Les écrans (ActiverEcrans).
        if (Appui(clavier, ctrl, Key.I, Key.F2)) ActiverEcrans.Identifier();
        if (Appui(clavier, ctrl, Key.X, Key.F3)) ActiverEcrans.EchangerChambreCorridor();
        if (Appui(clavier, ctrl, Key.D, Key.F4)) ActiverEcrans.DebugEcranSuivant();
        if (Appui(clavier, ctrl, Key.A, Key.F6)) ActiverEcrans.BasculerApercus();
        if (ctrl && clavier.digit0Key.wasPressedThisFrame) ActiverEcrans.ParDefaut();

        // Les touches de simulation marchent aussi panneau fermé (pour tester en voyant la scène).
        // Pas quand Control est enfoncé : Ctrl + une lettre est un raccourci de l'opérateur, pas un capteur.
        if (simulationClavier && !ctrl) SimulerCapteurs(clavier);
    }

    /// <summary>Control + la lettre (clavier de l'iPad), ou la touche F seule (clavier du Mac).</summary>
    static bool Appui(Keyboard clavier, bool ctrl, Key lettre, Key toucheMac)
    {
        if (ctrl && clavier[lettre].wasPressedThisFrame) return true;
        return !ctrl && clavier[toucheMac].wasPressedThisFrame;
    }

    /// <summary>Ctrl+Q ou le bouton : la 1re fois, demande de confirmer; la 2e (moins de 3 s après), quitte le jeu.</summary>
    static void Quitter()
    {
        if (!QuitterEnAttente)
        {
            heureDemandeQuitter = Time.unscaledTime;
            Debug.Log("[Panneau] Quitter? Appuyer encore sur Ctrl+Q (ou le bouton) dans les 3 s pour confirmer.");
            return;
        }

        Debug.Log("[Panneau] L'opérateur quitte le jeu.");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;   // dans l'éditeur : arrête le Play
#else
        Application.Quit();
#endif
    }

    /// <summary>true pendant les 3 s où l'opérateur peut confirmer qu'il veut quitter.</summary>
    static bool QuitterEnAttente => Time.unscaledTime - heureDemandeQuitter < DelaiConfirmerQuitter;

    /// <summary>Ctrl+T (F9) ou le bouton « Toutes les touches » : montre / cache la liste, par-dessus le panneau.</summary>
    public static void BasculerTouches()
    {
        touchesVisibles = !touchesVisibles;
        // Sans écran debug, la liste s'affiche sur le panneau de la chambre : on l'ouvre.
        if (touchesVisibles && !ActiverEcrans.DebugDisponible) ouvert = true;
    }

    void SimulerCapteurs(Keyboard clavier)
    {
        if (clavier.sKey.wasPressedThisFrame) Capteurs.DeclencherSonnette();
        if (clavier.hKey.wasPressedThisFrame) Capteurs.DeclencherHeurtoir();
        if (clavier.lKey.wasPressedThisFrame) Capteurs.BasculerInterrupteur();

        float direction = 0f;
        if (clavier.leftArrowKey.isPressed) direction -= 1f;
        if (clavier.rightArrowKey.isPressed) direction += 1f;
        if (direction != 0f)
        {
            Capteurs.ChangerPoignee(Capteurs.AnglePoignee + direction * vitessePoignee * Time.deltaTime);
        }

        if (clavier.bKey.wasPressedThisFrame) Capteurs.EntrerCodeNumpad(true);
        if (clavier.mKey.wasPressedThisFrame) Capteurs.EntrerCodeNumpad(false);
    }


    // ======================= LES DEUX PANNEAUX =======================

    void Construire(GestionnaireEtapes jeu)
    {
        if (police == null) police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        CreerEventSystem();

        vueDebug = new VuePanneau("Panneau opérateur — écran debug (créé par PanneauOperateur)", true, this, jeu);
        vueF1 = new VuePanneau("Panneau opérateur — chambre, Ctrl+O (créé par PanneauOperateur)", false, this, jeu);
    }

    void MettreAJourVues(GestionnaireEtapes jeu)
    {
        if (vueDebug == null) Construire(jeu);

        vueDebug.Montrer(ActiverEcrans.DebugDisponible, ActiverEcrans.Ecran(ActiverEcrans.Role.Debug), jeu);
        vueF1.Montrer(ouvert, ActiverEcrans.Ecran(ActiverEcrans.Role.Chambre), jeu);
    }

    /// <summary>Pour cliquer sur les boutons avec la souris. Les flèches et Entrée ne touchent PAS aux boutons.</summary>
    static void CreerEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;

        var objet = new GameObject("EventSystem (créé par PanneauOperateur)");
        var systeme = objet.AddComponent<EventSystem>();
        systeme.sendNavigationEvents = false;   // ← → servent à la poignée, pas à passer d'un bouton à l'autre
        objet.AddComponent<InputSystemUIInputModule>();
    }


    /// <summary>Un panneau complet, sur un Canvas. Le même contenu que l'ancien panneau F1, plus les écrans et les aperçus.</summary>
    class VuePanneau
    {
        readonly GameObject racine;
        readonly Canvas canvas;
        readonly Text etat, infos, osc, ecrans, interrupteur, poignee, boutonApercus, texteQuitter;
        readonly Button boutonQuitter;
        readonly Text texteDuree, texteDeuxMinutes, texteQuatreMinutes;   // la durée de l'expérience (DureeExperience)
        readonly Button boutonDeuxMinutes, boutonQuatreMinutes;
        readonly List<Button> boutonsEtapes = new List<Button>();
        readonly List<Text> textesEtapes = new List<Text>();
        readonly GameObject zoneApercus;
        readonly RawImage imageChambre, imageCorridor;
        readonly LayoutElement hauteurApercus;   // la rangée des aperçus : sa hauteur suit leur largeur
        readonly Text titreChambre, titreCorridor;
        readonly GameObject zoneTouches;   // la liste de toutes les touches (Ctrl+T)
        readonly Text ecransTouches;
        readonly StringBuilder tampon = new StringBuilder();

        public VuePanneau(string nom, bool opaque, PanneauOperateur panneau, GestionnaireEtapes jeu)
        {
            racine = new GameObject(nom);
            racine.SetActive(false);

            canvas = racine.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2000;   // par-dessus l'écran titre (1000), sous l'identification des écrans (5000)

            // Chaque texte collé sur un pixel entier de l'écran. Sans ça, un texte qui tombe entre deux pixels
            // (agrandissement 1280 × 720 → écran réel pas rond) est dessiné à cheval sur les deux : il a l'air flou.
            canvas.pixelPerfect = true;

            // Tout est placé comme sur un écran de 1280 × 720, puis agrandi pour l'écran réel SANS JAMAIS DÉPASSER (Expand) :
            // sur un écran plus haut (l'iPad), le moniteur OSC prend la place en plus; sur un écran plus large
            // (ex. : une fenêtre Game étirée dans l'éditeur), la colonne de droite s'élargit. Les aperçus restent visibles.
            var echelle = racine.AddComponent<CanvasScaler>();
            echelle.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            echelle.referenceResolution = new Vector2(1280f, 720f);
            echelle.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            racine.AddComponent<GraphicRaycaster>();

            var fond = Creer<Image>("Fond", racine.transform);
            fond.color = opaque ? new Color(0.06f, 0.06f, 0.08f, 1f) : new Color(0.06f, 0.06f, 0.08f, 0.93f);
            Etirer(fond.rectTransform, 0f);

            RectTransform contenu = CreerZone("Contenu", racine.transform);
            Etirer(contenu, 14f);
            var colonnes = contenu.gameObject.AddComponent<HorizontalLayoutGroup>();
            colonnes.spacing = 18f;
            colonnes.childControlWidth = true;
            colonnes.childControlHeight = true;
            colonnes.childForceExpandWidth = false;
            colonnes.childForceExpandHeight = true;

            Transform gauche = Colonne("Gauche", contenu, 430f);
            Transform droite = Colonne("Droite", contenu, -1f);

            // ---------- Colonne de gauche : naviguer dans les étapes, puis les écrans ----------

            Texte(gauche, "<b>LA PORTE — panneau opérateur</b>", 20, 28f);
            Texte(gauche, "Ctrl+N suivante · Ctrl+P précédente · Ctrl+E rejouer · Ctrl+R recommencer\n" +
                          "Ctrl+O panneau chambre · Ctrl+Q quitter · Ctrl+T toutes les touches\n" +
                          "Monstre : Ctrl+M avancer · Ctrl+J temps fini (jumpscare)", 12, 52f);

            Transform ligne = Ligne(gauche, 34f);
            Bouton(ligne, "<< Précédente", () => Jeu()?.Precedente(), out _);
            Bouton(ligne, "Rejouer l'étape", () => Jeu()?.RejouerEtape(), out _);
            Bouton(ligne, "Suivante >>", () => Jeu()?.Suivante(), out _);

            ligne = Ligne(gauche, 34f);
            Bouton(ligne, "RECOMMENCER TOUTE L'EXPÉRIENCE", () => Jeu()?.Recommencer(), out _);

            Texte(gauche, "<b>Aller directement à une étape :</b>", 14, 22f);
            for (int i = 0; i < jeu.Etapes.Count; i++)
            {
                int index = i;   // copie pour le bouton (sinon tous les boutons iraient à la dernière étape)
                ligne = Ligne(gauche, 28f);
                boutonsEtapes.Add(Bouton(ligne, jeu.Etapes[i].Nom, () => Jeu()?.AllerA(index), out Text texteEtape));
                texteEtape.alignment = TextAnchor.MiddleLeft;
                textesEtapes.Add(texteEtape);
            }

            Intervalle(gauche, 8f);
            Texte(gauche, "<b>Écrans</b>", 14, 22f);
            ecrans = Texte(gauche, "", 12, 34f);

            ligne = Ligne(gauche, 36f);   // 36 : assez haut pour un texte sur 2 lignes
            Bouton(ligne, "Identifier (Ctrl+I)", ActiverEcrans.Identifier, out _);
            Bouton(ligne, "Chambre ↔ Corridor (Ctrl+X)", ActiverEcrans.EchangerChambreCorridor, out _);

            ligne = Ligne(gauche, 36f);
            Bouton(ligne, "Debug → écran suivant (Ctrl+D)", ActiverEcrans.DebugEcranSuivant, out _);
            Bouton(ligne, "Par défaut (Ctrl+0)", ActiverEcrans.ParDefaut, out _);

            ligne = Ligne(gauche, 30f);
            Bouton(ligne, "", ActiverEcrans.BasculerApercus, out boutonApercus);

            Ressort(gauche, 8f);   // pousse « Quitter » tout en bas, à l'écart des autres boutons
            ligne = Ligne(gauche, 34f);
            boutonQuitter = Bouton(ligne, "", Quitter, out texteQuitter);
            ColorBlock rouge = boutonQuitter.colors;
            rouge.normalColor = new Color(0.45f, 0.12f, 0.12f, 1f);
            rouge.highlightedColor = new Color(0.60f, 0.16f, 0.16f, 1f);
            rouge.pressedColor = new Color(0.80f, 0.20f, 0.20f, 1f);
            rouge.selectedColor = rouge.normalColor;
            boutonQuitter.colors = rouge;

            // ---------- Colonne de droite : l'étape en cours, les capteurs, l'OSC, les aperçus ----------

            Transform haut = Ligne(droite, 30f);
            etat = Texte(haut, "", 18, 30f);
            etat.alignment = TextAnchor.MiddleLeft;
            etat.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Largeur(Bouton(haut, "Toutes les touches  (Ctrl+T)", BasculerTouches, out _), 230f);
            infos = Texte(droite, "", 14, 110f);

            // La durée de l'expérience (et la trame sonore qui va avec) : se choisit pendant l'attente des joueurs,
            // avant le coup de sonnette. Verrouillée pendant la partie.
            ligne = Ligne(droite, 30f);
            texteDuree = Texte(ligne, "", 14, 30f, 190f);
            texteDuree.alignment = TextAnchor.MiddleLeft;
            boutonDeuxMinutes = Bouton(ligne, "", () => ChoisirDuree(DureeExperience.Courte), out texteDeuxMinutes);
            boutonQuatreMinutes = Bouton(ligne, "", () => ChoisirDuree(DureeExperience.Longue), out texteQuatreMinutes);

            Texte(droite, "<b>Simuler les capteurs :</b>", 14, 22f);

            ligne = Ligne(droite, 30f);
            Bouton(ligne, "Sonnette (S)", Capteurs.DeclencherSonnette, out _);
            Bouton(ligne, "Heurtoir (H)", Capteurs.DeclencherHeurtoir, out _);
            Bouton(ligne, "", Capteurs.BasculerInterrupteur, out interrupteur);

            ligne = Ligne(droite, 30f);
            poignee = Texte(ligne, "", 14, 30f, 190f);
            poignee.alignment = TextAnchor.MiddleLeft;
            Bouton(ligne, "←", () => Capteurs.ChangerPoignee(Capteurs.AnglePoignee - panneau.pasPoignee), out _);
            Bouton(ligne, "Centre", () => Capteurs.ChangerPoignee(0f), out _);
            Bouton(ligne, "→", () => Capteurs.ChangerPoignee(Capteurs.AnglePoignee + panneau.pasPoignee), out _);

            ligne = Ligne(droite, 30f);
            Texte(ligne, "Numpad :", 14, 30f, 190f).alignment = TextAnchor.MiddleLeft;
            Bouton(ligne, "Bon code (B)", () => Capteurs.EntrerCodeNumpad(true), out _);
            Bouton(ligne, "Mauvais code (M)", () => Capteurs.EntrerCodeNumpad(false), out _);

            ligne = Ligne(droite, 30f);
            Texte(ligne, "Test des enceintes :", 14, 30f, 190f).alignment = TextAnchor.MiddleLeft;
            Bouton(ligne, "Bip CHAMBRE", () => ReglagesSons.Tester(Espace.Chambre), out _);
            Bouton(ligne, "Bip CORRIDOR", () => ReglagesSons.Tester(Espace.Corridor), out _);

            osc = Texte(droite, "", 13, -1f);   // prend toute la place qui reste
            LayoutElement placeOsc = osc.GetComponent<LayoutElement>();
            placeOsc.minHeight = placeOsc.preferredHeight = 80f;   // au moins 5 lignes, même avec de grands aperçus

            // Les aperçus en direct, en bas à droite (dans les DEUX panneaux), sur toute la largeur de la colonne.
            RectTransform rangee = Ligne(droite, HauteurMinApercus);
            rangee.GetComponent<HorizontalLayoutGroup>().spacing = 12f;
            imageChambre = Apercu(rangee, out titreChambre);
            imageCorridor = Apercu(rangee, out titreCorridor);
            hauteurApercus = rangee.GetComponent<LayoutElement>();
            zoneApercus = rangee.gameObject;

            // La liste de toutes les touches (Ctrl+T) : créée en dernier, donc dessinée par-dessus tout le reste.
            zoneTouches = ConstruireListeTouches(racine.transform, out ecransTouches);
            zoneTouches.SetActive(false);
        }

        static GestionnaireEtapes Jeu() => GestionnaireEtapes.Instance;

        /// <summary>Un clic sur « 2 minutes » ou « 4 minutes » : le bouton choisi passe au vert tout de suite.</summary>
        void ChoisirDuree(int minutes)
        {
            DureeExperience.Choisir(minutes);
            prochainRemplissage = 0f;
        }

        static readonly Color CouleurChoisie = new Color(0.22f, 0.40f, 0.24f, 1f);   // vert, comme l'étape en cours
        static readonly Color CouleurVerrouillee = new Color(0.13f, 0.13f, 0.15f, 1f);

        /// <summary>
        /// Un bouton de durée : vert = la durée choisie. Pendant la partie, les deux sont verrouillés (pas cliquables).
        /// </summary>
        static void MontrerChoixDuree(Button bouton, Text texte, int minutes, bool modifiable)
        {
            bool choisie = DureeExperience.Minutes == minutes;
            bool cliquable = modifiable && !choisie;
            if (bouton.interactable != cliquable) bouton.interactable = cliquable;

            ColorBlock couleurs = bouton.colors;
            Color inactive = choisie ? CouleurChoisie : CouleurVerrouillee;
            if (couleurs.disabledColor != inactive)
            {
                couleurs.disabledColor = inactive;
                bouton.colors = couleurs;
            }

            Ecrire(texte, choisie ? $"<b>{minutes} minutes</b>  (choisie)"
                                  : modifiable ? $"{minutes} minutes" : $"<color=#777777>{minutes} minutes</color>");
        }

        /// <summary>Affiche (ou cache) le panneau sur un écran, et remet ses textes à jour.</summary>
        public void Montrer(bool visible, int ecran, GestionnaireEtapes jeu)
        {
            if (visible && canvas.targetDisplay != ecran) canvas.targetDisplay = ecran;
            bool vientDApparaitre = visible && !racine.activeSelf;
            if (racine.activeSelf != visible) racine.SetActive(visible);
            if (!visible) return;

            // La liste des touches (Ctrl+T) : tout de suite.
            if (zoneTouches.activeSelf != touchesVisibles) zoneTouches.SetActive(touchesVisibles);

            // Les textes : 5 fois par seconde, pas à chaque image. Les refaire 60 fois par seconde créait de la mémoire
            // à jeter en continu, et Unity faisait régulièrement une pause pour la ramasser (petites saccades).
            if (vientDApparaitre || Time.unscaledTime >= prochainRemplissage)
            {
                prochainRemplissage = Time.unscaledTime + 0.2f;
                Remplir(jeu);
            }
        }

        float prochainRemplissage;

        void Remplir(GestionnaireEtapes jeu)
        {
            // L'étape en cours.
            Etape etape = jeu.EtapeActuelle;
            if (etape != null)
            {
                Ecrire(etat, $"<b>Étape en cours : {etape.Nom}</b>   ({etape.TempsDansEtape:0} s)");

                tampon.Clear();
                if (!string.IsNullOrEmpty(etape.note)) tampon.Append("<i>").Append(etape.note).Append("</i>\n");
                tampon.Append(etape.InfoOperateur());
                string monstre = MonstreDirecteur.InfoOperateur();
                if (!string.IsNullOrEmpty(monstre)) tampon.Append("\n\n").Append(monstre);
                Ecrire(infos, tampon.ToString());
            }

            // La liste des étapes : l'étape en cours est grisée (en vert).
            for (int i = 0; i < boutonsEtapes.Count && i < jeu.Etapes.Count; i++)
            {
                bool actuelle = i == jeu.IndexActuel;
                Ecrire(textesEtapes[i], actuelle ? $"  >  {jeu.Etapes[i].Nom}   (en cours)" : $"      {jeu.Etapes[i].Nom}");
                if (boutonsEtapes[i].interactable == actuelle) boutonsEtapes[i].interactable = !actuelle;
            }

            // La durée de l'expérience : modifiable seulement pendant l'attente des joueurs (écran titre).
            bool dureeModifiable = DureeExperience.Modifiable;
            Ecrire(texteDuree, dureeModifiable ? "<b>Durée de l'expérience :</b>" : "Durée (verrouillée) :");
            MontrerChoixDuree(boutonDeuxMinutes, texteDeuxMinutes, DureeExperience.Courte, dureeModifiable);
            MontrerChoixDuree(boutonQuatreMinutes, texteQuatreMinutes, DureeExperience.Longue, dureeModifiable);

            // Les capteurs.
            string modeInterrupteur = Capteurs.InterrupteurAllume ? "mode COULEURS" : "mode lumières";
            Ecrire(interrupteur, $"Interrupteur (L) : {modeInterrupteur}");
            Ecrire(poignee, $"Poignée (← →) : {Capteurs.AnglePoignee:0.00}");

            // Le moniteur OSC.
            tampon.Clear();
            tampon.Append("<b>Moniteur OSC</b>\n").Append(Capteurs.TexteConnexion).Append("\n");
            if (Capteurs.DerniersMessages.Count == 0)
            {
                tampon.Append("<color=#ff7070>Aucun message OSC reçu. Vérifier que TouchDesigner roule, " +
                              "et qu'il envoie vers la bonne IP et le bon port.</color>");
            }
            else
            {
                foreach (var paire in Capteurs.DerniersMessages)
                {
                    float ilYA = Time.time - paire.Value.heure;
                    string couleur = ilYA < 2f ? "#70ff70" : "#aaaaaa";   // vert = reçu récemment
                    string de = string.IsNullOrEmpty(paire.Value.ip) ? "" : $"   de {paire.Value.ip}";
                    tampon.Append($"<color={couleur}>{paire.Key}   =   {paire.Value.valeur}      (il y a {ilYA:0.0} s{de})</color>\n");
                }
            }
            Ecrire(osc, tampon.ToString());

            // Quitter : le bouton demande de confirmer pendant 3 s.
            Ecrire(texteQuitter, QuitterEnAttente
                ? "<b>Confirmer : cliquer encore (ou Ctrl+Q) pour QUITTER</b>"
                : "QUITTER LE JEU  (Ctrl+Q, 2 fois)");

            // La liste de toutes les touches (Ctrl+T), par-dessus le panneau : les écrans en ce moment.
            if (touchesVisibles) Ecrire(ecransTouches, "<b>Les écrans en ce moment :</b>   " + ActiverEcrans.Description().Replace("\n", "   "));

            // Les écrans et les aperçus.
            Ecrire(ecrans, ActiverEcrans.Description());
            Ecrire(boutonApercus, $"Aperçus de la chambre et du corridor : {(ActiverEcrans.Apercus ? "OUI" : "NON")}  (Ctrl+A)");

            if (zoneApercus != null)
            {
                bool afficher = ActiverEcrans.Apercus;
                if (zoneApercus.activeSelf != afficher) zoneApercus.SetActive(afficher);
                if (afficher)
                {
                    Montrer(imageChambre, ActiverEcrans.Apercu(ActiverEcrans.Role.Chambre));
                    Montrer(imageCorridor, ActiverEcrans.Apercu(ActiverEcrans.Role.Corridor));
                    AjusterHauteurApercus();
                    Ecrire(titreChambre, $"Chambre (visiteur) — écran {ActiverEcrans.Ecran(ActiverEcrans.Role.Chambre) + 1}");
                    Ecrire(titreCorridor, $"Corridor (locataire) — écran {ActiverEcrans.Ecran(ActiverEcrans.Role.Corridor) + 1}");
                }
            }
        }

        const float HauteurMinApercus = 228f;   // titre (20) + espace (6) + image (au moins 200)

        /// <summary>
        /// Les aperçus prennent toute la largeur de la colonne. La rangée prend la hauteur qu'il faut pour cette largeur
        /// (selon la forme des écrans), tant qu'il reste de la place dans la colonne (sinon : bandes noires sur les côtés).
        /// L'image ne change PAS de résolution (Taille Apercus, sur ActiverEcrans) : elle est seulement montrée plus grande.
        /// </summary>
        void AjusterHauteurApercus()
        {
            float largeur = ((RectTransform)imageChambre.transform.parent).rect.width;
            if (largeur <= 1f) return;   // pas encore placé

            float ratio = Mathf.Min(Ratio(imageChambre.texture), Ratio(imageCorridor.texture));   // le plus haut des deux
            float hauteur = Mathf.Max(HauteurMinApercus, 26f + largeur / ratio);
            if (Mathf.Abs(hauteurApercus.preferredHeight - hauteur) > 0.5f) hauteurApercus.preferredHeight = hauteur;
        }

        static float Ratio(Texture texture)
        {
            return texture != null && texture.height > 0 ? (float)texture.width / texture.height : 16f / 9f;
        }

        static void Montrer(RawImage image, Texture texture)
        {
            if (image.texture != texture) image.texture = texture;

            // L'image garde la forme de l'écran du joueur (jamais étirée) : bandes noires autour si besoin.
            if (texture != null && texture.height > 0 && image.TryGetComponent(out AspectRatioFitter forme))
            {
                float ratio = (float)texture.width / texture.height;
                if (!Mathf.Approximately(forme.aspectRatio, ratio)) forme.aspectRatio = ratio;
            }
        }

        /// <summary>Change le texte seulement s'il est différent (évite de refaire le texte à chaque image).</summary>
        static void Ecrire(Text texte, string contenu)
        {
            if (texte.text != contenu) texte.text = contenu;
        }

        /// <summary>Un aperçu en direct : un titre et l'image, à la forme de l'écran du joueur (16:9, 16:10, 4:3...).</summary>
        static RawImage Apercu(Transform parent, out Text titre)
        {
            // Les deux aperçus se partagent la largeur à parts ÉGALES (largeur de départ 0, peu importe la longueur du titre).
            RectTransform colonne = Colonne("Aperçu", parent, -1f);
            LayoutElement largeurColonne = colonne.GetComponent<LayoutElement>();
            largeurColonne.minWidth = 0f;
            largeurColonne.preferredWidth = 0f;
            titre = Texte(colonne, "", 13, 20f);

            // Le cadre : tout le reste de la colonne. Noir : les bandes autour d'un écran d'une autre forme.
            var cadre = Creer<Image>("Cadre", colonne);
            cadre.color = Color.black;
            cadre.raycastTarget = false;
            var taille = cadre.gameObject.AddComponent<LayoutElement>();
            taille.minHeight = 200f;
            taille.preferredHeight = 200f;
            taille.flexibleHeight = 1f;

            // L'image, la plus grande possible dans le cadre SANS être déformée (Montrer lui donne la forme de l'écran).
            var image = Creer<RawImage>("Image", cadre.transform);
            image.color = Color.white;
            image.raycastTarget = false;
            var forme = image.gameObject.AddComponent<AspectRatioFitter>();
            forme.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            forme.aspectRatio = 16f / 9f;
            return image;
        }

        /// <summary>
        /// La liste de toutes les touches (Ctrl+T / F9, ou le bouton « Toutes les touches »), par-dessus tout le panneau.
        /// À GARDER À JOUR avec LireClavier() et SimulerCapteurs() ci-dessus (et le guide, section 6).
        /// </summary>
        static GameObject ConstruireListeTouches(Transform parent, out Text ecransMaintenant)
        {
            var fond = Creer<Image>("Toutes les touches (Ctrl+T)", parent);
            fond.color = new Color(0.04f, 0.04f, 0.06f, 1f);   // opaque, et bloque aussi les clics vers les boutons du panneau dessous
            Etirer(fond.rectTransform, 0f);

            RectTransform contenu = CreerZone("Contenu", fond.transform);
            Etirer(contenu, 18f);
            var vertical = contenu.gameObject.AddComponent<VerticalLayoutGroup>();
            vertical.spacing = 8f;
            vertical.childControlWidth = true;
            vertical.childControlHeight = true;
            vertical.childForceExpandWidth = true;
            vertical.childForceExpandHeight = false;

            RectTransform haut = Ligne(contenu, 34f);
            Text titre = Texte(haut, "<b>TOUTES LES TOUCHES</b>", 22, 34f);
            titre.alignment = TextAnchor.MiddleLeft;
            titre.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Largeur(Bouton(haut, "Fermer  (Ctrl+T ou Échap)", BasculerTouches, out _), 240f);

            Texte(contenu, "<b>Ctrl + une lettre</b> : le clavier de l'iPad (pas de touches F sur le Magic Keyboard).   " +
                           "<color=#8c8c8c>En gris : la même chose sur le clavier du Mac.</color>   Dans l'éditeur, les deux marchent.", 14, 20f);

            RectTransform deux = CreerZone("Deux colonnes", contenu);
            var horizontal = deux.gameObject.AddComponent<HorizontalLayoutGroup>();
            horizontal.spacing = 40f;
            horizontal.childControlWidth = true;
            horizontal.childControlHeight = true;
            horizontal.childForceExpandWidth = true;
            horizontal.childForceExpandHeight = true;
            deux.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            Transform gauche = Colonne("Gauche", deux, -1f);
            TitreListe(gauche, "Les étapes");
            Touche(gauche, "Ctrl+N", "PgDn", "Étape suivante (réussit l'étape en cours)");
            Touche(gauche, "Ctrl+P", "PgUp", "Étape précédente");
            Touche(gauche, "Ctrl+E", "F5", "Rejouer l'étape en cours depuis son début");
            Touche(gauche, "Ctrl+R", "", "Recommencer toute l'expérience (écran titre)");
            TitreListe(gauche, "Le monstre");
            Touche(gauche, "Ctrl+M", "F7", "Il avance tout de suite (avant l'intro : l'intro)");
            Touche(gauche, "Ctrl+J", "F8", "Temps fini : jumpscare, puis on recommence");
            TitreListe(gauche, "Le panneau");
            Touche(gauche, "Ctrl+O", "F1", "Le panneau sur l'écran de la chambre : ouvrir / fermer");
            Touche(gauche, "Ctrl+T", "F9", "Cette liste : ouvrir / fermer (Échap la ferme aussi)");
            Touche(gauche, "Ctrl+Q", "", "Quitter : 2 fois en moins de 3 s (éditeur : arrête le Play)");

            Transform droite = Colonne("Droite", deux, -1f);
            TitreListe(droite, "Les écrans");
            Touche(droite, "Ctrl+I", "F2", "Identifier les écrans (numéro et rôle sur chacun)");
            Touche(droite, "Ctrl+X", "F3", "Échanger chambre ↔ corridor");
            Touche(droite, "Ctrl+D", "F4", "Écran debug → l'écran suivant");
            Touche(droite, "Ctrl+A", "F6", "Aperçus en direct (chambre, corridor) : oui / non");
            Touche(droite, "Ctrl+0", "", "Écrans par défaut : chambre 1, corridor 2, debug 3");
            TitreListe(droite, "Simuler les capteurs   <size=13><color=#8c8c8c>SANS Control · panneau ouvert ou fermé</color></size>");
            Touche(droite, "S", "", "Sonnette");
            Touche(droite, "H", "", "Heurtoir");
            Touche(droite, "L", "", "Interrupteur : mode lumières ↔ mode couleurs");
            Touche(droite, "L puis S", "", "Démarrer depuis l'écran titre (interrupteur + sonnette)");
            Touche(droite, "← →", "", "Poignée (garder la touche enfoncée)");
            Touche(droite, "B", "", "Numpad : bon code");
            Touche(droite, "M", "", "Numpad : mauvais code");

            Texte(contenu, "<color=#8c8c8c>Simuler les capteurs : seulement si « Simulation Clavier » est coché (PanneauOperateur). " +
                           "Pour l'exposition, le décocher si le clavier est à portée du public.</color>", 13, 18f);
            ecransMaintenant = Texte(contenu, "", 14, 20f);
            return fond.gameObject;
        }

        /// <summary>Un titre de la liste des touches.</summary>
        static void TitreListe(Transform colonne, string titre)
        {
            Intervalle(colonne, 4f);
            Texte(colonne, $"<color=#9fd0ff><b>{titre}</b></color>", 17, 26f);
        }

        /// <summary>Une ligne de la liste : la touche de l'iPad (Ctrl + lettre), celle du Mac en gris, puis ce qu'elle fait.</summary>
        static void Touche(Transform colonne, string ipad, string mac, string quoi)
        {
            RectTransform ligne = Ligne(colonne, 28f);
            string touches = $"<color=#ffd27a><b>{ipad}</b></color>";
            if (!string.IsNullOrEmpty(mac)) touches += $"   <color=#8c8c8c>{mac}</color>";
            Texte(ligne, touches, 15, 28f, 150f).alignment = TextAnchor.MiddleLeft;
            Text texte = Texte(ligne, quoi, 15, 28f);
            texte.alignment = TextAnchor.MiddleLeft;
            texte.GetComponent<LayoutElement>().flexibleWidth = 1f;
        }
    }


    // ======================= OUTILS POUR CONSTRUIRE LE PANNEAU =======================

    static T Creer<T>(string nom, Transform parent) where T : Component
    {
        var objet = new GameObject(nom, typeof(RectTransform));
        objet.transform.SetParent(parent, false);
        return objet.AddComponent<T>();
    }

    static RectTransform CreerZone(string nom, Transform parent)
    {
        var objet = new GameObject(nom, typeof(RectTransform));
        objet.transform.SetParent(parent, false);
        return (RectTransform)objet.transform;
    }

    /// <summary>Remplit tout le parent, avec une marge.</summary>
    static void Etirer(RectTransform rect, float marge)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(marge, marge);
        rect.offsetMax = new Vector2(-marge, -marge);
    }

    /// <summary>Une colonne : ses enfants sont placés de haut en bas. Largeur ≤ 0 = prend la place qui reste.</summary>
    static RectTransform Colonne(string nom, Transform parent, float largeur)
    {
        RectTransform zone = CreerZone(nom, parent);
        var groupe = zone.gameObject.AddComponent<VerticalLayoutGroup>();
        groupe.spacing = 6f;
        groupe.childAlignment = TextAnchor.UpperLeft;
        groupe.childControlWidth = true;
        groupe.childControlHeight = true;
        groupe.childForceExpandWidth = true;
        groupe.childForceExpandHeight = false;

        var element = zone.gameObject.AddComponent<LayoutElement>();
        if (largeur > 0f)
        {
            element.minWidth = largeur;
            element.preferredWidth = largeur;
            element.flexibleWidth = 0f;
        }
        else
        {
            element.flexibleWidth = 1f;
        }
        return zone;
    }

    /// <summary>Une ligne : ses enfants sont placés de gauche à droite (les boutons se partagent la largeur).</summary>
    static RectTransform Ligne(Transform parent, float hauteur)
    {
        RectTransform zone = CreerZone("Ligne", parent);
        var groupe = zone.gameObject.AddComponent<HorizontalLayoutGroup>();
        groupe.spacing = 6f;
        groupe.childAlignment = TextAnchor.MiddleLeft;
        groupe.childControlWidth = true;
        groupe.childControlHeight = true;
        groupe.childForceExpandWidth = false;
        groupe.childForceExpandHeight = true;

        // La ligne garde SA hauteur (sinon elle grandirait pour remplir la colonne) : la place en trop va
        // au moniteur OSC (à droite) et à l'espace au-dessus de « Quitter » (à gauche).
        var element = zone.gameObject.AddComponent<LayoutElement>();
        element.minHeight = hauteur;
        element.preferredHeight = hauteur;
        element.flexibleHeight = 0f;
        return zone;
    }

    static void Intervalle(Transform parent, float hauteur)
    {
        var element = CreerZone("Espace", parent).gameObject.AddComponent<LayoutElement>();
        element.minHeight = hauteur;
        element.preferredHeight = hauteur;
    }

    /// <summary>Un espace qui prend toute la hauteur qui reste dans la colonne (au moins « minimum »).</summary>
    static void Ressort(Transform parent, float minimum)
    {
        var element = CreerZone("Espace (flexible)", parent).gameObject.AddComponent<LayoutElement>();
        element.minHeight = minimum;
        element.preferredHeight = minimum;
        element.flexibleHeight = 1f;
    }

    /// <summary>Donne une largeur fixe à un bouton (sinon les boutons d'une ligne se partagent la largeur).</summary>
    static void Largeur(Component element, float largeur)
    {
        var taille = element.GetComponent<LayoutElement>();
        taille.minWidth = largeur;
        taille.preferredWidth = largeur;
        taille.flexibleWidth = 0f;
    }

    /// <summary>Un texte. Hauteur ≤ 0 = prend toute la hauteur qui reste. Largeur ≤ 0 = toute la largeur.</summary>
    static Text Texte(Transform parent, string contenu, int taille, float hauteur, float largeur = -1f)
    {
        var texte = Creer<Text>("Texte", parent);
        texte.font = police;
        texte.text = contenu;
        texte.fontSize = taille;
        texte.color = new Color(0.92f, 0.92f, 0.92f, 1f);
        texte.supportRichText = true;   // permet <b>, <i>, <color=...>
        texte.alignment = TextAnchor.UpperLeft;
        texte.horizontalOverflow = HorizontalWrapMode.Wrap;
        texte.verticalOverflow = VerticalWrapMode.Truncate;
        texte.raycastTarget = false;

        var element = texte.gameObject.AddComponent<LayoutElement>();
        if (hauteur > 0f)
        {
            element.minHeight = hauteur;
            element.preferredHeight = hauteur;
        }
        else
        {
            element.minHeight = 40f;
            element.preferredHeight = 40f;
            element.flexibleHeight = 1f;
        }

        if (largeur > 0f)
        {
            element.minWidth = largeur;
            element.preferredWidth = largeur;
            element.flexibleWidth = 0f;
        }
        return texte;
    }

    static Button Bouton(Transform parent, string etiquette, Action action, out Text texte)
    {
        var image = Creer<Image>("Bouton", parent);
        image.color = Color.white;   // la vraie couleur vient de « couleurs » ci-dessous

        var bouton = image.gameObject.AddComponent<Button>();
        bouton.targetGraphic = image;
        bouton.navigation = new Navigation { mode = Navigation.Mode.None };

        ColorBlock couleurs = bouton.colors;
        couleurs.normalColor = new Color(0.20f, 0.21f, 0.25f, 1f);
        couleurs.highlightedColor = new Color(0.30f, 0.32f, 0.38f, 1f);
        couleurs.pressedColor = new Color(0.45f, 0.47f, 0.55f, 1f);
        couleurs.selectedColor = couleurs.normalColor;
        couleurs.disabledColor = new Color(0.22f, 0.40f, 0.24f, 1f);   // l'étape en cours (bouton inactif) : en vert
        couleurs.colorMultiplier = 1f;
        bouton.colors = couleurs;

        bouton.onClick.AddListener(() =>
        {
            action();
            // Le bouton ne reste pas « sélectionné » : Entrée ou Espace ne le recliquent pas.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        });

        var element = image.gameObject.AddComponent<LayoutElement>();
        element.minWidth = 40f;
        element.flexibleWidth = 1f;

        texte = Creer<Text>("Texte", image.transform);
        texte.font = police;
        texte.text = etiquette;
        texte.fontSize = 14;
        texte.color = Color.white;
        texte.supportRichText = true;
        texte.alignment = TextAnchor.MiddleCenter;
        texte.horizontalOverflow = HorizontalWrapMode.Wrap;
        texte.verticalOverflow = VerticalWrapMode.Truncate;
        texte.raycastTarget = false;
        Etirer(texte.rectTransform, 4f);
        texte.rectTransform.offsetMin = new Vector2(6f, 0f);
        texte.rectTransform.offsetMax = new Vector2(-6f, 0f);

        return bouton;
    }
}

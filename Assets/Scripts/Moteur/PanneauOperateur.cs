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
///   Ctrl + Q       Ctrl + Q    QUITTER le jeu (appuyer 2 fois en moins de 3 s; dans l'éditeur : arrête le Play)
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
        if (ctrl && clavier.qKey.wasPressedThisFrame) Quitter();

        if (Appui(clavier, ctrl, Key.N, Key.PageDown)) jeu.Suivante();
        if (Appui(clavier, ctrl, Key.P, Key.PageUp)) jeu.Precedente();
        if (Appui(clavier, ctrl, Key.E, Key.F5)) jeu.RejouerEtape();
        if (ctrl && clavier.rKey.wasPressedThisFrame) jeu.Recommencer();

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

        vueDebug = new VuePanneau("Panneau opérateur — écran debug (créé par PanneauOperateur)", true, true, this, jeu);
        vueF1 = new VuePanneau("Panneau opérateur — chambre, Ctrl+O (créé par PanneauOperateur)", false, false, this, jeu);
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
        readonly List<Button> boutonsEtapes = new List<Button>();
        readonly List<Text> textesEtapes = new List<Text>();
        readonly GameObject zoneApercus;
        readonly RawImage imageChambre, imageCorridor;
        readonly Text titreChambre, titreCorridor;
        readonly StringBuilder tampon = new StringBuilder();

        public VuePanneau(string nom, bool opaque, bool avecApercus, PanneauOperateur panneau, GestionnaireEtapes jeu)
        {
            racine = new GameObject(nom);
            racine.SetActive(false);

            canvas = racine.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2000;   // par-dessus l'écran titre (1000), sous l'identification des écrans (5000)

            // Tout est placé comme sur un écran de 1280 de large, puis agrandi pour l'écran réel
            // (sur l'iPad, plus haut qu'un écran 16:9 : le moniteur OSC prend la place en plus).
            var echelle = racine.AddComponent<CanvasScaler>();
            echelle.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            echelle.referenceResolution = new Vector2(1280f, 720f);
            echelle.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            echelle.matchWidthOrHeight = 0f;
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
                          "Ctrl+O panneau sur la chambre · Ctrl+Q quitter · (clavier du Mac : PgDn, PgUp, F5, F1)", 12, 36f);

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

            ligne = Ligne(gauche, 30f);
            Bouton(ligne, "Identifier (Ctrl+I)", ActiverEcrans.Identifier, out _);
            Bouton(ligne, "Chambre ↔ Corridor (Ctrl+X)", ActiverEcrans.EchangerChambreCorridor, out _);

            ligne = Ligne(gauche, 30f);
            Bouton(ligne, "Debug → écran suivant (Ctrl+D)", ActiverEcrans.DebugEcranSuivant, out _);
            Bouton(ligne, "Par défaut (Ctrl+0)", ActiverEcrans.ParDefaut, out _);

            ligne = Ligne(gauche, 30f);
            Bouton(ligne, "", ActiverEcrans.BasculerApercus, out boutonApercus);

            Intervalle(gauche, 8f);
            ligne = Ligne(gauche, 34f);
            boutonQuitter = Bouton(ligne, "", Quitter, out texteQuitter);
            ColorBlock rouge = boutonQuitter.colors;
            rouge.normalColor = new Color(0.45f, 0.12f, 0.12f, 1f);
            rouge.highlightedColor = new Color(0.60f, 0.16f, 0.16f, 1f);
            rouge.pressedColor = new Color(0.80f, 0.20f, 0.20f, 1f);
            rouge.selectedColor = rouge.normalColor;
            boutonQuitter.colors = rouge;

            // ---------- Colonne de droite : l'étape en cours, les capteurs, l'OSC, les aperçus ----------

            etat = Texte(droite, "", 18, 28f);
            infos = Texte(droite, "", 14, 110f);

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

            if (avecApercus)
            {
                RectTransform rangee = Ligne(droite, 228f);
                rangee.GetComponent<HorizontalLayoutGroup>().spacing = 12f;
                imageChambre = Apercu(rangee, out titreChambre);
                imageCorridor = Apercu(rangee, out titreCorridor);
                zoneApercus = rangee.gameObject;
            }
        }

        static GestionnaireEtapes Jeu() => GestionnaireEtapes.Instance;

        /// <summary>Affiche (ou cache) le panneau sur un écran, et remet ses textes à jour.</summary>
        public void Montrer(bool visible, int ecran, GestionnaireEtapes jeu)
        {
            if (visible && canvas.targetDisplay != ecran) canvas.targetDisplay = ecran;
            if (racine.activeSelf != visible) racine.SetActive(visible);
            if (visible) Remplir(jeu);
        }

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
                Ecrire(infos, tampon.ToString());
            }

            // La liste des étapes : l'étape en cours est grisée (en vert).
            for (int i = 0; i < boutonsEtapes.Count && i < jeu.Etapes.Count; i++)
            {
                bool actuelle = i == jeu.IndexActuel;
                Ecrire(textesEtapes[i], actuelle ? $"  >  {jeu.Etapes[i].Nom}   (en cours)" : $"      {jeu.Etapes[i].Nom}");
                if (boutonsEtapes[i].interactable == actuelle) boutonsEtapes[i].interactable = !actuelle;
            }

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
                    Ecrire(titreChambre, $"Chambre (visiteur) — écran {ActiverEcrans.Ecran(ActiverEcrans.Role.Chambre) + 1}");
                    Ecrire(titreCorridor, $"Corridor (locataire) — écran {ActiverEcrans.Ecran(ActiverEcrans.Role.Corridor) + 1}");
                }
            }
        }

        static void Montrer(RawImage image, Texture texture)
        {
            if (image.texture != texture) image.texture = texture;
        }

        /// <summary>Change le texte seulement s'il est différent (évite de refaire le texte à chaque image).</summary>
        static void Ecrire(Text texte, string contenu)
        {
            if (texte.text != contenu) texte.text = contenu;
        }

        /// <summary>Un aperçu en direct : un titre et l'image (16:9).</summary>
        static RawImage Apercu(Transform parent, out Text titre)
        {
            Transform colonne = Colonne("Aperçu", parent, 356f);
            titre = Texte(colonne, "", 13, 20f);

            var image = Creer<RawImage>("Image", colonne);
            image.color = Color.white;
            image.raycastTarget = false;
            var taille = image.gameObject.AddComponent<LayoutElement>();
            taille.minHeight = 200f;
            taille.preferredHeight = 200f;
            return image;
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

        var element = zone.gameObject.AddComponent<LayoutElement>();
        element.minHeight = hauteur;
        element.preferredHeight = hauteur;
        return zone;
    }

    static void Intervalle(Transform parent, float hauteur)
    {
        var element = CreerZone("Espace", parent).gameObject.AddComponent<LayoutElement>();
        element.minHeight = hauteur;
        element.preferredHeight = hauteur;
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

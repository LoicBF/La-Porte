using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// L'écran titre, sur LES DEUX écrans des joueurs en même temps (la chambre et le corridor, voir ActiverEcrans) :
/// fond noir, le logo qui bat lentement comme un cœur (boum-boum... boum-boum...) et un petit texte.
///
/// Créé par l'étape « 0 - Attente des joueurs » (EtapeAttente) : on n'a rien à mettre dans la scène.
/// Quand l'expérience démarre, Disparaitre() fait un fondu au noir → scène, puis l'objet se détruit tout seul.
///
/// Le même écran sert d'ÉCRAN DE FIN (créé par l'étape « 4 - Porte ouverte », EtapeFin), avec son propre texte :
/// il arrive en fondu par-dessus la scène, et il reste jusqu'au retour à l'écran titre.
///
/// Tant qu'il existe (fondu compris), les capteurs sont EN PAUSE (Capteurs.EnPause) : rien ne change dans le décor
/// et aucun son d'objet ne joue. Les joueurs découvrent donc la scène dans son état de départ.
///
/// Il n'est jamais sur l'écran debug (l'iPad) lui-même, mais une copie exacte est dessinée dans les aperçus du panneau
/// (ActiverEcrans.MontrerDansApercu) : on y voit ce que les joueurs voient. Si on change les écrans pendant qu'il est
/// affiché (Ctrl+X, Ctrl+D, Ctrl+0), il suit tout seul.
/// </summary>
public class EcranTitre : MonoBehaviour
{
    /// <summary>Les réglages, remplis par EtapeAttente (c'est là qu'on les change, dans l'Inspector).</summary>
    [System.Serializable]
    public class Reglages
    {
        [Tooltip("Le logo (PNG avec transparence de préférence).\n" +
                 "Vide = Assets/Resources/Logo.png s'il existe, sinon le texte « LA PORTE ».")]
        public Texture2D logo;

        [Tooltip("Hauteur du logo, en pourcentage de la hauteur de l'écran.")]
        [Range(5f, 90f)] public float tailleLogo = 45f;

        [Tooltip("Taille de TOUT l'écran (logo + texte). 1 = taille d'origine, 0,7 = 30 % plus petit.\n" +
                 "Le tout reste toujours entièrement visible, même sur un écran moins large que 16:9.")]
        [Range(0.3f, 1f)] public float tailleGlobale = 0.7f;

        [TextArea(2, 4)]
        public string texte = "Appuyez sur l'interrupteur et interagissez avec la sonnette en même temps pour commencer l'expérience";

        [Tooltip("Taille du texte (pour un écran 1080p).")]
        public int tailleTexte = 34;

        public Color couleurTexte = new Color(0.75f, 0.75f, 0.75f, 1f);

        [Header("Battement de cœur")]
        [Tooltip("Battements par minute. 40 = lent et inquiétant, 60 = cœur au repos.")]
        [Range(20f, 120f)] public float battementsParMinute = 40f;

        [Tooltip("De combien le logo grossit à chaque battement (0,08 = 8 %).")]
        [Range(0f, 0.4f)] public float amplitude = 0.08f;

        [Tooltip("Coché : double battement « boum-boum » comme un vrai cœur. Décoché : un seul gonflement doux.")]
        public bool doubleBattement = true;

        [Header("Fondu")]
        [Tooltip("Durée du fondu (secondes) entre cet écran et la scène, sur les deux écrans.")]
        public float dureeFondu = 2.5f;
    }

    /// <summary>true tant que l'écran titre est visible (même pendant le fondu).</summary>
    public static bool EstAffiche { get; private set; }

    Reglages reglages;
    bool sansLogo;          // écran de fin : seulement le texte, au milieu
    // 0 = écran de la chambre, 1 = écran du corridor, 2 et 3 = leurs copies dans les aperçus du panneau debug.
    readonly Canvas[] canvases = new Canvas[4];
    readonly CanvasGroup[] groupes = new CanvasGroup[4];
    readonly RectTransform[] logos = new RectTransform[4];
    readonly Text[] textes = new Text[4];

    float coup;             // petit battement en plus quand un des deux joueurs fait sa part (0 à 1)
    float debutFondu = -1f;
    float debutApparition = -1f;


    // ---------- Utilisé par EtapeAttente (l'écran titre) et EtapeFin (l'écran de fin) ----------

    /// <summary>
    /// Crée l'écran. « enFondu » : il apparaît en fondu par-dessus la scène (l'écran de fin).
    /// « sansLogo » : pas de logo ni de titre, le texte seul au milieu de l'écran (l'écran de fin).
    /// </summary>
    public static EcranTitre Creer(Reglages reglages, string nom = "Écran titre (créé par 0 - Attente des joueurs)",
                                   bool enFondu = false, bool sansLogo = false)
    {
        var objet = new GameObject(nom);
        var ecran = objet.AddComponent<EcranTitre>();
        ecran.reglages = reglages;
        ecran.sansLogo = sansLogo;
        ecran.Construire();
        if (enFondu) ecran.Apparaitre();
        return ecran;
    }

    /// <summary>Fondu de la scène vers cet écran, sur les deux écrans des joueurs.</summary>
    public void Apparaitre()
    {
        debutApparition = Time.unscaledTime;
        foreach (CanvasGroup groupe in groupes)
        {
            if (groupe != null) groupe.alpha = 0f;
        }
    }

    /// <summary>Un battement plus fort, tout de suite : « ça a compté, il manque l'autre joueur ».</summary>
    public void Coup()
    {
        coup = 1f;
    }

    /// <summary>Change le petit texte sur les deux écrans et leurs aperçus (ex. « Mettez l'interrupteur vers le haut »).</summary>
    public void ChangerTexte(string nouveau)
    {
        foreach (Text texte in textes)
        {
            if (texte != null && texte.text != nouveau) texte.text = nouveau;
        }
    }

    /// <summary>Fondu vers la scène sur les deux écrans des joueurs, puis l'écran titre se détruit.</summary>
    public void Disparaitre()
    {
        if (debutFondu < 0f) debutFondu = Time.unscaledTime;
    }


    // ---------- Fonctionnement interne ----------

    void Construire()
    {
        EstAffiche = true;
        Capteurs.MettreEnPause(true);   // les objets ne réagissent plus jusqu'à la fin du fondu

        Texture2D logo = reglages.logo != null ? reglages.logo : Resources.Load<Texture2D>("Logo");
        Font police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // L'écran de la chambre (visiteur) et celui du corridor (locataire).
        for (int ecran = 0; ecran < 2; ecran++)
        {
            var canvasObjet = new GameObject(ecran == 0 ? "Écran de la chambre" : "Écran du corridor");
            canvasObjet.transform.SetParent(transform, false);

            var canvas = canvasObjet.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;   // par-dessus la scène (le panneau opérateur est à 2000)
            canvases[ecran] = canvas;

            var echelle = canvasObjet.AddComponent<CanvasScaler>();
            echelle.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            echelle.referenceResolution = new Vector2(1920f, 1080f);
            echelle.screenMatchMode = CanvasScaler.ScreenMatchMode.Shrink;   // tout reste visible, même sur un écran moins large que 16:9

            groupes[ecran] = canvasObjet.AddComponent<CanvasGroup>();
            groupes[ecran].blocksRaycasts = false;
            groupes[ecran].interactable = false;

            // Fond noir sur tout l'écran.
            var fond = CreerEnfant<Image>("Fond noir", canvasObjet.transform);
            fond.color = Color.black;
            fond.raycastTarget = false;
            Etirer(fond.rectTransform);

            float taille = Mathf.Clamp(reglages.tailleGlobale, 0.3f, 1f);

            // Le logo, au centre. Sur l'écran de fin, il est créé (pour mesurer sa largeur) mais caché :
            // le texte de fin a ainsi EXACTEMENT la même taille et la même largeur que celui de l'écran titre.
            float hauteur = 1080f * reglages.tailleLogo / 100f * taille;
            float largeurLogo;   // largeur VISIBLE du logo : le texte ne la dépasse pas
            float demiLogo;      // du centre du logo au bas de ce qu'on voit
            if (logo != null)
            {
                var image = CreerEnfant<RawImage>("Logo", canvasObjet.transform);
                image.texture = logo;
                image.raycastTarget = false;
                float ratio = logo.height > 0 ? (float)logo.width / logo.height : 1f;
                image.rectTransform.sizeDelta = new Vector2(hauteur * ratio, hauteur);
                logos[ecran] = image.rectTransform;
                largeurLogo = hauteur * ratio;
                demiLogo = hauteur * 0.5f;
            }
            else
            {
                int taillePolice = Mathf.RoundToInt(hauteur * 0.45f);
                var titre = CreerTexte("Logo (texte)", canvasObjet.transform, police, "LA PORTE", taillePolice, Color.white);
                titre.rectTransform.sizeDelta = new Vector2(1800f, hauteur);
                logos[ecran] = titre.rectTransform;
                largeurLogo = titre.preferredWidth > 1f ? Mathf.Min(titre.preferredWidth, 1800f) : taillePolice * 4.8f;
                demiLogo = taillePolice * 0.42f;   // les lettres majuscules (pas toute la boîte du texte)
            }
            if (sansLogo)
            {
                logos[ecran].gameObject.SetActive(false);
                logos[ecran] = null;
            }

            // Le petit texte : même taille de police sur l'écran titre et l'écran de fin, jamais plus large que le logo
            // (il passe à la ligne). Écran titre : JUSTE SOUS le logo. Écran de fin : au milieu de l'écran.
            int tailleTexte = Mathf.Max(8, Mathf.RoundToInt(reglages.tailleTexte * 2.2f * taille));
            var texte = textes[ecran] = CreerTexte("Texte", canvasObjet.transform, police, reglages.texte,
                                                   tailleTexte, reglages.couleurTexte);
            RectTransform zone = texte.rectTransform;
            zone.anchorMin = zone.anchorMax = new Vector2(0.5f, 0.5f);
            float largeurTexte = Mathf.Max(300f, largeurLogo);
            zone.sizeDelta = new Vector2(largeurTexte, 600f);
            float hauteurTexte = Mathf.Clamp(texte.preferredHeight, tailleTexte, 600f);

            if (sansLogo)
            {
                texte.alignment = TextAnchor.MiddleCenter;
                zone.pivot = new Vector2(0.5f, 0.5f);
                zone.anchoredPosition = Vector2.zero;
            }
            else
            {
                float ecart = hauteur * 0.08f;   // entre le bas du logo et le texte (le logo grossit un peu en battant)
                texte.alignment = TextAnchor.UpperCenter;

                // Le logo et le texte forment un bloc, centré sur l'écran.
                float bloc = 2f * demiLogo + ecart + hauteurTexte;
                float yLogo = bloc * 0.5f - demiLogo;
                logos[ecran].anchoredPosition = new Vector2(0f, yLogo);

                zone.pivot = new Vector2(0.5f, 1f);
                zone.anchoredPosition = new Vector2(0f, yLogo - demiLogo - ecart);
            }
        }

        // Les aperçus du panneau debug : une copie EXACTE de chaque écran (même mise en page), dessinée dans l'aperçu.
        // Le battement, les fondus et les changements de texte s'appliquent aux copies comme aux écrans.
        for (int ecran = 0; ecran < 2; ecran++)
        {
            int copie = ecran + 2;
            Canvas canvas = Instantiate(canvases[ecran], transform);
            canvas.name = ecran == 0 ? "Aperçu de la chambre (panneau debug)" : "Aperçu du corridor (panneau debug)";
            canvases[copie] = canvas;
            groupes[copie] = canvas.GetComponent<CanvasGroup>();
            textes[copie] = canvas.transform.Find("Texte").GetComponent<Text>();
            if (logos[ecran] != null) logos[copie] = (RectTransform)canvas.transform.Find(logos[ecran].name);
            ActiverEcrans.MontrerDansApercu(canvas, ecran == 0 ? ActiverEcrans.Role.Chambre : ActiverEcrans.Role.Corridor);
        }

        SuivreEcrans();
        ActiverEcrans.Change += SuivreEcrans;
    }

    /// <summary>Met chaque Canvas sur l'écran de sa pièce (choisi dans ActiverEcrans).</summary>
    void SuivreEcrans()
    {
        if (canvases[0] != null) canvases[0].targetDisplay = ActiverEcrans.Ecran(ActiverEcrans.Role.Chambre);
        if (canvases[1] != null) canvases[1].targetDisplay = ActiverEcrans.Ecran(ActiverEcrans.Role.Corridor);
    }

    void Update()
    {
        // Le battement : la taille du logo suit le rythme d'un cœur.
        float periode = 60f / Mathf.Max(1f, reglages.battementsParMinute);
        float phase = Mathf.Repeat(Time.unscaledTime, periode) / periode;   // de 0 à 1, une fois par battement

        coup = Mathf.MoveTowards(coup, 0f, Time.unscaledDeltaTime / 0.5f);
        float taille = 1f + reglages.amplitude * (Battement(phase) + 0.8f * Bosse(1f - coup, 0.3f, 0.25f));

        foreach (RectTransform logo in logos)
        {
            if (logo != null) logo.localScale = new Vector3(taille, taille, 1f);
        }

        // Le fondu d'apparition (l'écran de fin arrive par-dessus la scène).
        if (debutApparition >= 0f && debutFondu < 0f)
        {
            float t = Mathf.Clamp01((Time.unscaledTime - debutApparition) / Mathf.Max(0.01f, reglages.dureeFondu));
            float alpha = Mathf.SmoothStep(0f, 1f, t);
            foreach (CanvasGroup groupe in groupes)
            {
                if (groupe != null) groupe.alpha = alpha;
            }
            if (t >= 1f) debutApparition = -1f;
        }

        // Le fondu vers la scène.
        if (debutFondu >= 0f)
        {
            float t = Mathf.Clamp01((Time.unscaledTime - debutFondu) / Mathf.Max(0.01f, reglages.dureeFondu));
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
            foreach (CanvasGroup groupe in groupes)
            {
                if (groupe != null) groupe.alpha = alpha;
            }

            if (t >= 1f) Destroy(gameObject);
        }
    }

    void OnDestroy()
    {
        ActiverEcrans.Change -= SuivreEcrans;

        // Fin du fondu (la scène est entièrement visible) ou scène rechargée : les objets réagissent de nouveau.
        EstAffiche = false;
        Capteurs.MettreEnPause(false);
    }

    /// <summary>De 0 à 1 selon la phase du battement (0 à 1).</summary>
    float Battement(float phase)
    {
        if (!reglages.doubleBattement)
        {
            // Un seul gonflement doux, comme une respiration.
            return 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
        }

        // « Boum-boum » : un gros battement, un petit juste après, puis une longue pause.
        return Bosse(phase, 0.10f, 0.055f) + 0.6f * Bosse(phase, 0.27f, 0.06f);
    }

    /// <summary>Une bosse en cloche centrée sur « centre », de largeur « largeur ».</summary>
    static float Bosse(float x, float centre, float largeur)
    {
        float d = (x - centre) / largeur;
        return Mathf.Exp(-d * d);
    }

    static T CreerEnfant<T>(string nom, Transform parent) where T : Component
    {
        var objet = new GameObject(nom, typeof(RectTransform));
        objet.transform.SetParent(parent, false);
        return objet.AddComponent<T>();
    }

    static Text CreerTexte(string nom, Transform parent, Font police, string contenu, int taille, Color couleur)
    {
        var texte = CreerEnfant<Text>(nom, parent);
        texte.font = police;
        texte.text = contenu;
        texte.fontSize = taille;
        texte.color = couleur;
        texte.alignment = TextAnchor.MiddleCenter;
        texte.horizontalOverflow = HorizontalWrapMode.Wrap;
        texte.verticalOverflow = VerticalWrapMode.Overflow;
        texte.raycastTarget = false;
        return texte;
    }

    static void Etirer(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

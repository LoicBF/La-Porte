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
    /// <summary>
    /// L'écran titre AVEC les pastilles des deux joueurs (rempli par EtapeAttente) : leurs noms, les textes possibles,
    /// et la taille et la couleur du logo, du texte et des noms sur cet écran-là.
    /// </summary>
    public class Joueurs
    {
        public string[] etiquettes = { "Vous", "L'autre joueur" };
        /// <summary>Tous les textes que l'écran pourra montrer (ChangerTexte) : la place est réservée pour le plus long.</summary>
        public string[] textesAMesurer;
        public float echelleLogo = 1f;          // le logo, par rapport à « Taille Logo »
        public float echelleTexte = 1f;         // le texte, par rapport à « Taille Texte »
        public float echelleEtiquettes = 0.7f;  // les noms sous les pastilles, par rapport au texte
        public float margeOeillet = -1f;        // remplace « Marge Oeillet » sur cet écran (négatif = celle des réglages)
        public Color couleurTexte = new Color(1f, 0.8f, 0.25f, 1f);
        public Color couleurEtiquettes = Color.white;
    }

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

        [Tooltip("La partie de l'écran qu'on voit à travers l'ŒILLET : un cercle au centre, son diamètre en fraction\n" +
                 "de la hauteur de l'écran (0,5 = la moitié). Le logo et le texte sont réduits pour tenir ENTIÈREMENT dedans.\n" +
                 "Plus petit = texte plus petit. 1 = pas de limite (tout l'écran).")]
        [Range(0.2f, 1f)] public float zoneOeillet = 0.5f;

        [Tooltip("Le vide entre le contenu et le bord du cercle de l'œillet, en fraction du diamètre (0,1 = 10 % de chaque côté).\n" +
                 "Plus grand = tout reste plus loin du bord. Dans l'aperçu, c'est le cercle pâle.")]
        [Range(0f, 0.35f)] public float margeOeillet = 0.1f;

        [Tooltip("La longueur des lignes du texte, en fraction de la largeur utile du cercle (sans la marge).\n" +
                 "Plus petit = lignes plus courtes, le texte passe plus souvent à la ligne. 1 = toute la largeur.")]
        [Range(0.3f, 1f)] public float largeurLignes = 0.8f;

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

        /// <summary>Une copie de ces réglages avec un autre texte (ex. « Vous avez perdu » avec le look de l'écran de fin).</summary>
        public Reglages AvecTexte(string nouveauTexte)
        {
            var copie = (Reglages)MemberwiseClone();
            copie.texte = nouveauTexte;
            return copie;
        }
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

    // Les indicateurs des deux joueurs (écran titre seulement), sous le texte : [écran, 0 = « Vous » / 1 = « L'autre joueur »].
    /// <summary>Les écrans des joueurs, pour ChangerTexte : 0 = la chambre (visiteur), 1 = le corridor (locataire).</summary>
    public const int Chambre = 0, Corridor = 1;
    static readonly Color CouleurPasPret = new Color(0.80f, 0.16f, 0.16f, 1f);
    static readonly Color CouleurPret = new Color(0.20f, 0.90f, 0.35f, 1f);
    Joueurs joueurs;               // null = pas de pastilles (ex. l'écran de fin)
    bool pauseLeJeu = true;        // false = message par-dessus la scène, sans pause (voir Creer)
    readonly Image[,] pastilles = new Image[4, 2];
    readonly Image[,] halos = new Image[4, 2];
    readonly bool[,] prets = new bool[4, 2];
    // La rangée des pastilles de chaque écran, et son écart sous le texte : elle suit la hauteur du texte AFFICHÉ
    // (1 ou 2 lignes), pour ne pas laisser une ligne vide entre la consigne et les pastilles.
    readonly RectTransform[] rangees = new RectTransform[4];
    readonly float[] ecartsJoueurs = new float[4];
    static Sprite disque, disqueDoux;

    float coup;             // petit battement en plus quand un des deux joueurs fait sa part (0 à 1)
    float debutFondu = -1f;
    float debutApparition = -1f;

    // L'aperçu de l'éditeur (hors Play) : un seul écran, dans la vue Game, sans pause ni battement.
    // Sérialisés : ils survivent à une recompilation, pour qu'on puisse toujours retrouver et retirer l'aperçu.
    [SerializeField, HideInInspector] bool apercu;
    [SerializeField, HideInInspector] MonoBehaviour proprietaireApercu;
    Texture2D textureCercle;
    const string PrefixeApercu = "Aperçu de l'écran";


    // ---------- Utilisé par EtapeAttente (l'écran titre) et EtapeFin (l'écran de fin) ----------

    /// <summary>
    /// Crée l'écran. « enFondu » : il apparaît en fondu par-dessus la scène (l'écran de fin).
    /// « sansLogo » : pas de logo ni de titre, le texte seul au milieu de l'écran (l'écran de fin).
    /// « joueurs » : les pastilles des deux joueurs (voir Joueurs) ; null = pas de pastilles.
    /// </summary>
    /// « pauseLeJeu » : false = un simple message par-dessus la scène (ex. « Attendez la clé ») : le jeu n'est PAS mis
    /// en pause et EstAffiche ne change pas.
    public static EcranTitre Creer(Reglages reglages, string nom = "Écran titre (créé par 0 - Attente des joueurs)",
                                   bool enFondu = false, bool sansLogo = false, Joueurs joueurs = null, bool pauseLeJeu = true)
    {
        RetirerLesApercus(null);   // un aperçu de l'éditeur ne doit jamais rester par-dessus le vrai écran
        var objet = new GameObject(nom);
        var ecran = objet.AddComponent<EcranTitre>();
        ecran.reglages = reglages;
        ecran.sansLogo = sansLogo;
        ecran.joueurs = joueurs;
        ecran.pauseLeJeu = pauseLeJeu;
        ecran.Construire();
        if (enFondu) ecran.Apparaitre();
        return ecran;
    }


    // ---------- L'aperçu dans l'éditeur (hors Play) ----------

    /// <summary>
    /// Montre (ou retire) l'aperçu de cet écran dans la vue Game, hors Play. « proprietaire » = le script qui le demande
    /// (ex. l'étape « 0 - Attente des joueurs ») : chacun a son aperçu. « texte » vide = le texte des réglages.
    /// Ne fait rien en Play. L'aperçu n'est jamais enregistré dans la scène.
    /// Filet de sécurité : toutes les 0,25 s, un aperçu dont le propriétaire ne le veut plus est retiré (VerifierLesApercus).
    /// </summary>
    public static void MontrerApercu(MonoBehaviour proprietaire, Reglages reglages, string texte, bool sansLogo, bool afficher,
                                     Joueurs joueurs = null)
    {
        if (proprietaire == null) return;
        RetirerLesApercus(proprietaire);
        if (!afficher || Application.isPlaying || reglages == null) return;

        string avant = reglages.texte;
        if (!string.IsNullOrEmpty(texte)) reglages.texte = texte;
        try
        {
            var objet = new GameObject($"{PrefixeApercu} ({proprietaire.name})") { hideFlags = HideFlags.DontSave };
            var ecran = objet.AddComponent<EcranTitre>();
            ecran.apercu = true;
            ecran.proprietaireApercu = proprietaire;
            ecran.reglages = reglages;
            ecran.sansLogo = sansLogo;
            ecran.joueurs = joueurs;
            ecran.Construire();
            foreach (Transform enfant in objet.GetComponentsInChildren<Transform>(true)) enfant.gameObject.hideFlags = HideFlags.DontSave;
        }
        finally
        {
            reglages.texte = avant;   // le réglage de l'Inspector ne change pas
        }
    }

    /// <summary>Retire les aperçus de l'éditeur (de ce propriétaire, ou tous si null).</summary>
    public static void RetirerLesApercus(MonoBehaviour proprietaire)
    {
        foreach (EcranTitre ecran in Resources.FindObjectsOfTypeAll<EcranTitre>())
        {
            if (!EstUnApercu(ecran)) continue;
            if (proprietaire != null && ecran.proprietaireApercu != proprietaire) continue;
            Detruire(ecran);
        }
    }

    /// <summary>
    /// Un aperçu de l'éditeur ? On le reconnaît à sa case cachée OU à son nom : même un aperçu resté d'une ancienne
    /// version, ou sorti de la scène (scène rechargée), est retrouvé. Le vrai écran du jeu n'a jamais ce nom.
    /// </summary>
    static bool EstUnApercu(EcranTitre ecran)
    {
        if (ecran == null) return false;
#if UNITY_EDITOR
        if (UnityEditor.EditorUtility.IsPersistent(ecran)) return false;   // un fichier du projet, pas un objet de la scène
#endif
        return ecran.apercu || ecran.gameObject.name.StartsWith(PrefixeApercu);
    }

    static void Detruire(EcranTitre ecran)
    {
        if (Application.isPlaying) Destroy(ecran.gameObject);
        else DestroyImmediate(ecran.gameObject);
    }

#if UNITY_EDITOR
    /// <summary>Les aperçus partent avant le Play, et reviennent après (et après une recompilation), si leur case est cochée.</summary>
    [UnityEditor.InitializeOnLoadMethod]
    static void SuivreLeModePlay()
    {
        UnityEditor.EditorApplication.playModeStateChanged += etat =>
        {
            if (etat == UnityEditor.PlayModeStateChange.ExitingEditMode) RetirerLesApercus(null);
            if (etat == UnityEditor.PlayModeStateChange.EnteredEditMode) UnityEditor.EditorApplication.delayCall += RafraichirTousLesApercus;
        };
        UnityEditor.SceneManagement.EditorSceneManager.sceneClosing += (scene, retiree) => RetirerLesApercus(null);
        UnityEditor.SceneManagement.EditorSceneManager.sceneOpened += (scene, mode) => UnityEditor.EditorApplication.delayCall += RafraichirTousLesApercus;
        UnityEditor.EditorApplication.update += VerifierLesApercus;
        UnityEditor.EditorApplication.delayCall += RafraichirTousLesApercus;
    }

    static void RafraichirTousLesApercus()
    {
        if (Application.isPlaying) return;
        RetirerLesApercus(null);   // on repart de zéro : chaque étape remet le sien si sa case est cochée
        foreach (MonoBehaviour script in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (script is IApercuEcranTitre avecApercu) avecApercu.RafraichirApercu();
        }
    }

    static double prochaineVerification;

    /// <summary>
    /// Le filet de sécurité, 4 fois par seconde : un aperçu est retiré si on est en Play, si son étape n'existe plus,
    /// si sa case est décochée, ou s'il est en double. Quoi qu'il arrive, décocher la case le fait partir.
    /// </summary>
    static void VerifierLesApercus()
    {
        double maintenant = UnityEditor.EditorApplication.timeSinceStartup;
        if (maintenant < prochaineVerification) return;
        prochaineVerification = maintenant + 0.25;

        var dejaVus = new System.Collections.Generic.HashSet<MonoBehaviour>();
        foreach (EcranTitre ecran in Resources.FindObjectsOfTypeAll<EcranTitre>())
        {
            if (!EstUnApercu(ecran)) continue;
            MonoBehaviour proprietaire = ecran.proprietaireApercu;
            bool garder = !Application.isPlaying
                          && proprietaire != null
                          && proprietaire is IApercuEcranTitre avecApercu && avecApercu.ApercuVoulu
                          && dejaVus.Add(proprietaire);
            if (!garder) Detruire(ecran);
        }
    }

    [UnityEditor.MenuItem("La Porte/Retirer les aperçus des écrans (titre et fin)")]
    static void RetirerLesApercusDuMenu()
    {
        RetirerLesApercus(null);
        Debug.Log("[La Porte] Aperçus de l'écran titre et de l'écran de fin retirés. Ils reviennent si leur case est encore cochée.");
    }
#endif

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
        for (int i = 0; i < textes.Length; i++) PlacerLesPastilles(i);
    }

    /// <summary>Change le texte d'UN SEUL écran (Chambre = visiteur, Corridor = locataire) et de son aperçu.</summary>
    public void ChangerTexte(int ecran, string nouveau)
    {
        for (int i = ecran; i < textes.Length; i += 2)
        {
            if (textes[i] != null && textes[i].text != nouveau) textes[i].text = nouveau;
            PlacerLesPastilles(i);
        }
    }

    /// <summary>
    /// Les pastilles juste sous le texte affiché : une consigne d'une ligne ne laisse pas la place vide d'une 2e ligne.
    /// Le logo et le texte ne bougent pas (ils sont placés pour le plus long des textes possibles).
    /// </summary>
    void PlacerLesPastilles(int ecran)
    {
        RectTransform rangee = rangees[ecran];
        Text texte = textes[ecran];
        if (rangee == null || texte == null || sansLogo) return;
        float hauteur = Mathf.Max(texte.preferredHeight, texte.fontSize);
        RectTransform zone = texte.rectTransform;
        rangee.anchoredPosition = new Vector2(0f, zone.anchoredPosition.y - hauteur - ecartsJoueurs[ecran]);
    }

    /// <summary>
    /// Les pastilles des deux joueurs : vertes = prêt, rouges = pas encore. Chaque écran montre « Vous » à gauche
    /// et « L'autre joueur » à droite (sur l'écran de la chambre, « Vous » = le visiteur).
    /// </summary>
    public void MontrerJoueurs(bool visiteurPret, bool locatairePret)
    {
        for (int e = 0; e < 4; e++)
        {
            bool chambre = e % 2 == Chambre;
            prets[e, 0] = chambre ? visiteurPret : locatairePret;
            prets[e, 1] = chambre ? locatairePret : visiteurPret;
        }
    }

    /// <summary>Garde seulement UN écran (Chambre ou Corridor) et son aperçu : l'autre joueur continue de voir la scène.</summary>
    public void SeulementSur(int ecran)
    {
        for (int i = 0; i < canvases.Length; i++)
        {
            if (i % 2 == ecran || canvases[i] == null) continue;
            Destroy(canvases[i].gameObject);
            canvases[i] = null;
            groupes[i] = null;
            logos[i] = null;
            textes[i] = null;
        }
    }

    /// <summary>L'ordre d'affichage (1000 par défaut) : plus petit = sous les autres écrans (ex. l'écran de fin).</summary>
    public void Ordre(int ordre)
    {
        foreach (Canvas canvas in canvases)
        {
            if (canvas != null) canvas.sortingOrder = ordre;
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
        if (!apercu && pauseLeJeu)
        {
            EstAffiche = true;
            Capteurs.MettreEnPause(true);   // les objets ne réagissent plus jusqu'à la fin du fondu
        }

        Texture2D logo = reglages.logo != null ? reglages.logo : Resources.Load<Texture2D>("Logo");
        Font police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // L'écran de la chambre (visiteur) et celui du corridor (locataire). L'aperçu : un seul, dans la vue Game.
        for (int ecran = 0; ecran < (apercu ? 1 : 2); ecran++)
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

            // Le logo et le texte sont dans « Contenu », centré : il est réduit d'un coup pour tenir dans l'œillet.
            var contenuObjet = new GameObject("Contenu", typeof(RectTransform));
            contenuObjet.transform.SetParent(canvasObjet.transform, false);
            var contenu = (RectTransform)contenuObjet.transform;
            contenu.anchorMin = contenu.anchorMax = contenu.pivot = new Vector2(0.5f, 0.5f);
            contenu.sizeDelta = new Vector2(1920f, 1080f);
            contenu.anchoredPosition = Vector2.zero;

            // Le logo, au centre. Sur l'écran de fin, il est créé (pour mesurer sa largeur) mais caché :
            // le texte de fin a ainsi EXACTEMENT la même taille et la même largeur que celui de l'écran titre.
            float hauteur = 1080f * reglages.tailleLogo / 100f * taille * (joueurs != null ? Mathf.Max(0.1f, joueurs.echelleLogo) : 1f);
            float largeurLogo;   // largeur VISIBLE du logo : le texte ne la dépasse pas
            float demiLogo;      // du centre du logo au bas de ce qu'on voit
            if (logo != null)
            {
                var image = CreerEnfant<RawImage>("Logo", contenu);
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
                var titre = CreerTexte("Logo (texte)", contenu, police, "LA PORTE", taillePolice, Color.white);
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

            // Le petit texte : même taille de police sur l'écran titre et l'écran de fin.
            // Écran titre : JUSTE SOUS le logo. Écran de fin : au milieu de l'écran.
            // Avec les pastilles : le texte est plus gros et en couleur (c'est la consigne que le joueur doit lire).
            float echelleTexte = joueurs != null ? Mathf.Max(0.3f, joueurs.echelleTexte) : 1f;
            int tailleTexte = Mathf.Max(8, Mathf.RoundToInt(reglages.tailleTexte * 2.2f * taille * echelleTexte));
            var texte = textes[ecran] = CreerTexte("Texte", contenu, police, reglages.texte,
                                                   tailleTexte, joueurs != null ? joueurs.couleurTexte : reglages.couleurTexte);
            texte.alignment = sansLogo ? TextAnchor.MiddleCenter : TextAnchor.UpperCenter;
            RectTransform zone = texte.rectTransform;
            zone.anchorMin = zone.anchorMax = new Vector2(0.5f, 0.5f);
            float ecart = hauteur * 0.08f;   // entre le bas du logo et le texte (le logo grossit un peu en battant)

            // Les pastilles des deux joueurs, SOUS le texte : « Vous » et « L'autre joueur », rouges puis vertes.
            RectTransform rangee = null;
            float hauteurJoueurs = 0f, largeurJoueurs = 0f;
            float ecartJoueurs = tailleTexte * 1.2f;   // entre la consigne et les pastilles
            if (joueurs != null && joueurs.etiquettes != null && joueurs.etiquettes.Length >= 2 && !sansLogo)
            {
                float diametre = tailleTexte * 1.2f;
                int tailleEtiquette = Mathf.Max(8, Mathf.RoundToInt(tailleTexte * Mathf.Max(0.2f, joueurs.echelleEtiquettes)));
                rangee = (RectTransform)new GameObject("Joueurs", typeof(RectTransform)).transform;
                rangee.SetParent(contenu, false);
                rangee.anchorMin = rangee.anchorMax = new Vector2(0.5f, 0.5f);
                rangee.pivot = new Vector2(0.5f, 1f);

                float yPastille = -diametre * 0.7f;                   // un peu de place en haut pour le halo
                float yEtiquette = yPastille - diametre * 0.85f;      // le nom, sous la pastille
                float largeurEtiquette = 0f;
                float sommeEtiquettes = 0f;
                var noms = new Text[2];
                for (int j = 0; j < 2; j++)
                {
                    Image halo = halos[ecran, j] = CreerEnfant<Image>($"Halo {j}", rangee);
                    Image pastille = pastilles[ecran, j] = CreerEnfant<Image>($"Pastille {j}", rangee);
                    halo.sprite = Disque(true);
                    pastille.sprite = Disque(false);
                    halo.raycastTarget = pastille.raycastTarget = false;
                    halo.color = new Color(CouleurPret.r, CouleurPret.g, CouleurPret.b, 0f);
                    pastille.color = CouleurPasPret;
                    halo.rectTransform.sizeDelta = Vector2.one * diametre * 1.9f;
                    pastille.rectTransform.sizeDelta = Vector2.one * diametre;

                    Text nom = noms[j] = CreerTexte($"Étiquette {j}", rangee, police, joueurs.etiquettes[j], tailleEtiquette, joueurs.couleurEtiquettes);
                    nom.horizontalOverflow = HorizontalWrapMode.Overflow;
                    nom.alignment = TextAnchor.UpperCenter;
                    largeurEtiquette = Mathf.Max(largeurEtiquette, nom.preferredWidth);
                    sommeEtiquettes += Mathf.Max(nom.preferredWidth, diametre * 1.9f);
                }

                // Entre les centres des deux colonnes : juste assez pour que les deux noms ne se touchent pas.
                float espace = Mathf.Max(diametre * 2.6f, sommeEtiquettes * 0.5f + tailleEtiquette * 1.2f);
                for (int j = 0; j < 2; j++)
                {
                    float x = (j == 0 ? -0.5f : 0.5f) * espace;
                    foreach (RectTransform rond in new[] { halos[ecran, j].rectTransform, pastilles[ecran, j].rectTransform })
                    {
                        rond.anchorMin = rond.anchorMax = new Vector2(0.5f, 1f);
                        rond.pivot = new Vector2(0.5f, 0.5f);
                        rond.anchoredPosition = new Vector2(x, yPastille);
                    }
                    RectTransform zoneNom = noms[j].rectTransform;
                    zoneNom.anchorMin = zoneNom.anchorMax = zoneNom.pivot = new Vector2(0.5f, 1f);
                    zoneNom.sizeDelta = new Vector2(largeurEtiquette + tailleEtiquette, tailleEtiquette * 1.4f);
                    zoneNom.anchoredPosition = new Vector2(x, yEtiquette);
                }
                hauteurJoueurs = -yEtiquette + tailleEtiquette * 1.4f;
                largeurJoueurs = espace + Mathf.Max(largeurEtiquette, diametre * 1.9f);
                rangee.sizeDelta = new Vector2(largeurJoueurs, hauteurJoueurs);
            }

            // L'œillet : un cercle au centre de l'écran. « Marge Oeillet » garde un vide le long du bord, ce qui reste
            // est la place UTILE. Les lignes du texte font « Largeur Lignes » de cette place (il passe à la ligne).
            float zoneOeillet = Mathf.Clamp(reglages.zoneOeillet, 0.2f, 1f);
            float marge = Mathf.Clamp(MargeOeillet, 0f, 0.35f);
            float fractionLignes = Mathf.Clamp(reglages.largeurLignes, 0.3f, 1f);
            bool avecOeillet = zoneOeillet < 1f;
            float utile = 1080f * zoneOeillet * (1f - 2f * marge);
            float lignesVoulues = avecOeillet ? Mathf.Max(80f, utile * fractionLignes)
                                              : Mathf.Max(300f, 1920f * (1f - 2f * marge) * fractionLignes * taille);

            // Tenir dans l'œillet : la diagonale du bloc (logo qui bat compris) ne dépasse pas la place utile.
            // Si le bloc est trop grand, TOUT est réduit d'un coup. Les lignes sont alors refaites un peu plus
            // longues pour qu'à l'écran, après la réduction, elles aient quand même la longueur voulue.
            float battement = 1f + reglages.amplitude * 1.8f;   // le plus gros battement (avec un « coup »)
            float reduction = 1f;
            float hauteurTexte = tailleTexte;
            for (int passe = 0; passe < 3; passe++)
            {
                float largeurTexte = lignesVoulues / reduction;
                zone.sizeDelta = new Vector2(largeurTexte, 4000f);
                float largeurMesuree = Mesurer(texte, out float hauteurMesuree);   // le plus long des textes possibles
                hauteurTexte = Mathf.Max(hauteurMesuree, tailleTexte);

                float largeurBloc = Mathf.Min(Mathf.Max(largeurMesuree, 1f), largeurTexte);
                float hauteurBloc = hauteurTexte;
                if (rangee != null)
                {
                    largeurBloc = Mathf.Max(largeurBloc, largeurJoueurs);
                    hauteurBloc += ecartJoueurs + hauteurJoueurs;
                }
                if (!sansLogo)
                {
                    largeurBloc = Mathf.Max(largeurBloc, largeurLogo * battement);
                    hauteurBloc += 2f * demiLogo * battement + ecart;
                }
                float diagonale = Mathf.Sqrt(largeurBloc * largeurBloc + hauteurBloc * hauteurBloc);
                float nouvelle = avecOeillet ? Mathf.Min(1f, utile / Mathf.Max(1f, diagonale)) : 1f;
                bool stable = Mathf.Abs(nouvelle - reduction) < 0.01f;
                reduction = nouvelle;   // toujours mesurée sur la mise en page actuelle : le bloc tient forcément
                if (stable) break;
            }
            zone.sizeDelta = new Vector2(zone.sizeDelta.x, hauteurTexte + tailleTexte);

            if (sansLogo)
            {
                zone.pivot = new Vector2(0.5f, 0.5f);
                zone.anchoredPosition = Vector2.zero;
            }
            else
            {
                // Le logo et le texte forment un bloc, centré sur l'écran.
                // Le logo, le texte et les pastilles forment un bloc, centré sur l'écran.
                float joueurs = rangee != null ? ecartJoueurs + hauteurJoueurs : 0f;
                float bloc = 2f * demiLogo + ecart + hauteurTexte + joueurs;
                float yLogo = bloc * 0.5f - demiLogo;
                logos[ecran].anchoredPosition = new Vector2(0f, yLogo);

                zone.pivot = new Vector2(0.5f, 1f);
                zone.anchoredPosition = new Vector2(0f, yLogo - demiLogo - ecart);
                if (rangee != null) rangee.anchoredPosition = new Vector2(0f, yLogo - demiLogo - ecart - hauteurTexte - ecartJoueurs);
            }
            rangees[ecran] = rangee;
            ecartsJoueurs[ecran] = ecartJoueurs;
            PlacerLesPastilles(ecran);
            contenu.localScale = new Vector3(reduction, reduction, 1f);
        }

        if (apercu)
        {
            // Dans la vue Game (Display 1), avec le cercle de l'œillet par-dessus : ce qui est hors du cercle est assombri.
            canvases[0].targetDisplay = 0;
            canvases[0].sortingOrder = 1500;
            DessinerOeillet(canvases[0].transform, police);
            return;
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
            textes[copie] = canvas.transform.Find("Contenu/Texte").GetComponent<Text>();
            for (int j = 0; j < 2; j++)
            {
                Transform pastille = canvas.transform.Find($"Contenu/Joueurs/Pastille {j}");
                Transform halo = canvas.transform.Find($"Contenu/Joueurs/Halo {j}");
                if (pastille != null) pastilles[copie, j] = pastille.GetComponent<Image>();
                if (halo != null) halos[copie, j] = halo.GetComponent<Image>();
            }
            if (logos[ecran] != null) logos[copie] = (RectTransform)canvas.transform.Find("Contenu/" + logos[ecran].name);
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
        if (apercu || reglages == null) return;   // l'aperçu de l'éditeur ne bouge pas

        // Le battement : la taille du logo suit le rythme d'un cœur.
        float periode = 60f / Mathf.Max(1f, reglages.battementsParMinute);
        float phase = Mathf.Repeat(Time.unscaledTime, periode) / periode;   // de 0 à 1, une fois par battement

        coup = Mathf.MoveTowards(coup, 0f, Time.unscaledDeltaTime / 0.5f);
        float taille = 1f + reglages.amplitude * (Battement(phase) + 0.8f * Bosse(1f - coup, 0.3f, 0.25f));

        foreach (RectTransform logo in logos)
        {
            if (logo != null) logo.localScale = new Vector3(taille, taille, 1f);
        }

        // Les pastilles des joueurs glissent vers le vert (prêt) ou le rouge ; le halo vert bat avec le cœur.
        float vitesse = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 10f);
        float lueur = 0.2f + 0.2f * Mathf.Clamp01(Battement(phase));
        for (int e = 0; e < 4; e++)
        {
            for (int j = 0; j < 2; j++)
            {
                Image pastille = pastilles[e, j];
                if (pastille == null) continue;
                pastille.color = Color.Lerp(pastille.color, prets[e, j] ? CouleurPret : CouleurPasPret, vitesse);
                Image halo = halos[e, j];
                if (halo == null) continue;
                Color couleur = halo.color;
                couleur.a = Mathf.Lerp(couleur.a, prets[e, j] ? lueur : 0f, vitesse);
                halo.color = couleur;
            }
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
        if (textureCercle != null) { if (Application.isPlaying) Destroy(textureCercle); else DestroyImmediate(textureCercle); }
        if (apercu || !pauseLeJeu) return;   // l'aperçu (et un simple message) n'a jamais mis le jeu en pause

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

    /// <summary>
    /// Aperçu seulement : le cercle de l'œillet (« Zone Oeillet »). Hors du cercle, l'écran est assombri,
    /// avec un trait rouge sur le bord. Tout ce qui est dans le cercle se verra à travers l'œillet.
    /// </summary>
    void DessinerOeillet(Transform canvas, Font police)
    {
        const float cote = 2400f;   // un carré plus grand que l'écran (1920 × 1080), centré
        const int resolution = 512;
        float rayon = 0.5f * 1080f * Mathf.Clamp(reglages.zoneOeillet, 0.2f, 1f) / cote * resolution;   // en pixels de la texture
        float rayonUtile = rayon * (1f - 2f * Mathf.Clamp(MargeOeillet, 0f, 0.35f));            // la marge (cercle pâle)
        float centre = resolution * 0.5f;
        float trait = 1.5f;
        var bordUtile = new Color32(255, 60, 60, 80);

        textureCercle = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
        {
            name = "Cercle de l'œillet (aperçu)",
            hideFlags = HideFlags.DontSave,
            wrapMode = TextureWrapMode.Clamp,
        };
        var pixels = new Color32[resolution * resolution];
        var dehors = new Color32(0, 0, 0, 170);
        var bord = new Color32(255, 60, 60, 255);
        var dedans = new Color32(0, 0, 0, 0);
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - centre) * (x + 0.5f - centre) + (y + 0.5f - centre) * (y + 0.5f - centre));
                pixels[y * resolution + x] = Mathf.Abs(d - rayon) <= trait ? bord
                                           : d > rayon ? dehors
                                           : rayonUtile < rayon - 2f * trait && Mathf.Abs(d - rayonUtile) <= 0.8f ? bordUtile
                                           : dedans;
            }
        }
        textureCercle.SetPixels32(pixels);
        textureCercle.Apply(false, true);

        var cercle = CreerEnfant<RawImage>("Cercle de l'œillet (aperçu)", canvas);
        cercle.texture = textureCercle;
        cercle.raycastTarget = false;
        cercle.rectTransform.sizeDelta = new Vector2(cote, cote);

        var note = CreerTexte("Note (aperçu)", canvas, police,
                              "APERÇU hors Play · cercle rouge = ce qu'on voit par l'œillet (Zone Oeillet) · cercle pâle = la marge (Marge Oeillet)",
                              24, new Color(1f, 0.45f, 0.45f, 1f));
        RectTransform zone = note.rectTransform;
        zone.anchorMin = zone.anchorMax = zone.pivot = new Vector2(0.5f, 1f);
        zone.sizeDelta = new Vector2(1800f, 60f);
        zone.anchoredPosition = new Vector2(0f, -20f);
    }

    /// <summary>Le vide le long du bord de l'œillet : celui des pastilles s'il est donné, sinon « Marge Oeillet ».</summary>
    float MargeOeillet => joueurs != null && joueurs.margeOeillet >= 0f ? joueurs.margeOeillet : reglages.margeOeillet;

    /// <summary>La largeur (et la hauteur) du texte le plus grand parmi le texte actuel et « Textes A Mesurer ».</summary>
    float Mesurer(Text texte, out float hauteur)
    {
        float largeur = texte.preferredWidth;
        hauteur = texte.preferredHeight;
        if (joueurs == null || joueurs.textesAMesurer == null) return largeur;

        string actuel = texte.text;
        foreach (string possible in joueurs.textesAMesurer)
        {
            if (string.IsNullOrEmpty(possible)) continue;
            texte.text = possible;
            largeur = Mathf.Max(largeur, texte.preferredWidth);
            hauteur = Mathf.Max(hauteur, texte.preferredHeight);
        }
        texte.text = actuel;
        return largeur;
    }

    /// <summary>Un disque blanc (net, ou doux pour le halo), fabriqué une seule fois : la forme des pastilles.</summary>
    static Sprite Disque(bool doux)
    {
        Sprite deja = doux ? disqueDoux : disque;
        if (deja != null) return deja;

        const int cote = 128;
        var texture = new Texture2D(cote, cote, TextureFormat.RGBA32, false)
        {
            name = doux ? "Halo (pastilles)" : "Disque (pastilles)",
            hideFlags = HideFlags.DontSave,
            wrapMode = TextureWrapMode.Clamp,
        };
        var pixels = new Color32[cote * cote];
        float centre = cote * 0.5f, rayon = cote * 0.5f - 1f;
        for (int y = 0; y < cote; y++)
        {
            for (int x = 0; x < cote; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - centre) * (x + 0.5f - centre) + (y + 0.5f - centre) * (y + 0.5f - centre));
                float a = doux ? Mathf.Pow(Mathf.Clamp01(1f - d / rayon), 2f) : Mathf.Clamp01(rayon - d + 0.5f);
                pixels[y * cote + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        var sprite = Sprite.Create(texture, new Rect(0f, 0f, cote, cote), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontSave;
        if (doux) disqueDoux = sprite; else disque = sprite;
        return sprite;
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

/// <summary>Un script qui a un aperçu de l'écran titre (ou de fin) dans l'éditeur : EcranTitre le refait après un Play ou une recompilation.</summary>
public interface IApercuEcranTitre
{
    /// <summary>Refait l'aperçu (ou le retire si ApercuVoulu est faux).</summary>
    void RafraichirApercu();

    /// <summary>true si la case de l'aperçu est cochée (et l'écran activé) : sinon, EcranTitre retire l'aperçu tout seul.</summary>
    bool ApercuVoulu { get; }
}

using UnityEngine;

/// <summary>
/// Les lumières au plafond du corridor (l'écran du LOCATAIRE).
///
///  - Interrupteur fermé : TOUT le corridor est allumé, en blanc.
///    Tourner la poignée fait SCINTILLER les lumières qui correspondent à sa position
///    (même scintillement que la lampe sur pied) : ça montre au locataire que la poignée fait quelque chose.
///  - Interrupteur allumé : un filtre de couleur révèle l'ordre de l'énigme (réglé dans ReglagesJeu),
///    et seule une zone est éclairée, qui suit la poignée :
///      poignée au repos : la lumière la plus proche de la caméra du corridor;
///      poignée tournée (vers le haut OU vers le bas) : la zone avance vers le fond du corridor.
///    Les lumières qui ne font pas partie du code (ex. « light middle », la plus proche de la caméra) restent ÉTEINTES
///    (« Eteindre Hors Code ») : leur blanc passait pour une couleur de la combinaison. Les lumières du code ont
///    plus de portée et d'intensité dans ce mode (« Portee Couleurs », « Intensite Couleurs »).
///    Aperçu : au moment où on allume l'interrupteur, les couleurs restent allumées un moment au fond,
///    scintillent, puis s'éteignent. Le locataire voit qu'il y a des couleurs à découvrir avec la poignée.
///  - À partir de l'étape des têtes (ToutAllumer) : l'énigme des couleurs est finie,
///    TOUT le corridor revient à 1, en blanc, sans scintillement, peu importe l'interrupteur et la poignée
///    (il faut bien voir les têtes). Branché sur « 2 - Indices » : Au Debut et Etat Final → ToutAllumer.
///  - PHASE 2 (étape « 3 - Code du numpad », qui appelle InterrupteurPhase2) : interrupteur VERS LE BAS (lumière
///    éteinte) = le corridor baisse (« Intensite Corridor Sombre ») et un SPOT sort de la ventilation et éclaire les
///    têtes. Interrupteur vers le haut = l'éclairage normal revient. Le joueur voit que l'interrupteur fait quelque chose.
///
/// À mettre sur l'objet « Lights ».
/// </summary>
public class LumieresCorridor : MonoBehaviour
{
    [Tooltip("Toutes les lumières du plafond. L'ordre n'a pas d'importance si la caméra du corridor est assignée :\n" +
             "elles sont triées de la plus proche à la plus loin de la caméra.")]
    public Light[] lumieres;

    [Tooltip("La caméra du corridor. Au repos, c'est la lumière la plus proche d'elle qui est allumée.\n" +
             "Vide = la première lumière de la liste est le point de départ.")]
    public Transform cameraCorridor;

    [Tooltip("Les lumières qui montrent l'ordre des couleurs : 1re couleur, 2e couleur, etc.")]
    public Light[] lumieresDuCode;

    [Tooltip("Le « blanc » des lumières du corridor (interrupteur fermé, poignée au repos, étape des têtes) : un blanc chaud.\n" +
             "Les plafonniers, eux, s'affichent en blanc pur avec cette couleur (voir PlafonnierLumiere).")]
    public Color couleurBlanche = new Color(1f, 0.97f, 0.89f);

    [Header("Couleurs du code dans le corridor")]
    [Tooltip("Rend les couleurs du code plus franches sur les lumières du corridor (pas sur la lampe de la chambre).\n" +
             "Projetées sur les murs crème, les couleurs pâles (le vert surtout) se confondent avec le blanc.\n" +
             "1 = les couleurs de ReglagesJeu telles quelles. 2 = deux fois plus saturées (jamais plus que la couleur pure).")]
    [Range(1f, 3f)] public float saturationCouleurs = 1f;

    [Tooltip("Coché : chaque couleur du code est mise à sa luminosité maximum (même éclat pour toutes, aucune plus sombre).")]
    public bool couleursAPleineLuminosite = false;

    [Header("Mode couleurs (pendant l'énigme)")]
    [Tooltip("Coché : en mode couleurs, les lumières qui ne font PAS partie du code (ex. « light middle », la plus proche\n" +
             "de la caméra) sont ÉTEINTES, plafonnier compris. Sinon elles restent blanches, et les joueurs prenaient ce blanc\n" +
             "pour une couleur de la combinaison. Elles se rallument en blanc en mode lumières et à l'étape des têtes.")]
    public bool eteindreHorsCode = true;

    [Tooltip("La portée (Range) des lumières du code en mode couleurs : plus grand = la couleur couvre plus de mur.\n" +
             "En mode lumières et à l'étape des têtes, elles reprennent la portée de leur Light (5). 0 = ne pas changer la portée.")]
    public float porteeCouleurs = 7.5f;

    [Tooltip("Multiplie l'intensité des lumières du code en mode couleurs : plus haut = couleurs plus claires.\n" +
             "1 = comme les lumières blanches (« Intensite Max »).")]
    public float intensiteCouleurs = 1.5f;

    [Header("Zone éclairée qui suit la poignée")]
    public float intensiteMax = 1f;

    [Tooltip("L'intensité de TOUTES les lumières à partir de l'étape des têtes (ToutAllumer).")]
    public float intensiteToutAllume = 1f;

    [Tooltip("Combien de lumières sont éclairées autour de la position de la poignée.")]
    public float largeurDegrade = 1.5f;

    [Tooltip("Vitesse à laquelle la zone éclairée glisse vers la position de la poignée.")]
    public float vitesse = 4f;

    [Tooltip("Durée (secondes) du passage « tout allumé » ↔ « zone qui suit la poignée » quand on bascule l'interrupteur.\n" +
             "Petit = franc, comme un vrai interrupteur. 0 = instantané.")]
    public float dureeBasculeInterrupteur = 0.12f;

    [Tooltip("Durée (secondes) du dégradé du blanc aux couleurs du code (et des couleurs au blanc)\n" +
             "quand on bascule l'interrupteur. 0 = instantané.")]
    public float dureeTransitionCouleurs = 0.6f;

    [Header("Calibrage de la poignée (jusqu'au bout du corridor)")]
    [Tooltip("La valeur de la poignée tournée À FOND d'un côté (panneau opérateur → Poignée). Mesuré le 14 déc. : 0,49.\n" +
             "La poignée physique ne va pas jusqu'à 1 : sans ça, la dernière lumière n'était jamais atteinte.")]
    [Range(0.05f, 1f)] public float tourMaxPositif = 0.49f;

    [Tooltip("La valeur de la poignée tournée À FOND de l'autre côté, SANS le signe moins. Mesuré le 14 déc. : -0,60 → 0,6.")]
    [Range(0.05f, 1f)] public float tourMaxNegatif = 0.6f;

    [Tooltip("COCHÉ : si la poignée va plus loin que ces valeurs (capteur qui bouge, autre potentiomètre),\n" +
             "le maximum de ce côté grandit tout seul jusqu'à la valeur vue. Il ne rapetisse jamais.")]
    public bool calibrageAuto = true;

    [Tooltip("La dernière lumière est atteinte un peu AVANT le tour maximum (0,9 = à 90 %), pour l'avoir sans forcer la poignée.")]
    [Range(0.5f, 1f)] public float atteindreLaFinA = 0.9f;

    /// <summary>Le plus grand tour vu de chaque côté depuis le lancement (« static » : survit au rechargement de la scène).</summary>
    static float tourMaxVuPositif, tourMaxVuNegatif;

    [Header("Phase 1 : lumières de côté en mode couleurs")]
    [Tooltip("Phase 1, interrupteur en bas (mode couleurs) : les lumières de CÔTÉ près de la caméra (light lefside, light rightside)\n" +
             "restent allumées en blanc, à cette force (1 = normale, 0 = éteintes comme avant). Le couloir n'est plus tout noir\n" +
             "et on voit encore le monstre. Les lumières du MILIEU jusqu'au fond restent éteintes (sauf les couleurs du code) :\n" +
             "elles ne peuvent pas passer pour une couleur de la combinaison.")]
    [Range(0f, 1f)] public float intensiteCotesModeCouleurs = 0.45f;

    /// <summary>
    /// La force minimum des lumières de côté en ce moment (0 hors du mode couleurs de la phase 1).
    /// Lue par CopyLightIntensity sur light lefside / light rightside (qui copient light middle).
    /// </summary>
    public float IntensiteMinimumCotes { get; private set; }

    /// <summary>Vrai si cette lumière est une des lumières du corridor (la rangée du milieu, dans « Lumieres »).</summary>
    public bool Contient(Light lumiere) => lumiere != null && System.Array.IndexOf(lumieres, lumiere) >= 0;

    [Header("Phase 2 : interrupteur en bas → spot sur les têtes")]
    [Tooltip("Coché : pendant l'étape « 3 - Code du numpad », baisser l'interrupteur assombrit le corridor et allume un spot\n" +
             "qui sort de la ventilation et éclaire les têtes. Le remonter remet l'éclairage normal.")]
    public bool spotEnPhase2 = true;

    [Tooltip("La force des lumières du corridor quand l'interrupteur est en bas en phase 2 (1 = normal, 0 = noir).\n" +
             "Pas trop bas : le corridor doit rester lisible.")]
    [Range(0f, 1f)] public float intensiteCorridorSombre = 0.3f;

    [Tooltip("LA POIGNÉE règle la force du spot (phase 2, interrupteur en bas), avec le même calibrage que dans le couloir\n" +
             "(Tour Max Positif / Negatif). Poignée AU REPOS : cette force (faible, on devine les visages).\n" +
             "Les lumières du corridor sont à 1. Trop haut = les visages deviennent blancs.")]
    [Range(0f, 10f)] public float intensiteSpotRepos = 0.6f;

    [Tooltip("La force du spot quand la poignée est tournée À FOND (d'un côté ou de l'autre).")]
    [Range(0f, 10f)] public float intensiteSpotAFond = 2f;

    float intensiteSpot = -1f;   // la force actuelle, qui glisse vers celle que la poignée demande

    [Tooltip("L'ouverture du cône du spot (degrés). Plus grand = éclaire plus large autour des têtes.")]
    [Range(10f, 120f)] public float angleSpotTetes = 38f;

    [Tooltip("La partie du cône à pleine force (degrés, plus petit que l'angle du spot) : le reste fond vers le bord.")]
    [Range(0f, 120f)] public float angleInterieurSpotTetes = 15f;

    [Tooltip("La portée du spot (mètres).")]
    public float porteeSpotTetes = 4f;

    public Color couleurSpot = new Color(1f, 0.95f, 0.85f);

    [Tooltip("De combien (mètres) le spot est avancé vers la caméra du corridor, depuis la ventilation au-dessus des têtes.\n" +
             "0 = pile au-dessus : il éclaire le dessus des têtes. Plus grand = il éclaire mieux les VISAGES.")]
    public float spotVersLaCamera = 1f;

    [Tooltip("Monte (+) ou descend (-) le spot par rapport aux emplacements des têtes (sous la ventilation), en mètres.")]
    public float spotHauteur = 0f;

    [Tooltip("Les têtes (vide = trouvées toutes seules).")]
    public TetesQuiTombent tetes;

    bool phase2;          // vrai pendant l'étape « 3 - Code du numpad » (InterrupteurPhase2)
    float noirPhase2;     // 0 = éclairage normal, 1 = corridor sombre + spot (suit l'interrupteur, en fondu)
    Light spot;

    /// <summary>
    /// Appelé par l'étape « 3 - Code du numpad » (Entrer : true, Sortir : false). Pendant ce temps, l'interrupteur
    /// en bas assombrit le corridor et allume le spot sur les têtes.
    /// </summary>
    public void InterrupteurPhase2(bool actif)
    {
        phase2 = actif;
        if (!actif && spot != null) spot.enabled = false;
    }

    /// <summary>Le corridor assombri + le spot : la force (0 à 1) suit l'interrupteur en fondu.</summary>
    void MettreAJourPhase2()
    {
        bool voulu = spotEnPhase2 && phase2 && toutAllume && Capteurs.ModeCouleursAffiche;
        noirPhase2 = dureeBasculeInterrupteur > 0f
            ? Mathf.MoveTowards(noirPhase2, voulu ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, dureeBasculeInterrupteur * 2f))
            : (voulu ? 1f : 0f);

        if (noirPhase2 <= 0f)
        {
            if (spot != null) spot.enabled = false;
            return;
        }

        if (tetes == null) tetes = FindAnyObjectByType<TetesQuiTombent>();
        if (tetes == null || !tetes.CentreDesTetes(out Vector3 cible, out Vector3 ventilation))
        {
            if (spot != null) spot.enabled = false;   // pas de têtes tombées : rien à éclairer
            return;
        }

        if (spot == null)
        {
            var objet = new GameObject("Spot des têtes (phase 2, créé par LumieresCorridor)");
            objet.transform.SetParent(transform, true);
            spot = objet.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.shadows = LightShadows.None;   // il passe à travers le plafond, comme s'il sortait de la ventilation
        }

        // Depuis la ventilation, un peu avancé vers la caméra : la lumière arrive de face sur les visages.
        Vector3 versCamera = Vector3.zero;
        if (cameraCorridor != null) versCamera = Vector3.ProjectOnPlane(cameraCorridor.position - ventilation, Vector3.up).normalized;
        Vector3 source = ventilation + versCamera * spotVersLaCamera + Vector3.up * spotHauteur;

        spot.transform.position = source;
        if ((cible - source).sqrMagnitude > 1e-4f) spot.transform.rotation = Quaternion.LookRotation(cible - source);
        spot.spotAngle = angleSpotTetes;
        spot.innerSpotAngle = Mathf.Min(angleInterieurSpotTetes, angleSpotTetes);
        spot.range = porteeSpotTetes;
        spot.color = couleurSpot;
        // La poignée choisit la force : au repos = faible, tournée à fond = fort (glisse doucement).
        float voulue = Mathf.Lerp(intensiteSpotRepos, intensiteSpotAFond, TourPoignee());
        intensiteSpot = intensiteSpot < 0f ? voulue : Mathf.Lerp(intensiteSpot, voulue, 1f - Mathf.Exp(-vitesse * Time.deltaTime));
        spot.intensity = intensiteSpot * noirPhase2;
        spot.enabled = true;
    }

    [Header("Scintillement (interrupteur fermé)")]
    [Tooltip("Interrupteur fermé : tourner la poignée fait scintiller les lumières à sa position.")]
    public bool scintillerSiFerme = true;

    [Tooltip("De combien la poignée doit tourner (de -1 à 1) pour faire scintiller. Augmenter si le capteur tremble.")]
    public float seuilMouvementPoignee = 0.02f;

    [Tooltip("L'intensité pendant un scintillement (1 = normale), dans le temps.\n" +
             "Par défaut : la même courbe que la lampe sur pied (animation Lamp_interact, 0,5 s).")]
    public AnimationCurve courbeScintillement = new AnimationCurve(
        new Keyframe(0f, 1f),
        new Keyframe(0.033f, 0.51f, -13.4f, -13.4f),
        new Keyframe(0.05f, 0.33f, -1.2f, -1.2f),
        new Keyframe(0.1f, 0.31f),
        new Keyframe(0.117f, 0.54f),
        new Keyframe(0.133f, 0f),
        new Keyframe(0.183f, 0.54f),
        new Keyframe(0.217f, 0.24f),
        new Keyframe(0.233f, 0.59f),
        new Keyframe(0.333f, 0.05f),
        new Keyframe(0.35f, 0.46f, 12.4f, 12.4f),
        new Keyframe(0.383f, 0.67f, 3.6f, 3.6f),
        new Keyframe(0.5f, 1f));

    [Header("Aperçu des couleurs (quand on allume l'interrupteur)")]
    [Tooltip("En allumant l'interrupteur, les lumières de couleur restent allumées ce temps (secondes),\n" +
             "puis scintillent et s'éteignent : on voit qu'il y a des couleurs à découvrir avec la poignée. 0 = pas d'aperçu.")]
    public float dureeApercu = 1.2f;

    [Tooltip("Durée du scintillement à la fin de l'aperçu (secondes) : de plus en plus faible, jusqu'à s'éteindre.")]
    public float dureeScintillementApercu = 1f;

    float position;        // position actuelle de la zone éclairée, en « numéro de lumière » (0 = la plus proche de la caméra)
    float debutApercu = -100f;   // Time.time où l'interrupteur a été allumé (début de l'aperçu des couleurs)
    bool[] estCouleur;           // pour chaque lumière (après le tri) : est-ce une lumière du code?
    float[] porteesNormales;     // la portée (Range) de chaque Light dans la scène, reprise hors du mode couleurs
    float suitLaPoignee;   // 0 = tout le corridor allumé (interrupteur fermé), 1 = seulement la zone de la poignée
    float[] debutScintillement;   // Time.time du début du scintillement de chaque lumière
    float dernierAnglePoignee;
    bool toutAllume;       // vrai à partir de l'étape des têtes (ToutAllumer)
    float intensiteActuelle;   // glisse de intensiteMax vers intensiteToutAllume à l'étape des têtes
    Color[] couleurDepart;     // la couleur de chaque lumière au début du dégradé
    Color[] couleurCible;      // la couleur vers laquelle elle va (blanc, ou sa couleur du code)
    float debutDegrade = -100f;   // Time.time du début du dégradé de couleurs

    /// <summary>Vrai à partir de l'étape des têtes : tout le corridor est allumé en blanc, quoi qu'il arrive.</summary>
    public bool ToutEstAllume => toutAllume;


    /// <summary>
    /// L'énigme des couleurs est finie : tout le corridor revient à 1, en blanc, et y reste
    /// (jusqu'au rechargement de la scène). Appelé par l'étape des têtes (Au Debut et Etat Final).
    /// </summary>
    public void ToutAllumer()
    {
        toutAllume = true;
        MettreAJourCouleurs();
    }


    void OnEnable()  { Capteurs.Interrupteur += QuandInterrupteur; }
    void OnDisable() { Capteurs.Interrupteur -= QuandInterrupteur; }

    void Start()
    {
        TrierDeLaCameraVersLeFond();
        position = PositionVisee();   // pas de glissement au démarrage
        suitLaPoignee = Capteurs.ModeCouleursAffiche && !toutAllume ? 1f : 0f;
        modeAffiche = Capteurs.ModeCouleursAffiche;
        intensiteActuelle = toutAllume ? intensiteToutAllume : intensiteMax;
        dernierAnglePoignee = Capteurs.AnglePoignee;

        debutScintillement = new float[lumieres.Length];
        for (int i = 0; i < debutScintillement.Length; i++) debutScintillement[i] = -100f;

        estCouleur = new bool[lumieres.Length];
        porteesNormales = new float[lumieres.Length];
        for (int i = 0; i < lumieres.Length; i++)
        {
            estCouleur[i] = System.Array.IndexOf(lumieresDuCode, lumieres[i]) >= 0;
            porteesNormales[i] = lumieres[i].range;
        }

        MettreAJourCouleurs(instantane: true);   // au départ : directement les bonnes couleurs
    }

    /// <summary>Remet la liste dans l'ordre : la lumière la plus proche de la caméra en premier.</summary>
    void TrierDeLaCameraVersLeFond()
    {
        if (cameraCorridor == null) return;

        Vector3 camera = cameraCorridor.position;
        System.Array.Sort(lumieres, (a, b) =>
            Vector3.Distance(a.transform.position, camera).CompareTo(Vector3.Distance(b.transform.position, camera)));
    }

    void Update()
    {
        if (lumieres.Length == 0) return;

        // Glisse doucement vers la position de la poignée, et vers le mode choisi par l'interrupteur
        // (même vitesse peu importe les FPS).
        float lissage = 1f - Mathf.Exp(-vitesse * Time.deltaTime);
        position = Mathf.Lerp(position, PositionVisee(), lissage);
        // L'intro du monstre finit (elle se joue en mode lumières) : le corridor rejoint le mode de l'interrupteur.
        if (Capteurs.ModeCouleursAffiche != modeAffiche) QuandInterrupteur(Capteurs.ModeCouleursAffiche);
        bool modeEnigme = Capteurs.ModeCouleursAffiche && !toutAllume;
        float cibleMode = modeEnigme ? 1f : 0f;
        suitLaPoignee = dureeBasculeInterrupteur > 0f
            ? Mathf.MoveTowards(suitLaPoignee, cibleMode, Time.deltaTime / dureeBasculeInterrupteur)
            : cibleMode;
        intensiteActuelle = Mathf.Lerp(intensiteActuelle, toutAllume ? intensiteToutAllume : intensiteMax, lissage);

        VerifierPoignee();
        AppliquerDegradeCouleurs();
        float apercu = Apercu();
        MettreAJourPhase2();
        // Phase 1, mode couleurs : les lumières de côté gardent un peu de blanc (CopyLightIntensity le lit).
        IntensiteMinimumCotes = toutAllume ? 0f : intensiteCotesModeCouleurs * suitLaPoignee * intensiteActuelle;
        float sombre = Mathf.Lerp(1f, intensiteCorridorSombre, noirPhase2);   // phase 2, interrupteur en bas

        for (int i = 0; i < lumieres.Length; i++)
        {
            float distance = Mathf.Abs(i - position);
            float force = Mathf.Clamp01(1f - distance / largeurDegrade);
            force = Mathf.SmoothStep(0f, 1f, force);   // bords plus doux

            bool duCode = estCouleur != null && i < estCouleur.Length && estCouleur[i];

            // Interrupteur fermé : toutes à fond (sauf celles qui scintillent). Allumé : seulement la zone de la poignée,
            // et jamais une lumière hors du code (son blanc passait pour une couleur).
            float zone = duCode || !eteindreHorsCode ? force : 0f;
            float intensite = Mathf.Lerp(Scintillement(i), zone, suitLaPoignee);

            // Juste après avoir allumé l'interrupteur : les couleurs restent un moment (aperçu).
            if (duCode) intensite = Mathf.Max(intensite, apercu);

            // Mode couleurs : les lumières du code éclairent plus fort et plus loin (suit la bascule de l'interrupteur).
            float renfort = duCode ? Mathf.Lerp(1f, intensiteCouleurs, suitLaPoignee) : 1f;
            lumieres[i].intensity = intensite * intensiteActuelle * renfort * sombre;

            if (duCode && porteeCouleurs > 0f && porteesNormales != null && i < porteesNormales.Length)
                lumieres[i].range = Mathf.Lerp(porteesNormales[i], porteeCouleurs, suitLaPoignee);
        }
    }

    /// <summary>
    /// L'intensité (0 à 1) des lumières de couleur pendant l'aperçu :
    /// allumées pendant « dureeApercu », puis elles scintillent de plus en plus faiblement et s'éteignent.
    /// </summary>
    float Apercu()
    {
        float temps = Time.time - debutApercu;
        if (toutAllume || temps < 0f) return 0f;
        if (temps < dureeApercu) return 1f;

        float t = temps - dureeApercu;
        if (t >= dureeScintillementApercu || DureeScintillement <= 0f) return 0f;

        float scintillement = courbeScintillement.Evaluate(t % DureeScintillement);   // le même scintillement que la lampe, en boucle
        float fondu = 1f - t / dureeScintillementApercu;
        return scintillement * fondu;
    }

    /// <summary>Interrupteur fermé + la poignée a tourné : les lumières à sa position scintillent.</summary>
    void VerifierPoignee()
    {
        float angle = Capteurs.AnglePoignee;
        if (Mathf.Abs(angle - dernierAnglePoignee) <= seuilMouvementPoignee) return;   // ignore le petit bruit du capteur
        dernierAnglePoignee = angle;

        if (!scintillerSiFerme || Capteurs.ModeCouleursAffiche || toutAllume || debutScintillement == null) return;

        // La lumière la plus proche de la position de la poignée (les deux, si elle est entre deux).
        float cible = PositionVisee();
        for (int i = 0; i < lumieres.Length; i++)
        {
            bool correspond = Mathf.Abs(i - cible) < 0.75f;
            bool dejaEnTrain = Time.time - debutScintillement[i] < DureeScintillement;
            if (correspond && !dejaEnTrain) debutScintillement[i] = Time.time;   // pas de redémarrage en boucle : il va jusqu'au bout
        }
    }

    float DureeScintillement => courbeScintillement.length > 0 ? courbeScintillement[courbeScintillement.length - 1].time : 0f;

    /// <summary>L'intensité de cette lumière à cause du scintillement (1 = normale).</summary>
    float Scintillement(int i)
    {
        if (toutAllume) return 1f;   // étape des têtes : pile à 1, plus de scintillement
        if (debutScintillement == null || i >= debutScintillement.Length) return 1f;   // ex. : script recompilé pendant le Play

        float temps = Time.time - debutScintillement[i];
        return temps < DureeScintillement ? courbeScintillement.Evaluate(temps) : 1f;
    }

    bool modeAffiche;   // le dernier mode affiché (Capteurs.ModeCouleursAffiche)

    void QuandInterrupteur(bool _)
    {
        bool allume = Capteurs.ModeCouleursAffiche;   // pendant l'intro du monstre : toujours le mode lumières
        modeAffiche = allume;
        // On allume l'interrupteur : aperçu des couleurs avant qu'elles s'éteignent. On le ferme : plus d'aperçu.
        debutApercu = allume && !toutAllume ? Time.time : -100f;
        MettreAJourCouleurs();
    }

    /// <summary>
    /// Poignée → numéro de lumière.
    /// Au repos (0) : la lumière 0, la plus proche de la caméra.
    /// Tournée au maximum, vers le haut (1) OU vers le bas (-1) : la dernière, au fond du corridor.
    /// </summary>
    float PositionVisee() => TourPoignee() * (lumieres.Length - 1);

    /// <summary>
    /// La poignée de 0 (au repos) à 1 (tournée à fond, d'un côté ou de l'autre), avec son calibrage
    /// (Tour Max Positif / Negatif, Atteindre La Fin A). Sert au couloir (phase 1) et au spot des têtes (phase 2).
    /// </summary>
    float TourPoignee()
    {
        // Les deux sens avancent la zone vers le fond, chacun avec SON maximum (la poignée n'est pas symétrique).
        float angle = Capteurs.AnglePoignee;
        float tour = Mathf.Abs(angle);
        bool positif = angle >= 0f;
        float maximum = Mathf.Clamp(positif ? tourMaxPositif : tourMaxNegatif, 0.05f, 1f);
        if (calibrageAuto)
        {
            float vu = positif ? tourMaxVuPositif : tourMaxVuNegatif;
            if (tour > Mathf.Max(maximum, vu) + 0.03f)
                Debug.Log($"[Corridor] Poignée : elle va plus loin que prévu ({angle:0.00}). Le bout du corridor suit.");
            vu = Mathf.Max(vu, tour);
            if (positif) tourMaxVuPositif = vu; else tourMaxVuNegatif = vu;
            maximum = Mathf.Max(maximum, vu);
        }
        float fin = maximum * Mathf.Clamp(atteindreLaFinA, 0.5f, 1f);
        return Mathf.Clamp01(tour / Mathf.Max(0.01f, fin));
    }

    /// <summary>
    /// Choisit la couleur de chaque lumière (blanc, ou sa couleur du code pendant l'énigme)
    /// et lance le dégradé vers ces couleurs. « instantane » : directement, sans dégradé (au démarrage).
    /// </summary>
    void MettreAJourCouleurs(bool instantane = false)
    {
        if (couleurCible == null || couleurCible.Length != lumieres.Length)
        {
            couleurCible = new Color[lumieres.Length];
            couleurDepart = new Color[lumieres.Length];
            instantane = true;
        }

        for (int i = 0; i < lumieres.Length; i++)
        {
            couleurDepart[i] = lumieres[i].color;   // on part de la couleur actuelle (même au milieu d'un dégradé)
            couleurCible[i] = couleurBlanche;
        }

        bool couleursDuCode = Capteurs.ModeCouleursAffiche && !toutAllume;   // seulement pendant l'énigme
        ReglagesJeu reglages = ReglagesJeu.Instance;
        if (couleursDuCode && reglages == null)
        {
            Debug.LogError("[LumieresCorridor] Il manque un ReglagesJeu dans la scène.");
            couleursDuCode = false;
        }

        if (couleursDuCode)
        {
            for (int k = 0; k < lumieresDuCode.Length && k < reglages.ordreCouleurs.Length; k++)
            {
                Color couleur = CouleurFranche(reglages.Couleur(reglages.ordreCouleurs[k]));
                int i = System.Array.IndexOf(lumieres, lumieresDuCode[k]);

                if (i >= 0) couleurCible[i] = couleur;
                else if (lumieresDuCode[k] != null) lumieresDuCode[k].color = couleur;   // pas dans « Lumieres » : sans dégradé
            }
        }

        debutDegrade = instantane ? -100f : Time.time;
        AppliquerDegradeCouleurs();
    }

    /// <summary>La couleur du code, plus saturée (et à pleine luminosité) pour la lumière du corridor. Même teinte.</summary>
    Color CouleurFranche(Color couleur)
    {
        Color.RGBToHSV(couleur, out float teinte, out float saturation, out float luminosite);
        saturation = Mathf.Clamp01(saturation * saturationCouleurs);
        if (couleursAPleineLuminosite) luminosite = 1f;
        return Color.HSVToRGB(teinte, saturation, luminosite);
    }

    /// <summary>Le dégradé de couleurs : de la couleur de départ à la couleur cible, en « dureeTransitionCouleurs ».</summary>
    void AppliquerDegradeCouleurs()
    {
        if (couleurCible == null || couleurCible.Length != lumieres.Length) return;

        float t = dureeTransitionCouleurs > 0f ? Mathf.Clamp01((Time.time - debutDegrade) / dureeTransitionCouleurs) : 1f;
        float doux = Mathf.SmoothStep(0f, 1f, t);

        for (int i = 0; i < lumieres.Length; i++)
        {
            lumieres[i].color = Color.Lerp(couleurDepart[i], couleurCible[i], doux);
        }
    }
}

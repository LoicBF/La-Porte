using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Le monstre de Loïc pendant l'expérience. Tout se règle ici, sans toucher au code.
///
///   1. INTRO : quand l'écran titre est passé, la scène reste visible « Secondes Avant Intro » (3 à 5 s),
///      puis les lumières clignotent et s'éteignent. Dans le noir, la porte de la chambre s'ouvre et le monstre
///      apparaît. Les lumières se rallument : il est là. Il fait son intro (corridor : Porte_Repart,
///      chambre : Debut_Piece, il sort par la porte).
///   2. AVANCÉES : ensuite, le monstre avance d'un cran à intervalles réguliers : ses 4 avancées se partagent la durée
///      choisie dans le panneau debug (DureeExperience) : toutes les 30 s pour 2 minutes, toutes les 60 s pour 4 minutes.
///      LA CLÉ : l'énigme des couleurs est réussie → au début de « 2 - Indices », AVANT que les têtes et les journaux
///      tombent (la table est encore vide), il passe le bras par la porte de la chambre et prend LA clé de la table
///      (la vraie, celle de la scène : Couloir/Key), puis repart avec. Sa tête n'apparaît dans la porte de la chambre
///      (avancées 3 et 4) qu'après.
///   3. VICTOIRE (bon code avant la fin du temps, appelé par EtapeFin) : les lumières clignotent et s'éteignent
///      « Duree Noir Victoire » (3 s); elles se rallument : le monstre a disparu. Puis la fin habituelle
///      (têtes, clé, concierge).
///   4. TEMPS FINI (une avancée après la dernière : 4 × 30 s = 2 min, ou 4 × 60 s = 4 min) : JUMPSCARE sur les deux écrans,
///      puis l'expérience recommence au début.
///
/// LA PORTE DE LA CHAMBRE (PorteQuiSouvre) : ouverte d'un coup dans le noir de l'intro, fermée derrière lui,
/// ouverte pour la clé (puis refermée), entrouverte pour sa main (avancée 3), un peu plus pour sa tête (avancée 4).
/// Les moments exacts : les Animation Events « Porte » de ses animations (MonstreAnime.Porte). Une animation
/// SANS event « Porte » : la porte s'ouvre au début et se ferme à la fin.
///
/// Opérateur : Ctrl+M (F7) le monstre avance tout de suite · Ctrl+J (F8) temps fini tout de suite.
/// Mis en place par le menu « La Porte → Brancher le monstre ». La scène est rechargée à chaque recommencement :
/// tout repart de zéro.
/// </summary>
public class MonstreDirecteur : MonoBehaviour
{
    public static MonstreDirecteur Instance { get; private set; }

    [Serializable]
    public class Avancee
    {
        [Tooltip("Corridor : l'animation qui joue quand le monstre avance (vide = rien ne change).")]
        public string couloir;
        [Tooltip("Corridor : l'animation qui suit, en boucle (vide = il reste sur la dernière image).")]
        public string couloirEnsuite;
        [Tooltip("Chambre : l'animation qui joue à cette avancée (vide = rien ne change).")]
        public string chambre;
        [Tooltip("Chambre : l'animation qui suit (vide = il reste sur la dernière image).")]
        public string chambreEnsuite;

        public Avancee() { }

        public Avancee(string couloir, string couloirEnsuite, string chambre, string chambreEnsuite)
        {
            this.couloir = couloir;
            this.couloirEnsuite = couloirEnsuite;
            this.chambre = chambre;
            this.chambreEnsuite = chambreEnsuite;
        }
    }

    [Header("Les monstres (branchés par le menu)")]
    public MonstreAnime monstreCouloir;
    public MonstreAnime monstreChambre;
    public MonstreAnime monstreJumpscare;
    public PorteQuiSouvre porteChambre;

    [Header("Ses sons : ils sortent de lui (SonDuMonstre)")]
    [Tooltip("Tous ses sons (pas, intro, clé, marqueurs, jumpscare) sortent d'AudioSources posées sur lui : ils suivent son bassin.\n" +
             "Plus près de l'œilleton (la caméra de la pièce) que cette distance (mètres) : plein volume.\n" +
             "Plus loin : deux fois plus loin = deux fois moins fort (-6 dB), comme un vrai son 3D.\n" +
             "Plus grand = on l'entend fort de plus loin. Se règle pendant le Play.")]
    public float distancePleinVolume = 2f;
    [Tooltip("Plus loin que cette distance (mètres), ses sons ne baissent plus.\n" +
             "Avec 2 m et 12 m : au plus -15,6 dB (on l'entend encore un peu au fond du corridor).")]
    public float distanceMax = 12f;

    [Header("1. Intro")]
    [Tooltip("Secondes pendant lesquelles la scène est visible après l'écran titre (après son fondu de 2,5 s),\n" +
             "avant que les lumières commencent à clignoter. 1 = le monstre arrive vite (ex. 1 à 3).")]
    public float secondesAvantIntro = 1f;
    [Tooltip("Durée du clignotement des lumières avant le noir (secondes).")]
    public float dureeClignotement = 1.2f;
    [Tooltip("Durée du noir complet. Le monstre apparaît pendant le noir (et la porte de la chambre s'ouvre).")]
    public float dureeNoirIntro = 3f;
    [Tooltip("Quand les lumières se rallument, le monstre est là, immobile, pendant ce temps avant de faire son intro.")]
    public float secondesImmobile = 1f;
    public string introCouloir = "Porte_Repart";
    public string introChambre = "Debut_Piece";
    [Tooltip("Le son quand les lumières se rallument et qu'on voit le monstre pour la 1re fois (apparition-monstre), les deux écrans.\n" +
             "Branché par « La Porte → Brancher les sons ».")]
    public AudioSource sonApparition;
    [Tooltip("Le son de l'intro dans le corridor (intro-monstre-corridor), joué avec son animation.")]
    public AudioSource sonIntroCouloir;
    [Tooltip("Le son de l'intro dans la chambre (intro-monstre-chambre), joué avec son animation.")]
    public AudioSource sonIntroChambre;
    [Tooltip("Les pas que Loïc a marqués dans ses animations (marqueurs « son_pas »). Pour l'instant : seulement l'intro de la chambre\n" +
             "(Debut_Piece, 7 pas). Décocher si on les entend en double : « intro-monstre-chambre » de Gabriel semble déjà contenir des pas.\n" +
             "Ne touche pas aux Animation Events « Pas » ajoutés à la main dans l'import (comme le concierge) : eux jouent toujours.")]
    public bool pasDesMarqueursDeLoic = true;

    [Header("2. Avancées")]
    [Tooltip("Dans l'ordre. Chaque avancée joue une animation dans le corridor et/ou dans la chambre.\n" +
             "Elles se partagent la durée de l'expérience choisie dans le panneau debug (2 min = 4 × 30 s, 4 min = 4 × 60 s).")]
    public Avancee[] avancees =
    {
        new Avancee("Couloir_Etape1", "Couloir_Attente1_Boucle", "", ""),
        new Avancee("Couloir_Etape2", "Couloir_Attente2_Boucle", "", ""),
        new Avancee("Couloir_Etape3", "Couloir_Attente3_Boucle", "Piece_Etape3", ""),
        new Avancee("Couloir_Etape4", "Couloir_Attente4_Boucle", "Piece_Etape4", "Piece_Attente4_Boucle"),
    };
    [Tooltip("Coché : les animations de la chambre des avancées (sa tête dans la porte) attendent qu'il ait pris la clé.\n" +
             "Si les joueurs sont lents sur les couleurs, elles jouent juste après la prise de la clé.")]
    public bool chambreApresLaCle = true;

    [Header("La clé de la table (au début de « 2 - Indices », avant que les indices tombent)")]
    [Tooltip("L'animation où il passe le bras par la porte de la chambre et prend la clé.")]
    public string clipCle = "Cles_Table";
    [Tooltip("La clé posée sur la table de la chambre (Couloir/Key). Le menu la place là où sa main la prend.\n" +
             "Elle part dans sa main, puis disparaît avec lui derrière la porte.")]
    public Transform cleDeLaScene;
    [Tooltip("Secondes entre la réussite des couleurs (début de « 2 - Indices ») et son bras qui arrive.")]
    public float secondesAvantLeBras = 0.5f;
    [Tooltip("Secondes entre son départ avec la clé et la chute des têtes et des journaux.")]
    public float secondesApresLaCle = 0.5f;
    [Tooltip("Dans l'animation de la clé : le moment où sa main l'attrape (calculé par le menu à partir de l'animation de Loïc).")]
    public float momentPriseCle = 1.833f;
    [Tooltip("Le son quand il attrape la clé (cle-prendre), dans la chambre. Vide = pas de son.")]
    public AudioSource sonPriseCle;
    [Tooltip("Secondes de silence au début du fichier du son : il part plus tôt pour tomber pile quand la main touche la clé.")]
    public float avanceSonPriseCle = 0.29f;

    [Header("3. Victoire (bon code avant la fin du temps)")]
    public float dureeClignotementVictoire = 1.2f;
    [Tooltip("Durée du noir. Quand les lumières se rallument, le monstre a disparu.")]
    public float dureeNoirVictoire = 3f;

    [Header("4. Temps fini : jumpscare, puis on recommence")]
    [Tooltip("Décoché : quand le temps est fini, le monstre reste là et rien ne se passe.")]
    public bool jumpscareQuandTempsFini = true;
    [Tooltip("Le temps est fini : les lumières clignotent (ces secondes), puis s'éteignent pour de bon (elles ne se rallument pas).")]
    public float dureeClignotementFin = 1.2f;
    [Tooltip("Secondes dans le noir complet avant que le monstre surgisse (le jumpscare).")]
    public float secondesNoirAvantJumpscare = 3f;
    public string clipJumpscare = "Jumpscare";
    [Tooltip("La boîte noire du jumpscare (cachée en dehors du jumpscare). Loin du décor : X = -20.")]
    public GameObject decorJumpscare;
    [Tooltip("0 = l'écran de la chambre, 1 = celui du corridor. Elles remplacent les caméras des joueurs pendant le jumpscare.")]
    public Camera[] camerasJumpscare = new Camera[2];
    [Tooltip("Le son du jumpscare (joué par le marqueur son_jumpscare). Sert à attendre qu'il soit fini.")]
    public AudioSource sonJumpscare;
    [Tooltip("Secondes après la fin du jumpscare (animation et son) avant de recommencer.")]
    public float secondesApresJumpscare = 1f;

    [Header("4a. Éclairage du jumpscare (dans la boîte noire)")]
    [Tooltip("Multiplie la force des lumières de la boîte noire du jumpscare (le spot « Lumière » : 1,2 dans la scène).\n" +
             "1 = comme avant. Plus haut = on voit mieux le monstre (trop haut = il devient blanc).")]
    [Range(0.5f, 4f)] public float forceLumieresJumpscare = 1.5f;

    [Tooltip("La partie à pleine force du cône des spots de la boîte noire (degrés). Avant : 22° (seul le centre du corps\n" +
             "était éclairé). Plus grand = tout le corps est éclairé. 0 = ne pas changer.")]
    [Range(0f, 120f)] public float angleInterieurJumpscare = 55f;

    [Tooltip("Une lumière d'appoint (ponctuelle), BASSE, entre la caméra et le monstre : elle éclaire ses jambes et le bas\n" +
             "de son corps, que le spot (à hauteur des yeux) laissait dans le noir. 0 = pas de lumière d'appoint.")]
    [Range(0f, 3f)] public float intensiteAppointJumpscare = 0.8f;

    [Tooltip("La hauteur de la lumière d'appoint (mètres, depuis le sol de la boîte noire).")]
    public float hauteurAppointJumpscare = 0.6f;

    [Tooltip("La portée de la lumière d'appoint (mètres).")]
    public float porteeAppointJumpscare = 6f;

    [Header("4b. Après le jumpscare : statique, puis « vous avez perdu »")]
    [Tooltip("Coché : le jumpscare est COUPÉ NET avant la fin (« Couper Jumpscare A »), la statique de télé prend les deux écrans,\n" +
             "puis un fond noir avec « Texte Defaite », puis l'écran titre. Décoché : le jumpscare va jusqu'au bout, comme avant.")]
    public bool statiqueApresJumpscare = true;

    [Tooltip("Où le jumpscare est coupé, en part de sa durée (0,7 = à 70 %) : on n'arrive jamais à la fin.")]
    [Range(0.1f, 1f)] public float couperJumpscareA = 0.7f;

    [Tooltip("Secondes de statique (vidéo Assets/Resources/Video/statique.mp4, son Sons/statique.wav, dans les deux enceintes).")]
    public float secondesStatique = 1.5f;

    [Range(0f, 1f)] public float volumeStatique = 0.6f;

    [Tooltip("Le texte sur fond noir après la statique (même apparence que l'écran de fin).")]
    [TextArea(2, 4)] public string texteDefaite = "Vous avez malheureusement perdu.\nEssayez votre chance plus tard.";

    [Tooltip("Secondes du fondu de la statique vers le fond noir avec le texte (au moins 1 s : pas de coupure sèche).")]
    [Min(0f)] public float dureeTransitionDefaite = 1.5f;

    [Tooltip("Secondes pendant lesquelles le message reste affiché (après le fondu), puis l'écran titre revient.")]
    public float secondesMessageDefaite = 7f;

    enum Phase { Attente, Intro, Avancees, Victoire, Jumpscare, Fini }

    Phase phase = Phase.Attente;
    int avancee;                  // 0 = pas encore; 1, 2, 3, 4
    float heureProchaine = -1f;   // la prochaine avancée (ou le temps fini après la dernière)
    float heureIntro = -1f;
    float restantALaVictoire = -1f;   // à la victoire, l'horloge de la chambre s'arrête sur ce temps
    bool montre;                  // le monstre est apparu au moins une fois
    Coroutine deroulement;

    bool clePrise;                // il a pris la clé de la table (et il est reparti avec)
    PorteQuiSouvre.Etat porteDuClip = PorteQuiSouvre.Etat.Main;   // où l'event « Porte » ouvrir envoie la porte
    Transform cleSuit;            // l'os de sa main que la clé suit (pendant qu'il l'emporte)
    Vector3 clePosition;          // la clé, dans le repère de cet os (sa place au moment où il l'attrape)
    Quaternion cleRotation;
    Coroutine priseDeLaCle;
    Coroutine rattrapageChambre;
    readonly System.Collections.Generic.List<Avancee> chambreEnAttente = new System.Collections.Generic.List<Avancee>();

    // « static » = survit au rechargement de la scène (comme l'étape demandée dans GestionnaireEtapes).
    // Quand l'opérateur change d'étape (liste, Ctrl+P, Ctrl+E), la scène est rechargée : le monstre reprend où il en
    // était, SANS refaire son intro. Oublié quand la scène repart au début (écran titre).
    static bool progresSauve;
    static int avanceeSauvee;
    static float secondesAvantLaSuivanteSauvees;
    static bool clePriseSauvee;


    // ======================= Appelé par le reste du jeu =======================

    /// <summary>EtapeFin : le bon code est entré. Noir, le monstre disparaît, la lumière revient. (Rien si le monstre n'est jamais venu.)</summary>
    public static IEnumerator Victoire()
    {
        if (Instance == null || !Instance.montre) yield break;
        if (Instance.phase == Phase.Jumpscare || Instance.phase == Phase.Fini) yield break;
        yield return Instance.FaireVictoire();
    }

    /// <summary>
    /// true de la FIN DE L'ÉCRAN TITRE jusqu'à la fin de son intro : les secondes d'attente avant l'intro
    /// (« Secondes Avant Intro »), le clignotement, le noir, puis son animation d'intro.
    /// Capteurs bloque alors toutes les interactions des joueurs (Capteurs.InteractionsBloquees) :
    /// pas de « temps mort » où on peut toucher aux installations, et le mode des lumières ne change pas.
    /// </summary>
    public static bool IntroEnCours =>
        Instance != null &&
        (Instance.phase == Phase.Intro || (Instance.phase == Phase.Attente && Instance.heureIntro >= 0f));

    /// <summary>Opérateur (Ctrl+M) : la prochaine avancée tout de suite.</summary>
    public static void AvancerMaintenant()
    {
        if (Instance == null) return;
        if (Instance.phase == Phase.Avancees) Instance.heureProchaine = Time.time;
        else if (Instance.phase == Phase.Attente) Instance.heureIntro = Time.time;   // l'intro tout de suite
    }

    /// <summary>Opérateur (Ctrl+J) : le temps est fini tout de suite (jumpscare, puis on recommence).</summary>
    public static void TempsFiniMaintenant()
    {
        if (Instance == null || Instance.phase == Phase.Jumpscare) return;
        Instance.StopAllCoroutines();
        Instance.deroulement = Instance.StartCoroutine(Instance.TempsFini(true));
    }

    /// <summary>
    /// Pour l'horloge de la chambre (HorlogeCompteARebours) : les secondes qui restent avant le jumpscare.
    /// Avant que le monstre commence (écran titre, intro) : le temps total (2 ou 4 minutes, DureeExperience). Figé à la victoire.
    /// 0 quand le temps est fini. -1 = pas de monstre dans la scène.
    /// </summary>
    public static float SecondesRestantes
    {
        get
        {
            if (Instance == null) return -1f;
            MonstreDirecteur m = Instance;
            switch (m.phase)
            {
                case Phase.Avancees: return m.TempsRestant();
                case Phase.Jumpscare: return 0f;
                case Phase.Victoire:
                case Phase.Fini: return Mathf.Max(0f, m.restantALaVictoire);
                default: return m.TempsTotal;
            }
        }
    }

    /// <summary>Vrai pendant que le temps file (ses avancées) : les deux points de l'horloge clignotent.</summary>
    public static bool CompteARebours => Instance != null && Instance.phase == Phase.Avancees;

    /// <summary>Une ligne pour le panneau opérateur.</summary>
    public static string InfoOperateur()
    {
        if (Instance == null) return "";
        MonstreDirecteur m = Instance;
        switch (m.phase)
        {
            case Phase.Attente:
                return m.heureIntro < 0f
                    ? "<b>Monstre</b> : attend la fin de l'écran titre."
                    : $"<b>Monstre</b> : les lumières s'éteignent dans {Mathf.Max(0f, m.heureIntro - Time.time):0} s (Ctrl+M : tout de suite). " +
                      "Interactions des joueurs BLOQUÉES jusqu'à la fin de l'intro.";
            case Phase.Intro:
                return "<b>Monstre</b> : intro (coupure de courant, il apparaît). Interactions des joueurs BLOQUÉES jusqu'à la fin de l'intro.";
            case Phase.Avancees:
                float reste = m.TempsRestant();
                string cle = m.clePrise ? "il a pris la clé"
                    : m.priseDeLaCle != null ? "il prend la clé!"
                    : "la clé est sur la table (il vient la prendre après les couleurs, avant les indices)";
                return $"<b>Monstre</b> : avancée {m.avancee} sur {m.avancees.Length} · temps restant {Mathf.FloorToInt(reste / 60f)}:{Mathf.FloorToInt(reste % 60f):00} sur {DureeExperience.Minutes}:00" +
                       $" · {cle}\n   (Ctrl+M avancer · Ctrl+J temps fini)";
            case Phase.Victoire:
                return "<b>Monstre</b> : victoire! Il disparaît dans le noir.";
            case Phase.Jumpscare:
                return "<b>Monstre</b> : temps fini. Coupure de courant, jumpscare dans le noir, puis on recommence.";
            default:
                return m.montre ? "<b>Monstre</b> : parti." : "<b>Monstre</b> : pas dans cette partie (on a sauté directement à la fin).";
        }
    }


    // ======================= Déroulement =======================

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;

        // La scène va être rechargée (changement d'étape) : on retient où il en est.
        progresSauve = phase == Phase.Avancees;
        avanceeSauvee = avancee;
        secondesAvantLaSuivanteSauvees = Mathf.Max(0f, heureProchaine - Time.time);
        clePriseSauvee = clePrise || cleSuit != null || priseDeLaCle != null;
    }

    void Start()
    {
        // La scène vient d'être chargée : tout est caché.
        if (monstreCouloir != null) monstreCouloir.gameObject.SetActive(false);
        if (monstreChambre != null) monstreChambre.gameObject.SetActive(false);
        if (monstreJumpscare != null) monstreJumpscare.gameObject.SetActive(false);
        if (decorJumpscare != null) decorJumpscare.SetActive(false);
        if (monstreCouloir != null) monstreCouloir.jouerLesPas = pasDesMarqueursDeLoic;
        if (monstreChambre != null) monstreChambre.jouerLesPas = pasDesMarqueursDeLoic;

        // Ses sons sont chargés d'avance : dans le build, rien ne doit attendre le disque au moment où ils jouent.
        foreach (AudioSource son in new[] { sonApparition, sonIntroCouloir, sonIntroChambre, sonPriseCle, sonJumpscare })
        {
            if (son != null && son.clip != null) son.clip.LoadAudioData();
        }

        deroulement = StartCoroutine(Deroulement());
    }

    /// <summary>
    /// « 2 - Indices » (EtapeTimeline) commence : il vient d'abord prendre la clé sur la table encore vide.
    /// L'étape attend qu'il soit reparti avec, puis fait tomber les têtes et les journaux.
    /// (Rien à attendre s'il n'y a pas de monstre, ou s'il a déjà pris la clé.)
    /// </summary>
    public static IEnumerator PrendreLaCleAvantLesIndices()
    {
        MonstreDirecteur m = Instance;
        if (m == null || m.monstreChambre == null || m.cleDeLaScene == null || m.clePrise) yield break;

        // Son intro doit être finie (seulement si l'opérateur a sauté les couleurs pendant l'intro).
        float limite = Time.time + 40f;
        while (m != null && (m.phase == Phase.Attente || m.phase == Phase.Intro))
        {
            if (Time.time > limite) yield break;
            yield return null;
        }
        if (m == null || m.phase != Phase.Avancees) yield break;   // victoire, jumpscare...

        if (m.secondesAvantLeBras > 0f) yield return new WaitForSeconds(m.secondesAvantLeBras);
        if (m == null) yield break;
        if (!m.clePrise && m.priseDeLaCle == null) m.priseDeLaCle = m.StartCoroutine(m.PrendreLaCle());
        while (m != null && m.priseDeLaCle != null) yield return null;   // jusqu'à ce qu'il soit reparti avec
        if (m != null && m.secondesApresLaCle > 0f) yield return new WaitForSeconds(m.secondesApresLaCle);
    }

    /// <summary>
    /// Animation Event « Porte » (MonstreAnime.Porte) : « ouvrir » = l'angle prévu pour l'animation en cours
    /// (la clé, sa main ou sa tête), « fermer » = fermée.
    /// </summary>
    public static void BougerLaPorte(string etat)
    {
        if (Instance == null || Instance.porteChambre == null || string.IsNullOrEmpty(etat)) return;
        switch (etat.Trim().ToLowerInvariant())
        {
            case "fermer": Instance.porteChambre.Aller(PorteQuiSouvre.Etat.Fermee); break;
            case "ouvrir":
            case "entrouvrir": Instance.porteChambre.Aller(Instance.porteDuClip); break;
            default:
                Debug.LogWarning($"[Monstre] Event « Porte » : « {etat} » inconnu. Écrire ouvrir ou fermer.");
                break;
        }
    }

    /// <summary>On saute l'étape des indices (opérateur) : il a déjà pris la clé, elle n'est plus sur la table.</summary>
    public static void CleDejaPrise()
    {
        if (Instance == null || Instance.cleDeLaScene == null) return;
        Instance.clePrise = true;
        Instance.cleDeLaScene.gameObject.SetActive(false);
    }

    /// <summary>
    /// Pendant qu'il l'emporte, la clé suit sa main. LateUpdate : après l'Animator, à la vraie place de sa main cette image-ci.
    /// (La clé fait partie du modèle Couloir : on ne la change pas de parent, elle copie la position de l'os.)
    /// </summary>
    void LateUpdate()
    {
        if (cleSuit != null && cleDeLaScene != null)
        {
            cleDeLaScene.SetPositionAndRotation(cleSuit.TransformPoint(clePosition), cleSuit.rotation * cleRotation);
        }
    }

    /// <summary>Il est reparti avec la clé : elle disparaît (elle est derrière la porte, dans sa main).</summary>
    void CleEmportee()
    {
        cleSuit = null;
        if (cleDeLaScene != null) cleDeLaScene.gameObject.SetActive(false);
    }

    IEnumerator Deroulement()
    {
        // 1. D'où vient-on? Début de l'expérience (étape 0, écran titre) ou changement d'étape par l'opérateur.
        phase = Phase.Attente;
        GestionnaireEtapes jeu;
        while (true)
        {
            jeu = GestionnaireEtapes.Instance;
            if (jeu != null && jeu.Etapes != null && jeu.IndexActuel >= 0) break;
            yield return null;
        }
        bool depuisLEcranTitre = jeu.IndexActuel == 0;
        bool reprise = !depuisLEcranTitre && progresSauve;
        if (depuisLEcranTitre) progresSauve = false;   // nouvelle partie : on oublie l'ancienne
        if (reprise && clePriseSauvee) CleDejaPrise();   // il l'avait déjà prise : elle n'est plus sur la table

        // 2. On attend que la scène soit visible : écran titre passé, fondu fini, objets réveillés.
        while (!SceneVisible()) yield return null;
        if (ConciergeFin.EtapeFinEnCours())
        {
            phase = Phase.Fini;   // on a sauté directement à la fin : pas de monstre
            progresSauve = false;
            yield break;
        }

        if (!depuisLEcranTitre)
        {
            // L'opérateur a changé d'étape (la scène a été rechargée) : PAS d'intro, il est déjà là, derrière la porte
            // (PoserReprise l'entrouvre si sa main ou sa tête y sont déjà).
            if (porteChambre != null) porteChambre.Placer(PorteQuiSouvre.Etat.Fermee);
            montre = true;
            if (reprise)
            {
                int depart = Mathf.Clamp(avanceeSauvee, 1, avancees.Length);
                Debug.Log($"[Monstre] Changement d'étape : il reprend à l'avancée {depart}, sans intro.");
                yield return Avancees(depart, secondesAvantLaSuivanteSauvees, false);
            }
            else
            {
                Debug.Log("[Monstre] Changement d'étape : pas d'intro, il commence directement ses avancées.");
                yield return Avancees(1, SecondesParAvancee, true);
            }
            yield break;
        }

        // 3. Début de l'expérience : l'intro, quelques secondes après l'écran titre.
        heureIntro = Time.time + secondesAvantIntro;
        while (Time.time < heureIntro) yield return null;

        // 2. Intro : clignotement, noir (la porte s'ouvre, le monstre apparaît), lumière, puis son intro.
        phase = Phase.Intro;
        Coupure noir = Coupure.Obtenir();
        yield return noir.Clignoter(dureeClignotement);

        // Chaque morceau est protégé : une erreur (animation, son...) ne doit JAMAIS laisser la pièce dans le noir.
        Essayer(() => { if (porteChambre != null) porteChambre.Ouvrir(); }, "ouvrir la porte");
        Essayer(() => { if (monstreCouloir != null) monstreCouloir.Poser(introCouloir); }, "poser le monstre du corridor");
        Essayer(() => { if (monstreChambre != null) monstreChambre.Poser(introChambre); }, "poser le monstre de la chambre");
        montre = true;
        yield return new WaitForSeconds(dureeNoirIntro);

        // La lumière revient : on le voit. Le son d'apparition part en même temps que la lumière.
        Essayer(() => Jouer(sonApparition), "jouer le son d'apparition");
        yield return noir.Rallumer();
        yield return new WaitForSeconds(secondesImmobile);

        Essayer(() => { if (monstreCouloir != null) monstreCouloir.Jouer(introCouloir); }, "jouer l'intro du corridor");
        Essayer(() => { if (monstreChambre != null) monstreChambre.Jouer(introChambre); }, "jouer l'intro de la chambre");
        Essayer(() => Jouer(sonIntroCouloir), "jouer le son de l'intro du corridor");
        Essayer(() => Jouer(sonIntroChambre), "jouer le son de l'intro de la chambre");
        float dureeIntro = 0f;
        Essayer(() => dureeIntro = Mathf.Max(Longueur(monstreCouloir, introCouloir), Longueur(monstreChambre, introChambre)), "mesurer l'intro");
        float finIntro = Time.time + dureeIntro;
        while (Time.time < finIntro) yield return null;

        // Il est sorti par la porte : elle est fermée derrière lui (déjà faite si son intro a un event « Porte »).
        if (porteChambre != null) porteChambre.Aller(PorteQuiSouvre.Etat.Fermee);

        // 4. Les avancées.
        yield return Avancees(1, SecondesParAvancee, true);
    }

    /// <summary>
    /// Les avancées, une toutes les « SecondesParAvancee » (30 s ou 60 s), à partir de « depart ».
    /// « jouerLaPremiere » faux = reprise après un changement d'étape : il est directement dans l'état de cette avancée.
    /// Une avancée après la dernière : le temps est fini.
    /// </summary>
    IEnumerator Avancees(int depart, float avantLaSuivante, bool jouerLaPremiere)
    {
        phase = Phase.Avancees;
        for (avancee = depart; avancee <= avancees.Length; avancee++)
        {
            bool premiere = avancee == depart;
            if (premiere && !jouerLaPremiere) PoserReprise(avancee);
            else JouerAvancee(avancees[avancee - 1]);
            Debug.Log($"[Monstre] Avancée {avancee} sur {avancees.Length}.");

            heureProchaine = Time.time + (premiere ? avantLaSuivante : SecondesParAvancee);
            while (Time.time < heureProchaine) yield return null;
        }
        avancee = avancees.Length;

        // Le temps est fini (pas de bon code à temps).
        yield return TempsFini(false);
    }

    void JouerAvancee(Avancee a)
    {
        if (a == null) return;
        if (monstreCouloir != null && !string.IsNullOrEmpty(a.couloir)) monstreCouloir.Jouer(a.couloir, a.couloirEnsuite);
        // La clé n'est jamais dans les avancées : il la prend au début des indices (PrendreLaCleAvantLesIndices).
        if (monstreChambre != null && !string.IsNullOrEmpty(a.chambre) && a.chambre != clipCle)
        {
            if (chambreApresLaCle && !clePrise) chambreEnAttente.Add(a);
            else JouerChambre(a);
        }
    }

    /// <summary>Une animation des avancées dans la chambre (sa main, sa tête dans la porte), avec la porte.</summary>
    void JouerChambre(Avancee a, bool avecEnsuite = true)
    {
        monstreChambre.Jouer(a.chambre, avecEnsuite ? a.chambreEnsuite : null);
        PorteAuDebut(a.chambre, EtatPorte(a));
    }

    /// <summary>
    /// La porte quand une animation de la chambre commence. Si elle a des events « Porte » (dans l'import de Monstre.fbx),
    /// ce sont eux qui la bougent, au bon moment. Sinon, elle s'ouvre tout de suite : avant lui, jamais à travers lui.
    /// </summary>
    void PorteAuDebut(string clip, PorteQuiSouvre.Etat etat)
    {
        porteDuClip = etat;   // l'event « Porte » ouvrir de cette animation ira à cet angle
        if (porteChambre == null || monstreChambre == null) return;
        if (!monstreChambre.AUnEvent(clip, nameof(MonstreAnime.Porte))) porteChambre.Aller(etat);
    }

    /// <summary>Sa 1re apparition dans la chambre (avancée 3) : pour sa main. Les suivantes : pour sa tête.</summary>
    PorteQuiSouvre.Etat EtatPorte(Avancee a)
    {
        int rang = 0;
        foreach (Avancee x in avancees)
        {
            if (x == null || string.IsNullOrEmpty(x.chambre) || x.chambre == clipCle) continue;
            rang++;
            if (x == a) return rang == 1 ? PorteQuiSouvre.Etat.Main : PorteQuiSouvre.Etat.Tete;
        }
        return PorteQuiSouvre.Etat.Fermee;
    }

    /// <summary>Reprise après un changement d'étape : directement dans l'état de l'avancée « numero » (sans rejouer ce qui précède).</summary>
    void PoserReprise(int numero)
    {
        Avancee corridor = null, chambre = null;
        for (int i = 0; i < numero && i < avancees.Length; i++)
        {
            Avancee a = avancees[i];
            if (a == null) continue;
            if (!string.IsNullOrEmpty(a.couloir)) corridor = a;
            if (!string.IsNullOrEmpty(a.chambre) && a.chambre != clipCle)
            {
                if (chambreApresLaCle && !clePrise) chambreEnAttente.Add(a);   // sa tête attend qu'il ait pris la clé
                else chambre = a;
            }
        }
        if (corridor != null && monstreCouloir != null) PoserDansSonEtat(monstreCouloir, corridor.couloir, corridor.couloirEnsuite);
        if (chambre != null && monstreChambre != null) PoserDansSonEtat(monstreChambre, chambre.chambre, chambre.chambreEnsuite);
        if (porteChambre != null) porteChambre.Placer(chambre != null ? EtatPorte(chambre) : PorteQuiSouvre.Etat.Fermee);
    }

    /// <summary>Sa boucle s'il en a une, sinon la dernière image de l'animation.</summary>
    static void PoserDansSonEtat(MonstreAnime monstre, string clip, string ensuite)
    {
        if (!string.IsNullOrEmpty(ensuite)) monstre.Jouer(ensuite);
        else monstre.PoserFin(clip);
    }

    /// <summary>
    /// Il passe le bras par la porte de la chambre et prend LA clé de la table : au moment où sa main l'attrape,
    /// la clé de la scène s'accroche à l'os « Cles » de sa main, part avec lui, puis disparaît derrière la porte.
    /// </summary>
    IEnumerator PrendreLaCle()
    {
        Debug.Log("[Monstre] Couleurs réussies : il vient prendre la clé.");
        monstreChambre.Jouer(clipCle);
        PorteAuDebut(clipCle, PorteQuiSouvre.Etat.PourLaCle);   // pour son bras
        float duree = Longueur(monstreChambre, clipCle);
        float prise = Mathf.Clamp(momentPriseCle, 0f, duree);
        if (sonPriseCle != null && sonPriseCle.clip != null) sonPriseCle.PlayDelayed(Mathf.Max(0f, prise - avanceSonPriseCle));

        yield return new WaitForSeconds(prise);
        Transform main = monstreChambre.Os(MonstreAnime.OsCles);
        if (cleDeLaScene != null && main != null)
        {
            // Sa main est dessus : à partir de maintenant, la clé suit l'os (là où elle est, sans sauter).
            clePosition = main.InverseTransformPoint(cleDeLaScene.position);
            cleRotation = Quaternion.Inverse(main.rotation) * cleDeLaScene.rotation;
            cleSuit = main;
        }

        yield return new WaitForSeconds(Mathf.Max(0f, duree - prise));
        CleEmportee();   // partie avec lui, derrière la porte
        if (porteChambre != null) porteChambre.Aller(PorteQuiSouvre.Etat.Fermee);   // il est reparti (déjà fait par un event « Porte »)
        clePrise = true;
        priseDeLaCle = null;
        Debug.Log("[Monstre] Il a pris la clé.");

        // Les joueurs étaient lents : sa tête dans la porte (avancées déjà passées) arrive maintenant.
        if (chambreEnAttente.Count > 0) rattrapageChambre = StartCoroutine(RattraperChambre());
    }

    IEnumerator RattraperChambre()
    {
        while (chambreEnAttente.Count > 0)
        {
            Avancee a = chambreEnAttente[0];
            chambreEnAttente.RemoveAt(0);
            bool derniere = chambreEnAttente.Count == 0;
            JouerChambre(a, derniere);
            if (!derniere) yield return new WaitForSeconds(Longueur(monstreChambre, a.chambre));
        }
        rattrapageChambre = null;
    }

    void ArreterLaChambre()
    {
        if (cleSuit != null) CleEmportee();   // arrêté pendant qu'il l'emportait : elle part avec lui
        if (priseDeLaCle != null) StopCoroutine(priseDeLaCle);
        if (rattrapageChambre != null) StopCoroutine(rattrapageChambre);
        priseDeLaCle = null;
        rattrapageChambre = null;
        chambreEnAttente.Clear();
    }

    IEnumerator FaireVictoire()
    {
        StopAllCoroutines();   // (cette victoire tourne dans EtapeFin : elle n'est pas arrêtée)
        deroulement = null;
        priseDeLaCle = null;
        rattrapageChambre = null;
        restantALaVictoire = phase == Phase.Avancees ? TempsRestant() : TempsTotal;   // l'horloge de la chambre s'arrête là
        phase = Phase.Victoire;
        Debug.Log("[Monstre] Victoire avant la fin du temps : coupure de courant, le monstre disparaît.");

        Coupure noir = Coupure.Obtenir();
        yield return noir.Clignoter(dureeClignotementVictoire);

        if (monstreCouloir != null) monstreCouloir.Cacher();
        if (monstreChambre != null) monstreChambre.Cacher();
        if (cleSuit != null) CleEmportee();   // il l'avait dans la main : elle disparaît avec lui
        JournauxQuiTombent.ToutFaireDisparaitre();   // l'énigme est finie : la table est vide quand la lumière revient
        Arreter(sonIntroCouloir);
        Arreter(sonIntroChambre);
        yield return new WaitForSeconds(dureeNoirVictoire);

        yield return noir.Rallumer();
        phase = Phase.Fini;
    }

    IEnumerator TempsFini(bool parOperateur)
    {
        if (!jumpscareQuandTempsFini && !parOperateur)
        {
            phase = Phase.Fini;
            Debug.Log("[Monstre] Temps fini (pas de jumpscare : « Jumpscare Quand Temps Fini » est décoché).");
            yield break;
        }

        phase = Phase.Jumpscare;
        ArreterLaChambre();

        // La statique est préparée tout de suite (la vidéo prend un moment à décoder) : prête pour la coupure.
        EcranStatique statique = statiqueApresJumpscare
            ? EcranStatique.Preparer(Resources.Load<UnityEngine.Video.VideoClip>("Video/statique"),
                                     Resources.Load<AudioClip>("Sons/statique"), volumeStatique)
            : null;
        Debug.Log(parOperateur ? "[Monstre] Ctrl+J : coupure de courant, jumpscare, puis on recommence."
                               : "[Monstre] Temps fini : coupure de courant, jumpscare, puis on recommence.");

        // 1. Les lumières clignotent et s'éteignent... et ne se rallument pas.
        Coupure noir = Coupure.Obtenir();
        yield return noir.Clignoter(dureeClignotementFin);
        if (monstreCouloir != null) monstreCouloir.Cacher();
        if (monstreChambre != null) monstreChambre.Cacher();
        Arreter(sonIntroCouloir);
        Arreter(sonIntroChambre);
        yield return new WaitForSeconds(secondesNoirAvantJumpscare);

        // 2. Dans le noir, le monstre surgit : les caméras du jumpscare remplacent celles des joueurs, sur les mêmes écrans.
        if (decorJumpscare != null) decorJumpscare.SetActive(true);
        Essayer(EclairerLeJumpscare, "éclairer le jumpscare");
        ActiverEcrans ecrans = FindFirstObjectByType<ActiverEcrans>();
        if (camerasJumpscare != null && camerasJumpscare.Length >= 2)
        {
            if (camerasJumpscare[0] != null) camerasJumpscare[0].targetDisplay = ActiverEcrans.Ecran(ActiverEcrans.Role.Chambre);
            if (camerasJumpscare[1] != null) camerasJumpscare[1].targetDisplay = ActiverEcrans.Ecran(ActiverEcrans.Role.Corridor);
            foreach (Camera camera in camerasJumpscare)
            {
                if (camera != null) camera.enabled = true;
            }

            // Les aperçus du panneau debug montrent aussi le jumpscare.
            ActiverEcrans.MontrerCamera(ActiverEcrans.Role.Chambre, camerasJumpscare[0]);
            ActiverEcrans.MontrerCamera(ActiverEcrans.Role.Corridor, camerasJumpscare[1]);
        }
        if (ecrans != null)
        {
            if (ecrans.cameraChambre != null) ecrans.cameraChambre.enabled = false;
            if (ecrans.cameraCorridor != null) ecrans.cameraCorridor.enabled = false;
        }
        noir.Opacite = 0f;

        float duree = 0f;
        if (monstreJumpscare != null)
        {
            monstreJumpscare.Jouer(clipJumpscare);
            duree = Longueur(monstreJumpscare, clipJumpscare);
        }

        // Le son : lancé par le marqueur « son_jumpscare » de Loïc, au début de l'animation. Filet de sécurité :
        // s'il ne joue toujours pas 2 images plus tard, on le lance nous-mêmes.
        yield return null;
        yield return null;
        if (sonJumpscare != null && sonJumpscare.clip != null)
        {
            if (!sonJumpscare.isPlaying)
            {
                sonJumpscare.Play();
                Debug.Log("[Monstre] Le marqueur son_jumpscare n'a pas lancé le son : lancé directement.");
            }
            Debug.Log($"[Monstre] Son du jumpscare : « {sonJumpscare.clip.name} » ({sonJumpscare.clip.length:0.0} s), " +
                      $"joue : {sonJumpscare.isPlaying}, volume {sonJumpscare.volume:0.00}.");
            duree = Mathf.Max(duree, sonJumpscare.clip.length);
        }
        if (statique != null)
        {
            // Coupé net à « Couper Jumpscare A » : le son du jumpscare s'arrête, la statique prend les deux écrans.
            yield return new WaitForSeconds(duree * Mathf.Clamp01(couperJumpscareA));
            Arreter(sonJumpscare);
            statique.Montrer();
            yield return new WaitForSeconds(secondesStatique);

            // Fond noir et « Vous avez malheureusement perdu » (même apparence que l'écran de fin), SOUS la statique;
            // la statique s'efface en fondu (image et son) et laisse apparaître le message.
            EtapeFin fin = FindAnyObjectByType<EtapeFin>(FindObjectsInactive.Include);
            EcranTitre.Reglages reglages = fin != null ? fin.ecranFin.AvecTexte(texteDefaite)
                                                       : new EcranTitre.Reglages { texte = texteDefaite };
            EcranTitre.Creer(reglages, "Écran « vous avez perdu » (créé par le Monstre)", enFondu: false, sansLogo: true);
            yield return statique.Disparaitre(Mathf.Max(1f, dureeTransitionDefaite));
            yield return new WaitForSeconds(secondesMessageDefaite);
        }
        else
        {
            yield return new WaitForSeconds(duree + secondesApresJumpscare);
        }

        // Noir, puis on recommence au début (la scène est rechargée : tout revient comme avant).
        Coupure.Obtenir().Noir();
        yield return null;
        phase = Phase.Fini;
        if (GestionnaireEtapes.Instance != null) GestionnaireEtapes.Instance.Recommencer();
    }


    // ======================= Outils =======================

    /// <summary>
    /// Plus de lumière sur le monstre du jumpscare : les lumières de la boîte noire plus fortes et plus larges,
    /// et une lumière d'appoint basse pour ses jambes. (La scène est rechargée après : tout revient comme avant.)
    /// </summary>
    void EclairerLeJumpscare()
    {
        if (decorJumpscare != null)
        {
            foreach (Light lumiere in decorJumpscare.GetComponentsInChildren<Light>(true))
            {
                lumiere.intensity *= forceLumieresJumpscare;
                if (lumiere.type == LightType.Spot && angleInterieurJumpscare > 0f)
                    lumiere.innerSpotAngle = Mathf.Min(angleInterieurJumpscare, lumiere.spotAngle);
            }
        }

        if (intensiteAppointJumpscare <= 0f || camerasJumpscare == null || camerasJumpscare.Length == 0 || camerasJumpscare[0] == null) return;

        // Devant la caméra, à 0,5 m, basse : elle éclaire le bas du corps de face.
        Transform camera = camerasJumpscare[0].transform;
        Vector3 devant = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
        Vector3 position = camera.position + devant * 0.5f;
        position.y = (decorJumpscare != null ? decorJumpscare.transform.position.y : 0f) + hauteurAppointJumpscare;

        var objet = new GameObject("Lumière d'appoint du jumpscare (créée par le Monstre)");
        objet.transform.SetParent(decorJumpscare != null ? decorJumpscare.transform : transform, true);
        objet.transform.position = position;
        var appoint = objet.AddComponent<Light>();
        appoint.type = LightType.Point;
        appoint.shadows = LightShadows.None;
        appoint.intensity = intensiteAppointJumpscare;
        appoint.range = porteeAppointJumpscare;
        appoint.color = new Color(1f, 0.95f, 0.9f);
    }

    /// <summary>Fait l'action; si elle plante, l'erreur va dans la Console mais l'intro continue (les lumières se rallument).</summary>
    static void Essayer(Action action, string quoi)
    {
        try { action(); }
        catch (Exception e) { Debug.LogError($"[Monstre] Erreur en voulant {quoi} : {e.Message}\n{e.StackTrace}"); }
    }

    static bool SceneVisible()
    {
        GestionnaireEtapes jeu = GestionnaireEtapes.Instance;
        return jeu != null && jeu.Etapes != null && jeu.IndexActuel >= 1 && !Capteurs.EnPause && !EcranTitre.EstAffiche;
    }

    /// <summary>
    /// Secondes entre deux avancées : les avancées se partagent la durée choisie dans le panneau debug (DureeExperience).
    /// Le temps est fini une avancée après la dernière : 4 × 30 s = 2 min, ou 4 × 60 s = 4 min.
    /// </summary>
    float SecondesParAvancee => DureeExperience.Secondes / Mathf.Max(1, avancees.Length);

    float TempsTotal => Mathf.Max(0, avancees.Length) * SecondesParAvancee;

    float TempsRestant()
    {
        int restantes = Mathf.Max(0, avancees.Length - avancee);
        return Mathf.Max(0f, heureProchaine - Time.time) + restantes * SecondesParAvancee;
    }

    static float Longueur(MonstreAnime monstre, string clip) => monstre != null ? monstre.Longueur(clip) : 0f;

    static void Jouer(AudioSource son)
    {
        if (son != null && son.clip != null) son.Play();
    }

    static void Arreter(AudioSource son)
    {
        if (son != null) son.Stop();
    }
}

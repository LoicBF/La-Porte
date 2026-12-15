using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les journaux de la bibliothèque (étape « 2 - Indices ») : un journal par tête, avec l'affiche
/// « HELP WANTED » de cette tête (et son numéro) sur la couverture.
///
/// À chaque partie, ReglagesJeu choisit les têtes qui tombent. Les journaux de CES têtes tombent de la
/// bibliothèque sur la table, couverture vers le haut, en même temps que leur tête. Des LEURRES tombent avec
/// eux (les journaux d'autres têtes, au hasard) pour remplir toutes les arrivées : 4 journaux sur la table,
/// dont 2 seulement sont les bons. Chaque leurre tombe en même temps qu'une des têtes, et les places sont
/// tirées au hasard : on ne peut pas deviner les bons journaux par leur place ou leur moment.
/// Le journal glisse hors de l'étagère, tombe en tournant et rebondit un peu sur la table.
///
/// Chiffres phosphorescents : le numéro est peint par-dessus le visage (texture d'émission du matériau).
/// Sur les journaux tombés, il brille en vert quand la lumière de la pièce est éteinte (interrupteur levé),
/// baisse doucement dans le noir comme de la vraie peinture phosphorescente, et se recharge à la lumière.
/// Éclairée, la pièce montre les visages; dans le noir, les numéros.
///
///   - « Journaux » : un par tête, DANS LE MÊME ORDRE que ReglagesJeu → Tetes.
///   - « Arrivées » : où les journaux atterrissent (objets vides sur la table), une par journal qui tombe
///     (ReglagesJeu.NombreDeJournauxSurLaTable). On peut les déplacer à la main; aucun journal ne doit en toucher un autre.
///     La flèche bleue (avant) d'une arrivée = le haut de l'affiche : la tourner vers le fond de la pièce
///     pour que l'affiche se lise à l'endroit depuis la caméra de la pièce.
///   - Sélectionner cet objet (ou une arrivée) pour voir dans la Scene, en jaune, le journal posé à chaque arrivée.
///
/// Branché sur l'étape « 2 - Indices » (EtapeTimeline) : Au Debut → Lacher, Etat Final → PoserSurLaTable.
/// Le menu « La Porte → Brancher les journaux » crée et branche tout.
/// </summary>
public class JournauxQuiTombent : MonoBehaviour
{
    [Tooltip("Un journal par tête, dans le même ordre que ReglagesJeu → Tetes.")]
    public Transform[] journaux = new Transform[0];

    [Tooltip("Où les journaux atterrissent sur la table : une par journal qui tombe (les têtes tombées + les leurres).\n" +
             "Flèche bleue = haut de l'affiche.")]
    public Transform[] arrivees = new Transform[0];

    [Header("Leurres")]
    [Tooltip("Coché : à chaque partie, chaque journal reçoit une arrivée au hasard (on ne devine pas les bons par leur place).\n" +
             "Décoché : les journaux des têtes tombées vont sur les premières arrivées (dans l'ordre de chute), les leurres sur les autres.")]
    public bool placesAuHasard = true;

    [Tooltip("Les journaux qui tombent au même moment (le bon et un leurre) partent chacun avec un petit retard au hasard,\n" +
             "de 0 à ce nombre de secondes : on ne devine pas le bon par l'ordre. 0 = exactement ensemble.")]
    public float ecartDansLaPaire = 0.3f;

    [Header("Rythme")]
    [Tooltip("Coché : chaque journal tombe EN MÊME TEMPS que sa tête dans le corridor (mêmes délais que « Têtes qui tombent »);\n" +
             "les deux délais ci-dessous ne servent pas. Décoché : les journaux suivent leurs propres délais.")]
    public bool enMemeTempsQueLesTetes = true;

    [Tooltip("Les têtes à suivre (si « En Meme Temps Que Les Tetes »). Vide = trouvées toutes seules.")]
    public TetesQuiTombent tetes;

    [Tooltip("Temps (secondes) entre le début de l'étape et la chute du 1er journal.")]
    public float delaiAvantLePremier = 0.5f;

    [Tooltip("Temps (secondes) entre la chute de deux journaux.")]
    public float delaiEntreLesJournaux = 0.7f;

    [Header("Son")]
    [Tooltip("Joué quand CHAQUE journal commence à glisser hors de l'étagère (ex. : journal-tombe), dans la chambre. Vide = aucun son.")]
    public AudioSource sonChute;

    [Header("Chute")]
    [Tooltip("Temps (secondes) pendant lequel le journal glisse hors de l'étagère avant de tomber.")]
    public float dureeSortie = 0.25f;

    [Tooltip("Distance (mètres) dont le journal glisse vers la pièce avant de tomber.")]
    public float distanceSortie = 0.12f;

    [Tooltip("De combien (degrés) le journal penche vers la pièce en sortant de l'étagère.")]
    public float bascule = 20f;

    [Tooltip("Petit saut vers le haut (m/s) au moment de tomber. 0 = il tombe tout droit.")]
    public float elan = 0.8f;

    [Tooltip("Gravité (m/s²). Plus grand = chute plus rapide.")]
    public float gravite = 9.81f;

    [Tooltip("Hauteur (mètres) du rebond sur la table. 0 = pas de rebond.")]
    public float rebond = 0.025f;

    [Tooltip("Durée (secondes) du rebond.")]
    public float dureeRebond = 0.18f;

    [Tooltip("Les journaux qui tombent grossissent un peu pendant la chute, pour mieux se voir sur la table.\n" +
             "1 = même taille que sur l'étagère, 1,15 = 15 % plus grands. Ceux qui restent sur l'étagère ne changent pas.")]
    [Range(1f, 2f)] public float agrandissement = 1.15f;

    [Header("Chiffres phosphorescents")]
    [Tooltip("La lumière de la pièce : les chiffres brillent quand elle est éteinte.\n" +
             "Vide = la LumiereInterrupteur « inversée » de la scène (Point Light (7)), trouvée toute seule.")]
    public LumiereInterrupteur lumierePiece;

    [Tooltip("La couleur de la lueur (vert phosphorescent).")]
    [ColorUsage(false, true)] public Color couleurLueur = new Color(0.55f, 1f, 0.4f);

    [Tooltip("La force de la lueur, pièce dans le noir et peinture « chargée ».")]
    public float intensiteLueur = 1.2f;

    [Tooltip("Dans le noir, la lueur baisse jusqu'à cette part de sa force (1 = ne baisse pas).")]
    [Range(0f, 1f)] public float lueurMinimum = 0.55f;

    [Tooltip("Temps (secondes) pour que la lueur baisse de sa force maximum à « Lueur Minimum », dans le noir.")]
    public float dureeDeclin = 25f;

    [Tooltip("Temps (secondes) de lumière pour recharger complètement la peinture.")]
    public float dureeRecharge = 2f;


    /// <summary>
    /// Ce qu'il faut savoir d'un journal pour le poser à plat, couverture en haut. Exprimé dans le repère
    /// tourné du journal : reste vrai où qu'il soit. Mesuré dans l'éditeur et enregistré dans la scène,
    /// parce que dans un build le maillage (Read/Write désactivé) ne peut pas être lu.
    /// </summary>
    [System.Serializable]
    public struct Mesures
    {
        public Vector3 versLeCentre;   // de la position du journal à son centre
        public Vector3 normale;        // la couverture regarde par là
        public Vector3 hautAffiche;    // le haut de l'affiche
        public float epaisseur, largeur, hauteur;
        public int couverture;         // le numéro du matériau de la couverture (celui qui brille)
    }

    [HideInInspector] public Mesures[] mesures = new Mesures[0];
    bool[] tombe;
    bool prepare;
    Vector3[] echellesDOrigine;   // la taille de chaque journal sur l'étagère

    // Cette partie : les journaux qui vont sur la table (ceux des têtes tombées dans l'ordre de chute, puis les leurres),
    // l'arrivée de chacun, et avec quelle tête il tombe (0 = la 1re).
    int[] aPoser = new int[0];
    int[] place = new int[0];
    int[] moment = new int[0];

    static readonly int idCouleurEmission = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock bloc;
    float charge = 1f;   // la peinture phosphorescente : 1 = chargée, baisse dans le noir


    void Start()
    {
        if (lumierePiece == null)
        {
            foreach (LumiereInterrupteur lumiere in FindObjectsByType<LumiereInterrupteur>(FindObjectsSortMode.None))
            {
                if (lumierePiece == null || lumiere.inverser) lumierePiece = lumiere;
            }
        }
        AppliquerLueur(0f);   // sur l'étagère : aucun chiffre ne brille
    }

    /// <summary>
    /// La lueur suit la lumière de la pièce (même fondu), seulement sur les journaux tombés.
    /// LateUpdate : après LumiereInterrupteur (Update), pour prendre le niveau de cette image-ci.
    /// </summary>
    void LateUpdate()
    {
        float noir = lumierePiece != null
            ? 1f - lumierePiece.Niveau
            : (Capteurs.InterrupteurAllume ? 1f : 0f);   // sans lumière trouvée : interrupteur levé = noir

        if (noir > 0.5f) charge = Mathf.MoveTowards(charge, lueurMinimum, Time.deltaTime * (1f - lueurMinimum) / Mathf.Max(dureeDeclin, 0.01f));
        else charge = Mathf.MoveTowards(charge, 1f, Time.deltaTime / Mathf.Max(dureeRecharge, 0.01f));

        AppliquerLueur(noir * charge);
    }

    void AppliquerLueur(float force)
    {
        if (bloc == null) bloc = new MaterialPropertyBlock();
        for (int i = 0; i < journaux.Length && i < mesures.Length; i++)
        {
            if (journaux[i] == null) continue;
            Renderer rendu = journaux[i].GetComponentInChildren<Renderer>();
            if (rendu == null) continue;

            bool brille = tombe != null && i < tombe.Length && tombe[i];
            rendu.GetPropertyBlock(bloc, mesures[i].couverture);
            bloc.SetColor(idCouleurEmission, brille ? couleurLueur * (intensiteLueur * force) : Color.black);
            rendu.SetPropertyBlock(bloc, mesures[i].couverture);
        }
    }


    /// <summary>Au début de l'étape : les journaux (bons et leurres) tombent sur la table, avec les têtes.</summary>
    public void Lacher()
    {
        if (!Preparer()) return;
        StopAllCoroutines();
        enCours = 1;   // le lancement lui-même, jusqu'au départ du dernier journal
        StartCoroutine(LacherUnAUn());
    }

    int enCours;   // le lancement + les journaux en train de tomber

    /// <summary>Vrai tant que des journaux tombent encore (ex. : l'étape des indices attend que ce soit fini).</summary>
    public bool EnTrainDeTomber => enCours > 0;

    /// <summary>On saute l'étape : les journaux (bons et leurres) sont mis tout de suite sur la table.</summary>
    public void PoserSurLaTable()
    {
        if (!Preparer()) return;
        StopAllCoroutines();
        enCours = 0;

        for (int i = 0; i < aPoser.Length; i++)
        {
            if (!Valide(i)) continue;
            PoseFinale(aPoser[i], arrivees[place[i]], out Vector3 position, out Quaternion rotation);
            journaux[aPoser[i]].SetPositionAndRotation(position, rotation);
            journaux[aPoser[i]].localScale = echellesDOrigine[aPoser[i]] * agrandissement;
            tombe[aPoser[i]] = true;
        }
    }

    /// <summary>
    /// Victoire : les journaux tombés sur la table disparaissent (l'énigme est finie). Ceux de l'étagère restent.
    /// Appelé pendant le noir de la victoire : quand la lumière revient, la table est vide.
    /// </summary>
    public static void ToutFaireDisparaitre()
    {
        foreach (JournauxQuiTombent j in FindObjectsByType<JournauxQuiTombent>(FindObjectsSortMode.None)) j.FaireDisparaitre();
    }

    public void FaireDisparaitre()
    {
        StopAllCoroutines();
        enCours = 0;
        if (tombe == null) return;
        int n = 0;
        for (int i = 0; i < journaux.Length && i < tombe.Length; i++)
        {
            if (!tombe[i] || journaux[i] == null || !journaux[i].gameObject.activeSelf) continue;
            journaux[i].gameObject.SetActive(false);
            n++;
        }
        if (n > 0) Debug.Log($"[Journaux] Victoire : les {n} journaux de la table disparaissent.");
    }

    IEnumerator LacherUnAUn()
    {
        float avant = delaiAvantLePremier;
        float entre = delaiEntreLesJournaux;
        if (enMemeTempsQueLesTetes)
        {
            if (tetes == null) tetes = FindAnyObjectByType<TetesQuiTombent>();
            if (tetes != null)
            {
                // Le journal commence à glisser un peu avant : il quitte l'étagère quand la tête tombe.
                avant = Mathf.Max(0f, tetes.delaiAvantLaPremiere - dureeSortie);
                entre = tetes.delaiEntreLesTetes;
            }
        }
        yield return new WaitForSeconds(avant);

        // Un moment par tête qui tombe : son journal ET les leurres de ce moment partent ensemble
        // (chacun avec un petit retard au hasard, pour qu'on ne devine pas le bon par l'ordre).
        int moments = ReglagesJeu.Instance.TetesTombees.Length;
        bool avecLeurres = aPoser.Length > moments;
        for (int m = 0; m < moments; m++)
        {
            for (int i = 0; i < aPoser.Length; i++)
            {
                if (moment[i] != m || !Valide(i) || tombe[aPoser[i]]) continue;

                tombe[aPoser[i]] = true;
                float retard = avecLeurres ? Random.Range(0f, Mathf.Max(ecartDansLaPaire, 0f)) : 0f;
                enCours++;
                StartCoroutine(Tomber(journaux[aPoser[i]], aPoser[i], arrivees[place[i]], retard));
            }
            yield return new WaitForSeconds(entre);
        }
        enCours--;   // le lancement est fini (les journaux encore en l'air comptent toujours)
    }

    IEnumerator Tomber(Transform journal, int index, Transform arrivee, float retard)
    {
        if (retard > 0f) yield return new WaitForSeconds(retard);

        Vector3 depart = journal.position;
        Quaternion rotationDepart = journal.rotation;
        PoseFinale(index, arrivee, out Vector3 positionFinale, out Quaternion rotationFinale);
        SortieSon.Superposer(sonChute);

        Vector3 versLaPiece = positionFinale - depart;
        versLaPiece.y = 0f;
        versLaPiece = versLaPiece.sqrMagnitude > 1e-6f ? versLaPiece.normalized : Vector3.forward;
        Vector3 axeBascule = Vector3.Cross(Vector3.up, versLaPiece);

        // 1. Il glisse hors de l'étagère en penchant vers la pièce (de plus en plus vite).
        Vector3 sortie = depart + versLaPiece * distanceSortie;
        Quaternion rotationSortie = Quaternion.AngleAxis(bascule, axeBascule) * rotationDepart;
        for (float t = 0f; t < dureeSortie; t += Time.deltaTime)
        {
            float k = t / dureeSortie;
            k *= k;
            journal.SetPositionAndRotation(Vector3.Lerp(depart, sortie, k), Quaternion.Slerp(rotationDepart, rotationSortie, k));
            yield return null;
        }

        // 2. Il tombe (parabole) en se mettant à plat, couverture en haut.
        //    Il grossit un peu en même temps (« agrandissement »), pour arriver plus grand sur la table.
        float hauteurChute = Mathf.Max(sortie.y - positionFinale.y, 0.01f);
        float g = Mathf.Max(gravite, 0.1f);
        float duree = (elan + Mathf.Sqrt(elan * elan + 2f * g * hauteurChute)) / g;
        Vector3 echelleDepart = echellesDOrigine[index];
        Vector3 echelleFinale = echelleDepart * agrandissement;
        for (float t = 0f; t < duree; t += Time.deltaTime)
        {
            float k = t / duree;
            Vector3 p = Vector3.Lerp(sortie, positionFinale, k);
            p.y = sortie.y + elan * t - 0.5f * g * t * t;
            journal.SetPositionAndRotation(p, Quaternion.Slerp(rotationSortie, rotationFinale, 1f - (1f - k) * (1f - k)));
            journal.localScale = Vector3.Lerp(echelleDepart, echelleFinale, Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }
        journal.localScale = echelleFinale;

        // 3. Petit rebond sur la table.
        for (float t = 0f; t < dureeRebond && rebond > 0f; t += Time.deltaTime)
        {
            float k = t / dureeRebond;
            float bosse = Mathf.Sin(Mathf.PI * k);
            journal.SetPositionAndRotation(positionFinale + Vector3.up * (rebond * bosse),
                                           Quaternion.AngleAxis(4f * bosse * (1f - k), axeBascule) * rotationFinale);
            yield return null;
        }
        journal.SetPositionAndRotation(positionFinale, rotationFinale);
        enCours = Mathf.Max(0, enCours - 1);
    }

    /// <summary>La position et la rotation du journal posé à plat sur cette arrivée, couverture en haut.</summary>
    void PoseFinale(int index, Transform arrivee, out Vector3 position, out Quaternion rotation)
    {
        // Les mesures sont celles de l'étagère : on les grossit comme le journal (« agrandissement »).
        Mesures m = mesures[index];
        rotation = RotationAPlat(m, arrivee);
        position = arrivee.position + arrivee.up * (m.epaisseur * agrandissement / 2f) - rotation * (m.versLeCentre * agrandissement);
    }

    static Quaternion RotationAPlat(Mesures m, Transform arrivee)
    {
        Vector3 haut = arrivee.up;
        Vector3 avant = Vector3.ProjectOnPlane(arrivee.forward, haut);
        if (avant.sqrMagnitude < 1e-6f) avant = Vector3.ProjectOnPlane(Vector3.forward, haut);

        Vector3 hautAffiche = Vector3.ProjectOnPlane(m.hautAffiche, m.normale);
        Quaternion repereJournal = Quaternion.LookRotation(hautAffiche, m.normale);
        return Quaternion.LookRotation(avant, haut) * Quaternion.Inverse(repereJournal);
    }

    /// <summary>
    /// Mesure les journaux sur l'étagère (une seule fois, au plus tard au premier Lacher / PoserSurLaTable :
    /// le GestionnaireEtapes peut appeler PoserSurLaTable avant notre Start, quand on saute directement à une étape).
    /// </summary>
    bool Preparer()
    {
        if (prepare) return true;

        if (ReglagesJeu.Instance == null)
        {
            Debug.LogError("[Journaux] Aucun ReglagesJeu dans la scène : on ne sait pas quels journaux tombent.");
            return false;
        }
        prepare = true;
        tombe = new bool[journaux.Length];
        echellesDOrigine = new Vector3[journaux.Length];
        for (int i = 0; i < journaux.Length; i++) echellesDOrigine[i] = journaux[i] != null ? journaux[i].localScale : Vector3.one;

        // Normalement déjà mesurés dans l'éditeur; sinon (maillage lisible) on mesure maintenant.
        if (mesures == null || mesures.Length != journaux.Length) MesurerLesJournaux();
        for (int i = 0; i < journaux.Length; i++)
        {
            if (journaux[i] != null && mesures[i].epaisseur <= 0f)
            {
                Debug.LogError($"[Journaux] « {journaux[i].name} » n'est pas mesuré : il ne pourra pas tomber. Menu « La Porte → Brancher les journaux ».");
            }
        }

        int nombre = ReglagesJeu.Instance.TetesTombees.Length;
        if (journaux.Length != ReglagesJeu.Instance.tetes.Length)
        {
            Debug.LogError($"[Journaux] Il y a {ReglagesJeu.Instance.tetes.Length} têtes mais {journaux.Length} journaux : menu « La Porte → Brancher les journaux ».");
        }
        if (arrivees.Length < nombre)
        {
            Debug.LogError($"[Journaux] {nombre} journaux tombent, mais il n'y a que {arrivees.Length} arrivées sur « {name} ».");
        }
        else if (arrivees.Length < ReglagesJeu.NombreDeJournauxSurLaTable)
        {
            Debug.LogWarning($"[Journaux] Seulement {arrivees.Length} arrivées sur « {name} » (il en faut {ReglagesJeu.NombreDeJournauxSurLaTable}) : " +
                             "moins de leurres. Menu « La Porte → Brancher les journaux » pour ajouter les places manquantes.");
        }

        ChoisirLesJournaux();
        return true;
    }

    /// <summary>
    /// Les journaux qui vont sur la table cette partie : ceux des têtes tombées (ordre de chute), puis des leurres
    /// (d'autres têtes, au hasard) jusqu'à remplir les arrivées. Chacun reçoit une arrivée (au hasard si
    /// « Places Au Hasard ») et le moment où il tombe : chaque leurre tombe avec une des têtes, à tour de rôle.
    /// </summary>
    void ChoisirLesJournaux()
    {
        ReglagesJeu reglages = ReglagesJeu.Instance;
        int[] tombees = reglages.TetesTombees;

        List<int> liste = new List<int>();
        foreach (int t in tombees) if (t < journaux.Length) liste.Add(t);
        int bons = liste.Count;

        List<int> autres = new List<int>();
        for (int i = 0; i < journaux.Length; i++)
        {
            if (journaux[i] != null && !liste.Contains(i)) autres.Add(i);
        }
        Melanger(autres);
        for (int k = 0; liste.Count < arrivees.Length && k < autres.Count; k++) liste.Add(autres[k]);

        List<int> places = new List<int>();
        for (int i = 0; i < arrivees.Length; i++) places.Add(i);
        if (placesAuHasard) Melanger(places);

        int n = Mathf.Min(liste.Count, places.Count);
        aPoser = new int[n];
        place = new int[n];
        moment = new int[n];
        string leurres = "";
        for (int i = 0; i < n; i++)
        {
            aPoser[i] = liste[i];
            place[i] = places[i];
            moment[i] = i < bons || bons == 0 ? i : (i - bons) % bons;
            if (i >= bons && aPoser[i] < reglages.tetes.Length)
            {
                Tete tete = reglages.tetes[aPoser[i]];
                leurres += (leurres.Length > 0 ? ", " : "") + $"{tete.description} ({tete.numero})";
            }
        }
        if (leurres.Length > 0) Debug.Log($"[Journaux] Leurres sur la table : {leurres}");
    }

    /// <summary>Met la liste dans un ordre au hasard (mélange de Fisher-Yates).</summary>
    static void Melanger(List<int> liste)
    {
        for (int i = liste.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (liste[i], liste[j]) = (liste[j], liste[i]);
        }
    }

    /// <summary>Le i-ème journal à poser (aPoser[i]) peut aller sur son arrivée (place[i]).</summary>
    bool Valide(int i)
    {
        int journal = aPoser[i], arrivee = place[i];
        return journal < journaux.Length && journaux[journal] != null && journal < mesures.Length && mesures[journal].epaisseur > 0f
               && arrivee < arrivees.Length && arrivees[arrivee] != null;
    }

    /// <summary>Mesure chaque journal (couverture, haut de l'affiche, dimensions). Appelé par le menu, et dans l'éditeur.</summary>
    public void MesurerLesJournaux()
    {
        mesures = new Mesures[journaux.Length];
        for (int i = 0; i < journaux.Length; i++)
        {
            if (journaux[i] != null) Mesurer(journaux[i], out mesures[i]);
        }
    }

#if UNITY_EDITOR
    /// <summary>Éditeur : les mesures suivent si on change la liste des journaux.</summary>
    void OnValidate()
    {
        if (!Application.isPlaying) MesurerLesJournaux();
    }
#endif

    /// <summary>
    /// Trouve la couverture (le plus petit morceau du maillage : une seule face), le sens où elle regarde
    /// et le haut de l'affiche (le sens où la coordonnée V de la texture augmente). Tout est exprimé dans
    /// le repère tourné du journal, pour rester vrai quand on le tourne.
    /// </summary>
    static bool Mesurer(Transform journal, out Mesures m)
    {
        m = default;
        MeshFilter filtre = journal.GetComponentInChildren<MeshFilter>(true);
        if (filtre == null || filtre.sharedMesh == null) return false;

        Mesh maillage = filtre.sharedMesh;
        if (!maillage.isReadable && !Application.isEditor) return false;   // build : utiliser les mesures enregistrées

        int couverture = 0;
        int moinsDeTriangles = int.MaxValue;
        for (int s = 0; s < maillage.subMeshCount; s++)
        {
            int n = (int)maillage.GetIndexCount(s);
            if (n >= 3 && n < moinsDeTriangles) { moinsDeTriangles = n; couverture = s; }
        }
        if (moinsDeTriangles == int.MaxValue) return false;

        int[] triangles = maillage.GetTriangles(couverture);
        Vector3[] sommets = maillage.vertices;
        Vector2[] uv = maillage.uv;
        if (uv.Length != sommets.Length) return false;

        Vector3 p0 = sommets[triangles[0]], p1 = sommets[triangles[1]], p2 = sommets[triangles[2]];
        Vector2 t0 = uv[triangles[0]], t1 = uv[triangles[1]], t2 = uv[triangles[2]];
        Vector3 e1 = p1 - p0, e2 = p2 - p0;
        Vector2 d1 = t1 - t0, d2 = t2 - t0;
        float det = d1.x * d2.y - d2.x * d1.y;
        if (Mathf.Abs(det) < 1e-8f) return false;
        Vector3 sensV = (e2 * d1.x - e1 * d2.x) / det;   // le sens où V augmente (le haut de l'image)

        // La normale exacte de la face; les normales des sommets disent seulement de quel côté elle regarde.
        Vector3 normaleLocale = Vector3.Cross(e1, e2);
        Vector3[] normales = maillage.normals;
        if (normales.Length == sommets.Length)
        {
            Vector3 moyenne = normales[triangles[0]] + normales[triangles[1]] + normales[triangles[2]];
            if (Vector3.Dot(normaleLocale, moyenne) < 0f) normaleLocale = -normaleLocale;
        }

        Matrix4x4 versMonde = filtre.transform.localToWorldMatrix;
        Quaternion inverse = Quaternion.Inverse(journal.rotation);
        Vector3 normale = (inverse * versMonde.inverse.transpose.MultiplyVector(normaleLocale)).normalized;
        Vector3 haut = (inverse * versMonde.MultiplyVector(sensV)).normalized;
        Vector3 centre = filtre.transform.TransformPoint(maillage.bounds.center);

        // Les dimensions : les coins du maillage projetés sur les axes de la couverture.
        Vector3 lateral = Vector3.Cross(normale, haut).normalized;
        Vector3 min = Vector3.one * float.MaxValue, max = -min;
        Bounds b = maillage.bounds;
        for (int c = 0; c < 8; c++)
        {
            Vector3 coin = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
            Vector3 r = inverse * (filtre.transform.TransformPoint(coin) - journal.position);
            Vector3 p = new Vector3(Vector3.Dot(r, lateral), Vector3.Dot(r, normale), Vector3.Dot(r, haut));
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        m.versLeCentre = inverse * (centre - journal.position);
        m.normale = normale;
        m.hautAffiche = haut;
        m.couverture = couverture;
        m.largeur = max.x - min.x;
        m.epaisseur = max.y - min.y;
        m.hauteur = max.z - min.z;
        return m.epaisseur > 0f;
    }


#if UNITY_EDITOR
    /// <summary>Éditeur seulement : le journal posé à chaque arrivée (si cet objet ou une arrivée est sélectionné).</summary>
    void OnDrawGizmos()
    {
        if (!EstSelectionne() || Application.isPlaying) return;

        Mesures m = default;
        foreach (Mesures candidate in mesures)
        {
            if (candidate.epaisseur > 0f) { m = candidate; break; }
        }
        if (m.epaisseur <= 0f) return;

        Gizmos.color = Color.yellow;
        for (int i = 0; i < arrivees.Length; i++)
        {
            if (arrivees[i] == null) continue;

            Quaternion rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(arrivees[i].forward, arrivees[i].up), arrivees[i].up);
            Gizmos.matrix = Matrix4x4.TRS(arrivees[i].position, rotation, Vector3.one);
            Gizmos.DrawWireCube(new Vector3(0f, m.epaisseur / 2f, 0f), new Vector3(m.largeur, m.epaisseur, m.hauteur));
            // flèche : le haut de l'affiche
            Gizmos.DrawLine(new Vector3(0f, m.epaisseur, 0f), new Vector3(0f, m.epaisseur, m.hauteur * 0.45f));
            Gizmos.DrawLine(new Vector3(0f, m.epaisseur, m.hauteur * 0.45f), new Vector3(-m.largeur * 0.15f, m.epaisseur, m.hauteur * 0.3f));
            Gizmos.DrawLine(new Vector3(0f, m.epaisseur, m.hauteur * 0.45f), new Vector3(m.largeur * 0.15f, m.epaisseur, m.hauteur * 0.3f));
        }
        Gizmos.matrix = Matrix4x4.identity;
    }

    bool EstSelectionne()
    {
        foreach (Transform choisi in UnityEditor.Selection.transforms)
        {
            if (choisi.IsChildOf(transform)) return true;
        }
        return false;
    }
#endif
}

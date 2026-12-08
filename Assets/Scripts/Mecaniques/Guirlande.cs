using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// La GUIRLANDE de la chambre : des ampoules accrochées à un fil (FilElectrique, sur le même objet).
/// Elle sert de retour pour l'énigme des couleurs : chaque couleur confirmée à la sonnette s'allume sur une ampoule,
/// dans l'ordre. Le visiteur voit où il en est dans la combinaison.
///
///  - Le nombre d'ampoules se règle ici (« Nombre Ampoules »). Elles sont réparties le long du fil, toutes seules.
///    Pour changer le trajet : déplacer les points du fil, les ampoules suivent (même sans Play).
///  - « Repartition » dit quelles ampoules s'allument pour chaque couleur :
///      Par Groupes     : le fil est coupé en autant de morceaux que de couleurs dans le code (ex. 9 ampoules,
///                        3 couleurs → 3 ampoules par couleur).
///      Une Par Couleur : la 1re ampoule pour la 1re couleur, la 2e pour la 2e... les autres restent éteintes.
///    Il faut au moins autant d'ampoules que de couleurs dans le code (3), sinon les dernières couleurs ne se voient pas.
///  - Mauvaise couleur : les ampoules allumées clignotent avec la lampe, puis s'éteignent (on recommence du début).
///  - Combinaison réussie : toutes clignotent, puis s'éteignent pour le reste de la partie.
///
/// Les ampoules sont fabriquées par ce script (elles ne sont pas sauvegardées dans la scène) : rien à modéliser.
/// Créée par le menu « La Porte → Faire la guirlande » (sur le fil sélectionné).
/// Commandée par l'étape « 1 - Énigme des couleurs » (champ « Guirlande »). Pour un autre usage : Allumer(), Eteindre()...
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(FilElectrique))]
public class Guirlande : MonoBehaviour
{
    public enum Repartition { ParGroupes, UneParCouleur }

    [Header("Ampoules")]
    [Tooltip("Combien d'ampoules sur le fil. Au moins le nombre de couleurs du code (3).")]
    [Min(1)] public int nombreAmpoules = 3;

    [Tooltip("Par Groupes : chaque couleur allume un morceau de la guirlande (ex. 6 ampoules, 3 couleurs → 2 par couleur).\n" +
             "Une Par Couleur : une ampoule par couleur, au début du fil. Les autres restent éteintes.")]
    public Repartition repartition = Repartition.ParGroupes;

    [Tooltip("L'espace sans ampoule à chaque bout du fil (0,1 = 10 % de sa longueur de chaque côté).")]
    [Range(0f, 0.45f)] public float margeAuxBouts = 0.1f;

    [Tooltip("La hauteur d'une ampoule, douille comprise (mètres).")]
    [Min(0.01f)] public float tailleAmpoule = 0.07f;

    [Tooltip("Le nombre de côtés des ampoules. Peu = look PSX.")]
    [Range(3, 12)] public int cotes = 6;

    [Header("Apparence")]
    [Tooltip("Le matériau du verre (PSX non éclairé : sa couleur est réglée par ce script). Vide = créé tout seul.")]
    public Material materiauVerre;

    [Tooltip("Le matériau de la douille. Vide = celui du fil.")]
    public Material materiauDouille;

    [Tooltip("La couleur d'une ampoule éteinte (du verre sombre).")]
    public Color couleurEteinte = new Color(0.1f, 0.1f, 0.1f, 1f);

    [Tooltip("1 = la couleur exacte de ReglagesJeu. Plus = plus éclatant (les couleurs pâlissent un peu).")]
    [Range(0.5f, 3f)] public float brillance = 1f;

    [Tooltip("Secondes pour qu'une ampoule s'allume ou s'éteigne. 0 = d'un coup.")]
    [Min(0f)] public float dureeFondu = 0.15f;

    [Header("Lumière autour des ampoules")]
    [Tooltip("Chaque ampoule allumée éclaire un peu le mur et le rideau autour d'elle, de sa couleur.")]
    public bool lumieres = true;

    [Tooltip("Jusqu'où va la lumière de chaque ampoule (mètres).")]
    [Min(0.05f)] public float porteeLumiere = 0.6f;

    [Min(0f)] public float intensiteLumiere = 0.8f;

    [Header("Aperçu (hors Play seulement)")]
    [Tooltip("Coché : hors Play, les ampoules sont allumées avec la combinaison de ReglagesJeu, pour voir le rendu.\n" +
             "Ne change rien au jeu (en Play, elles commencent éteintes).")]
    public bool apercuAllumees = false;

    /// <summary>Le nombre d'ampoules vraiment sur le fil.</summary>
    public int NombreAmpoules => ampoules.Count;

    const string PrefixeNom = "Ampoule de la guirlande";
    const float ProportionDouille = 0.3f;   // la douille fait 30 % de la hauteur de l'ampoule
    static readonly int IdCouleur = Shader.PropertyToID("_MainColor");

    class Ampoule
    {
        public Transform objet;
        public MeshRenderer rendu;
        public Light lumiere;
        public Color couleur = Color.white;
        public bool allumee;
        public float niveau;     // 0 = éteinte, 1 = allumée (glisse vers « allumee », le fondu)
        public bool cachee;      // éteinte un instant (clignotement)
    }

    readonly List<Ampoule> ampoules = new List<Ampoule>();
    FilElectrique fil;
    Mesh maillage;
    Material verreCree;
    MaterialPropertyBlock bloc;
    Coroutine effet;
    bool effetEteintALaFin;   // l'effet en cours finit par tout éteindre (erreur)
    bool aRefaire;
    bool dejaPrevenu;
    float coupureAffichee = 1f;


    // ---------- Commandes (pour l'énigme, ou autre chose) ----------

    /// <summary>
    /// Allume les ampoules de la couleur n° « rang » du code (0 = la 1re), sur « nombreDeCouleurs » au total.
    /// </summary>
    public void Allumer(int rang, int nombreDeCouleurs, Color couleur)
    {
        Preparer();
        ArreterEffet();
        bool trouvee = false;
        for (int i = 0; i < ampoules.Count; i++)
        {
            if (Rang(i, nombreDeCouleurs) != rang) continue;
            ampoules[i].couleur = couleur;
            ampoules[i].allumee = true;
            trouvee = true;
        }

        if (!trouvee && !dejaPrevenu)
        {
            dejaPrevenu = true;
            Debug.LogWarning($"[Guirlande] Pas d'ampoule pour la couleur n° {rang + 1} : il y a {ampoules.Count} ampoules pour " +
                             $"{nombreDeCouleurs} couleurs. Augmentez « Nombre Ampoules » sur « {name} ».", this);
        }
    }

    /// <summary>Toute la combinaison d'un coup, sans effet (ex. : étape sautée). « combien » = nombre de couleurs à montrer.</summary>
    public void AfficherCombinaison(Color[] couleurs, int combien)
    {
        Preparer();
        ArreterEffet();
        for (int i = 0; i < ampoules.Count; i++)
        {
            int rang = Rang(i, couleurs.Length);
            bool allumee = rang >= 0 && rang < combien;
            ampoules[i].allumee = allumee;
            if (allumee) ampoules[i].couleur = couleurs[rang];
            ampoules[i].niveau = allumee ? 1f : 0f;
        }
        ToutAfficher();
    }

    /// <summary>Toutes les ampoules s'éteignent (avec le fondu, ou d'un coup).</summary>
    public void Eteindre(bool dUnCoup = false)
    {
        Preparer();
        ArreterEffet();
        foreach (Ampoule ampoule in ampoules)
        {
            ampoule.allumee = false;
            if (dUnCoup) ampoule.niveau = 0f;
        }
        if (dUnCoup) ToutAfficher();
    }

    /// <summary>Mauvaise couleur : les ampoules allumées clignotent « fois » fois, puis tout s'éteint.</summary>
    public void Erreur(int fois = 3, float duree = 0.1f)
    {
        Lancer(RoutineClignoter(fois, duree, false), true);
    }

    /// <summary>
    /// Combinaison réussie : tout clignote « fois » fois, puis s'éteint en fondu
    /// (ou reste allumé si « resterAllumees »).
    /// </summary>
    public void Reussite(int fois = 4, float duree = 0.1f, bool resterAllumees = false)
    {
        Lancer(RoutineClignoter(fois, duree, resterAllumees), !resterAllumees);
    }


    // ---------- Quelle ampoule pour quelle couleur ----------

    /// <summary>La couleur (son rang dans le code) que montre cette ampoule. -1 = aucune (elle reste éteinte).</summary>
    int Rang(int ampoule, int nombreDeCouleurs)
    {
        if (nombreDeCouleurs <= 0) return -1;
        int n = ampoules.Count;
        if (repartition == Repartition.UneParCouleur || n <= nombreDeCouleurs)
            return ampoule < nombreDeCouleurs ? ampoule : -1;
        return ampoule * nombreDeCouleurs / n;   // par groupes : des morceaux égaux (à une ampoule près)
    }


    // ---------- Effets ----------

    void Lancer(IEnumerator routine, bool eteintALaFin)
    {
        Preparer();
        ArreterEffet();
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        effetEteintALaFin = eteintALaFin;
        effet = StartCoroutine(routine);
    }

    /// <summary>
    /// Arrête l'effet en cours, comme s'il était fini : une erreur interrompue (ex. : nouvelle bonne couleur
    /// pendant le clignotement) éteint quand même les couleurs d'avant.
    /// </summary>
    void ArreterEffet()
    {
        if (effet != null)
        {
            StopCoroutine(effet);
            if (effetEteintALaFin)
            {
                foreach (Ampoule ampoule in ampoules) { ampoule.allumee = false; ampoule.niveau = 0f; }
            }
        }
        effet = null;
        foreach (Ampoule ampoule in ampoules) ampoule.cachee = false;
        ToutAfficher();
    }

    IEnumerator RoutineClignoter(int fois, float duree, bool resterAllumees)
    {
        // Les ampoules allumées s'affichent tout de suite à pleine force : le clignotement se voit bien.
        foreach (Ampoule ampoule in ampoules) if (ampoule.allumee) ampoule.niveau = 1f;

        for (int f = 0; f < fois; f++)
        {
            foreach (Ampoule ampoule in ampoules) ampoule.cachee = true;
            ToutAfficher();
            yield return new WaitForSeconds(duree);
            foreach (Ampoule ampoule in ampoules) ampoule.cachee = false;
            ToutAfficher();
            yield return new WaitForSeconds(duree);
        }

        effet = null;
        if (!resterAllumees)
        {
            foreach (Ampoule ampoule in ampoules) ampoule.allumee = false;
        }
    }


    // ---------- Cycle de vie ----------

    void OnEnable()
    {
        fil = GetComponent<FilElectrique>();
        fil.Reconstruit += Placer;
        DemanderConstruction();
    }

    void OnDisable()
    {
        if (fil != null) fil.Reconstruit -= Placer;
        effet = null;

        // Seulement quand le SCRIPT est décoché : on peut alors retirer les ampoules tout de suite.
        // (Quand tout l'objet se désactive, Unity interdit de changer ses enfants : elles se cachent avec lui,
        // et la prochaine construction les remplace.)
        if (!enabled) Detruire();
    }

    void OnDestroy()
    {
        if (maillage != null) Jeter(maillage);
        if (verreCree != null) Jeter(verreCree);
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        nombreAmpoules = Mathf.Clamp(nombreAmpoules, 1, 200);
        DemanderConstruction();
    }
#endif

    /// <summary>Une commande arrive avant la première construction (ex. : au tout début de la partie) : on construit d'abord.</summary>
    void Preparer()
    {
        if (aRefaire && isActiveAndEnabled) Construire();
    }

    void DemanderConstruction()
    {
        aRefaire = true;
#if UNITY_EDITOR
        // Hors Play, LateUpdate ne tourne pas tout seul : on construit juste après (pas pendant OnValidate / OnEnable).
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && isActiveAndEnabled && aRefaire) Construire();
            };
        }
#endif
    }

    void Start()
    {
        if (aRefaire) Construire();   // en Play : prêtes dès la première image
    }

    void LateUpdate()
    {
        if (aRefaire) Construire();

        // Coupure de courant du monstre : le verre suit (comme l'ampoule de la lampe).
        if (!Mathf.Approximately(Coupure.ForceLumieres, coupureAffichee)) ToutAfficher();

        // Le fondu des ampoules qui s'allument ou s'éteignent.
        float pas = dureeFondu > 0f ? Time.deltaTime / dureeFondu : 1f;
        for (int i = 0; i < ampoules.Count; i++)
        {
            Ampoule ampoule = ampoules[i];
            float cible = ampoule.allumee ? 1f : 0f;
            if (ampoule.niveau == cible) continue;
            ampoule.niveau = Mathf.MoveTowards(ampoule.niveau, cible, pas);
            Afficher(ampoule);
        }
    }


    // ---------- Construction des ampoules ----------

    void Construire()
    {
        aRefaire = false;
        if (fil == null) fil = GetComponent<FilElectrique>();

        // On garde l'état des ampoules (en Play, si on change leur nombre pendant la partie).
        List<Ampoule> anciennes = new List<Ampoule>(ampoules);
        Detruire();

        if (maillage == null) maillage = new Mesh { name = "Ampoule de la guirlande (faite par Guirlande)", hideFlags = HideFlags.DontSave };
        ConstruireMaillage(maillage);

        Material verre = materiauVerre != null ? materiauVerre : VerreParDefaut();
        Material douille = materiauDouille != null ? materiauDouille : GetComponent<MeshRenderer>().sharedMaterial;
        if (douille == null) douille = verre;
        if (bloc == null) bloc = new MaterialPropertyBlock();

        for (int i = 0; i < nombreAmpoules; i++)
        {
            var objet = new GameObject($"{PrefixeNom} {i + 1}", typeof(MeshFilter), typeof(MeshRenderer))
            {
                hideFlags = HideFlags.DontSave | HideFlags.NotEditable,   // refaite à chaque fois : jamais dans la scène
            };
            objet.transform.SetParent(transform, false);
            objet.GetComponent<MeshFilter>().sharedMesh = maillage;

            MeshRenderer rendu = objet.GetComponent<MeshRenderer>();
            rendu.sharedMaterials = new[] { douille, verre };   // sous-maillage 0 = douille, 1 = verre
            rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var lumiereObjet = new GameObject("Lumière") { hideFlags = objet.hideFlags };
            lumiereObjet.transform.SetParent(objet.transform, false);
            lumiereObjet.transform.localPosition = Vector3.down * (tailleAmpoule * 0.62f);   // au milieu du verre
            Light lumiere = lumiereObjet.AddComponent<Light>();
            lumiere.type = LightType.Point;
            lumiere.shadows = LightShadows.None;
            lumiere.enabled = false;

            var ampoule = new Ampoule { objet = objet.transform, rendu = rendu, lumiere = lumiere };
            if (Application.isPlaying && i < anciennes.Count)
            {
                ampoule.couleur = anciennes[i].couleur;
                ampoule.allumee = anciennes[i].allumee;
                ampoule.niveau = anciennes[i].niveau;
            }
            ampoules.Add(ampoule);
        }

        Placer();
        if (!Application.isPlaying) AppliquerApercu();   // hors Play : éteintes, ou l'aperçu si coché
        else ToutAfficher();
    }

    /// <summary>Retire les ampoules (celles de la liste, et celles qui resteraient d'avant une recompilation).</summary>
    void Detruire()
    {
        ampoules.Clear();
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform enfant = transform.GetChild(i);
            if (enfant.name.StartsWith(PrefixeNom) && (enfant.gameObject.hideFlags & HideFlags.DontSave) != 0) Jeter(enfant.gameObject);
        }
    }

    static void Jeter(Object objet)
    {
        if (Application.isPlaying) Destroy(objet);
        else DestroyImmediate(objet);
    }

    /// <summary>Les ampoules, réparties le long du fil, pendues dessous (la douille contre le fil).</summary>
    void Placer()
    {
        if (fil == null || ampoules.Count == 0) return;

        int n = ampoules.Count;
        Vector3 echelle = transform.lossyScale;
        Vector3 inverse = new Vector3(1f / Mathf.Max(1e-4f, echelle.x), 1f / Mathf.Max(1e-4f, echelle.y), 1f / Mathf.Max(1e-4f, echelle.z));

        for (int i = 0; i < n; i++)
        {
            float fraction = n == 1 ? 0.5f : Mathf.Lerp(margeAuxBouts, 1f - margeAuxBouts, i / (float)(n - 1));
            if (!fil.PositionLeLong(fraction, out Vector3 position, out Vector3 tangente)) return;

            Vector3 avant = Vector3.ProjectOnPlane(tangente, Vector3.up);
            if (avant.sqrMagnitude < 1e-6f) avant = Vector3.forward;
            Transform objet = ampoules[i].objet;
            objet.SetPositionAndRotation(position - Vector3.up * fil.rayon, Quaternion.LookRotation(avant, Vector3.up));
            objet.localScale = inverse;   // la taille en mètres, peu importe l'échelle du fil
        }
    }

    void AppliquerApercu()
    {
        ReglagesJeu reglages = ReglagesJeu.Instance != null ? ReglagesJeu.Instance : FindAnyObjectByType<ReglagesJeu>();
        int[] ordre = reglages != null ? reglages.ordreCouleurs : new int[0];

        for (int i = 0; i < ampoules.Count; i++)
        {
            int rang = Rang(i, ordre.Length);
            bool allumee = apercuAllumees && rang >= 0;
            ampoules[i].allumee = allumee;
            ampoules[i].niveau = allumee ? 1f : 0f;
            if (allumee) ampoules[i].couleur = reglages.Couleur(ordre[rang]);
        }
        ToutAfficher();
    }

    void ToutAfficher()
    {
        coupureAffichee = Coupure.ForceLumieres;
        foreach (Ampoule ampoule in ampoules) Afficher(ampoule);
    }

    /// <summary>La couleur du verre et la lumière d'une ampoule, selon son état.</summary>
    void Afficher(Ampoule ampoule)
    {
        if (ampoule.rendu == null) return;
        float force = ampoule.cachee ? 0f : Mathf.SmoothStep(0f, 1f, ampoule.niveau);

        // Le verre ne dépend pas des lumières : il suit à la main les coupures de courant du monstre.
        Color allumee = ampoule.couleur * (brillance * Coupure.ForceLumieres);
        allumee.a = 1f;
        ampoule.rendu.GetPropertyBlock(bloc, 1);
        bloc.SetColor(IdCouleur, Color.Lerp(couleurEteinte, allumee, force));
        ampoule.rendu.SetPropertyBlock(bloc, 1);

        // La vraie lumière, elle, est déjà baissée par Coupure pendant les coupures.
        ampoule.lumiere.enabled = lumieres && force > 0.01f;
        ampoule.lumiere.color = ampoule.couleur;
        ampoule.lumiere.range = porteeLumiere;
        ampoule.lumiere.intensity = intensiteLumiere * force;
    }

    Material VerreParDefaut()
    {
        if (verreCree != null) return verreCree;
        Shader psx = Shader.Find("PSX/PSXLit");
        verreCree = new Material(psx != null ? psx : Shader.Find("Unlit/Color"))
        {
            name = "Verre de la guirlande (fait par Guirlande)",
            hideFlags = HideFlags.DontSave,
        };
        if (verreCree.HasProperty("_LightingMode")) verreCree.SetFloat("_LightingMode", 1f);   // PSX : non éclairé
        verreCree.SetColor(IdCouleur, Color.white);
        Debug.LogWarning($"[Guirlande] « {name} » n'a pas de matériau de verre : lancez « La Porte → Faire la guirlande » pour le créer.", this);
        return verreCree;
    }


    // ---------- Le maillage d'une ampoule (pendue, le haut de la douille à l'origine, vers le bas) ----------

    void ConstruireMaillage(Mesh mesh)
    {
        float h = tailleAmpoule;
        var sommets = new List<Vector3>();
        var douille = new List<int>();
        var verre = new List<int>();

        // La douille : un petit cylindre, fermé en haut et en bas.
        Tour(sommets, douille, new[] { new Vector2(0.2f, 0f), new Vector2(0.2f, -ProportionDouille) }, h);
        Disque(sommets, douille, 0.2f * h, 0f, true);
        Disque(sommets, douille, 0.2f * h, -ProportionDouille * h, false);

        // Le verre : une forme de poire, du bas de la douille jusqu'à la pointe.
        Tour(sommets, verre, new[]
        {
            new Vector2(0.17f, -ProportionDouille), new Vector2(0.26f, -0.42f), new Vector2(0.34f, -0.58f),
            new Vector2(0.31f, -0.78f), new Vector2(0.18f, -0.93f), new Vector2(0f, -1f),
        }, h);

        mesh.Clear();
        mesh.SetVertices(sommets);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(douille, 0);
        mesh.SetTriangles(verre, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    /// <summary>Une forme de révolution autour de l'axe Y : « profil » = (rayon, hauteur), en fraction de « h ».</summary>
    void Tour(List<Vector3> sommets, List<int> triangles, Vector2[] profil, float h)
    {
        int premier = sommets.Count;
        foreach (Vector2 p in profil)
        {
            for (int s = 0; s < cotes; s++)
            {
                float angle = 2f * Mathf.PI * s / cotes;
                sommets.Add(new Vector3(Mathf.Cos(angle) * p.x * h, p.y * h, Mathf.Sin(angle) * p.x * h));
            }
        }
        for (int j = 0; j < profil.Length - 1; j++)
        {
            for (int s = 0; s < cotes; s++)
            {
                int a = premier + j * cotes + s;
                int b = premier + j * cotes + (s + 1) % cotes;
                int c = a + cotes;
                int d = b + cotes;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }
        }
    }

    /// <summary>Un disque horizontal (pour fermer la douille), tourné vers le haut ou vers le bas.</summary>
    void Disque(List<Vector3> sommets, List<int> triangles, float rayon, float y, bool versLeHaut)
    {
        int centre = sommets.Count;
        sommets.Add(new Vector3(0f, y, 0f));
        for (int s = 0; s < cotes; s++)
        {
            float angle = 2f * Mathf.PI * s / cotes;
            sommets.Add(new Vector3(Mathf.Cos(angle) * rayon, y, Mathf.Sin(angle) * rayon));
        }
        for (int s = 0; s < cotes; s++)
        {
            int a = centre + 1 + s;
            int b = centre + 1 + (s + 1) % cotes;
            triangles.Add(centre);
            triangles.Add(versLeHaut ? b : a);
            triangles.Add(versLeHaut ? a : b);
        }
    }


    /// <summary>Dans la vue Scene : un petit cercle à l'endroit de chaque ampoule, quand la guirlande est sélectionnée.</summary>
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.9f);
        foreach (Ampoule ampoule in ampoules)
        {
            if (ampoule.objet != null) Gizmos.DrawWireSphere(ampoule.objet.position + Vector3.down * tailleAmpoule * 0.62f, tailleAmpoule * 0.4f);
        }
    }
}

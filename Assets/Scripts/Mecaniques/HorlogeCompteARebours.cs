using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// L'HORLOGE de la chambre : un afficheur à DEL rouge (7 segments) qui montre le temps qui reste au monstre,
/// de 02:00 à 00:00 (MonstreDirecteur).
///   - Avant que le monstre commence (écran titre, intro) : 02:00, fixe.
///   - Pendant ses avancées : le compte à rebours; les deux points clignotent.
///   - À la victoire : elle s'arrête sur le temps qui restait et CLIGNOTE (tout l'affichage), comme un réveil.
///     Temps fini : 00:00.
///   - Changement d'étape par l'opérateur : elle reprend au bon temps (comme le monstre).
///
/// À mettre sur l'écran noir de l'horloge faite dans Blender (« Horloge_Ecran », dans Couloir.fbx) :
/// le menu « La Porte → Brancher l'horloge » le fait.
/// L'horloge du CORRIDOR (« Horloge du corridor » dans la scène : sur le mur de gauche, tournée vers la caméra
/// du corridor) utilise le même script, sur « Horloge_Corridor_Ecran » (« Camera Qui Regarde » = Corridor Camera).
///
/// Les chiffres ne sont PAS des images : quand le jeu roule, ce script crée sur l'écran noir 4 chiffres de
/// 7 segments (a à g) et les 2 points du « : », à la taille de l'écran. Un segment allumé est rouge et lumineux
/// (émissif), un segment éteint est presque noir.
///
///      ─a─
///     f   b
///      ─g─
///     e   c
///      ─d─
/// </summary>
public class HorlogeCompteARebours : MonoBehaviour
{
    [Header("Couleurs")]
    [Tooltip("La couleur des chiffres allumés.")]
    public Color couleur = new Color(1f, 0.06f, 0.04f, 1f);
    [Tooltip("La force de la lueur rouge (émissif). 0 = pas de lueur.")]
    [Range(0f, 4f)] public float intensiteLueur = 1.6f;
    [Tooltip("Les segments éteints : 0 = invisibles, 0,1 = on les devine (comme sur une vraie horloge vue de près).")]
    [Range(0f, 0.5f)] public float segmentsEteints = 0.06f;

    [Header("Forme (en part de la taille de l'écran noir)")]
    [Tooltip("Marge autour des chiffres, en part de la hauteur de l'écran noir.")]
    [Range(0f, 0.4f)] public float marge = 0.16f;
    [Tooltip("Épaisseur des segments, en part de la hauteur d'un chiffre.")]
    [Range(0.04f, 0.25f)] public float epaisseur = 0.12f;
    [Tooltip("Largeur d'un chiffre, en part de sa hauteur.")]
    [Range(0.3f, 0.9f)] public float largeurChiffre = 0.56f;
    [Tooltip("Penche les chiffres vers la droite (degrés), comme certaines horloges. 0 = droits.")]
    [Range(-15f, 15f)] public float inclinaison = 0f;

    [Header("Affichage")]
    [Tooltip("Coché : 02:00. Décoché : le zéro des minutes est éteint ( 2:00).")]
    public bool zeroDevant = true;
    [Tooltip("Les deux points clignotent pendant le compte à rebours (fixes le reste du temps).")]
    public bool deuxPointsClignotent = true;

    [Header("Victoire")]
    [Tooltip("Coché : quand on gagne (étape « 4 - Porte ouverte »), tout l'affichage clignote, arrêté sur le temps qui restait.")]
    public bool clignoterALaVictoire = true;
    [Tooltip("Clignotements par seconde, à la victoire.")]
    [Range(0.5f, 6f)] public float vitesseClignotement = 2f;

    [Header("Branché par le menu « La Porte → Brancher l'horloge »")]
    [Tooltip("Le matériau des segments (PSXLit, avec émissif). Le script en fait ses copies allumée et éteinte.")]
    public Material materiauSegments;
    [Tooltip("Le cadre gris. Les chiffres vont du côté de la caméra qui regarde l'horloge; sans elle, à l'opposé du cadre.")]
    public Transform cadre;
    [Tooltip("La caméra qui regarde l'horloge : les chiffres vont de son côté.\n" +
             "Vide = « Room Camera » (l'horloge de la chambre). L'horloge du corridor : « Corridor Camera ».")]
    public Transform cameraQuiRegarde;

    // Les segments allumés de chaque chiffre (bits a b c d e f g, a à gauche). La 11e case = un tiret (g seul).
    static readonly int[] Motifs = { 0b1111110, 0b0110000, 0b1101101, 0b1111001, 0b0110011, 0b1011011, 0b1011111, 0b1110000, 0b1111111, 0b1111011, 0b0000001 };
    const int Tiret = 10;

    readonly MeshRenderer[] segments = new MeshRenderer[4 * 7];
    readonly MeshRenderer[] points = new MeshRenderer[2];
    readonly bool[] etatSegments = new bool[4 * 7];
    readonly bool[] etatPoints = new bool[2];
    readonly int[] chiffresAffiches = new int[4];
    readonly List<Mesh> maillages = new List<Mesh>();
    GameObject racine;
    Material allume, eteint;
    Color couleurAppliquee;
    float lueurAppliquee = -1f, eteintsAppliques = -1f;
    int dernierAffichage = int.MinValue;

    /// <summary>Ce que l'horloge affiche en ce moment (ex. « 01:59 »).</summary>
    public string Affiche { get; private set; } = "";


    void Start()
    {
        if (!Construire())
        {
            enabled = false;
            return;
        }
        AppliquerCouleurs();
        Afficher(true);
    }

    void Update()
    {
        // Les couleurs se règlent aussi pendant le Play.
        if (couleur != couleurAppliquee || intensiteLueur != lueurAppliquee || segmentsEteints != eteintsAppliques) AppliquerCouleurs();
        Afficher(false);
    }

    void OnDestroy()
    {
        if (racine != null) Destroy(racine);
        foreach (Mesh maillage in maillages) if (maillage != null) Destroy(maillage);
        if (allume != null) Destroy(allume);
        if (eteint != null) Destroy(eteint);
    }


    // ======================= Ce qui est affiché =======================

    void Afficher(bool tout)
    {
        float reste = MonstreDirecteur.SecondesRestantes;
        bool deuxPoints;
        int code;
        if (reste < 0f)
        {
            // Pas de monstre dans la scène : « --:-- ».
            for (int i = 0; i < 4; i++) chiffresAffiches[i] = Tiret;
            deuxPoints = true;
            code = -1;
        }
        else
        {
            int secondes = Mathf.Clamp(Mathf.CeilToInt(reste), 0, 99 * 60 + 59);
            int minutes = secondes / 60, sec = secondes % 60;
            chiffresAffiches[0] = minutes / 10;
            chiffresAffiches[1] = minutes % 10;
            chiffresAffiches[2] = sec / 10;
            chiffresAffiches[3] = sec % 10;
            // Les deux points : allumés pendant la première moitié de chaque seconde du compte à rebours.
            deuxPoints = !deuxPointsClignotent || !MonstreDirecteur.CompteARebours || reste - Mathf.Floor(reste) >= 0.5f;
            code = secondes;
        }

        if (code != dernierAffichage)
        {
            dernierAffichage = code;
            Affiche = code < 0 ? "--:--" : $"{chiffresAffiches[0]}{chiffresAffiches[1]}:{chiffresAffiches[2]}{chiffresAffiches[3]}";
        }

        // Victoire : tout s'éteint pendant la 2e moitié de chaque clignotement.
        bool cache = clignoterALaVictoire && ConciergeFin.EtapeFinEnCours()
                     && Mathf.Repeat(Time.unscaledTime * vitesseClignotement, 1f) >= 0.5f;
        if (cache) deuxPoints = false;

        for (int i = 0; i < 4; i++)
        {
            int motif = cache ? 0 : Motifs[chiffresAffiches[i]];
            bool zeroEteint = i == 0 && !zeroDevant && chiffresAffiches[0] == 0;
            for (int s = 0; s < 7; s++)
            {
                bool on = !zeroEteint && ((motif >> (6 - s)) & 1) == 1;
                Allumer(segments[i * 7 + s], ref etatSegments[i * 7 + s], on, tout);
            }
        }
        for (int p = 0; p < 2; p++) Allumer(points[p], ref etatPoints[p], deuxPoints, tout);
    }

    void Allumer(MeshRenderer rendu, ref bool etat, bool on, bool tout)
    {
        if (rendu == null || (!tout && etat == on)) return;
        etat = on;
        rendu.sharedMaterial = on ? allume : eteint;
    }

    void AppliquerCouleurs()
    {
        if (allume == null)
        {
            Material modele = materiauSegments;
            if (modele == null)
            {
                Renderer ecran = GetComponent<Renderer>();
                if (ecran != null) modele = ecran.sharedMaterial;
            }
            Shader psx = Shader.Find("PSX/PSXLit");
            allume = modele != null ? new Material(modele) : new Material(psx != null ? psx : Shader.Find("Unlit/Color"));
            eteint = new Material(allume);
            allume.name = "Horloge, segment allumé";
            eteint.name = "Horloge, segment éteint";
            foreach (Material m in new[] { allume, eteint })
            {
                if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);   // visible des deux côtés
                if (m.HasProperty("_PrecisionGeometryOverrideMode")) m.SetFloat("_PrecisionGeometryOverrideMode", 1f);   // pas de tremblement PSX
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
                if (m.HasProperty("_EmissionTexture")) m.SetTexture("_EmissionTexture", null);
            }
        }

        couleurAppliquee = couleur;
        lueurAppliquee = intensiteLueur;
        eteintsAppliques = segmentsEteints;

        Couleurs(allume, couleur, couleur * intensiteLueur);
        Color sombre = couleur * segmentsEteints;
        Couleurs(eteint, sombre, sombre * 0.6f);
    }

    static void Couleurs(Material m, Color principale, Color lueur)
    {
        principale.a = 1f;
        lueur.a = 1f;
        if (m.HasProperty("_MainColor")) m.SetColor("_MainColor", principale);
        if (m.HasProperty("_Color")) m.SetColor("_Color", principale);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", lueur);
        if (lueur.maxColorComponent > 0.0001f) m.EnableKeyword("_EMISSION");
        else m.DisableKeyword("_EMISSION");
    }


    // ======================= Les chiffres, à la taille de l'écran noir =======================

    bool Construire()
    {
        MeshFilter filtre = GetComponent<MeshFilter>();
        if (filtre == null || filtre.sharedMesh == null)
        {
            Debug.LogWarning($"[Horloge] « {name} » n'a pas de maillage : mettre ce script sur l'écran noir de l'horloge (Horloge_Ecran).");
            return false;
        }

        // L'écran noir : un plan (4 sommets) ou un mince bloc. Son axe le plus court = son épaisseur (0 pour un plan);
        // les deux autres = la face des chiffres.
        Bounds b = filtre.sharedMesh.bounds;
        Vector3 centre = transform.TransformPoint(b.center);
        Vector3[] axes =
        {
            transform.TransformVector(new Vector3(b.extents.x, 0f, 0f)),
            transform.TransformVector(new Vector3(0f, b.extents.y, 0f)),
            transform.TransformVector(new Vector3(0f, 0f, b.extents.z)),
        };
        int mince = 0;
        for (int i = 1; i < 3; i++) if (axes[i].magnitude < axes[mince].magnitude) mince = i;
        float demiEpaisseur = axes[mince].magnitude;
        Vector3 cote1 = axes[(mince + 1) % 3], cote2 = axes[(mince + 2) % 3];
        Vector3 devant = Vector3.Cross(cote1, cote2);
        if (devant.sqrMagnitude < 1e-12f)
        {
            Debug.LogWarning($"[Horloge] L'écran noir « {name} » n'a pas de surface (vérifier son maillage dans Blender).");
            return false;
        }
        devant.Normalize();

        // De quel côté vont les chiffres : vers la caméra qui la regarde (l'horloge est là pour qu'on la voie) :
        // « Camera Qui Regarde », sinon la caméra de la chambre.
        // Sinon : à l'opposé du cadre gris, sinon du côté où regarde la face du maillage.
        if (cadre == null && transform.parent != null)
            cadre = transform.parent.name == "Horloge_Cadre" ? transform.parent : transform.parent.Find("Horloge_Cadre");
        Transform cameraVue = cameraQuiRegarde;
        if (cameraVue == null)
        {
            GameObject cameraChambre = GameObject.Find("Room Camera");
            if (cameraChambre != null) cameraVue = cameraChambre.transform;
        }
        float sens = cameraVue != null ? Vector3.Dot(devant, cameraVue.position - centre) : 0f;
        if (Mathf.Abs(sens) < 0.01f && cadre != null) sens = Vector3.Dot(devant, centre - CentreDe(cadre));
        if (Mathf.Abs(sens) < 0.0001f) sens = Vector3.Dot(devant, NormaleMoyenne(filtre.sharedMesh));
        if (sens < 0f) devant = -devant;

        // Le haut : le côté le plus vertical de l'écran (les chiffres suivent l'écran). La droite : vue de devant.
        bool premierEnHaut = Mathf.Abs(Vector3.Dot(cote1.normalized, Vector3.up)) >= Mathf.Abs(Vector3.Dot(cote2.normalized, Vector3.up));
        Vector3 haut = premierEnHaut ? cote1 : cote2;
        float hauteurFace = 2f * haut.magnitude;
        float largeurFace = 2f * (premierEnHaut ? cote2 : cote1).magnitude;
        haut = Vector3.ProjectOnPlane(haut, devant).normalized;
        if (Vector3.Dot(haut, Vector3.up) < 0f) haut = -haut;
        Vector3 droite = Vector3.Cross(devant, haut);
        Vector3 milieu = centre + devant * (demiEpaisseur + 0.0015f);   // 1,5 mm devant l'écran

        // La place des 4 chiffres et des deux points.
        float margeAbs = hauteurFace * marge;
        float h = hauteurFace - 2f * margeAbs;
        float w = h * largeurChiffre;
        float t = h * epaisseur;
        float largeurPoints = w * 0.35f;
        float espace = w * 0.22f;
        float total = 4f * w + largeurPoints + 4f * espace;
        float disponible = largeurFace - 2f * margeAbs;
        if (total > disponible && total > 0f)
        {
            float k = disponible / total;
            h *= k; w *= k; t *= k; largeurPoints *= k; espace *= k;
            total = disponible;
        }
        if (h <= 0.001f)
        {
            Debug.LogWarning($"[Horloge] L'écran noir « {name} » est trop petit pour les chiffres.");
            return false;
        }

        // Tous les morceaux dans un objet posé sur l'écran : x = droite, y = haut, z = vers l'intérieur de l'écran.
        racine = new GameObject("Horloge, chiffres (créés par HorlogeCompteARebours)");
        racine.transform.SetPositionAndRotation(milieu, Quaternion.LookRotation(-devant, haut));

        float pente = Mathf.Tan(inclinaison * Mathf.Deg2Rad);
        float x = -total * 0.5f;
        float[] centresX = new float[4];
        centresX[0] = x + w * 0.5f; x += w + espace;
        centresX[1] = x + w * 0.5f; x += w + espace;
        float centrePoints = x + largeurPoints * 0.5f; x += largeurPoints + espace;
        centresX[2] = x + w * 0.5f; x += w + espace;
        centresX[3] = x + w * 0.5f;

        Vector2[][] formes = SegmentsDUnChiffre(w, h, t);
        const string Lettres = "abcdefg";
        for (int i = 0; i < 4; i++)
        {
            for (int s = 0; s < 7; s++)
                segments[i * 7 + s] = CreerMorceau($"Chiffre {i + 1}, segment {Lettres[s]}", formes[s], centresX[i], pente);
        }
        points[0] = CreerMorceau("Deux points (haut)", Rond(0f, h * 0.2f, t * 0.6f), centrePoints, pente);
        points[1] = CreerMorceau("Deux points (bas)", Rond(0f, -h * 0.2f, t * 0.6f), centrePoints, pente);
        return true;
    }

    /// <summary>La direction moyenne des normales du maillage (pour un plan : le côté vers lequel il regarde).</summary>
    Vector3 NormaleMoyenne(Mesh maillage)
    {
        Vector3 somme = Vector3.zero;
        foreach (Vector3 normale in maillage.normals) somme += transform.TransformDirection(normale);
        return somme;
    }

    static Vector3 CentreDe(Transform objet)
    {
        Renderer rendu = objet.GetComponent<Renderer>();
        return rendu != null ? rendu.bounds.center : objet.position;
    }

    /// <summary>Les 7 segments d'un chiffre centré en (0, 0), de largeur w et de hauteur h (épaisseur t).</summary>
    static Vector2[][] SegmentsDUnChiffre(float w, float h, float t)
    {
        float jeu = t * 0.18f;                                          // le petit espace entre deux segments
        float xg = -w * 0.5f + t * 0.5f, xd = w * 0.5f - t * 0.5f;       // les axes des segments verticaux
        float yh = h * 0.5f - t * 0.5f, ym = 0f, yb = -h * 0.5f + t * 0.5f;   // les axes des segments horizontaux
        return new[]
        {
            Horizontal(xg + jeu, xd - jeu, yh, t),   // a
            Vertical(xd, ym + jeu, yh - jeu, t),     // b
            Vertical(xd, yb + jeu, ym - jeu, t),     // c
            Horizontal(xg + jeu, xd - jeu, yb, t),   // d
            Vertical(xg, yb + jeu, ym - jeu, t),     // e
            Vertical(xg, ym + jeu, yh - jeu, t),     // f
            Horizontal(xg + jeu, xd - jeu, ym, t),   // g
        };
    }

    // Un segment = un hexagone aux bouts pointus (points dans le sens des aiguilles d'une montre, vus de devant).
    static Vector2[] Horizontal(float x0, float x1, float y, float t) => new[]
    {
        new Vector2(x0, y), new Vector2(x0 + t * 0.5f, y + t * 0.5f), new Vector2(x1 - t * 0.5f, y + t * 0.5f),
        new Vector2(x1, y), new Vector2(x1 - t * 0.5f, y - t * 0.5f), new Vector2(x0 + t * 0.5f, y - t * 0.5f),
    };

    static Vector2[] Vertical(float x, float y0, float y1, float t) => new[]
    {
        new Vector2(x, y0), new Vector2(x - t * 0.5f, y0 + t * 0.5f), new Vector2(x - t * 0.5f, y1 - t * 0.5f),
        new Vector2(x, y1), new Vector2(x + t * 0.5f, y1 - t * 0.5f), new Vector2(x + t * 0.5f, y0 + t * 0.5f),
    };

    static Vector2[] Rond(float cx, float cy, float rayon)
    {
        var p = new Vector2[8];
        for (int k = 0; k < 8; k++)
        {
            float angle = Mathf.PI * 0.5f - k * Mathf.PI * 2f / 8f;
            p[k] = new Vector2(cx + Mathf.Cos(angle) * rayon, cy + Mathf.Sin(angle) * rayon);
        }
        return p;
    }

    MeshRenderer CreerMorceau(string nom, Vector2[] forme, float decalageX, float pente)
    {
        var objet = new GameObject(nom);
        objet.transform.SetParent(racine.transform, false);

        var sommets = new Vector3[forme.Length + 1];
        Vector2 milieu = Vector2.zero;
        foreach (Vector2 p in forme) milieu += p;
        milieu /= forme.Length;
        sommets[0] = Point(milieu, decalageX, pente);
        for (int i = 0; i < forme.Length; i++) sommets[i + 1] = Point(forme[i], decalageX, pente);

        var triangles = new int[forme.Length * 3];
        for (int i = 0; i < forme.Length; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 1;
            triangles[i * 3 + 2] = (i + 1) % forme.Length + 1;
        }

        var maillage = new Mesh { name = nom };
        maillage.vertices = sommets;
        maillage.uv = new Vector2[sommets.Length];
        maillage.triangles = triangles;
        maillage.RecalculateNormals();
        maillage.RecalculateBounds();
        maillages.Add(maillage);

        objet.AddComponent<MeshFilter>().sharedMesh = maillage;
        var rendu = objet.AddComponent<MeshRenderer>();
        rendu.shadowCastingMode = ShadowCastingMode.Off;
        rendu.receiveShadows = false;
        return rendu;
    }

    static Vector3 Point(Vector2 p, float decalageX, float pente) => new Vector3(p.x + p.y * pente + decalageX, p.y, 0f);
}

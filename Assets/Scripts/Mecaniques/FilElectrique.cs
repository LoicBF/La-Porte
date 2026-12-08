using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un fil électrique : un tube qui passe par des points, de la prise jusqu'à la lampe.
///
///  - Le fil passe par les « Points », dans l'ordre. Le premier est la FICHE, enfoncée dans la prise
///    (son axe bleu Z sort du mur); le dernier entre dans le pied de la lampe.
///  - Pour changer le trajet : déplacer les points dans la scène (les enfants « Point 1 », « Point 2 »...).
///    Le fil suit tout de suite, même sans Play.
///  - Le dernier point est un enfant de la lampe : quand la lampe tremble (heurtoir), le bout du fil suit.
///
/// Créé par le menu « La Porte → Brancher le fil de la lampe ».
/// Sert aussi de fil à la GUIRLANDE (script Guirlande sur le même objet, qui y accroche ses ampoules) :
/// voir PositionLeLong() et l'événement Reconstruit.
/// Le maillage est refait par ce script (il n'est pas sauvegardé dans la scène) : rien à modéliser.
/// Décocher ce script = le fil disparaît.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class FilElectrique : MonoBehaviour
{
    const string NomMaillage = "Fil électrique (fait par FilElectrique)";

    [Tooltip("Les points du fil, dans l'ordre : la fiche (dans la prise), les points du trajet, puis le bout dans la lampe.\n" +
             "Déplacez-les dans la scène pour changer le trajet : le fil suit.")]
    public Transform[] points = new Transform[0];

    [Tooltip("L'épaisseur du fil : son rayon, en mètres (0.005 = un fil de 1 cm de large).")]
    [Min(0.001f)] public float rayon = 0.005f;

    [Tooltip("Le nombre de côtés du tube. Peu de côtés = look PSX.")]
    [Range(3, 12)] public int cotes = 5;

    [Tooltip("Combien de morceaux droits entre deux points. Plus = des courbes plus douces.")]
    [Range(1, 12)] public int morceauxParPoint = 5;

    [Header("Fiche (au premier point)")]
    [Tooltip("Dessine la fiche : une petite boîte contre la prise, qui sort vers l'axe bleu (Z) du premier point.")]
    public bool fiche = true;

    [Tooltip("La taille de la fiche, en mètres : largeur (X), hauteur (Y), épaisseur hors du mur (Z).")]
    public Vector3 tailleFiche = new Vector3(0.024f, 0.03f, 0.026f);

    Mesh maillage;
    bool aRefaire = true;
    Matrix4x4 derniereMatrice;
    readonly List<Vector3> dernieresPositions = new List<Vector3>();
    readonly List<Quaternion> dernieresRotations = new List<Quaternion>();

    // Réutilisées à chaque construction (pas de déchets à chaque image quand la lampe tremble).
    readonly List<Vector3> controle = new List<Vector3>();
    readonly List<Vector3> centres = new List<Vector3>();
    readonly List<Vector3> sommets = new List<Vector3>();
    readonly List<Vector3> normales = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<int> triangles = new List<int>();


    void OnEnable()
    {
        Construire();
    }

    void LateUpdate()
    {
        // La lampe tremble → le bout du fil bouge → on refait le tube (seulement quand quelque chose a bougé).
        if (aRefaire || ABouge()) Construire();
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        aRefaire = true;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null && isActiveAndEnabled && gameObject.scene.IsValid()) Construire();
        };
    }
#endif

    void OnDisable()
    {
        // Le maillage n'est jamais sauvegardé : on le jette ici, OnEnable le refait.
        if (maillage == null) return;
        MeshFilter filtre = GetComponent<MeshFilter>();
        if (filtre != null && filtre.sharedMesh == maillage) filtre.sharedMesh = null;
        if (Application.isPlaying) Destroy(maillage);
        else DestroyImmediate(maillage);
        maillage = null;
    }


    /// <summary>Refait le tube (et la fiche) à partir de la position des points.</summary>
    public void Construire()
    {
        aRefaire = false;
        MemoriserPositions();

        MeshFilter filtre = GetComponent<MeshFilter>();
        if (maillage == null)
        {
            // Après une recompilation, le maillage d'avant est encore là : on le reprend au lieu d'en créer un autre.
            Mesh existant = filtre.sharedMesh;
            if (existant != null && existant.name == NomMaillage) maillage = existant;
            else maillage = new Mesh { name = NomMaillage, hideFlags = HideFlags.DontSave };
        }
        if (filtre.sharedMesh != maillage) filtre.sharedMesh = maillage;

        sommets.Clear();
        normales.Clear();
        uvs.Clear();
        triangles.Clear();

        centres.Clear();
        if (PointsDeControle())
        {
            Courbe();
            Tube();
            if (fiche) Fiche();
        }
        MesurerLongueur();

        maillage.Clear();
        maillage.SetVertices(sommets);
        maillage.SetNormals(normales);
        maillage.SetUVs(0, uvs);
        maillage.SetTriangles(triangles, 0);
        maillage.RecalculateBounds();

        Reconstruit?.Invoke();
    }


    // ---------- Le trajet ----------

    /// <summary>Les points par où passe le fil (dans le monde). Faux s'il n'y en a pas assez.</summary>
    bool PointsDeControle()
    {
        controle.Clear();
        if (points == null) return false;

        for (int i = 0; i < points.Length; i++)
        {
            Transform point = points[i];
            if (point == null) continue;

            if (i == 0 && fiche)
            {
                // Le fil sort du devant de la fiche (il part de 4 mm dedans), bien droit, avant de tomber.
                Vector3 devant = point.position + point.forward * (tailleFiche.z - 0.002f);
                Ajouter(devant - point.forward * 0.004f);
                Ajouter(devant + point.forward * Mathf.Max(0.01f, 2f * rayon));
            }
            else
            {
                Ajouter(point.position);
            }
        }
        return controle.Count >= 2;
    }

    void Ajouter(Vector3 position)
    {
        if (controle.Count > 0 && (controle[controle.Count - 1] - position).sqrMagnitude < 1e-8f) return;
        controle.Add(position);
    }

    /// <summary>Une courbe douce qui passe par tous les points (Catmull-Rom « centripète » : pas de boucles).</summary>
    void Courbe()
    {
        centres.Clear();
        int n = controle.Count;
        for (int i = 0; i < n - 1; i++)
        {
            Vector3 p0 = i > 0 ? controle[i - 1] : 2f * controle[0] - controle[1];
            Vector3 p1 = controle[i];
            Vector3 p2 = controle[i + 1];
            Vector3 p3 = i + 2 < n ? controle[i + 2] : 2f * controle[n - 1] - controle[n - 2];

            for (int j = 0; j < morceauxParPoint; j++)
            {
                centres.Add(CatmullRom(p0, p1, p2, p3, j / (float)morceauxParPoint));
            }
        }
        centres.Add(controle[n - 1]);
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t0 = 0f;
        float t1 = t0 + Mathf.Max(Mathf.Sqrt(Vector3.Distance(p0, p1)), 1e-4f);
        float t2 = t1 + Mathf.Max(Mathf.Sqrt(Vector3.Distance(p1, p2)), 1e-4f);
        float t3 = t2 + Mathf.Max(Mathf.Sqrt(Vector3.Distance(p2, p3)), 1e-4f);
        float u = Mathf.Lerp(t1, t2, t);

        Vector3 a1 = ((t1 - u) * p0 + (u - t0) * p1) / (t1 - t0);
        Vector3 a2 = ((t2 - u) * p1 + (u - t1) * p2) / (t2 - t1);
        Vector3 a3 = ((t3 - u) * p2 + (u - t2) * p3) / (t3 - t2);
        Vector3 b1 = ((t2 - u) * a1 + (u - t0) * a2) / (t2 - t0);
        Vector3 b2 = ((t3 - u) * a2 + (u - t1) * a3) / (t3 - t1);
        return ((t2 - u) * b1 + (u - t1) * b2) / (t2 - t1);
    }


    // ---------- Le maillage ----------

    /// <summary>Un anneau de « cotes » sommets autour de chaque point de la courbe, reliés en tube, fermé aux deux bouts.</summary>
    void Tube()
    {
        int anneaux = centres.Count;
        int parAnneau = cotes + 1;   // le premier sommet est doublé (la couture des UV)
        int premier = sommets.Count;

        Vector3 normale = Vector3.zero;
        Vector3 tangentePrecedente = Vector3.zero;
        float longueur = 0f;

        for (int k = 0; k < anneaux; k++)
        {
            Vector3 tangente = Tangente(k);

            if (k == 0)
            {
                normale = Vector3.Cross(tangente, Vector3.up);
                if (normale.sqrMagnitude < 1e-6f) normale = Vector3.Cross(tangente, Vector3.right);
                normale.Normalize();
            }
            else
            {
                // On fait « glisser » l'anneau le long de la courbe : le tube ne se tord pas sur lui-même.
                normale = Quaternion.FromToRotation(tangentePrecedente, tangente) * normale;
                normale = (normale - Vector3.Dot(normale, tangente) * tangente).normalized;
                longueur += Vector3.Distance(centres[k - 1], centres[k]);
            }
            Vector3 binormale = Vector3.Cross(tangente, normale);
            tangentePrecedente = tangente;

            for (int s = 0; s < parAnneau; s++)
            {
                float angle = 2f * Mathf.PI * s / cotes;
                Vector3 direction = Mathf.Cos(angle) * normale + Mathf.Sin(angle) * binormale;
                sommets.Add(Local(centres[k] + direction * rayon));
                normales.Add(transform.InverseTransformDirection(direction));
                uvs.Add(new Vector2(s / (float)cotes, longueur / (2f * Mathf.PI * rayon)));
            }
        }

        for (int k = 0; k < anneaux - 1; k++)
        {
            for (int s = 0; s < cotes; s++)
            {
                int a = premier + k * parAnneau + s;
                int b = a + 1;
                int c = a + parAnneau;
                int d = c + 1;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }
        }

        Bouchon(0, false);
        Bouchon(anneaux - 1, true);
    }

    Vector3 Tangente(int k)
    {
        Vector3 avant = centres[Mathf.Max(k - 1, 0)];
        Vector3 apres = centres[Mathf.Min(k + 1, centres.Count - 1)];
        Vector3 tangente = apres - avant;
        return tangente.sqrMagnitude > 1e-12f ? tangente.normalized : Vector3.forward;
    }

    /// <summary>Ferme un bout du tube (un disque).</summary>
    void Bouchon(int anneau, bool auBout)
    {
        Vector3 tangente = Tangente(anneau) * (auBout ? 1f : -1f);
        Vector3 normale = transform.InverseTransformDirection(tangente);
        int parAnneau = cotes + 1;
        int bord = anneau * parAnneau;    // le tube commence au sommet 0 du maillage
        int centre = sommets.Count;

        sommets.Add(Local(centres[anneau]));
        normales.Add(normale);
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int s = 0; s < cotes; s++)
        {
            sommets.Add(sommets[bord + s]);
            normales.Add(normale);
            uvs.Add(new Vector2(0.5f, 0.5f));
        }

        for (int s = 0; s < cotes; s++)
        {
            int a = centre + 1 + s;
            int b = centre + 1 + (s + 1) % cotes;
            triangles.Add(centre);
            triangles.Add(auBout ? a : b);
            triangles.Add(auBout ? b : a);
        }
    }

    /// <summary>La fiche : une boîte collée sur la prise, au premier point.</summary>
    void Fiche()
    {
        Transform point = points[0];
        if (point == null) return;

        Vector3 droite = point.right;
        Vector3 haut = point.up;
        Vector3 avant = point.forward;
        Vector3 centre = point.position + avant * (tailleFiche.z * 0.5f - 0.002f);   // 2 mm dans la prise : pas de jour

        Face(centre, droite, haut);
        Face(centre, -droite, haut);
        Face(centre, haut, avant);
        Face(centre, -haut, avant);
        Face(centre, avant, droite);
        Face(centre, -avant, droite);
    }

    /// <summary>Une face de la fiche, tournée vers « normale ». « axeA » est un des deux axes de la face.</summary>
    void Face(Vector3 centre, Vector3 normale, Vector3 axeA)
    {
        Vector3 axeB = Vector3.Cross(normale, axeA);
        Vector3 milieu = centre + normale * DemiTaille(normale);
        Vector3 a = axeA * DemiTaille(axeA);
        Vector3 b = axeB * DemiTaille(axeB);
        Vector3 n = transform.InverseTransformDirection(normale);
        int premier = sommets.Count;

        sommets.Add(Local(milieu - a - b));
        sommets.Add(Local(milieu - a + b));
        sommets.Add(Local(milieu + a + b));
        sommets.Add(Local(milieu + a - b));
        for (int i = 0; i < 4; i++) normales.Add(n);
        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(0f, 1f));
        uvs.Add(new Vector2(1f, 1f));
        uvs.Add(new Vector2(1f, 0f));

        triangles.Add(premier); triangles.Add(premier + 2); triangles.Add(premier + 1);
        triangles.Add(premier); triangles.Add(premier + 3); triangles.Add(premier + 2);
    }

    /// <summary>La demi-taille de la fiche le long de cet axe (un des 3 axes du premier point).</summary>
    float DemiTaille(Vector3 axe)
    {
        Transform point = points[0];
        return 0.5f * (Mathf.Abs(Vector3.Dot(axe, point.right)) * tailleFiche.x +
                       Mathf.Abs(Vector3.Dot(axe, point.up)) * tailleFiche.y +
                       Mathf.Abs(Vector3.Dot(axe, point.forward)) * tailleFiche.z);
    }

    Vector3 Local(Vector3 monde) => transform.InverseTransformPoint(monde);


    // ---------- Pour les objets accrochés au fil (ex. : les ampoules de la guirlande) ----------

    /// <summary>Appelé chaque fois que le tube est refait (un point a bougé, un réglage a changé).</summary>
    public event System.Action Reconstruit;

    /// <summary>La longueur du fil (mètres), le long de la courbe. 0 tant qu'il n'est pas construit.</summary>
    public float Longueur { get; private set; }

    /// <summary>
    /// Un point SUR le fil (dans le monde), à cette fraction de sa longueur (0 = premier point, 1 = dernier),
    /// et la direction du fil à cet endroit. Faux si le fil n'a pas encore de courbe.
    /// </summary>
    public bool PositionLeLong(float fraction, out Vector3 position, out Vector3 tangente)
    {
        position = transform.position;
        tangente = transform.forward;
        if (centres.Count < 2) return false;

        float cible = Mathf.Clamp01(fraction) * Longueur;
        float parcouru = 0f;
        for (int k = 1; k < centres.Count; k++)
        {
            float morceau = Vector3.Distance(centres[k - 1], centres[k]);
            if (parcouru + morceau >= cible || k == centres.Count - 1)
            {
                float t = morceau > 1e-6f ? Mathf.Clamp01((cible - parcouru) / morceau) : 0f;
                position = Vector3.Lerp(centres[k - 1], centres[k], t);
                tangente = Tangente(k);
                return true;
            }
            parcouru += morceau;
        }
        return false;
    }

    void MesurerLongueur()
    {
        float longueur = 0f;
        for (int k = 1; k < centres.Count; k++) longueur += Vector3.Distance(centres[k - 1], centres[k]);
        Longueur = longueur;
    }


    // ---------- Quand refaire le tube ----------

    void MemoriserPositions()
    {
        derniereMatrice = transform.localToWorldMatrix;
        dernieresPositions.Clear();
        dernieresRotations.Clear();
        if (points == null) return;
        foreach (Transform point in points)
        {
            dernieresPositions.Add(point != null ? point.position : Vector3.zero);
            dernieresRotations.Add(point != null ? point.rotation : Quaternion.identity);
        }
    }

    bool ABouge()
    {
        if (transform.localToWorldMatrix != derniereMatrice) return true;
        if (points == null) return dernieresPositions.Count > 0;
        if (points.Length != dernieresPositions.Count) return true;

        for (int i = 0; i < points.Length; i++)
        {
            Transform point = points[i];
            Vector3 position = point != null ? point.position : Vector3.zero;
            Quaternion rotation = point != null ? point.rotation : Quaternion.identity;
            if (position != dernieresPositions[i] || rotation != dernieresRotations[i]) return true;
        }
        return false;
    }


    /// <summary>Les points et le trajet, visibles dans la vue Scene quand le fil est sélectionné.</summary>
    void OnDrawGizmosSelected()
    {
        if (points == null) return;
        Gizmos.color = Color.yellow;
        Transform precedent = null;
        foreach (Transform point in points)
        {
            if (point == null) continue;
            Gizmos.DrawWireSphere(point.position, 0.012f);
            if (precedent != null) Gizmos.DrawLine(precedent.position, point.position);
            precedent = point;
        }
    }
}

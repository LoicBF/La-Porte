using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Peinture « glow in the dark » : un matériau (ex. : le tableau Cadre) brille SEULEMENT quand il est dans le noir.
/// Quand une lumière l'éclaire, il n'a aucune émission : on voit la peinture normalement.
///
///   - Le script mesure la lumière qui arrive vraiment sur l'objet (toutes les lumières Point et Spot allumées
///     de la scène, selon leur intensité, leur portée et la distance), peu importe ce qui les allume
///     (interrupteur, poignée, couleurs...).
///   - Comme de la vraie peinture phosphorescente : dans le noir, la lueur baisse doucement jusqu'à un minimum;
///     à la lumière, elle se recharge.
///   - Ce qui brille : la texture « Emission » du matériau; la couleur : son « Emission Color » (ex. : vert).
///     Seule la force est commandée, par objet (MaterialPropertyBlock) : le matériau lui-même n'est pas modifié.
///
/// Le menu « La Porte → Tableau phosphorescent » crée l'objet et choisit Cadre.mat.
/// Régler les seuils : en Play, regarder « Lumiere Mesuree » corridor allumé, puis éteint.
/// </summary>
public class LueurDansLeNoir : MonoBehaviour
{
    /// <summary>
    /// Les lumières ULTRAVIOLETTES (ex. la lampe sur pied en phase 2) : elles ne comptent pas comme de la lumière
    /// (une lumière noire fait briller la peinture phosphorescente, elle ne l'éteint pas).
    /// </summary>
    public static readonly HashSet<Light> LumieresUltraviolet = new HashSet<Light>();

    [Tooltip("Le matériau qui brille dans le noir. Tous les objets de la scène qui l'utilisent sont commandés.")]
    public Material materiau;

    [Header("La lueur")]
    [Tooltip("La couleur de la lueur, c'est la couleur d'émission (Emission Color) du MATÉRIAU (ex. : le vert de Cadre.mat).\n" +
             "Cette teinte la multiplie en plus. Blanc = la couleur du matériau telle quelle.")]
    [ColorUsage(false, true)] public Color teinte = Color.white;
    [Tooltip("La force de la lueur dans le noir complet, peinture chargée.")]
    public float intensite = 1.5f;

    [Header("Quand est-ce le noir?")]
    [Tooltip("Lumière mesurée en dessous de laquelle c'est le noir complet : la lueur est à fond.")]
    public float seuilNoir = 0.05f;
    [Tooltip("Lumière mesurée au-dessus de laquelle c'est éclairé : aucune lueur. Entre les deux : fondu.")]
    public float seuilEclaire = 0.25f;

    [Header("Peinture phosphorescente")]
    [Tooltip("Dans le noir, la lueur baisse jusqu'à cette part de sa force (1 = ne baisse pas).")]
    [Range(0f, 1f)] public float lueurMinimum = 0.55f;
    [Tooltip("Temps (secondes) pour que la lueur baisse de sa force maximum à « Lueur Minimum », dans le noir.")]
    public float dureeDeclin = 25f;
    [Tooltip("Temps (secondes) de lumière pour recharger complètement la peinture.")]
    public float dureeRecharge = 2f;

    [Header("Diagnostic (en Play)")]
    [Tooltip("La lumière qui arrive sur l'objet en ce moment. Sert à régler les deux seuils.")]
    public float lumiereMesuree;
    [Tooltip("La force de la lueur en ce moment (0 = éteinte).")]
    public float lueurActuelle;

    class Cible
    {
        public Renderer rendu;
        public int indexMateriau;
        public Vector3 centre;      // dans le repère de l'objet : là où on mesure la lumière
    }

    readonly List<Cible> cibles = new List<Cible>();
    MaterialPropertyBlock bloc;
    float charge = 1f;
    Light[] lumieres;
    float prochaineListe;

    static readonly int IdEmission = Shader.PropertyToID("_EmissionColor");


    void Start()
    {
        if (materiau == null)
        {
            Debug.LogWarning($"[Lueur] « {name} » : aucun matériau choisi.", this);
            enabled = false;
            return;
        }

        foreach (Renderer rendu in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Material[] mats = rendu.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != materiau) continue;
                cibles.Add(new Cible { rendu = rendu, indexMateriau = i, centre = CentreLocal(rendu, i) });
            }
        }
        if (cibles.Count == 0) Debug.LogWarning($"[Lueur] Aucun objet n'utilise « {materiau.name} ».", this);

        // La couleur de la lueur : celle choisie sur le matériau (Emission Color).
        couleurMateriau = materiau.HasProperty(IdEmission) ? materiau.GetColor(IdEmission) : Color.white;
        bloc = new MaterialPropertyBlock();
    }

    Color couleurMateriau = Color.white;

    /// <summary>Le centre de la partie de l'objet qui porte ce matériau (sous-maillage), dans le repère de l'objet.</summary>
    static Vector3 CentreLocal(Renderer rendu, int index)
    {
        MeshFilter filtre = rendu.GetComponent<MeshFilter>();
        Mesh maillage = filtre != null ? filtre.sharedMesh : (rendu as SkinnedMeshRenderer)?.sharedMesh;
        if (maillage != null && index < maillage.subMeshCount) return maillage.GetSubMesh(index).bounds.center;
        return rendu.transform.InverseTransformPoint(rendu.bounds.center);
    }

    void LateUpdate()
    {
        if (cibles.Count == 0) return;

        // La liste des lumières, rafraîchie de temps en temps (des lumières peuvent être créées par le code).
        if (lumieres == null || Time.time >= prochaineListe)
        {
            lumieres = FindObjectsByType<Light>(FindObjectsSortMode.None);
            prochaineListe = Time.time + 1f;
        }

        Vector3 point = cibles[0].rendu.transform.TransformPoint(cibles[0].centre);
        lumiereMesuree = Mesurer(point);

        float noir = 1f - Mathf.InverseLerp(seuilNoir, Mathf.Max(seuilEclaire, seuilNoir + 0.001f), lumiereMesuree);
        noir = Mathf.SmoothStep(0f, 1f, noir);

        if (noir > 0.5f) charge = Mathf.MoveTowards(charge, lueurMinimum, Time.deltaTime * (1f - lueurMinimum) / Mathf.Max(dureeDeclin, 0.01f));
        else charge = Mathf.MoveTowards(charge, 1f, Time.deltaTime / Mathf.Max(dureeRecharge, 0.01f));

        lueurActuelle = noir * charge;
        Color couleur = couleurMateriau * teinte * (intensite * lueurActuelle);
        foreach (Cible cible in cibles)
        {
            if (cible.rendu == null) continue;
            cible.rendu.GetPropertyBlock(bloc, cible.indexMateriau);
            bloc.SetColor(IdEmission, couleur);
            cible.rendu.SetPropertyBlock(bloc, cible.indexMateriau);
        }
    }

    /// <summary>
    /// La lumière qui arrive à ce point : somme des lumières Point et Spot allumées, selon leur intensité,
    /// la distance (atténuation douce jusqu'à leur portée) et, pour un Spot, l'angle du cône.
    /// Les murs ne bloquent pas la mesure : seules les lumières assez proches comptent.
    /// </summary>
    float Mesurer(Vector3 point)
    {
        float total = 0f;
        foreach (Light lumiere in lumieres)
        {
            if (lumiere == null || !lumiere.isActiveAndEnabled || lumiere.intensity <= 0f) continue;
            if (LumieresUltraviolet.Contains(lumiere)) continue;   // lumière UV : elle ne recharge pas la peinture
            if (lumiere.type != LightType.Point && lumiere.type != LightType.Spot) continue;

            Vector3 vers = point - lumiere.transform.position;
            float d = vers.magnitude;
            if (d >= lumiere.range) continue;

            float x = d / lumiere.range;
            float bord = Mathf.Clamp01(1f - x * x * x * x);
            float attenuation = bord * bord / (1f + 25f * x * x);

            if (lumiere.type == LightType.Spot)
            {
                float angle = Vector3.Angle(lumiere.transform.forward, vers);
                if (angle > lumiere.spotAngle * 0.5f) continue;
            }

            total += lumiere.intensity * lumiere.color.maxColorComponent * attenuation;
        }
        return total * Coupure.ForceLumieres;   // coupure de courant du monstre : moins de lumière, il brille
    }

    void OnDisable()
    {
        // Le matériau retrouve son émission normale.
        foreach (Cible cible in cibles)
        {
            if (cible.rendu == null) continue;
            cible.rendu.GetPropertyBlock(bloc ??= new MaterialPropertyBlock(), cible.indexMateriau);
            bloc.Clear();
            cible.rendu.SetPropertyBlock(bloc, cible.indexMateriau);
        }
    }
}

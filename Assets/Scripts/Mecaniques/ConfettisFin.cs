using UnityEngine;

/// <summary>
/// Des confettis qui tombent du plafond de la chambre quand la porte s'ouvre (étape « 4 - Porte ouverte »).
///
/// Mettre ce script sur un objet vide, JUSTE AU-DESSUS du plafond de la chambre (« Confettis de la chambre » dans la scène) :
/// les confettis sortent du plafond au lieu d'apparaître dans l'air.
/// Le système de particules est construit par le script : il n'y a rien à régler dans un composant Particle System.
/// L'étape Fin les lance juste après que le monstre a disparu (ConfettisFin.LancerTous).
/// Les confettis tombent en tournoyant, se posent sur le sol (« Hauteur Sol ») et y restent un moment.
/// </summary>
public class ConfettisFin : MonoBehaviour
{
    [Tooltip("Matériau des confettis (Assets/Materials/Confettis : PSXLit opaque, sans éclairage, couleur des particules, les deux faces).")]
    public Material materiau;

    [Tooltip("Combien de confettis, en tout.")]
    public int nombre = 400;

    [Tooltip("La zone d'où ils tombent (mètres) : largeur (X) et profondeur (Z), centrée sur cet objet.")]
    public Vector2 zone = new Vector2(3f, 2.2f);

    [Tooltip("Secondes pendant lesquelles ils tombent : ils arrivent petit à petit, pas tous d'un coup.")]
    public float etalement = 3f;

    [Tooltip("Secondes entre la fin de la coupure de courant et les premiers confettis.")]
    public float attente = 0.5f;

    [Tooltip("Taille d'un confetti (mètres), au hasard entre les deux.")]
    public Vector2 taille = new Vector2(0.03f, 0.055f);

    [Tooltip("Vitesse de chute. Plus petit = ils flottent plus longtemps.")]
    [Range(0.01f, 0.5f)] public float gravite = 0.07f;

    [Tooltip("Hauteur du sol de la chambre (Y, dans la scène) : les confettis s'y posent.")]
    public float hauteurSol = 0f;

    [Tooltip("Secondes avant qu'un confetti disparaisse (posé au sol), au hasard entre les deux.")]
    public Vector2 duree = new Vector2(9f, 14f);

    [Tooltip("Les couleurs, choisies au hasard pour chaque confetti (8 au plus).")]
    public Color[] couleurs =
    {
        new Color(0.95f, 0.20f, 0.25f), new Color(1f, 0.85f, 0.15f), new Color(0.20f, 0.75f, 1f),
        new Color(0.30f, 0.90f, 0.35f), new Color(1f, 0.40f, 0.85f), new Color(1f, 0.55f, 0.10f), Color.white
    };

    ParticleSystem particules;

    /// <summary>Lance tous les confettis de la scène.</summary>
    public static void LancerTous()
    {
        foreach (ConfettisFin confettis in FindObjectsByType<ConfettisFin>(FindObjectsSortMode.None)) confettis.Lancer();
    }

    void Awake()
    {
        Construire();
    }

    public void Lancer()
    {
        if (particules == null) Construire();
        StopAllCoroutines();
        StartCoroutine(LancerApres());
    }

    System.Collections.IEnumerator LancerApres()
    {
        if (attente > 0f) yield return new WaitForSeconds(attente);
        particules.Clear();
        particules.Play();
        Debug.Log("[Fin] Confettis dans la chambre.");
    }

    void Construire()
    {
        particules = GetComponent<ParticleSystem>();
        if (particules == null) particules = gameObject.AddComponent<ParticleSystem>();
        particules.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var principal = particules.main;
        principal.playOnAwake = false;
        principal.loop = false;
        principal.duration = Mathf.Max(0.1f, etalement);
        principal.startLifetime = new ParticleSystem.MinMaxCurve(duree.x, duree.y);
        principal.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.4f);
        principal.startSize = new ParticleSystem.MinMaxCurve(taille.x, taille.y);
        principal.startRotation3D = true;
        principal.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        principal.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        principal.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        principal.gravityModifier = gravite;
        principal.simulationSpace = ParticleSystemSimulationSpace.World;
        principal.maxParticles = Mathf.Max(nombre, 1);
        principal.startColor = CouleursAuHasard();

        // Petit à petit : quelques-uns d'abord, de plus en plus, puis ça se calme (pendant « Etalement »).
        var emission = particules.emission;
        var debit = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.15f));
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(nombre / Mathf.Max(0.1f, etalement) * 1.6f, debit);
        emission.SetBursts(new ParticleSystem.Burst[0]);

        var forme = particules.shape;
        forme.enabled = true;
        forme.shapeType = ParticleSystemShapeType.Box;
        forme.scale = new Vector3(zone.x, 0.05f, zone.y);
        forme.rotation = Vector3.zero;

        // Ils tournoient en tombant (sur les 3 axes : on voit leurs deux faces).
        var rotation = particules.rotationOverLifetime;
        rotation.enabled = true;
        rotation.separateAxes = true;
        rotation.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
        rotation.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
        rotation.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

        // Un peu de vent : ils flottent de côté au lieu de tomber droit.
        var bruit = particules.noise;
        bruit.enabled = true;
        bruit.strength = 0.35f;
        bruit.frequency = 0.6f;
        bruit.scrollSpeed = 0.3f;
        bruit.damping = true;

        // Ils ralentissent dans l'air (sinon ils tombent comme des cailloux).
        var frein = particules.limitVelocityOverLifetime;
        frein.enabled = true;
        frein.limit = 0.9f;
        frein.dampen = 0.15f;

        // Le sol : ils s'y posent et ne bougent plus.
        var collision = particules.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.Planes;
        collision.SetPlane(0, Sol());
        collision.dampen = 1f;
        collision.bounce = 0f;
        collision.lifetimeLoss = 0f;
        collision.radiusScale = 0.3f;

        var rendu = GetComponent<ParticleSystemRenderer>();
        rendu.renderMode = ParticleSystemRenderMode.Mesh;
        rendu.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        rendu.alignment = ParticleSystemRenderSpace.World;
        rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rendu.receiveShadows = false;
        if (materiau != null) rendu.sharedMaterial = materiau;
        else Debug.LogWarning("[Fin] Confettis : aucun matériau (Assets/Materials/Confettis). Ils risquent d'être roses ou invisibles.");
    }

    Transform Sol()
    {
        Transform sol = transform.Find("Sol des confettis");
        if (sol == null)
        {
            sol = new GameObject("Sol des confettis").transform;
            sol.SetParent(transform, false);
        }
        sol.position = new Vector3(transform.position.x, hauteurSol, transform.position.z);
        sol.rotation = Quaternion.identity;   // un plan horizontal : son « haut » (Y) pointe vers le plafond
        return sol;
    }

    ParticleSystem.MinMaxGradient CouleursAuHasard()
    {
        Color[] liste = couleurs != null && couleurs.Length > 0 ? couleurs : new[] { Color.white };
        int n = Mathf.Min(liste.Length, 8);
        var cles = new GradientColorKey[n];
        for (int i = 0; i < n; i++) cles[i] = new GradientColorKey(liste[i], n == 1 ? 0f : (i + 0.5f) / n);

        var degrade = new Gradient { mode = GradientMode.Fixed };
        degrade.SetKeys(cles, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return new ParticleSystem.MinMaxGradient(degrade) { mode = ParticleSystemGradientMode.RandomColor };
    }


#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube(transform.position, new Vector3(zone.x, 0.05f, zone.y));
        Gizmos.DrawWireCube(new Vector3(transform.position.x, hauteurSol, transform.position.z), new Vector3(zone.x, 0f, zone.y));
    }
#endif
}

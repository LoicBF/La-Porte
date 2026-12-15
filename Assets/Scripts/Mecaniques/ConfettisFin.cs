using UnityEngine;

/// <summary>
/// Des confettis qui tombent du plafond de la chambre quand la porte s'ouvre (étape « 4 - Porte ouverte »).
///
/// Mettre ce script sur un objet vide, JUSTE AU-DESSUS du plafond de la chambre (« Confettis de la chambre » dans la scène) :
/// les confettis sortent du plafond au lieu d'apparaître dans l'air.
/// Le système de particules est construit par le script : il n'y a rien à régler dans un composant Particle System.
/// L'étape Fin les lance juste après que le monstre a disparu (ConfettisFin.LancerTous).
/// Les confettis tombent en tournoyant, se posent sur le sol (« Hauteur Sol ») et y restent, immobiles, jusqu'à la fin de l'expérience.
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

    [Header("La table (les confettis s'y posent aussi)")]
    [Tooltip("Le centre de la table (dans la scène). Le modèle « Table » de Couloir.fbx : dessus à 0,51 m.")]
    public Vector3 centreTable = new Vector3(-0.586f, 0.255f, -1.947f);
    [Tooltip("La taille de la table (mètres) : largeur (X), hauteur (Y), profondeur (Z).")]
    public Vector3 tailleTable = new Vector3(1.3f, 0.51f, 0.86f);
    [Tooltip("La rotation de la table autour de la verticale (degrés).")]
    public float rotationTable = 5.1f;

    [Tooltip("Décoché : les confettis restent jusqu'à la fin de l'expérience (la scène est rechargée pour les prochains joueurs).\n" +
             "Coché : chacun disparaît après « Duree » secondes.")]
    public bool disparaitre = false;

    [Tooltip("Avec « Disparaitre » coché : secondes avant qu'un confetti disparaisse, au hasard entre les deux.")]
    public Vector2 duree = new Vector2(9f, 14f);

    [Tooltip("Les couleurs, choisies au hasard pour chaque confetti (8 au plus).")]
    public Color[] couleurs =
    {
        new Color(0.95f, 0.20f, 0.25f), new Color(1f, 0.85f, 0.15f), new Color(0.20f, 0.75f, 1f),
        new Color(0.30f, 0.90f, 0.35f), new Color(1f, 0.40f, 0.85f), new Color(1f, 0.55f, 0.10f), Color.white
    };

    [Tooltip("Le « pop » des confettis (pop-confettis), dans la chambre. Branché par « La Porte → Brancher les sons ».")]
    public AudioSource son;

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
        if (son != null && son.clip != null) son.Play();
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
        principal.startLifetime = disparaitre
            ? new ParticleSystem.MinMaxCurve(duree.x, duree.y)
            : new ParticleSystem.MinMaxCurve(3600f);   // une heure : ils restent jusqu'au rechargement de la scène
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
        forme.randomDirectionAmount = 1f;

        // Ils tournoient en tombant (sur les 3 axes : on voit leurs deux faces). La rotation dépend de leur VITESSE :
        // posés au sol (vitesse 0), ils ne tournent plus.
        var ancienneRotation = particules.rotationOverLifetime;
        ancienneRotation.enabled = false;
        var rotation = particules.rotationBySpeed;
        rotation.enabled = true;
        rotation.separateAxes = true;
        rotation.range = new Vector2(0f, 0.5f);   // pleine rotation à partir de 0,5 m/s
        rotation.x = TourneSelonVitesse(6f);
        rotation.y = TourneSelonVitesse(4f);
        rotation.z = TourneSelonVitesse(6f);

        // Pas de « bruit » (vent) : il les ferait glisser sur le sol. Ils partent plutôt dans des directions au hasard.
        var bruit = particules.noise;
        bruit.enabled = false;

        // Ils ralentissent dans l'air (sinon ils tombent comme des cailloux).
        var frein = particules.limitVelocityOverLifetime;
        frein.enabled = true;
        frein.limit = 0.9f;
        frein.dampen = 0.15f;

        // Le sol et la table : ils s'y posent et ne bougent plus. La chambre n'a pas de colliders :
        // le script crée deux boîtes invisibles (« Collisions des confettis »), qui ne servent qu'aux confettis.
        CreerLesCollisions();
        var collision = particules.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.High;
        collision.collidesWith = ~0;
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

    /// <summary>Tourne de −max à +max (au hasard) à pleine vitesse, pas du tout à l'arrêt.</summary>
    static ParticleSystem.MinMaxCurve TourneSelonVitesse(float max)
    {
        return new ParticleSystem.MinMaxCurve(max,
            new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, -1f)),
            new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
    }

    void CreerLesCollisions()
    {
        Transform groupe = transform.Find("Collisions des confettis");
        if (groupe == null)
        {
            groupe = new GameObject("Collisions des confettis").transform;
            groupe.SetParent(transform, false);
        }

        // Le sol : une boîte mince sous la zone, son dessus à « Hauteur Sol ».
        Boite(groupe, "Sol", new Vector3(transform.position.x, hauteurSol - 0.05f, transform.position.z),
              Quaternion.identity, new Vector3(zone.x + 4f, 0.1f, zone.y + 4f));
        // La table.
        Boite(groupe, "Table", centreTable, Quaternion.Euler(0f, rotationTable, 0f), tailleTable);
    }

    static void Boite(Transform groupe, string nom, Vector3 centre, Quaternion rotation, Vector3 taille)
    {
        Transform objet = groupe.Find(nom);
        if (objet == null)
        {
            objet = new GameObject(nom).transform;
            objet.SetParent(groupe, false);
        }
        objet.SetPositionAndRotation(centre, rotation);
        objet.localScale = Vector3.one;
        BoxCollider boite = objet.GetComponent<BoxCollider>();
        if (boite == null) boite = objet.gameObject.AddComponent<BoxCollider>();
        boite.size = taille;
        boite.center = Vector3.zero;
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
        Gizmos.matrix = Matrix4x4.TRS(centreTable, Quaternion.Euler(0f, rotationTable, 0f), Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, tailleTable);
    }
#endif
}

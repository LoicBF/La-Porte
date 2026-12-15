using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les têtes qui tombent de la ventilation (étape « 2 - Indices »), PENDUES à une corde élastique.
///
/// À chaque partie, ReglagesJeu choisit 2 têtes au hasard (et le code du numpad à 4 chiffres qui va avec).
/// Ce script crée ces têtes à partir de leur prefab (Assets/Prefabs/Tetes), cachées.
/// Au début de l'étape, il les lâche une après l'autre, chacune à son emplacement
/// (les premiers de la liste : s'il y a plus d'emplacements que de têtes, les derniers ne servent pas) :
/// la tête tombe, la corde la retient, elle rebondit un peu et se balance (physique : Rigidbody + SpringJoint).
///
/// Heurtoir : chaque coup pousse les têtes et les fait tourner, pour voir leurs détails.
/// Face à la caméra : les têtes regardent la caméra du corridor et ne tournent pas de plus de « Rotation Max » (45°)
/// de chaque côté, pour qu'on ne les voie jamais de dos; après un coup, elles reviennent doucement face à la caméra.
///
///   - Les emplacements sont des objets vides : c'est là que la corde est attachée (au-dessus du plafond,
///     sous la ventilation : une tête est cachée jusqu'à ce qu'elle tombe).
///   - Sélectionner cet objet (ou un emplacement) pour voir dans la Scene (éditeur seulement), en jaune,
///     la corde et la tête au repos. En ROUGE : la tête toucherait le sol (corde trop longue).
///   - Chaque tête part avec la rotation de son prefab.
///
/// Branché sur l'étape « 2 - Indices » (EtapeTimeline) : Au Debut → Lacher, Etat Final → PoserAuSol.
/// </summary>
public class TetesQuiTombent : MonoBehaviour
{
    [Tooltip("Les objets vides d'où tombent les têtes (et où leur corde est attachée), dans l'ordre de chute.")]
    public Transform[] emplacements = new Transform[0];

    [Tooltip("Temps (secondes) entre le début de l'étape et la chute de la 1re tête.")]
    public float delaiAvantLaPremiere = 0.2f;

    [Tooltip("Temps (secondes) entre la chute de deux têtes.")]
    public float delaiEntreLesTetes = 0.6f;

    [Tooltip("Petite rotation au hasard quand une tête est lâchée, pour qu'elles ne tombent pas toutes pareil (0 = aucune).")]
    public float rotationAuHasard = 2f;

    [Header("Corde")]
    [Tooltip("Longueur de la corde au repos (mètres), de l'emplacement jusqu'au dessus de la tête.")]
    public float longueurCorde = 1.6f;

    [Tooltip("Raideur de la corde. Plus petit = plus élastique (la tête descend plus bas et rebondit plus).")]
    public float raideur = 800f;

    [Tooltip("Freine les rebonds. Plus grand = la tête se calme plus vite.")]
    public float amortissement = 10f;

    [Tooltip("Freine le balancement (résistance de l'air). 0 = la tête se balance très longtemps.")]
    public float freinageBalancement = 0.3f;

    [Tooltip("Freine la rotation de la tête sur elle-même. 0 = elle tourne très longtemps.")]
    public float freinageRotation = 0.5f;

    [Tooltip("Épaisseur de la corde (mètres). Trop fine, elle disparaît avec la basse résolution PS1.")]
    public float epaisseurCorde = 0.03f;

    [Tooltip("Combien de fois la texture de la corde se répète par mètre. 0 = automatique (une répétition toutes les 6 épaisseurs). Plus petit = motif plus grand.")]
    public float repetitionsCordeParMetre = 0f;

    [Tooltip("Matériau de la corde. Vide = Resources/CordeTete.")]
    public Material materiauCorde;

    [Header("Heurtoir")]
    [Tooltip("Vitesse (m/s) donnée à chaque tête par un coup de heurtoir, dans une direction au hasard. 0 = rien.")]
    public float pousseeHeurtoir = 0.6f;

    [Tooltip("Vitesse de rotation (tours/s) donnée autour de la corde par un coup de heurtoir, pour voir les côtés.")]
    public float rotationHeurtoir = 0.4f;

    [Header("Face à la caméra")]
    [Tooltip("Les têtes regardent la caméra du corridor : elles peuvent tourner sur elles-mêmes de ce nombre de degrés,\n" +
             "de chaque côté, mais pas plus (pour qu'on ne les voie jamais de dos). 180 = aucune limite.")]
    [Range(0f, 180f)] public float rotationMax = 45f;

    [Tooltip("Ramène doucement chaque tête face à la caméra après un coup de heurtoir. 0 = elle reste où elle s'est arrêtée.")]
    public float rappelVersCamera = 3f;

    [Tooltip("Arrivée au bout (« Rotation Max »), la tête repart dans l'autre sens avec cette part de sa vitesse. 0 = elle s'arrête net.")]
    [Range(0f, 1f)] public float rebondALaLimite = 0.3f;

    [Tooltip("La caméra que les têtes regardent. Vide = « Corridor Camera ».")]
    public Transform cameraCorridor;

    [Header("Remontée (étape « 4 - Porte ouverte »)")]
    [Tooltip("Durée (secondes) de la remontée d'une tête dans la ventilation, tirée par sa corde.")]
    public float dureeRemontee = 4f;

    [Tooltip("Temps (secondes) entre le départ de deux têtes qui remontent (0 = ensemble).")]
    public float decalageRemontee = 0.4f;

    [Header("Son")]
    [Tooltip("La séquence complète de Gabriel (vent-tete-tombe) : coups dans la vent, charnière, corde qui se tend.\n" +
             "Jouée UNE seule fois, au début de l'étape, en même temps que l'animation de la vent (début de la Timeline).\n" +
             "Vide = aucun son.")]
    public AudioSource sonChute;

    [Tooltip("Décale le son par rapport à l'animation de la vent (secondes).\n" +
             "Positif = le son part plus tard. Négatif = le son commence plus loin dans le fichier (il « rattrape » l'image).")]
    public float decalageSon = 0f;

    const float TailleTete = 0.45f;   // seulement pour le dessin dans l'éditeur


    /// <summary>Une tête créée pour cette partie.</summary>
    class TeteCreee
    {
        public GameObject objet;
        public Rigidbody corps;
        public Transform emplacement;
        public Vector3 versLeCentre;   // de la position de la tête au centre de ce qu'on voit
        public float demiHauteur;
        public Vector3 pointDAttache;  // le dessus de la tête, dans le repère de la tête
        public LineRenderer corde;
        public bool lachee;
        public Vector3 faceLocale;     // le côté du visage, dans le repère de la tête (le prefab regarde la caméra)
    }

    readonly List<TeteCreee> tetes = new List<TeteCreee>();
    bool creees;

    /// <summary>
    /// Pour le spot de la phase 2 (LumieresCorridor) : le centre des têtes tombées et le centre de leurs emplacements
    /// (là où la corde est attachée, sous la ventilation). Faux si aucune tête n'est tombée. Ne change rien aux têtes.
    /// </summary>
    public bool CentreDesTetes(out Vector3 centreTetes, out Vector3 centreEmplacements)
    {
        centreTetes = centreEmplacements = Vector3.zero;
        int nombre = 0;
        foreach (TeteCreee tete in tetes)
        {
            if (!tete.lachee || tete.objet == null || !tete.objet.activeInHierarchy) continue;
            Vector3 centre = tete.corps != null ? tete.corps.worldCenterOfMass : tete.objet.transform.position;
            centreTetes += centre;
            centreEmplacements += tete.emplacement != null ? tete.emplacement.position : centre + Vector3.up * longueurCorde;
            nombre++;
        }
        if (nombre == 0) return false;
        centreTetes /= nombre;
        centreEmplacements /= nombre;
        return true;
    }
    bool enTrainDeLacher;   // les têtes tombent encore une après l'autre

    /// <summary>
    /// Vrai tant que les têtes ne sont pas toutes tombées (elles partent une après l'autre).
    /// Ne tient PAS compte du balancement au bout de la corde, qui peut durer longtemps.
    /// Ex. : l'étape des indices attend que ce soit faux pour rendre les lumières à l'interrupteur.
    /// </summary>
    public bool EnTrainDeTomber => enTrainDeLacher;


    /// <summary>Vrai dès que la première tête est lâchée (ou en train de l'être) : on ne peut plus changer les têtes.</summary>
    public bool DejaLachees => enTrainDeLacher || tetes.Exists(t => t.lachee);

    void OnEnable()
    {
        Capteurs.Heurtoir += Pousser;
        ReglagesJeu.TetesChangees += Recreer;
    }

    void OnDisable()
    {
        Capteurs.Heurtoir -= Pousser;
        ReglagesJeu.TetesChangees -= Recreer;
    }

    /// <summary>
    /// Nouveau code de l'Arduino (ReglagesJeu) : on jette les têtes préparées (cachées) et on crée celles du nouveau code.
    /// Rien si elles sont déjà tombées.
    /// </summary>
    void Recreer()
    {
        if (DejaLachees) return;

        foreach (TeteCreee tete in tetes)
        {
            if (tete.corde != null) Destroy(tete.corde.gameObject);
            if (tete.objet != null) Destroy(tete.objet);
        }
        tetes.Clear();
        creees = false;
        Creer();
        Debug.Log($"[Têtes] Têtes refaites pour le code de l'Arduino : {ReglagesJeu.Instance.TexteTetesTombees()}");
    }

    void Start()
    {
        TrouverCamera();
        Creer();
    }

    void TrouverCamera()
    {
        if (cameraCorridor != null) return;
        GameObject objet = GameObject.Find("Corridor Camera");
        if (objet != null) cameraCorridor = objet.transform;
    }

    /// <summary>Chaque pas de physique : les têtes pendues restent face à la caméra, à « Rotation Max » degrés près.</summary>
    void FixedUpdate()
    {
        if (cameraCorridor == null || rotationMax >= 180f) return;
        foreach (TeteCreee tete in tetes)
        {
            if (!tete.lachee || tete.corps == null || tete.corps.isKinematic) continue;
            GarderFaceACamera(tete);
        }
    }

    /// <summary>
    /// Seulement la rotation sur elle-même (autour de la verticale) est limitée : le balancement et les petites
    /// inclinaisons de la corde ne changent pas. Au-delà de la limite, la tête est remise à la limite et repart dans l'autre sens.
    /// </summary>
    void GarderFaceACamera(TeteCreee tete)
    {
        Rigidbody corps = tete.corps;
        Vector3 face = Vector3.ProjectOnPlane(corps.rotation * tete.faceLocale, Vector3.up);
        Vector3 versCamera = Vector3.ProjectOnPlane(cameraCorridor.position - corps.worldCenterOfMass, Vector3.up);
        if (face.sqrMagnitude < 1e-4f || versCamera.sqrMagnitude < 1e-4f) return;   // tête presque à l'horizontale : rien à mesurer

        float angle = Vector3.SignedAngle(versCamera, face, Vector3.up);   // > 0 : tournée dans le sens des aiguilles d'une montre

        if (rappelVersCamera > 0f)
            corps.AddTorque(Vector3.up * (-angle * Mathf.Deg2Rad * rappelVersCamera), ForceMode.Acceleration);

        if (Mathf.Abs(angle) <= rotationMax) return;

        float exces = angle - Mathf.Sign(angle) * rotationMax;
        corps.rotation = Quaternion.AngleAxis(-exces, Vector3.up) * corps.rotation;

        Vector3 vitesse = corps.angularVelocity;
        if (vitesse.y * angle > 0f) vitesse.y = -vitesse.y * rebondALaLimite;   // elle tournait vers l'extérieur : elle repart
        corps.angularVelocity = vitesse;
    }

    /// <summary>Tourne la tête (autour de la verticale) pour que son visage regarde la caméra. Rien si pas de caméra.</summary>
    void TournerVersCamera(TeteCreee tete)
    {
        TrouverCamera();
        if (cameraCorridor == null) return;
        Transform objet = tete.objet.transform;
        Vector3 centre = objet.position + tete.versLeCentre;
        Vector3 face = Vector3.ProjectOnPlane(objet.rotation * tete.faceLocale, Vector3.up);
        Vector3 versCamera = Vector3.ProjectOnPlane(cameraCorridor.position - centre, Vector3.up);
        if (face.sqrMagnitude < 1e-4f || versCamera.sqrMagnitude < 1e-4f) return;

        Quaternion tour = Quaternion.AngleAxis(Vector3.SignedAngle(face, versCamera, Vector3.up), Vector3.up);
        objet.rotation = tour * objet.rotation;
        objet.position = centre - tour * tete.versLeCentre;   // elle tourne autour de son centre
        tete.versLeCentre = tour * tete.versLeCentre;
    }

    void LateUpdate()
    {
        // La corde suit la tête (après la physique et l'interpolation).
        foreach (TeteCreee tete in tetes)
        {
            if (tete.corde == null || !tete.lachee) continue;
            tete.corde.SetPosition(0, tete.emplacement.position);
            tete.corde.SetPosition(1, tete.objet.transform.TransformPoint(tete.pointDAttache));
        }
    }

    /// <summary>Au début de l'étape : les têtes tombent une après l'autre, retenues par leur corde.</summary>
    public void Lacher()
    {
        Creer();
        StopAllCoroutines();
        enTrainDeLacher = true;
        StartCoroutine(LacherUneAUne());
        StartCoroutine(JouerSonDeLaVent());
    }

    /// <summary>
    /// On saute l'étape : les têtes pas encore tombées sont mises tout de suite au bout de leur corde, immobiles.
    /// (Le nom date d'avant les cordes; il est gardé parce qu'il est branché dans la scène.)
    /// </summary>
    public void PoserAuSol()
    {
        Creer();
        StopAllCoroutines();
        enTrainDeLacher = false;

        foreach (TeteCreee tete in tetes)
        {
            if (tete.lachee) continue;

            Vector3 centre = tete.emplacement.position + Vector3.down * (DescenteAuRepos(tete) + tete.demiHauteur);
            Apparaitre(tete, centre);
            if (tete.corps != null)
            {
                tete.corps.linearVelocity = Vector3.zero;
                tete.corps.angularVelocity = Vector3.zero;
            }
        }
    }

    /// <summary>
    /// Étape Fin : les têtes remontent doucement dans la ventilation, tirées par leur corde, puis disparaissent.
    /// À utiliser avec « yield return » : se termine quand la dernière tête est rentrée.
    /// </summary>
    public IEnumerator Remonter()
    {
        List<TeteCreee> pendues = tetes.FindAll(t => t.lachee && t.objet != null && t.objet.activeInHierarchy);
        if (pendues.Count == 0) yield break;

        int finies = 0;
        for (int i = 0; i < pendues.Count; i++)
        {
            StartCoroutine(RemonterUne(pendues[i], i * decalageRemontee, () => finies++));
        }
        while (finies < pendues.Count) yield return null;
    }

    IEnumerator RemonterUne(TeteCreee tete, float attente, System.Action quandFini)
    {
        if (attente > 0f) yield return new WaitForSeconds(attente);

        // Plus de physique : c'est la corde qui la tire, en ligne droite vers le point d'attache.
        if (tete.corps != null)
        {
            tete.corps.linearVelocity = Vector3.zero;
            tete.corps.angularVelocity = Vector3.zero;
            tete.corps.isKinematic = true;
            tete.corps.interpolation = RigidbodyInterpolation.None;
        }

        // Le dessus de la tête (où la corde est nouée) remonte en ligne droite le long de la corde,
        // jusqu'à ce que la tête soit cachée dans la ventilation, comme avant sa chute (son centre à l'emplacement).
        // La tête garde son orientation : elle monte sans tourner.
        Transform objet = tete.objet.transform;
        Vector3 noeudDepart = objet.TransformPoint(tete.pointDAttache);
        Vector3 noeudArrivee = tete.emplacement.position + Vector3.up * tete.demiHauteur;
        Vector3 duNoeudALObjet = objet.position - noeudDepart;

        for (float t = 0f; t < dureeRemontee; t += Time.deltaTime)
        {
            float x = Mathf.SmoothStep(0f, 1f, t / dureeRemontee);   // démarre et s'arrête doucement
            objet.position = Vector3.Lerp(noeudDepart, noeudArrivee, x) + duNoeudALObjet;
            yield return null;
        }
        tete.lachee = false;
        if (tete.corde != null) tete.corde.enabled = false;
        tete.objet.SetActive(false);
        quandFini();
    }

    /// <summary>Un coup de heurtoir : chaque tête tombée est poussée et tourne sur elle-même.</summary>
    void Pousser()
    {
        foreach (TeteCreee tete in tetes)
        {
            if (!tete.lachee || tete.corps == null) continue;

            Vector2 direction = Random.insideUnitCircle.normalized;
            tete.corps.AddForce(new Vector3(direction.x, 0f, direction.y) * pousseeHeurtoir, ForceMode.VelocityChange);

            float sens = Random.value < 0.5f ? -1f : 1f;
            tete.corps.AddTorque(Vector3.up * (sens * rotationHeurtoir * 2f * Mathf.PI), ForceMode.VelocityChange);
        }
    }

    IEnumerator LacherUneAUne()
    {
        yield return new WaitForSeconds(delaiAvantLaPremiere);

        foreach (TeteCreee tete in tetes)
        {
            if (tete.lachee) continue;

            Apparaitre(tete, tete.emplacement.position);
            if (tete.corps != null) tete.corps.angularVelocity = Random.insideUnitSphere * rotationAuHasard;

            yield return new WaitForSeconds(delaiEntreLesTetes);
        }
        enTrainDeLacher = false;
    }

    /// <summary>
    /// Le son de la vent part avec l'animation de la vent : Lacher est appelé au début de l'étape,
    /// à la même image que la Timeline démarre (EtapeTimeline : Au Debut, puis Play).
    /// </summary>
    IEnumerator JouerSonDeLaVent()
    {
        if (sonChute == null || sonChute.clip == null) yield break;

        if (decalageSon > 0f) yield return new WaitForSeconds(decalageSon);

        sonChute.Stop();
        sonChute.time = Mathf.Clamp(-decalageSon, 0f, sonChute.clip.length - 0.01f);   // négatif : on saute le début
        sonChute.Play();
    }

    /// <summary>Montre la tête, centrée sur ce point, et l'attache à sa corde. La physique fait le reste.</summary>
    void Apparaitre(TeteCreee tete, Vector3 centre)
    {
        TournerVersCamera(tete);   // elle part face à la caméra
        tete.objet.transform.position = centre - tete.versLeCentre;
        tete.objet.SetActive(true);
        tete.lachee = true;

        Attacher(tete);
        if (tete.corde != null)
        {
            tete.corde.enabled = true;
            LateUpdate();   // la corde est déjà au bon endroit dès la première image
        }
    }

    /// <summary>
    /// La corde : un SpringJoint entre le dessus de la tête et l'emplacement.
    /// Plus courte que la longueur de la corde, elle est molle; au-delà, elle tire comme un élastique.
    /// </summary>
    void Attacher(TeteCreee tete)
    {
        if (tete.corps == null || tete.objet.GetComponent<SpringJoint>() != null) return;

        SpringJoint joint = tete.objet.AddComponent<SpringJoint>();
        joint.autoConfigureConnectedAnchor = false;
        joint.connectedBody = null;   // attachée au décor (au plafond)
        joint.anchor = tete.pointDAttache;
        joint.connectedAnchor = tete.emplacement.position;
        joint.minDistance = 0f;
        joint.maxDistance = longueurCorde;
        joint.spring = raideur;
        joint.damper = amortissement;
        joint.tolerance = 0.005f;
        joint.enableCollision = false;

        tete.corps.linearDamping = freinageBalancement;
        tete.corps.angularDamping = freinageRotation;
    }

    /// <summary>De combien la tête descend sous l'emplacement, une fois immobile : la corde + son étirement par le poids.</summary>
    float DescenteAuRepos(TeteCreee tete)
    {
        float masse = tete.corps != null ? tete.corps.mass : 0f;
        float etirement = raideur > 0f ? masse * -Physics.gravity.y / raideur : 0f;
        return longueurCorde + etirement;
    }

    /// <summary>
    /// Crée les têtes tirées au hasard, cachées. Une seule fois, au plus tard au premier Lacher / PoserAuSol
    /// (le GestionnaireEtapes peut appeler PoserAuSol avant notre Start, quand on saute directement à une étape).
    /// </summary>
    void Creer()
    {
        if (creees) return;
        creees = true;

        ReglagesJeu reglages = ReglagesJeu.Instance;
        if (reglages == null)
        {
            Debug.LogError("[Têtes] Aucun ReglagesJeu dans la scène : les têtes ne peuvent pas être choisies.");
            return;
        }

        if (materiauCorde == null) materiauCorde = Resources.Load<Material>("CordeTete");

        int[] tombees = reglages.TetesTombees;
        if (emplacements.Length < tombees.Length)
        {
            Debug.LogError($"[Têtes] {tombees.Length} têtes tombent, mais il n'y a que {emplacements.Length} emplacements sur « {name} ».");
        }

        for (int i = 0; i < tombees.Length && i < emplacements.Length; i++)
        {
            Tete tete = reglages.tetes[tombees[i]];

            if (tete.modele == null)
            {
                Debug.LogError($"[Têtes] Pas de prefab pour « {tete.description} » : menu « La Porte → Finaliser les têtes ».");
                continue;
            }
            if (emplacements[i] == null)
            {
                Debug.LogError($"[Têtes] L'emplacement {i + 1} est vide sur « {name} ».");
                continue;
            }

            GameObject objet = Instantiate(tete.modele, emplacements[i].position, tete.modele.transform.rotation, transform);
            objet.name = tete.modele.name;

            Rigidbody corps = objet.GetComponent<Rigidbody>();
            if (corps == null)
            {
                Debug.LogWarning($"[Têtes] « {objet.name} » n'a pas de Rigidbody : elle ne tombera pas. Menu « La Porte → Finaliser les têtes ».");
            }

            Bounds bornes = Bornes(objet.transform);
            Vector3 dessus = bornes.center + Vector3.up * bornes.extents.y;

            // Le visage : le prefab regarde la caméra du corridor (les têtes sont tournées de 180°, visage vers la caméra).
            // Sans caméra : le devant du modèle (+Z, le côté de la moustache).
            TrouverCamera();
            Vector3 face = Vector3.forward;
            if (cameraCorridor != null)
            {
                Vector3 versCamera = Vector3.ProjectOnPlane(cameraCorridor.position - bornes.center, Vector3.up);
                if (versCamera.sqrMagnitude > 1e-4f) face = Quaternion.Inverse(objet.transform.rotation) * versCamera.normalized;
            }

            tetes.Add(new TeteCreee
            {
                objet = objet,
                corps = corps,
                emplacement = emplacements[i],
                versLeCentre = bornes.center - objet.transform.position,
                demiHauteur = bornes.extents.y,
                pointDAttache = objet.transform.InverseTransformPoint(dessus),
                corde = corps != null ? CreerCorde(objet.name) : null,
                faceLocale = face,
            });

            objet.SetActive(false);   // cachée jusqu'à sa chute
        }
    }

    /// <summary>La corde visible : une ligne entre l'emplacement et le dessus de la tête.</summary>
    LineRenderer CreerCorde(string nomTete)
    {
        GameObject objet = new GameObject("Corde - " + nomTete);
        objet.transform.SetParent(transform, false);

        LineRenderer ligne = objet.AddComponent<LineRenderer>();
        ligne.useWorldSpace = true;
        ligne.positionCount = 2;
        ligne.widthMultiplier = epaisseurCorde;
        ligne.sharedMaterial = materiauCorde;
        RepeterTexture(ligne, epaisseurCorde, repetitionsCordeParMetre);
        ligne.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ligne.receiveShadows = false;
        ligne.enabled = false;   // apparaît avec sa tête
        return ligne;
    }

    /// <summary>
    /// La texture de la corde se répète le long de la ligne au lieu d'être étirée.
    /// 0 répétition par mètre = automatique : une répétition toutes les 6 épaisseurs de corde (motif bien visible).
    /// La texture doit être en Wrap Mode « Repeat ».
    /// </summary>
    public static void RepeterTexture(LineRenderer ligne, float epaisseur, float repetitionsParMetre)
    {
        float parMetre = repetitionsParMetre > 0f ? repetitionsParMetre : 1f / (6f * Mathf.Max(epaisseur, 0.001f));
        ligne.textureMode = LineTextureMode.Tile;
        ligne.textureScale = new Vector2(parMetre, 1f);
    }

    /// <summary>La boîte (dans le monde) qui contient tous les morceaux visibles de la tête (visage, cheveux, lunettes...).</summary>
    static Bounds Bornes(Transform objet)
    {
        Bounds bornes = new Bounds(objet.position, Vector3.zero);
        bool trouve = false;

        foreach (Renderer rendu in objet.GetComponentsInChildren<Renderer>())
        {
            if (!trouve)
            {
                bornes = rendu.bounds;
                trouve = true;
            }
            else
            {
                bornes.Encapsulate(rendu.bounds);
            }
        }
        return bornes;
    }


#if UNITY_EDITOR
    /// <summary>Éditeur seulement : la corde et la tête au repos (si cet objet ou un emplacement est sélectionné).</summary>
    void OnDrawGizmos()
    {
        if (!EstSelectionne()) return;

        // Étirement approximatif (une tête d'environ 4 kg) : seulement pour le dessin.
        float descente = longueurCorde + (raideur > 0f ? 4f * 9.81f / raideur : 0f);

        foreach (Transform emplacement in emplacements)
        {
            if (emplacement == null) continue;

            Vector3 attache = emplacement.position;
            Vector3 centreAuRepos = attache + Vector3.down * (descente + TailleTete / 2f);
            bool toucheLeSol = HauteurDuSol(attache, out float sol) && sol > centreAuRepos.y - TailleTete / 2f;

            Gizmos.color = toucheLeSol ? Color.red : Color.yellow;
            Gizmos.DrawLine(attache, centreAuRepos + Vector3.up * (TailleTete / 2f));
            Gizmos.DrawWireCube(centreAuRepos, Vector3.one * TailleTete);
        }
    }

    /// <summary>
    /// Le sol sous ce point : le collider le PLUS BAS (la corde passe par la ventilation,
    /// qu'il ne faut pas prendre pour le sol).
    /// </summary>
    static bool HauteurDuSol(Vector3 depart, out float hauteur)
    {
        hauteur = float.MaxValue;
        foreach (RaycastHit touche in Physics.RaycastAll(depart, Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore))
        {
            hauteur = Mathf.Min(hauteur, touche.point.y);
        }
        return hauteur < float.MaxValue;
    }

    bool EstSelectionne()
    {
        foreach (Transform choisi in UnityEditor.Selection.transforms)
        {
            if (choisi.IsChildOf(transform)) return true;   // cet objet ou un de ses enfants (les emplacements)
        }
        return false;
    }
#endif
}

using System.Collections;
using UnityEngine;

/// <summary>
/// La lampe sur pied dans la pièce (l'écran du VISITEUR).
///
///  - Interrupteur : allume / ferme la lampe, en fondu (pas d'un coup).
///  - Heurtoir : fait défiler les couleurs en boucle — seulement si la lampe est allumée.
///    Au départ, la lampe est sur la couleur de la LED de l'Arduino (sinon : la 1re couleur hors de la solution,
///    ou la 1re couleur tout court quand la solution les utilise toutes, comme avec 3 couleurs).
///  - La sonnette (sélection d'une couleur) est gérée par l'étape EtapeEnigmeCouleurs.
///  - PHASE 2 (étape « 3 - Code du numpad » : ModeUltraviolet) : la lampe devient une LUMIÈRE ULTRAVIOLETTE (mauve).
///    C'est elle qui « fait apparaître » les chiffres verts phosphorescents. Le heurtoir ne change plus sa couleur
///    (ça ne voulait plus rien dire) : il la fait trembler ET vaciller, allumée ou éteinte.
///  - L'ampoule (le matériau émissif) suit la lumière : éteinte avec elle, et de la même couleur.
///  - Animation « on peut interagir avec moi » (Lamp_interact) : la lampe tremble.
///    Elle joue seulement à chaque coup de heurtoir, allumée OU éteinte (je cogne → la lampe réagit).
///    Lampe allumée : seul le MOUVEMENT de l'animation est gardé.
///    Lampe ÉTEINTE + coup de heurtoir : elle tremble ET sa lumière scintille (suivant l'animation),
///    puis elle redevient éteinte. Ça montre au visiteur qu'il peut interagir avec elle.
///
/// Fonctionne tout le temps, peu importe l'étape.
/// À mettre sur l'objet de la lampe.
/// </summary>
public class LampeSurPied : MonoBehaviour
{
    public Light lumiere;

    [Tooltip("L'objet dont le matériau émissif s'allume avec la lampe.\n" +
             "Vide = l'objet parent de la lumière (le modèle de la lampe).")]
    public Renderer ampoule;

    [Tooltip("Durée (secondes) du fondu quand la lampe s'allume ou s'éteint avec l'interrupteur. 0 = instantané.")]
    public float dureeFondu = 0.4f;

    [Header("Animation « on peut interagir avec moi »")]
    [Tooltip("L'Animator de la lampe (avec Lamp.controller). Vide = celui du modèle parent de la lumière.\n" +
             "Il est mis en pause au démarrage : l'animation ne joue que quand on la demande.")]
    public Animator animateur;

    [Tooltip("Le nom de l'état de l'Animator à jouer.")]
    public string etatAnimation = "Lamp_interact";

    [Tooltip("Combien de fois l'animation se répète chaque fois qu'elle joue (1 = une seule fois).")]
    [Min(1)] public int repetitions = 1;

    [Tooltip("Joue aussi l'animation à chaque coup de heurtoir : le visiteur voit que c'est SON geste qui fait réagir la lampe.")]
    public bool animerAChaqueCoup = true;

    [Tooltip("Lampe ÉTEINTE : à chaque coup de heurtoir, elle tremble ET sa lumière scintille brièvement, puis redevient éteinte.\n" +
             "Décoché : elle tremble seulement.")]
    public bool scintillerSiEteinte = true;

    [Tooltip("COCHÉ (par défaut) : la lampe affiche TOUJOURS la couleur de la LED de l'Arduino (/couleur) : c'est l'Arduino\n" +
             "qui compte les coups de heurtoir, donc même en cognant très vite, la lampe et la LED restent pareilles.\n" +
             "(L'Arduino change la LED en mode couleurs : interrupteur à 0, comme Unity.)\n" +
             "DÉCOCHÉ : Unity compte lui-même les coups (la lampe peut alors se décaler de la LED).")]
    public bool suivreLaLED = true;

    [Header("Phase 2 : lumière ultraviolette")]
    [Tooltip("La couleur de la lampe pendant l'étape « 3 - Code du numpad » : un mauve de lumière noire (UV).")]
    public Color couleurUltraviolet = new Color(0.55f, 0.15f, 1f);

    [Tooltip("La force de la lampe UV, par rapport à sa force normale (1 = pareille).")]
    [Range(0f, 3f)] public float intensiteUltraviolet = 1f;

    /// <summary>Vrai pendant l'étape « 3 - Code du numpad » : lampe mauve (UV), le heurtoir la fait vaciller.</summary>
    public bool Ultraviolet { get; private set; }

    /// <summary>Appelé par l'étape « 3 - Code du numpad » (Entrer : true, Sortir : false).</summary>
    public void ModeUltraviolet(bool actif)
    {
        Ultraviolet = actif;
        // Le tableau phosphorescent ne compte pas la lumière UV comme de la lumière : elle le fait briller, au contraire.
        if (actif) LueurDansLeNoir.LumieresUltraviolet.Add(lumiere);
        else LueurDansLeNoir.LumieresUltraviolet.Remove(lumiere);
        Afficher();
    }

    void OnDestroy() => LueurDansLeNoir.LumieresUltraviolet.Remove(lumiere);

    /// <summary>La force de la lampe allumée : normale, ou celle de la lampe UV.</summary>
    float IntensiteBase => intensiteNormale * (Ultraviolet ? intensiteUltraviolet : 1f);

    public int IndexCouleur { get; private set; }
    public bool EstAllumee => Capteurs.ModeCouleursAffiche;   // éteinte pendant l'intro du monstre (mode lumières)
    public bool AnimationEnCours => routineAnimation != null;

    /// <summary>Vrai quand la couleur est fixée (après l'énigme) : le heurtoir ne la change plus.</summary>
    public bool CouleurFixee { get; private set; }

    float intensiteNormale;
    float niveau;                 // 0 = éteinte, 1 = allumée; glisse vers ce que l'interrupteur demande (le fondu)
    bool cacheeParClignotement;   // la sonnette fait clignoter la lampe : éteinte d'un coup, un court instant
    Coroutine clignotement;
    Coroutine routineAnimation;
    bool scintillementEnCours;    // l'animation en cours doit aussi montrer la lumière (lampe éteinte + heurtoir)
    PartieEmissive partieEmissive;
    Quaternion rotationNormale;   // la position de la lampe au repos (l'animation la fait trembler)
    float coupureAffichee = 1f;   // Coupure.ForceLumieres au dernier Afficher() : l'ampoule suit les coupures de courant


    void Awake()
    {
        intensiteNormale = lumiere.intensity;

        if (ampoule == null) ampoule = lumiere.GetComponentInParent<Renderer>();
        partieEmissive = new PartieEmissive(ampoule, nameof(LampeSurPied));

        if (animateur == null) animateur = lumiere.GetComponentInParent<Animator>();
        if (animateur != null)
        {
            rotationNormale = animateur.transform.localRotation;
            animateur.enabled = false;   // sinon l'animation tourne en boucle dès le départ
        }
    }

    void OnEnable()
    {
        Capteurs.Heurtoir += CouleurSuivante;
        Capteurs.Interrupteur += QuandInterrupteur;
    }

    void OnDisable()
    {
        Capteurs.Heurtoir -= CouleurSuivante;
        Capteurs.Interrupteur -= QuandInterrupteur;
    }

    void Start()
    {
        IndexCouleur = SuitLArduino ? Capteurs.CouleurArduino : CouleurDeDepart();
        niveau = EstAllumee ? 1f : 0f;   // au départ : directement dans le bon état, sans fondu
        Afficher();
    }

    /// <summary>true quand l'Arduino envoie la couleur de sa LED (Capteurs → Adresse Couleur Lampe) : la lampe la suit.</summary>
    bool SuitLArduino
    {
        get
        {
            int index = Capteurs.CouleurArduino;
            return suivreLaLED && index >= 0 && ReglagesJeu.Instance != null && index < ReglagesJeu.Instance.couleursLampe.Length;
        }
    }

    void Update()
    {
        // La couleur de la LED de l'Arduino : la lampe affiche TOUJOURS la même, du début à la fin du jeu
        // (même après l'énigme : la LED continue de changer au heurtoir, la lampe aussi).
        if (SuitLArduino && IndexCouleur != Capteurs.CouleurArduino)
        {
            IndexCouleur = Capteurs.CouleurArduino;
            Afficher();
        }

        // Le fondu : la lampe glisse vers allumée ou éteinte, selon l'interrupteur.
        float cible = EstAllumee ? 1f : 0f;
        if (niveau == cible) return;

        niveau = dureeFondu > 0f ? Mathf.MoveTowards(niveau, cible, Time.deltaTime / dureeFondu) : cible;
        Afficher();
    }

    /// <summary>La force visible de la lampe : 0 = éteinte, 1 = allumée (avec le fondu et le clignotement).</summary>
    float Force => cacheeParClignotement ? 0f : Mathf.SmoothStep(0f, 1f, niveau);

    void LateUpdate()
    {
        // Coupure de courant du monstre (sa lumière est baissée par Coupure) : l'ampoule suit.
        // Ici et pas dans Update : la coupure change dans une coroutine, APRÈS les Update. Comme ça, l'ampoule
        // s'éteint à la même image que la lumière (pas une image en retard pendant le clignotement).
        if (!Mathf.Approximately(Coupure.ForceLumieres, coupureAffichee)) Afficher();

        // L'animation Lamp_interact anime aussi l'intensité de la lumière (de 0 à 1, elle scintille)
        // et la couleur de l'abat-jour. LateUpdate passe APRÈS l'Animator : on décide ici ce qu'on en garde.
        if (!AnimationEnCours) return;

        float scintillement = Mathf.Clamp01(lumiere.intensity);   // la valeur que l'Animator vient d'écrire
        partieEmissive.RetirerCouleursAnimees();                  // l'abat-jour : seulement nos couleurs à nous

        if (scintillementEnCours && (!EstAllumee || Ultraviolet))
        {
            // Lampe éteinte (ou lampe UV) qui réagit au heurtoir : la lumière et l'ampoule vacillent, dans sa couleur.
            lumiere.enabled = true;
            lumiere.intensity = scintillement * IntensiteBase;
            partieEmissive.Allumer(lumiere.color * (scintillement * Coupure.ForceLumieres));
        }
        else
        {
            // On ne garde que le mouvement : la lumière comme l'interrupteur (et le fondu) la veulent.
            lumiere.intensity = IntensiteBase * Force;
        }
    }

    /// <summary>
    /// La première couleur qui ne fait PAS partie de la solution :
    /// le visiteur ne peut pas réussir le 1er choix par hasard en sonnant tout de suite.
    /// Avec 3 couleurs (la solution les utilise toutes) : la première de la liste.
    /// </summary>
    int CouleurDeDepart()
    {
        ReglagesJeu reglages = ReglagesJeu.Instance;

        for (int i = 0; i < reglages.couleursLampe.Length; i++)
        {
            if (System.Array.IndexOf(reglages.ordreCouleurs, i) < 0) return i;
        }

        return 0;   // toutes les couleurs font partie de la solution
    }

    void QuandInterrupteur(bool allume)
    {
        Afficher();
    }

    void CouleurSuivante()
    {
        // La lampe réagit au heurtoir, allumée ou non. Éteinte, sa lumière scintille aussi.
        if (animerAChaqueCoup) JouerAnimation(Ultraviolet || (scintillerSiEteinte && !EstAllumee));

        if (Ultraviolet) return;   // phase 2 : la lampe UV vacille, mais ne change plus de couleur

        if (!EstAllumee) return;   // condition du document : la couleur ne change que si la lampe est allumée
        if (CouleurFixee) return;   // après l'énigme : la lampe tremble encore, mais garde sa couleur

        if (SuitLArduino) return;   // c'est l'Arduino qui change la couleur (sa LED), la lampe la suit dans Update

        int nombreDeCouleurs = ReglagesJeu.Instance.couleursLampe.Length;
        IndexCouleur = (IndexCouleur + 1) % nombreDeCouleurs;
        Afficher();
    }

    /// <summary>
    /// La lampe prend cette couleur (son nom dans ReglagesJeu → Couleurs Lampe, ex. « Mauve ») et la garde
    /// pour le reste de la partie : le heurtoir la fait encore trembler, mais ne change plus sa couleur.
    /// Le rechargement de la scène (recommencer) la libère.
    /// </summary>
    public void FixerCouleur(string nom)
    {
        if (SuitLArduino)
        {
            // La LED de l'Arduino ne sait pas que l'énigme est réussie : la lampe reste synchronisée avec elle.
            Debug.Log($"[LampeSurPied] Couleur « {nom} » pas fixée : la lampe suit la LED de l'Arduino (/couleur).");
            return;
        }

        CouleurNommee[] couleurs = ReglagesJeu.Instance.couleursLampe;
        for (int i = 0; i < couleurs.Length; i++)
        {
            if (!string.Equals(couleurs[i].nom, nom, System.StringComparison.OrdinalIgnoreCase)) continue;

            IndexCouleur = i;
            CouleurFixee = true;
            Afficher();
            return;
        }
        Debug.LogWarning($"[LampeSurPied] Pas de couleur « {nom} » dans ReglagesJeu → Couleurs Lampe : la couleur n'est pas fixée.");
    }

    /// <summary>La lumière ET l'ampoule, toujours ensemble : la couleur de la lampe, à la force du moment (fondu).</summary>
    void Afficher()
    {
        lumiere.color = Ultraviolet ? couleurUltraviolet : ReglagesJeu.Instance.Couleur(IndexCouleur);

        float force = Force;
        lumiere.intensity = IntensiteBase * force;   // la coupure de courant, elle, est appliquée au rendu (Coupure)
        lumiere.enabled = force > 0f;

        coupureAffichee = Coupure.ForceLumieres;
        if (force > 0f) partieEmissive.Allumer(lumiere.color * (force * coupureAffichee));
        else partieEmissive.Eteindre();
    }

    /// <summary>Petit retour visuel : la lampe s'éteint et se rallume « fois » fois.</summary>
    public void Clignoter(int fois, float duree)
    {
        if (clignotement != null) StopCoroutine(clignotement);
        clignotement = StartCoroutine(RoutineClignoter(fois, duree));
    }

    IEnumerator RoutineClignoter(int fois, float duree)
    {
        for (int i = 0; i < fois; i++)
        {
            cacheeParClignotement = true;    // clignotement : d'un coup, c'est voulu (retour de la sonnette)
            Afficher();
            yield return new WaitForSeconds(duree);
            cacheeParClignotement = false;
            Afficher();
            yield return new WaitForSeconds(duree);
        }
        clignotement = null;
    }


    // ---------- Animation « on peut interagir avec moi » ----------

    /// <summary>
    /// La lampe tremble (animation Lamp_interact), allumée ou éteinte, puis revient droite.
    /// « scintiller » : si la lampe est éteinte, sa lumière scintille aussi pendant l'animation.
    /// Si elle joue déjà, elle recommence du début.
    /// </summary>
    public void JouerAnimation(bool scintiller = false)
    {
        if (animateur == null) return;

        if (routineAnimation != null)
        {
            StopCoroutine(routineAnimation);
            if (scintillementEnCours)
            {
                scintillementEnCours = false;
                Afficher();   // la lumière du scintillement d'avant ne reste pas allumée
            }
        }

        scintillementEnCours = scintiller;
        routineAnimation = StartCoroutine(RoutineAnimation());
    }

    IEnumerator RoutineAnimation()
    {
        float debut = Time.time;
        animateur.enabled = true;
        animateur.Play(etatAnimation, 0, 0f);
        yield return null;   // une image : l'Animator connaît maintenant la durée de l'animation

        // L'animation est en boucle (Loop Time) : on l'arrête pile à la fin du nombre de répétitions voulu.
        float duree = animateur.GetCurrentAnimatorStateInfo(0).length * repetitions;
        yield return new WaitForSeconds(duree - (Time.time - debut));

        routineAnimation = null;
        RemettreNormal();
    }

    /// <summary>Après l'animation : la lampe droite, son intensité et son ampoule normales (éteinte si elle l'était).</summary>
    void RemettreNormal()
    {
        scintillementEnCours = false;
        animateur.enabled = false;
        animateur.transform.localRotation = rotationNormale;
        partieEmissive.RetirerCouleursAnimees();   // l'Animator a posé sa propre couleur d'émission
        Afficher();
    }
}

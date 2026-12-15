using System.Collections;
using UnityEngine;
using UnityEngine.Playables;

/// <summary>
/// Fin : le bon code a été entré, la porte s'ouvre.
///   1. Le monstre disparaît dans une coupure de courant (MonstreDirecteur, s'il est venu pendant la partie).
///   2. Les têtes remontent dans la ventilation, la clé tombe, le concierge arrive : il prend la clé,
///      la glisse dans la fente de la porte, puis repart.
///   3. L'ÉCRAN DE FIN : fond noir, SANS logo ni titre, le texte seul au milieu : « Utilisez la clé pour ouvrir la porte
///      et finir l'expérience ». Il arrive en fondu sur les deux écrans, quand le concierge est reparti.
///   4. « Secondes Ecran Fin » (15 s) plus tard, l'expérience recommence à l'écran titre pour les prochains joueurs.
/// </summary>
public class EtapeFin : Etape, IApercuEcranTitre
{
    [Tooltip("Optionnel : une Timeline de fin. Décocher « Play On Awake » sur le PlayableDirector.")]
    public PlayableDirector timelineFin;

    public AudioSource sonFin;

    [Tooltip("Objets cachés au départ, qui apparaissent quand la porte s'ouvre (la clé, qui tombe en apparaissant, et le concierge).\n" +
             "Si « Remonter Les Tetes » est coché : ils apparaissent seulement quand les têtes sont rentrées dans la ventilation.")]
    public GameObject[] objetsAAfficher;

    [Header("Les têtes remontent, puis la clé tombe")]
    [Tooltip("Coché : les têtes remontent doucement dans la ventilation, PUIS les « Objets à afficher » apparaissent (la clé tombe, le concierge arrive).\n" +
             "Décoché : tout apparaît tout de suite, les têtes restent pendues.\n" +
             "Durée de la remontée : sur « Têtes qui tombent » (Duree Remontee).")]
    public bool remonterLesTetes = true;
    [Tooltip("Vide = trouvé tout seul dans la scène.")]
    public TetesQuiTombent tetes;
    [Tooltip("Secondes entre la dernière tête rentrée et la chute de la clé.")]
    public float pauseAvantLaCle = 0.5f;

    [Tooltip("Adresse OSC envoyée avec 1 pour déverrouiller la vraie porte. Laisser vide s'il n'y a pas de serrure électrique.")]
    public string adresseOscPorte = "";

    [Header("Écran de fin (comme l'écran titre)")]
    [Tooltip("Coché : quand le concierge est reparti, les deux écrans passent à l'écran de fin.\n" +
             "Décoché : pas d'écran de fin, l'expérience recommence « Secondes Ecran Fin » après le départ du concierge.")]
    public bool afficherEcranFin = true;
    [Tooltip("Le texte, le logo, le battement de cœur et le fondu de l'écran de fin (mêmes réglages que l'écran titre).")]
    public EcranTitre.Reglages ecranFin = new EcranTitre.Reglages
    {
        texte = "Utilisez la clé pour ouvrir la porte et finir l'expérience"
    };
    [Tooltip("Secondes entre le départ du concierge et l'écran de fin.")]
    public float pauseAvantEcranFin = 1f;
    [Tooltip("Secondes d'écran de fin, puis l'expérience recommence à l'écran titre.")]
    public float secondesEcranFin = 15f;
    [Tooltip("Filet de sécurité : l'écran de fin arrive au plus tard ces secondes après le bon code (si le concierge reste bloqué).")]
    public float secondesMaxAvantEcranFin = 60f;

    [Header("Victoire : son de foule et message pour le visiteur")]
    [Tooltip("Joué avec les confettis : on a réussi! Vide = Assets/Resources/Sons/victoire-foule.wav.")]
    public AudioClip sonVictoire;
    [Range(0f, 1f)] public float volumeVictoire = 0.9f;
    [Tooltip("Dans quelle enceinte : Chambre (le visiteur, qui voit les confettis), Corridor, ou Les Deux.")]
    public Espace espaceSonVictoire = Espace.Chambre;

    [Tooltip("Coché : quelques secondes après les confettis, l'écran de la CHAMBRE passe au noir (fondu) avec « Texte Attente Cle ».\n" +
             "Le corridor continue (le concierge). Quand l'écran de fin arrive, il remplace ce message.")]
    public bool messageAttenteCle = true;
    [Tooltip("Secondes entre les confettis et le message.")]
    public float secondesAvantMessageCle = 4f;
    [TextArea(2, 4)] public string texteAttenteCle = "Attendez que l'autre joueur reçoive la clé pour ouvrir la porte.";

    [Header("Aperçu (hors Play)")]
    [Tooltip("Coché : l'écran de fin s'affiche dans la vue Game, hors Play, et change TOUT DE SUITE quand on modifie ses réglages.\n" +
             "Le cercle rouge = ce qu'on voit par l'œillet (Zone Oeillet). Ne change rien au jeu (il disparaît au Play).\n" +
             "Décocher pour revoir la scène dans la vue Game.")]
    public bool apercuEcranFin = false;

    EcranTitre ecran;
    EcranTitre ecranAttente;   // « Attendez que l'autre joueur reçoive la clé » (chambre seulement)
    float heureEcranFin = -1f;

#if UNITY_EDITOR
    void OnValidate()
    {
        // Pas pendant OnValidate lui-même (Unity interdit d'y créer ou détruire des objets) : juste après.
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) RafraichirApercu(); };
    }
#endif

    public void RafraichirApercu()
    {
        EcranTitre.MontrerApercu(this, ecranFin, null, true, ApercuVoulu);
    }

    public bool ApercuVoulu => apercuEcranFin && afficherEcranFin && gameObject.activeInHierarchy;


    protected override void Entrer()
    {
        Capteurs.EnvoyerOSC(adresseOscPorte, 1f);
        JouerSon(sonFin);
        if (timelineFin != null) timelineFin.Play();

        heureEcranFin = -1f;
        StartCoroutine(Deroulement());
    }

    protected override void Sortir()
    {
        if (ecran != null) Destroy(ecran.gameObject);
        ecran = null;
        if (ecranAttente != null) Destroy(ecranAttente.gameObject);
        ecranAttente = null;
    }

    IEnumerator Deroulement()
    {
        float limite = Time.time + secondesMaxAvantEcranFin;

        // 1. Le monstre disparaît dans une coupure de courant (s'il est venu pendant la partie).
        yield return MonstreDirecteur.Victoire();
        JournauxQuiTombent.ToutFaireDisparaitre();   // déjà fait pendant le noir; ici si le monstre n'est jamais venu
        ConfettisFin.LancerTous();   // des confettis tombent du plafond de la chambre
        JouerVictoire();             // la foule applaudit (enceinte de la chambre)
        if (messageAttenteCle) StartCoroutine(MessageAttenteCle());

        // 2. Les têtes remontent, la clé tombe, le concierge arrive... et on attend qu'il soit reparti.
        yield return TetesPuisCle();
        ConciergeFin concierge = TrouverConcierge();
        while (concierge != null && !concierge.Termine && Time.time < limite) yield return null;
        if (pauseAvantEcranFin > 0f) yield return new WaitForSeconds(pauseAvantEcranFin);

        // 3. L'écran de fin.
        if (afficherEcranFin) ecran = EcranTitre.Creer(ecranFin, "Écran de fin (créé par 4 - Porte ouverte)", enFondu: true, sansLogo: true);
        heureEcranFin = Time.time;
        if (ecranAttente != null)
        {
            // L'écran de fin arrive en fondu PAR-DESSUS le message « attendez la clé », qui part une fois le fondu fini.
            Destroy(ecranAttente.gameObject, afficherEcranFin ? ecranFin.dureeFondu : 0f);
            ecranAttente = null;
        }
        Debug.Log($"[Fin] Écran de fin : retour à l'écran titre dans {secondesEcranFin:0} s.");

        // 4. Puis l'écran titre, pour les prochains joueurs.
        yield return new WaitForSeconds(secondesEcranFin);
        Terminer();   // c'est la dernière étape : le gestionnaire recommence au début
    }

    /// <summary>Le son de victoire (la foule), dans l'enceinte choisie.</summary>
    void JouerVictoire()
    {
        AudioClip clip = sonVictoire != null ? sonVictoire : Resources.Load<AudioClip>("Sons/victoire-foule");
        if (clip == null) { Debug.LogWarning("[Fin] Pas de son de victoire (Assets/Resources/Sons/victoire-foule.wav)."); return; }
        var objet = new GameObject("Son de victoire (foule)");
        objet.transform.SetParent(transform, false);
        var source = objet.AddComponent<AudioSource>();
        source.playOnAwake = false;
        var sortie = objet.AddComponent<SortieSon>();
        sortie.espace = espaceSonVictoire;
        sortie.Appliquer();
        source.PlayOneShot(clip, volumeVictoire);
        Destroy(objet, clip.length + 0.5f);
    }

    /// <summary>Quelques secondes après les confettis : la chambre passe au noir avec « Attendez que l'autre joueur... ».</summary>
    IEnumerator MessageAttenteCle()
    {
        yield return new WaitForSeconds(secondesAvantMessageCle);
        if (heureEcranFin >= 0f) yield break;   // l'écran de fin est déjà là
        ecranAttente = EcranTitre.Creer(ecranFin.AvecTexte(texteAttenteCle), "Message « attendez la clé » (chambre, créé par 4 - Porte ouverte)",
                                        enFondu: true, sansLogo: true, pauseLeJeu: false);
        ecranAttente.SeulementSur(EcranTitre.Chambre);
        ecranAttente.Ordre(990);   // sous l'écran de fin, qui arrive en fondu par-dessus
    }

    /// <summary>Les têtes remontent dans la ventilation; quand elles sont rentrées, la clé tombe et le concierge arrive.</summary>
    IEnumerator TetesPuisCle()
    {
        if (remonterLesTetes)
        {
            if (tetes == null) tetes = FindFirstObjectByType<TetesQuiTombent>(FindObjectsInactive.Include);
            if (tetes != null)
            {
                yield return tetes.Remonter();
                if (pauseAvantLaCle > 0f) yield return new WaitForSeconds(pauseAvantLaCle);
            }
        }

        if (objetsAAfficher == null) yield break;
        foreach (GameObject objet in objetsAAfficher)
        {
            if (objet != null) objet.SetActive(true);
        }
    }

    /// <summary>Le concierge, parmi les « Objets à afficher » (null s'il n'y en a pas).</summary>
    ConciergeFin TrouverConcierge()
    {
        if (objetsAAfficher == null) return null;
        foreach (GameObject objet in objetsAAfficher)
        {
            if (objet == null) continue;
            ConciergeFin concierge = objet.GetComponentInChildren<ConciergeFin>(true);
            if (concierge != null) return concierge;
        }
        return null;
    }

    public override string InfoOperateur()
    {
        if (heureEcranFin >= 0f)
        {
            float reste = Mathf.Max(0f, secondesEcranFin - (Time.time - heureEcranFin));
            return $"Écran de fin (« {ecranFin.texte} »). Retour à l'écran titre dans {reste:0} s.";
        }
        return "Bravo! Le monstre disparaît, les têtes remontent, la clé tombe et le concierge la glisse dans la fente. " +
               $"Quand il est reparti : l'écran de fin, puis l'écran titre {secondesEcranFin:0} s plus tard.";
    }
}

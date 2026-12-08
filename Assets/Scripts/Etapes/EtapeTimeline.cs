using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;

/// <summary>
/// Joue une Timeline (une petite cinématique), puis passe à l'étape suivante.
///
/// Partie A, étape 4 du document — les indices :
///   - corridor : deux têtes tombent de la ventilation au plafond (physique : TetesQuiTombent, branché ci-dessous);
///   - pièce    : un journal tombe de la bibliothèque sur la table (Timeline).
///
/// Ce qui n'est pas dans la Timeline (ex. : la physique) se branche sur « Au Debut » et « Etat Final »;
/// ce qui ne vaut que pendant l'étape (ex. : la lumière de la pièce forcée allumée) se défait dans « A La Fin ».
///
/// Important : sur le PlayableDirector, DÉCOCHER « Play On Awake ».
/// Pas encore de Timeline? Laisser vide : l'étape attend « dureeSansTimeline » secondes.
/// </summary>
public class EtapeTimeline : Etape
{
    public PlayableDirector timeline;

    [Tooltip("Si aucune Timeline n'est assignée : temps d'attente avant de passer à la suite (pour tester).")]
    public float dureeSansTimeline = 3f;

    [Tooltip("Temps d'attente supplémentaire après la fin de la Timeline.")]
    public float attenteApres = 0f;

    [Tooltip("Au début de l'étape (et si on la saute), passe en MODE LUMIÈRES : plafond de la pièce allumé,\n" +
             "lampe éteinte, corridor en blanc. Ça reste comme ça jusqu'à la prochaine bascule de l'interrupteur.")]
    public bool passerEnModeLumieres = true;

    [Header("Le monstre")]
    [Tooltip("Coché (étape « 2 - Indices ») : au début de l'étape, le monstre passe d'abord le bras par la porte de la chambre\n" +
             "et prend la clé sur la table (MonstreDirecteur), PUIS les têtes et les journaux tombent.\n" +
             "Le mode lumières est mis tout de suite : on voit son bras.")]
    public bool monstrePrendLaCleAvant = false;

    [Header("Les lumières pendant l'étape")]
    [Tooltip("Coché : dès le début de l'étape (AVANT que le monstre prenne la clé), la chambre et le corridor s'allument,\n" +
             "peu importe l'interrupteur, pour qu'on voie tout (le bras du monstre, les têtes, les journaux).\n" +
             "L'étape attend ensuite que les têtes soient toutes tombées et les journaux posés, puis la chambre suit de nouveau\n" +
             "l'interrupteur (allumée ou éteinte selon sa position). Les têtes peuvent encore se balancer : on ne les attend pas.")]
    public bool allumerPendantLEtape = true;

    [Tooltip("Secondes après la chute de la dernière tête et du dernier journal, avant de rendre la chambre à l'interrupteur\n" +
             "(le temps du premier rebond de la corde).")]
    [Min(0f)] public float secondesApresLaChute = 1f;

    [Tooltip("Sécurité : au plus ce temps (secondes) d'attente après la Timeline, même si une chute n'est pas finie.")]
    [Min(0f)] public float attenteMaxAnimations = 5f;

    [Header("En plus de la Timeline (optionnel)")]
    [Tooltip("Appelé au début de l'étape, en même temps que la Timeline.\nEx. : Têtes qui tombent → TetesQuiTombent.Lacher.")]
    public UnityEvent auDebut = new UnityEvent();

    [Tooltip("Appelé quand on saute l'étape : tout doit être mis dans son état final, tout de suite.\n" +
             "Ex. : Têtes qui tombent → TetesQuiTombent.PoserAuSol.")]
    public UnityEvent etatFinal = new UnityEvent();

    [Tooltip("Appelé quand on quitte l'étape (finie, ou sautée pendant qu'elle jouait) : défaire ce qui ne vaut que\n" +
             "pendant l'étape. Ex. : Point Light (7) → LumiereInterrupteur.SuivreInterrupteur.")]
    public UnityEvent aLaFin = new UnityEvent();


    void Awake()
    {
        if (timeline != null && timeline.playOnAwake)
        {
            Debug.LogWarning($"[{Nom}] Décochez « Play On Awake » sur le PlayableDirector, sinon il joue dès le départ.");
        }

        // Le graphe de la Timeline est construit dès le chargement de la scène. Sinon, Unity le construit au moment
        // où l'étape commence, et ça fait une petite saccade (≈ 45 ms) juste quand le monstre prend la clé.
        if (timeline != null && timeline.playableAsset != null && !timeline.playableGraph.IsValid()) timeline.RebuildGraph();
    }

    bool attendLeMonstre;
    bool attendLesAnimations;

    protected override void Entrer()
    {
        if (passerEnModeLumieres) Capteurs.ForcerModeLumieres();
        if (allumerPendantLEtape) ToutAllumer();
        StartCoroutine(MonstrePuisTimeline());
    }

    /// <summary>La chambre (LumiereInterrupteur) et le corridor (LumieresCorridor) allumés, peu importe l'interrupteur.</summary>
    static void ToutAllumer()
    {
        foreach (LumiereInterrupteur lumiere in FindObjectsByType<LumiereInterrupteur>(FindObjectsSortMode.None)) lumiere.ToutAllumer();
        foreach (LumieresCorridor corridor in FindObjectsByType<LumieresCorridor>(FindObjectsSortMode.None)) corridor.ToutAllumer();
    }

    /// <summary>La chambre suit de nouveau l'interrupteur. (Le corridor, lui, reste allumé jusqu'à la fin : c'est voulu.)</summary>
    static void RendreLesLumieresALInterrupteur()
    {
        foreach (LumiereInterrupteur lumiere in FindObjectsByType<LumiereInterrupteur>(FindObjectsSortMode.None)) lumiere.SuivreInterrupteur();
    }

    /// <summary>
    /// Attend que les têtes soient toutes tombées et les journaux posés, puis « secondesApresLaChute ».
    /// Au plus « attenteMaxAnimations ». Le balancement des têtes n'est pas attendu (il dure longtemps).
    /// </summary>
    IEnumerator AttendreLaFinDesAnimations()
    {
        TetesQuiTombent tetes = FindAnyObjectByType<TetesQuiTombent>();
        JournauxQuiTombent journaux = FindAnyObjectByType<JournauxQuiTombent>();
        attendLesAnimations = true;

        float limite = Time.time + attenteMaxAnimations;
        while (Time.time < limite &&
               ((tetes != null && tetes.EnTrainDeTomber) || (journaux != null && journaux.EnTrainDeTomber)))
        {
            yield return null;
        }

        float reste = Mathf.Min(secondesApresLaChute, limite - Time.time);
        if (reste > 0f) yield return new WaitForSeconds(reste);
        attendLesAnimations = false;
    }

    IEnumerator MonstrePuisTimeline()
    {
        if (monstrePrendLaCleAvant)
        {
            attendLeMonstre = true;
            yield return MonstreDirecteur.PrendreLaCleAvantLesIndices();
            attendLeMonstre = false;
        }
        auDebut.Invoke();
        yield return Deroulement();
    }

    protected override void Sortir()
    {
        attendLeMonstre = false;
        attendLesAnimations = false;
        aLaFin.Invoke();
        if (allumerPendantLEtape) RendreLesLumieresALInterrupteur();   // même si « A La Fin » ne le fait pas
    }

    IEnumerator Deroulement()
    {
        float duree = dureeSansTimeline;

        if (timeline != null)
        {
            timeline.extrapolationMode = DirectorWrapMode.Hold;   // garde la dernière image (journal sur la table)
            timeline.time = 0;
            timeline.Play();
            duree = (float)timeline.duration;
        }

        yield return new WaitForSeconds(duree + attenteApres);
        if (allumerPendantLEtape) yield return AttendreLaFinDesAnimations();
        Terminer();
    }

    /// <summary>Saute directement à la fin (les têtes et le journal déjà tombés).</summary>
    public override void AppliquerEtatFinal()
    {
        if (passerEnModeLumieres) Capteurs.ForcerModeLumieres();
        if (monstrePrendLaCleAvant) MonstreDirecteur.CleDejaPrise();   // la clé n'est plus sur la table
        etatFinal.Invoke();
        if (timeline == null) return;

        timeline.extrapolationMode = DirectorWrapMode.Hold;
        timeline.Play();
        timeline.time = timeline.duration;
        timeline.Evaluate();
    }

    public override string InfoOperateur()
    {
        if (attendLeMonstre) return "Le monstre vient prendre la clé sur la table : les têtes et les journaux tombent après.";
        if (attendLesAnimations) return "Attend la fin de la chute des têtes et des journaux, puis la chambre suit de nouveau l'interrupteur.";
        if (timeline == null) return $"Pas de Timeline assignée : attente de {dureeSansTimeline:0} s.";
        return $"Timeline : {timeline.time:0.0} / {timeline.duration:0.0} s";
    }
}

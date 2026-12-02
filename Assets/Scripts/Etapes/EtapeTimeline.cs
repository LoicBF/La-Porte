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

    protected override void Entrer()
    {
        if (passerEnModeLumieres) Capteurs.ForcerModeLumieres();
        StartCoroutine(MonstrePuisTimeline());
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
        aLaFin.Invoke();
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
        if (timeline == null) return $"Pas de Timeline assignée : attente de {dureeSansTimeline:0} s.";
        return $"Timeline : {timeline.time:0.0} / {timeline.duration:0.0} s";
    }
}

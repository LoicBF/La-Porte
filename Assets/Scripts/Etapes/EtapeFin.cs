using System.Collections;
using UnityEngine;
using UnityEngine.Playables;

/// <summary>
/// Fin : le bon code a été entré, la porte s'ouvre.
/// Après quelques secondes, l'expérience recommence au début pour les prochains joueurs.
/// </summary>
public class EtapeFin : Etape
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

    public float secondesAvantRecommencer = 30f;


    protected override void Entrer()
    {
        Capteurs.EnvoyerOSC(adresseOscPorte, 1f);
        JouerSon(sonFin);
        if (timelineFin != null) timelineFin.Play();

        StartCoroutine(MonstrePuisTetes());
        StartCoroutine(AttendrePuisRecommencer());
    }

    /// <summary>
    /// D'abord le monstre disparaît dans une coupure de courant (MonstreDirecteur, s'il est venu pendant la partie),
    /// puis les têtes remontent, la clé tombe et le concierge arrive.
    /// </summary>
    IEnumerator MonstrePuisTetes()
    {
        yield return MonstreDirecteur.Victoire();
        yield return TetesPuisCle();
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

    IEnumerator AttendrePuisRecommencer()
    {
        yield return new WaitForSeconds(secondesAvantRecommencer);
        Terminer();   // c'est la dernière étape : le gestionnaire recommence au début
    }

    public override string InfoOperateur()
    {
        float reste = Mathf.Max(0f, secondesAvantRecommencer - TempsDansEtape);
        return $"Bravo! Retour au début dans {reste:0} s.";
    }
}

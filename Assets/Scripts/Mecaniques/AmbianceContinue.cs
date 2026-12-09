using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// La trame sonore de Gabriel : elle part quand l'expérience commence (le coup de sonnette à l'écran titre,
/// ou l'opérateur qui passe l'écran titre) et joue jusqu'à la fin de la partie, sans jamais se couper.
/// Pendant l'attente des joueurs (écran titre), elle est éteinte.
///
/// DEUX VERSIONS, selon la durée choisie dans le panneau debug (DureeExperience) :
///   • 2 minutes : le son de l'AudioSource (ambiance-appart / ambiance-corridor, 130 s);
///   • 4 minutes : « Clip Quatre Minutes » (ambiance-appart-tres-long / ambiance-corridor-tres-long, 260 s).
/// La version est choisie au moment où la partie commence (la durée est verrouillée pendant la partie).
///
/// Les ambiances de Gabriel MONTENT : presque silencieuses au début, fortes à la fin.
/// Arrivée au bout, l'ambiance ne repart PAS au début : on entendrait une coupure (le son tomberait d'un coup
/// de -20 dB à -47 dB). Elle reboucle plutôt sur ses dernières secondes (« Secondes De Fin En Boucle »), avec un
/// fondu enchaîné : elle reste au niveau de la fin aussi longtemps qu'il faut.
///
/// Elle ne se coupe pas quand la scène se recharge pour un changement d'étape (liste, Ctrl+P, Ctrl+E).
/// Quand l'expérience revient à l'écran titre (Ctrl+R, la fin, le jumpscare) : un fondu de sortie, puis le silence
/// jusqu'au prochain coup de sonnette, où elle repart du début : chaque groupe entend la montée en entier.
/// (Deux ambiances avec le même nom d'objet = la même ambiance.)
///
/// À mettre sur un objet avec une AudioSource et un SortieSon (le menu « La Porte → Brancher les sons » le fait).
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AmbianceContinue : MonoBehaviour
{
    [Tooltip("La version 4 minutes de cette ambiance (ambiance-appart-tres-long / ambiance-corridor-tres-long),\n" +
             "jouée quand l'opérateur choisit « 4 minutes » dans le panneau debug. La version 2 minutes est le son de l'AudioSource.\n" +
             "Branchée par le menu « La Porte → Brancher les sons ». Vide : la version 2 minutes joue aussi en 4 minutes.")]
    public AudioClip clipQuatreMinutes;

    [Tooltip("Arrivée au bout du fichier, l'ambiance reboucle sur ses dernières secondes (la partie forte et stable de la fin).")]
    public float secondesDeFinEnBoucle = 20f;

    [Tooltip("Durée du fondu enchaîné quand elle reboucle, et du fondu de sortie quand l'expérience revient à l'écran titre (secondes).")]
    public float dureeFondu = 2f;

    static readonly Dictionary<string, AmbianceContinue> enCours = new Dictionary<string, AmbianceContinue>();

    // Deux lecteurs du même son : pendant un fondu enchaîné, l'un s'éteint pendant que l'autre monte.
    readonly AudioSource[] lecteurs = new AudioSource[2];
    readonly SortieSon[] sorties = new SortieSon[2];
    AudioClip clipDeuxMinutes;   // le son de l'AudioSource
    bool joue;                   // la trame joue pour la partie en cours (false pendant l'attente et le fondu de sortie)
    int actif;                   // le lecteur qu'on entend
    float enchainement = -1f;    // de 0 à 1 pendant un fondu enchaîné; -1 = pas de fondu
    float tempsVu;               // la dernière position lue du lecteur actif (pour voir s'il est arrivé au bout)
    Coroutine fonduSortie;


    void Awake()
    {
        if (enCours.TryGetValue(name, out AmbianceContinue dejaLa) && dejaLa != null)
        {
            Destroy(gameObject);   // l'ambiance existe déjà depuis le chargement d'avant : on garde celle-là
            return;
        }

        enCours[name] = this;
        transform.SetParent(null);       // DontDestroyOnLoad marche seulement sur un objet à la racine
        DontDestroyOnLoad(gameObject);

        lecteurs[0] = GetComponent<AudioSource>();
        sorties[0] = GetComponent<SortieSon>();
        clipDeuxMinutes = lecteurs[0].clip;
        lecteurs[1] = DeuxiemeLecteur(out sorties[1]);
        foreach (AudioSource lecteur in lecteurs)
        {
            lecteur.loop = false;   // c'est ce script qui reboucle (sur la fin)
            lecteur.Stop();         // silence pendant l'attente des joueurs : elle part au coup de sonnette
        }
    }

    void OnDestroy()
    {
        if (enCours.TryGetValue(name, out AmbianceContinue moi) && moi == this) enCours.Remove(name);
    }

    void Update()
    {
        // Le 2e lecteur suit les réglages du 1er (pièce, volume), même changés pendant le jeu.
        if (sorties[0] != null && sorties[1] != null)
        {
            sorties[1].espace = sorties[0].espace;
            sorties[1].volume = sorties[0].volume;
        }

        SuivreLaPartie();
        if (!joue) return;

        AudioSource lecteur = lecteurs[actif];
        AudioClip clip = lecteur.clip;
        if (clip == null) return;

        if (enchainement >= 0f)
        {
            enchainement += Time.unscaledDeltaTime / Mathf.Max(0.05f, dureeFondu);
            float t = Mathf.Clamp01(enchainement);
            Fondu(1 - actif, Mathf.Cos(t * Mathf.PI * 0.5f));   // l'ancien lecteur s'éteint
            Fondu(actif, Mathf.Sin(t * Mathf.PI * 0.5f));       // le nouveau monte
            if (t >= 1f)
            {
                lecteurs[1 - actif].Stop();
                enchainement = -1f;
            }
            return;
        }

        if (lecteur.isPlaying) tempsVu = lecteur.time;
        bool presqueAuBout = lecteur.isPlaying && lecteur.time >= clip.length - dureeFondu;
        bool arriveAuBout = !lecteur.isPlaying && tempsVu >= clip.length - dureeFondu * 2f;
        if (presqueAuBout || arriveAuBout) Reboucler(clip);
    }

    /// <summary>
    /// Étape 0 (l'attente des joueurs, écran titre) : silence. Une étape après (la partie) : la trame joue.
    /// Pendant le rechargement de la scène (changement d'étape), le gestionnaire n'est pas encore prêt : on ne change rien.
    /// </summary>
    void SuivreLaPartie()
    {
        GestionnaireEtapes jeu = GestionnaireEtapes.Instance;
        if (jeu == null || jeu.Etapes == null || jeu.IndexActuel < 0) return;

        bool partieEnCours = jeu.IndexActuel >= 1;
        if (partieEnCours && !joue) Commencer();
        else if (!partieEnCours && joue) Arreter();
    }

    /// <summary>La partie commence (coup de sonnette) : la version de la durée choisie, depuis le début.</summary>
    void Commencer()
    {
        if (fonduSortie != null)
        {
            StopCoroutine(fonduSortie);
            fonduSortie = null;
        }

        AudioClip clip = ClipPourLaDuree();
        foreach (AudioSource lecteur in lecteurs)
        {
            lecteur.Stop();
            lecteur.clip = clip;
        }

        joue = true;
        enchainement = -1f;
        actif = 0;
        tempsVu = 0f;
        Fondu(0, 1f);
        Fondu(1, 0f);
        if (clip == null) return;

        lecteurs[0].Play();
        Debug.Log($"[Ambiance] « {name} » : la partie commence, « {clip.name} » ({clip.length:0} s, expérience de {DureeExperience.Minutes} min).");
    }

    /// <summary>Retour à l'écran titre : fondu de sortie, puis silence jusqu'au prochain coup de sonnette.</summary>
    void Arreter()
    {
        joue = false;
        if (fonduSortie == null) fonduSortie = StartCoroutine(FonduDeSortie());
    }

    IEnumerator FonduDeSortie()
    {
        float[] depart = { FonduActuel(0), FonduActuel(1) };
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.05f, dureeFondu))
        {
            Fondu(0, depart[0] * (1f - t));
            Fondu(1, depart[1] * (1f - t));
            yield return null;
        }

        foreach (AudioSource lecteur in lecteurs) lecteur.Stop();
        enchainement = -1f;
        fonduSortie = null;
    }

    AudioClip ClipPourLaDuree()
    {
        if (!DureeExperience.EstLongue) return clipDeuxMinutes;
        if (clipQuatreMinutes != null) return clipQuatreMinutes;

        Debug.LogWarning($"[Ambiance] « {name} » : pas de version 4 minutes (« Clip Quatre Minutes » est vide : " +
                         "menu « La Porte → Brancher les sons », puis Ctrl+S). On joue la version 2 minutes.");
        return clipDeuxMinutes;
    }

    /// <summary>L'autre lecteur repart au début de la « fin en boucle », en fondu enchaîné avec celui qui arrive au bout.</summary>
    void Reboucler(AudioClip clip)
    {
        int suivant = 1 - actif;
        float debutBoucle = Mathf.Max(0f, clip.length - Mathf.Max(secondesDeFinEnBoucle, dureeFondu * 2f));
        Fondu(suivant, 0f);
        lecteurs[suivant].Play();
        lecteurs[suivant].time = debutBoucle;
        actif = suivant;
        tempsVu = debutBoucle;
        enchainement = 0f;
    }

    AudioSource DeuxiemeLecteur(out SortieSon sortie)
    {
        AudioSource modele = lecteurs[0];
        var objet = new GameObject(name + " (2e lecteur, pour les fondus)");
        objet.transform.SetParent(transform, false);

        AudioSource copie = objet.AddComponent<AudioSource>();
        copie.clip = modele.clip;
        copie.playOnAwake = false;
        copie.priority = modele.priority;
        copie.pitch = modele.pitch;
        copie.outputAudioMixerGroup = modele.outputAudioMixerGroup;
        copie.spatialBlend = modele.spatialBlend;
        copie.panStereo = modele.panStereo;
        copie.volume = 0f;

        sortie = null;
        if (sorties[0] != null)
        {
            sortie = objet.AddComponent<SortieSon>();
            sortie.espace = sorties[0].espace;
            sortie.volume = sorties[0].volume;
        }
        return copie;
    }

    void Fondu(int i, float valeur)
    {
        if (sorties[i] != null) sorties[i].fondu = valeur;
        else if (lecteurs[i] != null) lecteurs[i].volume = valeur;
    }

    float FonduActuel(int i) => sorties[i] != null ? sorties[i].fondu : (lecteurs[i] != null ? lecteurs[i].volume : 0f);
}

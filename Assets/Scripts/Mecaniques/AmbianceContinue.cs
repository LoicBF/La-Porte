using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Une ambiance qui joue du lancement du jeu jusqu'à la fin, sans jamais se couper.
///
/// Les ambiances de Gabriel MONTENT pendant 130 s : presque silencieuses au début, fortes à la fin.
/// Arrivée au bout, l'ambiance ne repart PAS au début : on entendrait une coupure (le son tomberait d'un coup
/// de -20 dB à -47 dB). Elle reboucle plutôt sur ses dernières secondes (« Secondes De Fin En Boucle »), avec un
/// fondu enchaîné : elle reste au niveau de la fin aussi longtemps qu'il faut.
///
/// Elle ne se coupe pas quand la scène se recharge pour un changement d'étape (liste, Ctrl+P, Ctrl+E).
/// Quand l'expérience recommence à l'écran titre (Ctrl+R, la fin, le jumpscare) : un fondu de sortie, puis elle
/// repart du début, pour que chaque groupe entende la montée en entier.
/// (Deux ambiances avec le même nom d'objet = la même ambiance.)
///
/// À mettre sur un objet avec une AudioSource et un SortieSon (le menu « La Porte → Brancher les sons » le fait).
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AmbianceContinue : MonoBehaviour
{
    [Tooltip("Arrivée au bout du fichier, l'ambiance reboucle sur ses dernières secondes (la partie forte et stable de la fin).")]
    public float secondesDeFinEnBoucle = 20f;

    [Tooltip("Durée du fondu enchaîné quand elle reboucle, et du fondu de sortie quand l'expérience recommence (secondes).")]
    public float dureeFondu = 2f;

    static readonly Dictionary<string, AmbianceContinue> enCours = new Dictionary<string, AmbianceContinue>();

    // Deux lecteurs du même son : pendant un fondu enchaîné, l'un s'éteint pendant que l'autre monte.
    readonly AudioSource[] lecteurs = new AudioSource[2];
    readonly SortieSon[] sorties = new SortieSon[2];
    int actif;                   // le lecteur qu'on entend
    float enchainement = -1f;    // de 0 à 1 pendant un fondu enchaîné; -1 = pas de fondu
    float tempsVu;               // la dernière position lue du lecteur actif (pour voir s'il est arrivé au bout)
    int imageCreation;
    Coroutine recommencement;


    void Awake()
    {
        if (enCours.TryGetValue(name, out AmbianceContinue dejaLa) && dejaLa != null)
        {
            Destroy(gameObject);   // l'ambiance joue déjà depuis le chargement d'avant : on la laisse continuer
            return;
        }

        enCours[name] = this;
        transform.SetParent(null);       // DontDestroyOnLoad marche seulement sur un objet à la racine
        DontDestroyOnLoad(gameObject);
        imageCreation = Time.frameCount;

        lecteurs[0] = GetComponent<AudioSource>();
        sorties[0] = GetComponent<SortieSon>();
        lecteurs[1] = DeuxiemeLecteur(out sorties[1]);
        foreach (AudioSource lecteur in lecteurs) lecteur.loop = false;   // c'est ce script qui reboucle (sur la fin)

        Fondu(0, 1f);
        Fondu(1, 0f);
        lecteurs[0].Play();

        SceneManager.sceneLoaded += SceneChargee;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneChargee;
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
        if (recommencement != null) return;   // l'expérience recommence : fondu de sortie en cours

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

    void SceneChargee(Scene scene, LoadSceneMode mode)
    {
        if (Time.frameCount == imageCreation) return;   // le lancement du jeu : elle vient de commencer
        if (recommencement == null) recommencement = StartCoroutine(SiNouveauGroupe());
    }

    /// <summary>
    /// La scène vient d'être rechargée. Changement d'étape : l'ambiance continue.
    /// Retour à l'écran titre (étape 0 : Ctrl+R, la fin, le jumpscare) : un nouveau groupe, elle repart du début.
    /// </summary>
    IEnumerator SiNouveauGroupe()
    {
        float limite = Time.unscaledTime + 3f;
        while (Time.unscaledTime < limite && (GestionnaireEtapes.Instance == null || GestionnaireEtapes.Instance.IndexActuel < 0))
            yield return null;
        if (GestionnaireEtapes.Instance == null || GestionnaireEtapes.Instance.IndexActuel != 0)
        {
            recommencement = null;
            yield break;
        }

        // Fondu de sortie...
        float[] depart = { FonduActuel(0), FonduActuel(1) };
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.05f, dureeFondu))
        {
            Fondu(0, depart[0] * (1f - t));
            Fondu(1, depart[1] * (1f - t));
            yield return null;
        }

        // ... puis la montée de Gabriel, depuis le début.
        foreach (AudioSource lecteur in lecteurs) lecteur.Stop();
        enchainement = -1f;
        actif = 0;
        tempsVu = 0f;
        Fondu(0, 1f);
        Fondu(1, 0f);
        lecteurs[0].Play();
        lecteurs[0].time = 0f;
        recommencement = null;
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

using System.Globalization;
using UnityEngine;

/// <summary>
/// Partie B du document : le code du numpad.
///
///   Locataire : décrit les deux têtes tombées (dans l'ordre).
///   Visiteur  : retrouve ces personnes dans le journal, et leur numéro;
///               entre le code sur le numpad.
///
/// Le code change à chaque partie (il dépend des têtes tombées, voir ReglagesJeu).
/// Unity l'envoie donc à TouchDesigner, qui le vérifie : Unity reçoit seulement « bon » (1) ou « mauvais » (-1).
/// Bon code → on passe à la suivante. Mauvais code → « CODE FAUX » un moment, et on peut réessayer.
/// </summary>
public class EtapeCodeNumpad : Etape
{
    [Header("Envoi du code à TouchDesigner")]
    [Tooltip("Adresse OSC où Unity envoie le code de la partie (un nombre à 4 chiffres, ex. 9125) :\n" +
             "au début de l'étape, puis chaque seconde tant qu'elle dure. Vide = ne rien envoyer.\n" +
             "Unity l'envoie à l'ordi de TouchDesigner : voir Jeu → Capteurs (IP trouvée toute seule, port 7001 par défaut).")]
    public string adresseOscCode = "/code_attendu";

    [Header("Sons (optionnels)")]
    public AudioSource sonMauvaisCode;
    public AudioSource sonBonCode;

    [Header("Sonnette (phase 2) : le monstre grogne")]
    [Tooltip("La sonnette ne sert plus à l'énigme en phase 2 : elle fait GROGNER le monstre derrière la porte de la chambre\n" +
             "(seulement dans l'enceinte de la chambre, celle du visiteur). Vide = Assets/Resources/Sons/grognement-monstre.wav.")]
    public AudioClip grognement;

    [Range(0f, 1f)] public float volumeGrognement = 0.9f;

    [Tooltip("Pas de nouveau grognement avant ce temps (secondes) : sonner plusieurs fois de suite ne les empile pas.")]
    public float pauseEntreGrognements = 4f;

    [Tooltip("Hauteur au hasard entre ces deux valeurs (1 = normale) : chaque grognement est un peu différent.")]
    public Vector2 hauteurGrognement = new Vector2(0.85f, 1.05f);

    AudioSource sourceGrognement;
    float heureDernierGrognement = -100f;

    /// <summary>Time.time du dernier mauvais code (pour afficher « CODE FAUX » un moment).</summary>
    public float HeureDerniereErreur { get; private set; } = -100f;

    int mauvaisEssais;
    float heureDernierEnvoi;


    protected override void Entrer()
    {
        mauvaisEssais = 0;
        EnvoyerCode();
        // Phase 2 : l'interrupteur en bas assombrit le corridor et allume le spot sur les têtes (LumieresCorridor).
        foreach (LumieresCorridor corridor in FindObjectsByType<LumieresCorridor>(FindObjectsSortMode.None)) corridor.InterrupteurPhase2(true);
        // Phase 2 : la lampe de la chambre devient une lumière ultraviolette (mauve); le heurtoir la fait vaciller.
        foreach (LampeSurPied lampe in FindObjectsByType<LampeSurPied>(FindObjectsSortMode.None)) lampe.ModeUltraviolet(true);
    }

    protected override void Sortir()
    {
        foreach (LumieresCorridor corridor in FindObjectsByType<LumieresCorridor>(FindObjectsSortMode.None)) corridor.InterrupteurPhase2(false);
        foreach (LampeSurPied lampe in FindObjectsByType<LampeSurPied>(FindObjectsSortMode.None)) lampe.ModeUltraviolet(false);
    }

    void Update()   // seulement pendant cette étape (le gestionnaire désactive les autres)
    {
        // Renvoyé chaque seconde : si TouchDesigner redémarre ou rate un message, il l'a quand même.
        if (Capteurs.PeutEnvoyerOSC && Time.time - heureDernierEnvoi >= 1f) EnvoyerCode();
    }

    /// <summary>Phase 2 : la sonnette fait grogner le monstre, derrière la porte (enceinte de la chambre).</summary>
    public override void QuandSonnette()
    {
        if (Time.time - heureDernierGrognement < pauseEntreGrognements) return;

        if (sourceGrognement == null)
        {
            AudioClip clip = grognement != null ? grognement : Resources.Load<AudioClip>("Sons/grognement-monstre");
            if (clip == null) { Debug.LogWarning($"[{Nom}] Pas de son de grognement (Assets/Resources/Sons/grognement-monstre.wav)."); return; }
            var objet = new GameObject("Grognement du monstre (sonnette, phase 2)");
            objet.transform.SetParent(transform, false);
            sourceGrognement = objet.AddComponent<AudioSource>();
            sourceGrognement.playOnAwake = false;
            sourceGrognement.clip = clip;
            var sortie = objet.AddComponent<SortieSon>();
            sortie.espace = Espace.Chambre;   // le visiteur, qui vient de sonner
            sortie.Appliquer();
        }

        heureDernierGrognement = Time.time;
        sourceGrognement.pitch = Random.Range(hauteurGrognement.x, hauteurGrognement.y);
        sourceGrognement.PlayOneShot(sourceGrognement.clip, volumeGrognement);
    }

    public override void QuandCodeNumpad(bool bonCode)
    {
        if (bonCode)
        {
            JouerSon(sonBonCode);
            Terminer();
        }
        else
        {
            JouerSon(sonMauvaisCode);
            mauvaisEssais++;
            HeureDerniereErreur = Time.time;
        }
    }

    void EnvoyerCode()
    {
        heureDernierEnvoi = Time.time;
        string code = ReglagesJeu.Instance.CodeNumpad;

        if (!float.TryParse(code, NumberStyles.Integer, CultureInfo.InvariantCulture, out float nombre))
        {
            Debug.LogError($"[{Nom}] Le code « {code} » n'est pas un nombre : vérifier les numéros des têtes (ReglagesJeu → Tetes).");
            return;
        }
        Capteurs.EnvoyerOSC(adresseOscCode, nombre);
    }

    public override string InfoOperateur()
    {
        ReglagesJeu reglages = ReglagesJeu.Instance;
        string envoi = Capteurs.PeutEnvoyerOSC
            ? $"Envoyé à TouchDesigner sur {adresseOscCode} ({Capteurs.TexteEnvoi.Replace("Envoi vers TouchDesigner : ", "")})"
            : "<color=#ff7070>TouchDesigner ne reçoit pas le code : Unity ne connaît pas encore son IP " +
              "(il doit d'abord envoyer de l'OSC à Unity, ou remplir « Ip Touch Designer » sur Jeu → Capteurs).</color>";

        return $"Code : {reglages.CodeNumpad}  ({reglages.TexteTetesTombees()})\n" +
               $"{envoi}\n" +
               $"Mauvais essais : {mauvaisEssais}";
    }
}

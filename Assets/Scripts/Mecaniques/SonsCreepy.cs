using UnityEngine;

/// <summary>
/// Les sons « creepy » de Gabriel (creepy-1, creepy-2…) : pendant la partie, de temps en temps,
/// un des sons tombe à un moment au hasard, pour que les joueurs ne se sentent jamais tranquilles.
///
///   - Pendant l'attente des joueurs (écran titre) ET pendant la partie, jusqu'au bon code. Plus rien à la victoire.
///   - Jamais pendant l'intro du monstre (elle a ses propres sons) : le son attend qu'elle soit finie.
///   - Un son au hasard parmi « Sons », jamais le même deux fois de suite (s'il y en a au moins deux),
///     avec un pitch un peu différent à chaque fois.
///   - L'attente (« Attente ») compte à partir de la FIN du son précédent : deux sons ne se chevauchent jamais.
///   - « Piece Au Hasard » coché : chaque son tombe dans la chambre OU dans le corridor, au hasard.
///     Décoché : toujours dans la pièce de son SortieSon.
///
/// Le volume se règle sur le SortieSon du même objet. Les fichiers passent par Outils/ps1_crush.py comme les autres.
/// À mettre sur un objet avec une AudioSource et un SortieSon (le menu « La Porte → Brancher les sons » le fait).
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class SonsCreepy : MonoBehaviour
{
    [Tooltip("Les sons creepy (creepy-1, creepy-2…). Branchés par le menu « La Porte → Brancher les sons ».")]
    public AudioClip[] sons;

    [Tooltip("L'AudioSource qui les joue (avec son SortieSon). Vide = celle de cet objet.")]
    public AudioSource source;

    [Tooltip("Secondes au hasard entre deux sons (minimum, maximum), à partir de la fin du son précédent.\n" +
             "Le premier son de la partie arrive aussi après ce temps-là.")]
    public Vector2 attente = new Vector2(20f, 60f);

    [Tooltip("Pitch au hasard entre ces deux valeurs (1 = normal). Change la hauteur ET la vitesse du son.")]
    public Vector2 pitch = new Vector2(0.9f, 1.05f);

    [Tooltip("Coché : chaque son tombe au hasard dans la chambre OU dans le corridor.\n" +
             "Décoché : toujours dans la pièce choisie sur le SortieSon.")]
    public bool pieceAuHasard = true;

    [Tooltip("Écrit chaque son dans la Console (pour régler les moments).")]
    public bool journal = false;

    SortieSon sortie;
    Espace espaceChoisi;        // la pièce du SortieSon (quand « Piece Au Hasard » est décoché)
    float prochain = -1f;       // Time.time du prochain son; -1 = pas de partie en cours
    AudioClip dernier;


    void Awake()
    {
        if (source == null) source = GetComponent<AudioSource>();
        sortie = source != null ? source.GetComponent<SortieSon>() : null;
        if (sortie != null) espaceChoisi = sortie.espace;

        if (source != null)
        {
            source.playOnAwake = false;
            source.loop = false;
        }
    }

    void Update()
    {
        if (source == null || sons == null || sons.Length == 0) return;

        if (!PartieEnCours())
        {
            if (source.isPlaying) source.Stop();   // ex. : un son creepy jouait au moment du bon code : il est coupé
            prochain = -1f;
            return;
        }

        if (prochain < 0f)
        {
            prochain = Time.time + Attente();
            if (journal) Debug.Log($"[Creepy] La partie commence : premier son dans {prochain - Time.time:0} s.");
            return;
        }

        // L'intro du monstre a ses propres sons : un son de l'écran titre est coupé, le prochain attend qu'elle soit finie.
        if (MonstreDirecteur.IntroEnCours)
        {
            if (source.isPlaying) source.Stop();
            if (prochain < Time.time + 2f) prochain = Time.time + 2f;
            return;
        }

        if (Time.time < prochain) return;

        Jouer();
    }

    /// <summary>
    /// De l'attente des joueurs (écran titre) jusqu'au bon code : l'ambiance inquiète commence avant même la partie.
    /// Plus rien à la victoire (étape Fin) : pas de confusion avec la fin heureuse.
    /// </summary>
    static bool PartieEnCours()
    {
        GestionnaireEtapes jeu = GestionnaireEtapes.Instance;
        return jeu != null && jeu.Etapes != null && jeu.IndexActuel >= 0 && !(jeu.EtapeActuelle is EtapeFin);
    }

    void Jouer()
    {
        AudioClip clip = Choisir();
        if (clip == null)
        {
            prochain = Time.time + Attente();
            return;
        }

        if (sortie != null)
        {
            sortie.espace = pieceAuHasard ? (Random.value < 0.5f ? Espace.Chambre : Espace.Corridor) : espaceChoisi;
            sortie.Appliquer();
        }

        source.Stop();
        source.clip = clip;
        source.pitch = Random.Range(Mathf.Min(pitch.x, pitch.y), Mathf.Max(pitch.x, pitch.y));
        source.Play();
        dernier = clip;

        float duree = clip.length / Mathf.Max(0.1f, source.pitch);
        prochain = Time.time + duree + Attente();

        if (journal)
        {
            string piece = sortie == null ? "?" : sortie.espace == Espace.Chambre ? "CHAMBRE" : sortie.espace == Espace.Corridor ? "CORRIDOR" : "LES DEUX";
            Debug.Log($"[Creepy] « {clip.name} » dans la {piece} (pitch {source.pitch:0.00}). Prochain dans {prochain - Time.time:0} s.");
        }
    }

    /// <summary>Un son au hasard, jamais le même deux fois de suite (s'il y en a au moins deux de branchés).</summary>
    AudioClip Choisir()
    {
        int valides = 0;
        foreach (AudioClip clip in sons) if (clip != null) valides++;
        if (valides == 0) return null;

        AudioClip choix = null;
        for (int essai = 0; essai < 10; essai++)
        {
            choix = sons[Random.Range(0, sons.Length)];
            if (choix != null && (choix != dernier || valides == 1)) break;
        }
        return choix != null ? choix : dernier;
    }

    float Attente() => Random.Range(Mathf.Min(attente.x, attente.y), Mathf.Max(attente.x, attente.y));
}

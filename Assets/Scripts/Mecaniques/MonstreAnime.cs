using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Un monstre de Loïc dans la scène (il y en a trois : corridor, chambre, jumpscare).
/// Joue ses animations par leur nom (celles de Monstre.fbx) et reçoit les marqueurs de Loïc.
///
///   - Chaque animation place elle-même le monstre au bon endroit (elle a été faite dans le décor) :
///     l'objet reste à (0, 0, 0), on ne le déplace jamais.
///   - Les marqueurs de Blender deviennent des Animation Events « Marqueur » (menu « La Porte → Brancher le monstre ») :
///       son_pas      → un pas (SonsDePas, si « Jouer Les Pas » est coché)
///       son_xxx      → le son branché pour ce marqueur dans « Sons » (ex. son_jumpscare → jumpscare.wav)
///       evt_lumiere  → les lumières clignotent un instant
///   - Les pas : des Animation Events « Pas » placés à la main dans l'import de Monstre.fbx (comme pour le concierge).
///     Ils appellent SonsDePas.Pas() (sur ce même objet) : un pas dans la pièce de ce monstre.
///   - La porte de la chambre : des Animation Events « Porte » placés à la main dans l'import (texte : ouvrir ou
///     fermer). Le menu « Brancher le monstre » les garde (il ne refait que les « Marqueur »).
///
/// C'est MonstreDirecteur qui décide quoi jouer et quand.
/// </summary>
[RequireComponent(typeof(Animator))]
public class MonstreAnime : MonoBehaviour
{
    [Serializable]
    public class SonDeMarqueur
    {
        [Tooltip("Le nom du marqueur dans l'animation de Loïc (ex. son_jumpscare).")]
        public string marqueur;
        public AudioSource source;
    }

    public Animator animateur;

    [Header("Sons")]
    [Tooltip("Les pas (marqueurs son_pas).")]
    public SonsDePas pas;
    [Tooltip("Les marqueurs son_pas de Loïc font un pas. Réglé au Play par MonstreDirecteur → « Pas Des Marqueurs De Loic ».\n" +
             "Les Animation Events « Pas » ajoutés à la main jouent toujours.")]
    public bool jouerLesPas = true;
    [Tooltip("Les autres marqueurs son_xxx et le son qu'ils jouent.")]
    public SonDeMarqueur[] sons = new SonDeMarqueur[0];

    [Header("La clé")]
    [Tooltip("Cache la clé de Loïc (Mesh_Cles) : le monstre prend la vraie clé de la scène (Monstre → MonstreDirecteur → Cle De La Scene).")]
    public bool cacherSaCle = true;

    /// <summary>La clé que Loïc a mise dans son modèle, et l'os qui la porte.</summary>
    public const string NomSaCle = "Mesh_Cles";
    public const string OsCles = "Cles";

    [Header("Diagnostic")]
    [Tooltip("Écrit chaque animation et chaque marqueur dans la Console.")]
    public bool journal = false;

    /// <summary>L'animation en cours (vide si le monstre est caché).</summary>
    public string ClipEnCours { get; private set; } = "";

    Coroutine enchainement;


    void Awake()
    {
        if (animateur == null) animateur = GetComponent<Animator>();
        animateur.applyRootMotion = false;
        animateur.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // les marqueurs jouent même hors du champ
        RecalculerLesBornes(gameObject);
        if (cacherSaCle) CacherSaCle(gameObject);
    }

    /// <summary>Cache la clé de Loïc : sinon elle apparaît sur la table à côté de la vraie clé de la scène.</summary>
    public static void CacherSaCle(GameObject monstre)
    {
        foreach (Renderer rendu in monstre.GetComponentsInChildren<Renderer>(true))
        {
            if (rendu.gameObject.name == NomSaCle) rendu.enabled = false;
        }
    }

    /// <summary>Un os du monstre par son nom (ex. « Cles », l'os qui porte la clé).</summary>
    public Transform Os(string nom)
    {
        foreach (Transform os in GetComponentsInChildren<Transform>(true))
        {
            if (os.name == nom) return os;
        }
        return null;
    }

    /// <summary>
    /// Les animations emmènent le monstre loin de l'endroit où il a été modélisé (corridor, boîte noire) :
    /// sans ça, Unity croit qu'il est hors du champ des caméras et ne le dessine pas.
    /// </summary>
    public static void RecalculerLesBornes(GameObject monstre)
    {
        foreach (SkinnedMeshRenderer rendu in monstre.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            rendu.updateWhenOffscreen = true;
        }
    }

    /// <summary>Montre le monstre, figé sur la première image de l'animation (ex. dans le noir, avant son intro).</summary>
    public void Poser(string clip)
    {
        if (!Montrer(clip)) return;
        animateur.speed = 0f;
        animateur.Play(clip, 0, 0f);
        animateur.Update(0f);
    }

    /// <summary>
    /// Joue l'animation depuis le début. « ensuite » : l'animation qui suit quand elle est finie (souvent une boucle).
    /// Sans « ensuite », le monstre reste sur la dernière image.
    /// </summary>
    public void Jouer(string clip, string ensuite = null)
    {
        if (!Montrer(clip)) return;
        animateur.speed = 1f;
        animateur.Play(clip, 0, 0f);
        animateur.Update(0f);
        if (journal) Debug.Log($"[Monstre] {name} : {clip}" + (string.IsNullOrEmpty(ensuite) ? "" : $" puis {ensuite}"));

        if (!string.IsNullOrEmpty(ensuite)) enchainement = StartCoroutine(Enchainer(clip, ensuite));
    }

    /// <summary>Montre le monstre directement sur la DERNIÈRE image de l'animation (reprise après un changement d'étape).</summary>
    public void PoserFin(string clip)
    {
        if (!Montrer(clip)) return;
        animateur.speed = 1f;
        animateur.Play(clip, 0, 1f);
        animateur.Update(0f);
    }

    /// <summary>Cache le monstre (il disparaît).</summary>
    public void Cacher()
    {
        if (enchainement != null) StopCoroutine(enchainement);
        enchainement = null;
        ClipEnCours = "";
        gameObject.SetActive(false);
    }

    /// <summary>La durée de l'animation (0 si elle n'existe pas).</summary>
    public float Longueur(string clip)
    {
        AnimationClip trouve = Trouver(clip);
        return trouve != null ? trouve.length : 0f;
    }

    /// <summary>Vrai si cette animation existe dans le contrôleur du monstre.</summary>
    public bool Existe(string clip) => Trouver(clip) != null;

    /// <summary>Vrai si cette animation a au moins un Animation Event qui appelle « fonction » (ex. « Porte »).</summary>
    public bool AUnEvent(string clip, string fonction)
    {
        AnimationClip trouve = Trouver(clip);
        if (trouve == null) return false;
        foreach (AnimationEvent evenement in trouve.events)
        {
            if (evenement.functionName == fonction) return true;
        }
        return false;
    }


    // ---------- Appelé par les Animation Events (les marqueurs de Loïc) ----------

    public void Marqueur(string nom)
    {
        if (journal) Debug.Log($"[Monstre] {name} : marqueur « {nom} » ({ClipEnCours})");
        if (string.IsNullOrEmpty(nom)) return;

        if (nom.StartsWith("son_pas"))
        {
            if (jouerLesPas && pas != null) pas.Pas();
            return;
        }
        if (nom.StartsWith("evt_lumiere"))
        {
            Coupure.Obtenir().Eclair();
            return;
        }
        foreach (SonDeMarqueur son in sons)
        {
            if (son != null && son.source != null && son.marqueur == nom)
            {
                son.source.Play();
                return;
            }
        }
        if (journal) Debug.Log($"[Monstre] {name} : rien de branché pour « {nom} »");
    }


    /// <summary>
    /// Animation Event « Porte » (ajouté à la main dans l'import de Monstre.fbx, onglet Animation → Events) :
    /// la porte de la chambre bouge à cette image-là. Texte : « ouvrir » (l'angle prévu pour cette animation) ou « fermer ».
    /// </summary>
    public void Porte(string etat)
    {
        if (journal) Debug.Log($"[Monstre] {name} : porte « {etat} » ({ClipEnCours})");
        MonstreDirecteur.BougerLaPorte(etat);
    }


    // ---------- Fonctionnement interne ----------

    bool Montrer(string clip)
    {
        if (string.IsNullOrEmpty(clip)) return false;
        if (enchainement != null) StopCoroutine(enchainement);
        enchainement = null;

        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (animateur == null) animateur = GetComponent<Animator>();
        if (!Existe(clip))
        {
            Debug.LogWarning($"[Monstre] {name} : pas d'animation « {clip} » dans Monstre.fbx. Vérifier le nom sur « Monstre → MonstreDirecteur ».");
            return false;
        }
        ClipEnCours = clip;
        return true;
    }

    IEnumerator Enchainer(string clip, string ensuite)
    {
        int etat = Animator.StringToHash(clip);
        yield return null;   // laisse l'animation démarrer
        while (true)
        {
            AnimatorStateInfo info = animateur.GetCurrentAnimatorStateInfo(0);
            if (info.shortNameHash != etat) yield break;   // une autre animation a pris la place
            if (info.normalizedTime >= 1f) break;
            yield return null;
        }
        enchainement = null;
        if (!Existe(ensuite))
        {
            Debug.LogWarning($"[Monstre] {name} : pas d'animation « {ensuite} » dans Monstre.fbx.");
            yield break;
        }
        ClipEnCours = ensuite;
        animateur.Play(ensuite, 0, 0f);
        if (journal) Debug.Log($"[Monstre] {name} : {ensuite}");
    }

    AnimationClip Trouver(string clip)
    {
        if (string.IsNullOrEmpty(clip) || animateur == null || animateur.runtimeAnimatorController == null) return null;
        foreach (AnimationClip c in animateur.runtimeAnimatorController.animationClips)
        {
            if (c != null && c.name == clip) return c;
        }
        return null;
    }
}

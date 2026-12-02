using UnityEngine;

/// <summary>
/// Un bruit de pas à chaque fois qu'un pied touche le sol, tiré au hasard dans un AudioEvent
/// (variante, pitch et volume différents à chaque pas).
///
/// Deux façons de déclencher les pas (les deux peuvent marcher ensemble) :
///   1. Automatique, pour un personnage Humanoid (le concierge) : le script suit la hauteur des deux pieds.
///      Un pied qui se lève puis redescend au sol = un pas. Seulement quand le personnage avance.
///   2. Par l'animation, pour le monstre (rig Generic) : un Animation Event qui appelle « Pas »
///      (les marqueurs « son_pas » de son animation).
///
/// À mettre sur l'objet qui a l'Animator. Le menu « La Porte → Brancher les sons » le fait pour le concierge.
/// </summary>
public class SonsDePas : MonoBehaviour
{
    [Tooltip("Les variantes de pas (Assets/Audio/.../Pas/*.asset). Pitch et volume au hasard se règlent dedans.")]
    public AudioEvent pas;
    [Tooltip("L'AudioSource qui joue les pas (avec son SortieSon : la pièce où on les entend).")]
    public AudioSource source;

    [Header("Détection automatique des pieds (Humanoid)")]
    public bool detecterLesPieds = true;
    [Tooltip("Mètres au-dessus de sa position la plus basse : le pied est considéré levé.")]
    public float hauteurLevee = 0.05f;
    [Tooltip("Mètres au-dessus de sa position la plus basse : le pied est considéré posé (= un pas).")]
    public float hauteurPosee = 0.02f;
    [Tooltip("Pas de son si le personnage avance moins vite que ça (m/s) : pas de pas quand il tourne sur place ou prend la clé.")]
    public float vitesseMinimum = 0.15f;
    [Tooltip("Jamais deux pas plus rapprochés que ça (secondes).")]
    public float ecartMinimum = 0.2f;

    class Pied
    {
        public Transform os;
        public float plusBas = float.MaxValue;
        public bool leve;
    }

    Pied gauche, droit;
    Vector3 dernierePosition;
    float dernierPas = -1f;


    void Awake()
    {
        Animator animateur = GetComponent<Animator>();
        if (animateur != null && animateur.isHuman)
        {
            gauche = new Pied { os = animateur.GetBoneTransform(HumanBodyBones.LeftFoot) };
            droit = new Pied { os = animateur.GetBoneTransform(HumanBodyBones.RightFoot) };
        }
    }

    void OnEnable()
    {
        dernierePosition = transform.position;
    }

    // LateUpdate : après l'animation de l'image, les pieds sont à leur vraie place.
    void LateUpdate()
    {
        Vector3 deplacement = transform.position - dernierePosition;
        deplacement.y = 0f;
        float vitesse = Time.deltaTime > 0f ? deplacement.magnitude / Time.deltaTime : 0f;
        dernierePosition = transform.position;

        if (!detecterLesPieds || gauche == null) return;
        bool avance = vitesse > vitesseMinimum;
        Suivre(gauche, avance);
        Suivre(droit, avance);
    }

    void Suivre(Pied pied, bool avance)
    {
        if (pied.os == null) return;

        float hauteur = pied.os.position.y - transform.position.y;
        pied.plusBas = Mathf.Min(pied.plusBas, hauteur);

        if (hauteur > pied.plusBas + hauteurLevee) pied.leve = true;
        else if (pied.leve && hauteur < pied.plusBas + hauteurPosee)
        {
            pied.leve = false;
            if (avance) Pas();
        }
    }

    /// <summary>Joue un pas. Appelé par la détection des pieds, ou par un Animation Event « Pas ».</summary>
    public void Pas()
    {
        if (Time.time - dernierPas < ecartMinimum)
        {
            if (journal) Debug.Log($"[Pas] {name} : ignoré (moins de {ecartMinimum} s depuis le dernier)");
            return;
        }
        dernierPas = Time.time;

        if (pas == null || source == null)
        {
            Debug.LogWarning($"[Pas] {name} : rien à jouer (Pas = {(pas == null ? "vide" : pas.name)}, Source = {(source == null ? "vide" : source.name)}). Refaire « La Porte → Brancher les sons ».");
            return;
        }

        pas.PlayRandom(source);
        if (journal)
        {
            Debug.Log($"[Pas] {name} à {Time.time:0.00} s → « {source.name} » (active : {source.isActiveAndEnabled}, volume : {source.volume:0.00}, " +
                      $"muet : {source.mute}, pan : {source.panStereo:0}, pitch : {source.pitch:0.00}, AudioListener.volume : {AudioListener.volume:0.00}, pause : {AudioListener.pause})");
        }
    }

    [Header("Diagnostic")]
    [Tooltip("Écrit chaque pas dans la Console (pour vérifier que les Animation Events arrivent). À décocher ensuite.")]
    public bool journal = false;
}

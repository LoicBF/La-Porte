using UnityEngine;

/// <summary>
/// Un son qui SORT DU MONSTRE (ses pas, son intro, la prise de la clé, ses marqueurs son_xxx, le jumpscare) :
/// l'AudioSource suit son corps pendant ses animations, et le son baisse quand il s'éloigne de l'œilleton.
///
/// Pourquoi pas le son 3D de Unity : il n'y a qu'UN AudioListener pour les deux pièces, et chaque pièce a SON enceinte
/// (chambre à gauche, corridor à droite : SortieSon). Un son 3D de Unity irait à gauche ou à droite selon sa place par
/// rapport à cet AudioListener : on entendrait le monstre du corridor dans la chambre. Ici, le son reste dans l'enceinte
/// de sa pièce, et son VOLUME suit la distance entre le monstre et la caméra de cette pièce (l'oreille du joueur),
/// comme un vrai son 3D :
///   • plus près que « Distance Plein Volume » (sur MonstreDirecteur) : plein volume;
///   • plus loin : deux fois plus loin = deux fois moins fort (-6 dB), jusqu'à « Distance Max ».
///
/// À mettre sur un enfant du monstre (MonstreAnime), avec une AudioSource et un SortieSon.
/// Le menu « La Porte → Brancher le monstre » le fait pour tous ses sons.
/// </summary>
[RequireComponent(typeof(AudioSource))]
[RequireComponent(typeof(SortieSon))]
public class SonDuMonstre : MonoBehaviour
{
    /// <summary>L'os que les sons suivent (le bassin du rig de Loïc). Sans lui : le centre du corps.</summary>
    public const string OsSuivi = "Bassin";

    [Tooltip("Coché : pas de baisse avec la distance (le jumpscare : le monstre surgit droit sur la caméra, il doit frapper fort).")]
    public bool pleinVolume = false;

    [Tooltip("L'oreille. Vide = la caméra de la pièce du SortieSon (chambre : Room Camera, corridor : Corridor Camera).")]
    public Transform oreille;

    [Header("En direct (Play, lecture seule)")]
    [Tooltip("La distance entre le monstre et l'oreille (mètres).")]
    [SerializeField] float distance;
    [Tooltip("Le volume dû à la distance (1 = plein volume).")]
    [SerializeField] float volumeDistance = 1f;

    SortieSon sortie;
    Transform os;                 // le bassin du monstre
    SkinnedMeshRenderer[] corps;  // sans bassin : le centre du corps


    void Awake()
    {
        sortie = GetComponent<SortieSon>();
        MonstreAnime monstre = GetComponentInParent<MonstreAnime>(true);
        if (monstre != null)
        {
            os = monstre.Os(OsSuivi);
            if (os == null) corps = monstre.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        }
        else Debug.LogWarning($"[Sons du monstre] « {name} » n'est pas sous un monstre (MonstreAnime) : le son ne le suit pas.");
    }

    void OnEnable() => Suivre();

    // LateUpdate : après l'Animator, le corps est à sa vraie place pour cette image.
    void LateUpdate() => Suivre();

    void Suivre()
    {
        if (sortie == null) return;
        if (Position(out Vector3 ici)) transform.position = ici;

        volumeDistance = 1f;
        Transform ecoute = Oreille();
        if (ecoute != null)
        {
            distance = Vector3.Distance(transform.position, ecoute.position);
            if (!pleinVolume) volumeDistance = Attenuation(distance);
        }

        // Tout de suite (pas à l'image suivante) : un pas qui tombe pendant l'animation a déjà le bon volume.
        sortie.attenuation = volumeDistance;
        sortie.Appliquer();
    }

    /// <summary>Le bassin du monstre, ou le centre de son corps.</summary>
    bool Position(out Vector3 ici)
    {
        if (os != null)
        {
            ici = os.position;
            return true;
        }

        ici = Vector3.zero;
        if (corps == null) return false;
        bool trouve = false;
        Bounds boite = default;
        foreach (SkinnedMeshRenderer rendu in corps)
        {
            if (rendu == null || !rendu.enabled || rendu.name == MonstreAnime.NomSaCle) continue;
            if (!trouve) boite = rendu.bounds;
            else boite.Encapsulate(rendu.bounds);
            trouve = true;
        }
        if (trouve) ici = boite.center;
        return trouve;
    }

    Transform Oreille()
    {
        if (oreille != null) return oreille;
        Camera camera = null;
        if (sortie.espace == Espace.Chambre) camera = ActiverEcrans.CameraDe(ActiverEcrans.Role.Chambre);
        else if (sortie.espace == Espace.Corridor) camera = ActiverEcrans.CameraDe(ActiverEcrans.Role.Corridor);
        return camera != null ? camera.transform : null;
    }

    /// <summary>Comme le son 3D « Logarithmic » de Unity : plein volume jusqu'à la distance min, puis min / distance.</summary>
    static float Attenuation(float metres)
    {
        MonstreDirecteur reglages = MonstreDirecteur.Instance;
        float pleine = Mathf.Max(0.1f, reglages != null ? reglages.distancePleinVolume : 2f);
        float max = Mathf.Max(pleine, reglages != null ? reglages.distanceMax : 12f);
        return pleine / Mathf.Clamp(metres, pleine, max);
    }
}

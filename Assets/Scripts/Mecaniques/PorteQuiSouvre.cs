using UnityEngine;

/// <summary>
/// La porte de la chambre (« Door » du modèle Couloir), qui tourne sur sa charnière. Pilotée par MonstreDirecteur :
///   - fermée au départ; elle s'ouvre d'un coup dans le noir de l'intro, et le monstre sort par là;
///   - elle se ferme derrière lui;
///   - la clé : ouverte pour son bras (Angle Cle), refermée quand il repart avec;
///   - avancée 3, sa main : entrouverte (Angle Main); avancée 4, sa tête : un peu plus (Angle Tete).
/// Les moments exacts : des Animation Events « Porte » dans l'import de Monstre.fbx (voir MonstreAnime.Porte).
/// Sans event, elle s'ouvre au début de l'animation et se ferme à la fin.
///
/// Les angles sont assez grands pour que le monstre ne touche pas la porte (mesuré dans ses animations).
/// S'il passe encore à travers : agrandir l'angle de ce moment-là.
///
/// LA LUMIÈRE DE L'AUTRE PIÈCE (derrière la porte, « Chambre door light ») : éteinte quand la porte est fermée
/// (HauntedPSX n'a pas d'ombres : sinon elle éclairerait la chambre à travers la porte). En mode couleurs, elle reste
/// FAIBLE (« Force Lumiere En Mode Couleurs ») au lieu de s'éteindre : on voit encore le monstre avancer dans la porte.
///
/// Le menu « La Porte → Brancher le monstre » trouve la porte, la charnière (le côté opposé à la poignée)
/// et le sens d'ouverture (vers l'intérieur de la chambre). La scène est rechargée au recommencement :
/// la porte redevient fermée toute seule.
/// </summary>
public class PorteQuiSouvre : MonoBehaviour
{
    public enum Etat { Fermee, PourLaCle, Main, Tete, Ouverte }

    [Tooltip("La porte (et sa poignée si elle n'est pas son enfant).")]
    public Transform[] pieces;

    [Tooltip("Le point de la charnière, dans la scène (le cercle jaune quand cet objet est sélectionné).")]
    public Vector3 charniere;

    [Tooltip("De combien de degrés la porte s'ouvre EN GRAND (l'intro). Le signe donne le sens (vers l'intérieur de la chambre).")]
    public float angle = 95f;

    [Header("Ouverture pour chaque moment (degrés, dans le même sens)")]
    [Tooltip("La clé : son bras va jusqu'à la table, il lui faut la porte grande ouverte.")]
    public float angleCle = 95f;
    [Tooltip("Avancée 3 : sa main sort.")]
    public float angleMain = 25f;
    [Tooltip("Avancée 4 : sa tête passe.")]
    public float angleTete = 45f;
    [Tooltip("Secondes pour s'ouvrir (vite : il arrive tôt dans ses animations).")]
    public float secondesOuverture = 0.3f;
    [Tooltip("Secondes pour se fermer.")]
    public float secondesFermeture = 0.4f;

    [Header("La lumière de l'autre pièce (derrière la porte)")]
    [Tooltip("Éteinte quand la porte est fermée. Vide = l'objet « Chambre door light » de la scène.")]
    public Light lumiereAutrePiece;
    [Tooltip("Coché : baissée en mode couleurs (interrupteur en bas), à « Force Lumiere En Mode Couleurs ».")]
    public bool eteindreEnModeCouleurs = true;

    [Tooltip("Mode couleurs (interrupteur en bas) : la force de la lumière derrière la porte (1 = normale, 0 = éteinte comme avant).\n" +
             "Assez pour voir le monstre avancer dans la porte, sans trop attirer l'œil.")]
    [Range(0f, 1f)] public float forceLumiereEnModeCouleurs = 0.6f;
    [Tooltip("Durée du fondu de la lumière quand l'interrupteur change (secondes).")]
    public float dureeFonduLumiere = 0.4f;

    const string NomLumiere = "Chambre door light";

    /// <summary>Où la porte va (ou est).</summary>
    public Etat EtatActuel { get; private set; } = Etat.Fermee;

    /// <summary>Vrai dès que la porte n'est plus complètement fermée.</summary>
    public bool Ouverte => Mathf.Abs(angleActuel) > 0.5f;

    Vector3[] positionsFermees;
    Quaternion[] rotationsFermees;
    float angleActuel;   // 0 = fermée (même signe que « angle »)
    float angleDepart, angleCible, dureeMouvement;
    float debutMouvement = -1f;

    float intensiteLumiere;
    float niveauLumiere;   // l'interrupteur : 0 = éteinte, 1 = allumée (avec le fondu)


    /// <summary>Ouvre la porte en grand, tout de suite (dans le noir de l'intro : pas besoin d'animation).</summary>
    public void Ouvrir() => Placer(Etat.Ouverte);

    /// <summary>La porte va à cet état en tournant doucement.</summary>
    public void Aller(Etat etat)
    {
        EtatActuel = etat;
        float cible = Angle(etat);
        if (Mathf.Approximately(cible, angleActuel))
        {
            debutMouvement = -1f;
            return;
        }

        angleDepart = angleActuel;
        angleCible = cible;
        dureeMouvement = Mathf.Abs(cible) < Mathf.Abs(angleActuel) ? secondesFermeture : secondesOuverture;
        if (dureeMouvement <= 0f)
        {
            Placer(etat);
            return;
        }
        debutMouvement = Time.time;
    }

    /// <summary>Tout de suite dans cet état, sans animation (noir de l'intro, reprise après un changement d'étape).</summary>
    public void Placer(Etat etat)
    {
        EtatActuel = etat;
        debutMouvement = -1f;
        Tourner(Angle(etat));
    }


    // ---------- Fonctionnement interne ----------

    void Awake()
    {
        // La scène vient d'être chargée : la porte est fermée. On retient cette place (tous les angles partent d'elle).
        int n = pieces != null ? pieces.Length : 0;
        positionsFermees = new Vector3[n];
        rotationsFermees = new Quaternion[n];
        for (int i = 0; i < n; i++)
        {
            if (pieces[i] == null) continue;
            positionsFermees[i] = pieces[i].position;
            rotationsFermees[i] = pieces[i].rotation;
        }

        if (lumiereAutrePiece == null)
        {
            GameObject objet = GameObject.Find(NomLumiere);
            if (objet != null) lumiereAutrePiece = objet.GetComponent<Light>();
        }
        if (lumiereAutrePiece != null)
        {
            intensiteLumiere = lumiereAutrePiece.intensity;
            niveauLumiere = CibleLumiere();
            SuivreLumiere();
        }
    }

    void Update()
    {
        if (debutMouvement >= 0f)
        {
            float t = Mathf.Clamp01((Time.time - debutMouvement) / dureeMouvement);
            Tourner(Mathf.Lerp(angleDepart, angleCible, Mathf.SmoothStep(0f, 1f, t)));
            if (t >= 1f) debutMouvement = -1f;
        }

        SuivreLumiere();
    }

    float Angle(Etat etat)
    {
        float sens = angle < 0f ? -1f : 1f;
        switch (etat)
        {
            case Etat.PourLaCle: return sens * Mathf.Abs(angleCle);
            case Etat.Main: return sens * Mathf.Abs(angleMain);
            case Etat.Tete: return sens * Mathf.Abs(angleTete);
            case Etat.Ouverte: return angle;
            default: return 0f;
        }
    }

    void Tourner(float nouvelAngle)
    {
        angleActuel = nouvelAngle;
        if (pieces == null || positionsFermees == null) return;

        Quaternion rotation = Quaternion.AngleAxis(nouvelAngle, Vector3.up);
        for (int i = 0; i < pieces.Length && i < positionsFermees.Length; i++)
        {
            if (pieces[i] == null) continue;
            pieces[i].SetPositionAndRotation(charniere + rotation * (positionsFermees[i] - charniere),
                                             rotation * rotationsFermees[i]);
        }
    }

    float CibleLumiere() => eteindreEnModeCouleurs && Capteurs.ModeCouleursAffiche ? forceLumiereEnModeCouleurs : 1f;

    /// <summary>
    /// La lumière de l'autre pièce : éteinte d'un coup quand la porte est fermée (plus rien ne passe),
    /// en fondu quand on passe en mode couleurs (comme le ventilateur). Les coupures de courant la baissent aussi (Coupure).
    /// </summary>
    void SuivreLumiere()
    {
        if (lumiereAutrePiece == null) return;

        float cible = CibleLumiere();
        niveauLumiere = dureeFonduLumiere > 0f
            ? Mathf.MoveTowards(niveauLumiere, cible, Time.deltaTime / dureeFonduLumiere)
            : cible;

        float force = Ouverte ? niveauLumiere : 0f;   // pas de SmoothStep : 0,25 = vraiment 25 %
        lumiereAutrePiece.intensity = intensiteLumiere * force;
        lumiereAutrePiece.enabled = force > 0f;
    }


#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(charniere, 0.08f);
        Gizmos.DrawLine(charniere, charniere + Vector3.up * 2.3f);
    }
#endif
}

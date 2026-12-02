using UnityEngine;

/// <summary>
/// La porte de la chambre (« Door » du modèle Couloir) : elle s'ouvre d'un coup, en tournant sur sa charnière,
/// pendant le noir de l'intro du monstre (MonstreDirecteur). Il sort par là, puis y passe le bras et la tête.
///
/// Le menu « La Porte → Brancher le monstre » trouve la porte, la charnière (le côté opposé à la poignée)
/// et le sens d'ouverture (vers l'intérieur de la chambre). La scène est rechargée au recommencement :
/// la porte redevient fermée toute seule.
/// </summary>
public class PorteQuiSouvre : MonoBehaviour
{
    [Tooltip("La porte (et sa poignée si elle n'est pas son enfant).")]
    public Transform[] pieces;

    [Tooltip("Le point de la charnière, dans la scène (le cercle jaune quand cet objet est sélectionné).")]
    public Vector3 charniere;

    [Tooltip("De combien de degrés la porte s'ouvre. Le signe donne le sens (vers l'intérieur de la chambre).")]
    public float angle = 95f;

    public bool Ouverte { get; private set; }


    /// <summary>Ouvre la porte tout de suite (on est dans le noir : pas besoin d'animation).</summary>
    public void Ouvrir()
    {
        if (Ouverte || pieces == null) return;
        Ouverte = true;

        Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.up);
        foreach (Transform piece in pieces)
        {
            if (piece == null) continue;
            piece.SetPositionAndRotation(charniere + rotation * (piece.position - charniere), rotation * piece.rotation);
        }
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

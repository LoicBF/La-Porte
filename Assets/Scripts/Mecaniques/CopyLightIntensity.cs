using UnityEngine;

/// <summary>
/// Copie l'intensité (et, si coché, la couleur) d'une autre lumière, à chaque image.
/// Ex. : « light lefside » et « light rightside » suivent « light middle » :
/// les trois lumières blanches près de la caméra du corridor s'allument et s'éteignent ensemble.
/// (light middle est la 1re lumière de LumieresCorridor : allumée quand la poignée est au repos.)
///
/// Fonctionne tout le temps, peu importe l'étape.
/// À mettre directement sur l'objet de la lumière qui copie.
/// </summary>
[RequireComponent(typeof(Light))]
public class CopyLightIntensity : MonoBehaviour
{
    [Tooltip("L'objet de la lumière à copier (ex. : light middle).")]
    public GameObject MainLight;

    [Tooltip("Copier aussi la couleur de la lumière suivie. Décocher pour garder la couleur de cette lumière.")]
    public bool copierCouleur = true;

    Light lumiere;
    Light lumiereACopier;
    LumieresCorridor corridor;   // seulement pour une lumière de CÔTÉ du corridor (voir Awake)


    void Awake()
    {
        lumiere = GetComponent<Light>();
        if (MainLight != null) lumiereACopier = MainLight.GetComponent<Light>();

        if (lumiereACopier == null)
        {
            Debug.LogError($"[CopyLightIntensity] « {name} » : le champ Main Light est vide ou n'a pas de Light.");
            enabled = false;
            return;
        }

        // Une lumière de côté du corridor (ex. light lefside) : elle copie une lumière du corridor sans en faire partie.
        // En mode couleurs (phase 1), elle garde alors un peu de blanc (LumieresCorridor → Intensite Cotes Mode Couleurs).
        // light middle, qui copie light 3, fait partie du corridor : elle reste éteinte comme avant.
        LumieresCorridor trouve = FindAnyObjectByType<LumieresCorridor>();
        if (trouve != null && trouve.Contient(lumiereACopier) && !trouve.Contient(lumiere)) corridor = trouve;
    }

    // LateUpdate : après LumieresCorridor (Update), pour copier la valeur de cette image-ci.
    void LateUpdate()
    {
        float intensite = lumiereACopier.intensity;
        if (corridor != null) intensite = Mathf.Max(intensite, corridor.IntensiteMinimumCotes);
        lumiere.intensity = intensite;
        if (copierCouleur) lumiere.color = lumiereACopier.color;
    }
}

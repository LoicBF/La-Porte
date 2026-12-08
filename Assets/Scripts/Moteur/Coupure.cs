using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Les « coupures de courant » du monstre : les VRAIES LUMIÈRES de la scène clignotent, s'éteignent, puis se rallument.
/// C'est dans la scène elle-même (pas un voile sur les écrans) : les écrans des joueurs ET les aperçus du panneau
/// debug montrent exactement la même chose.
///
///   - Toutes les lumières (Light) de la scène sont baissées : corridor, chambre, lampe, lumière du monstre...
///     Les plafonniers, l'ampoule de la lampe et celle du ventilateur suivent
///     (PlafonnierLumiere, LampeSurPied, LumiereInterrupteur lisent ForceLumieres).
///   - Le tableau phosphorescent (LueurDansLeNoir) mesure moins de lumière : il se met à briller dans le noir.
///   - L'horloge de la chambre reste allumée (son affichage ne dépend pas des lumières).
///
/// Comment : juste avant le rendu des caméras, l'intensité de chaque lumière est multipliée par ForceLumieres,
/// puis remise juste après. Les scripts qui règlent les lumières (LumieresCorridor, LampeSurPied...) ne voient
/// donc jamais la coupure : ils continuent comme d'habitude, et tout revient pile comme avant au rallumage.
///
/// Il est créé tout seul la première fois qu'on s'en sert (Coupure.Obtenir()) : rien à mettre dans la scène.
/// La scène est rechargée à chaque recommencement : il disparaît avec elle (lumières normales).
/// </summary>
public class Coupure : MonoBehaviour
{
    static Coupure instance;

    float opacite;

    // Pendant un rendu : les lumières baissées et leur intensité normale, pour les remettre juste après.
    readonly List<Light> lumieresBaissees = new List<Light>();
    readonly List<float> intensitesNormales = new List<float>();
    float refletsNormaux;
    bool baissees;


    /// <summary>La coupure de la scène (créée la première fois).</summary>
    public static Coupure Obtenir()
    {
        if (instance != null) return instance;

        GameObject objet = new GameObject("Coupure de courant (lumières de la scène)");
        instance = objet.AddComponent<Coupure>();
        return instance;
    }

    /// <summary>
    /// La force des lumières de la scène en ce moment : 1 = normales, 0 = coupure complète (tout noir).
    /// Pour les scripts qui font briller quelque chose sans Light (plafonniers, ampoule, tableau phosphorescent).
    /// </summary>
    public static float ForceLumieres => instance != null ? 1f - instance.opacite : 1f;

    /// <summary>0 = rien (lumières allumées), 1 = tout noir (lumières éteintes).</summary>
    public float Opacite
    {
        get => opacite;
        set => opacite = Mathf.Clamp01(value);
    }

    /// <summary>Tout noir, tout de suite.</summary>
    public void Noir() => Opacite = 1f;

    /// <summary>
    /// Les lumières clignotent pendant « duree » secondes : de plus en plus de noir, et ça finit dans le noir complet.
    /// </summary>
    public IEnumerator Clignoter(float duree)
    {
        float debut = Time.time;
        bool allume = true;
        while (Time.time - debut < duree)
        {
            float avance = Mathf.Clamp01((Time.time - debut) / Mathf.Max(0.01f, duree));   // 0 → 1
            allume = !allume;
            Opacite = allume ? Random.Range(0f, 0.3f) : Random.Range(0.7f, 0.95f);
            float attente = allume
                ? Random.Range(0.05f, 0.16f) * (1.15f - avance)   // allumé : de plus en plus court
                : Random.Range(0.04f, 0.12f) * (0.6f + avance);   // éteint : de plus en plus long
            yield return new WaitForSeconds(Mathf.Max(0.02f, attente));
        }
        Noir();
    }

    /// <summary>Les lumières se rallument (un petit hoquet, puis plus de coupure).</summary>
    public IEnumerator Rallumer()
    {
        Opacite = 0.5f;
        yield return new WaitForSeconds(0.06f);
        Opacite = 1f;
        yield return new WaitForSeconds(0.1f);
        Opacite = 0f;
    }

    /// <summary>Un bref clignotement qui revient à la lumière (marqueur « evt_lumiere » d'une animation).</summary>
    public void Eclair(float duree = 0.6f)
    {
        StartCoroutine(EclairPuisLumiere(duree));
    }

    IEnumerator EclairPuisLumiere(float duree)
    {
        yield return Clignoter(duree);
        Opacite = 0f;
    }


    // ---------- Fonctionnement interne ----------

    void OnEnable()
    {
        RenderPipelineManager.beginContextRendering += Baisser;
        RenderPipelineManager.endContextRendering += Remettre;

        if (GraphicsSettings.currentRenderPipeline == null)
            Debug.LogWarning("[Coupure] Pas de pipeline de rendu (URP) : les coupures de courant ne baissent pas les lumières.");
    }

    void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= Baisser;
        RenderPipelineManager.endContextRendering -= Remettre;
        Remettre(default, null);   // jamais de lumières laissées baissées
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    /// <summary>Juste avant le rendu des caméras : chaque lumière de la scène × ForceLumieres.</summary>
    void Baisser(ScriptableRenderContext contexte, List<Camera> cameras)
    {
        Remettre(contexte, cameras);   // sécurité : un rendu précédent pas refermé

        float force = ForceLumieres;
        if (force >= 0.999f) return;   // pas de coupure : on ne touche à rien

        foreach (Light lumiere in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            lumieresBaissees.Add(lumiere);
            intensitesNormales.Add(lumiere.intensity);
            lumiere.intensity *= force;
        }

        // Les reflets du ciel par défaut sur les surfaces lisses : éteints aussi, pour un vrai noir.
        refletsNormaux = RenderSettings.reflectionIntensity;
        RenderSettings.reflectionIntensity = refletsNormaux * force;
        baissees = true;
    }

    /// <summary>Juste après le rendu : les lumières reprennent leur intensité, comme si rien ne s'était passé.</summary>
    void Remettre(ScriptableRenderContext contexte, List<Camera> cameras)
    {
        if (!baissees) return;

        for (int i = 0; i < lumieresBaissees.Count; i++)
        {
            if (lumieresBaissees[i] != null) lumieresBaissees[i].intensity = intensitesNormales[i];
        }
        RenderSettings.reflectionIntensity = refletsNormaux;

        lumieresBaissees.Clear();
        intensitesNormales.Clear();
        baissees = false;
    }
}

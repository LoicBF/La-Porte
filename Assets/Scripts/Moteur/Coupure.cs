using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Les « coupures de courant » du monstre : un voile noir sur les écrans des deux pièces (chambre et corridor),
/// qui clignote puis devient tout noir, puis disparaît (les lumières se rallument).
///
/// Il est créé tout seul la première fois qu'on s'en sert (Coupure.Obtenir()) : rien à mettre dans la scène.
/// Comme l'écran titre, il suit les écrans choisis dans ActiverEcrans (Ctrl+X, Ctrl+D...).
/// Il est sous l'écran titre (1000) et sous le panneau opérateur (2000), jamais sur l'écran debug.
/// La scène est rechargée à chaque recommencement : il disparaît avec elle.
/// </summary>
public class Coupure : MonoBehaviour
{
    static Coupure instance;

    readonly Canvas[] canvases = new Canvas[2];   // 0 = chambre, 1 = corridor
    readonly Image[] voiles = new Image[2];
    float opacite;


    /// <summary>Le voile de la scène (créé la première fois).</summary>
    public static Coupure Obtenir()
    {
        if (instance != null) return instance;

        GameObject objet = new GameObject("Coupure de courant (voile noir)");
        instance = objet.AddComponent<Coupure>();
        instance.Construire();
        return instance;
    }

    /// <summary>0 = rien (lumières allumées), 1 = tout noir.</summary>
    public float Opacite
    {
        get => opacite;
        set
        {
            opacite = Mathf.Clamp01(value);
            for (int i = 0; i < 2; i++)
            {
                if (voiles[i] != null) voiles[i].color = new Color(0f, 0f, 0f, opacite);
                if (canvases[i] != null) canvases[i].enabled = opacite > 0.001f;
            }
        }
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

    /// <summary>Les lumières se rallument (un petit hoquet, puis plus de voile).</summary>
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

    void Construire()
    {
        for (int i = 0; i < 2; i++)
        {
            GameObject canvasObjet = new GameObject(i == 0 ? "Voile (chambre)" : "Voile (corridor)");
            canvasObjet.transform.SetParent(transform, false);
            Canvas canvas = canvasObjet.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;   // sous l'écran titre (1000) et le panneau opérateur (2000)

            GameObject noirObjet = new GameObject("Noir");
            noirObjet.transform.SetParent(canvasObjet.transform, false);
            Image image = noirObjet.AddComponent<Image>();
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            canvases[i] = canvas;
            voiles[i] = image;
        }
        SuivreEcrans();
        Opacite = 0f;
    }

    void OnEnable() => ActiverEcrans.Change += SuivreEcrans;
    void OnDisable() => ActiverEcrans.Change -= SuivreEcrans;

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    /// <summary>Chaque voile sur l'écran de sa pièce (choisi dans ActiverEcrans).</summary>
    void SuivreEcrans()
    {
        if (canvases[0] != null) canvases[0].targetDisplay = ActiverEcrans.Ecran(ActiverEcrans.Role.Chambre);
        if (canvases[1] != null) canvases[1].targetDisplay = ActiverEcrans.Ecran(ActiverEcrans.Role.Corridor);
    }
}

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// La STATIQUE de télé, plein écran sur les deux écrans des joueurs (et dans les aperçus du panneau debug).
/// Sert après le jumpscare (MonstreDirecteur) : le jumpscare est coupé net, la statique prend les écrans.
///
///   - Preparer() crée tout, CACHÉ, et prépare la vidéo à l'avance (le décodage prend un moment) :
///     à appeler quelques secondes avant d'en avoir besoin.
///   - Montrer() : d'un coup, sans fondu. Le bruit sort dans les DEUX enceintes (SortieSon : Les Deux).
///   - Détruire l'objet pour l'enlever.
///
/// La vidéo : Assets/Resources/Video/statique.mp4 (3 s en boucle). Le son : Assets/Resources/Sons/statique.wav.
/// Filet de sécurité : tant que la vidéo n'a pas d'image (pas encore prête, ou elle ne se lit pas), une statique
/// est dessinée au hasard à chaque image : l'écran n'est jamais vide.
/// </summary>
public class EcranStatique : MonoBehaviour
{
    // 0 = chambre, 1 = corridor, 2 et 3 = leurs copies dans les aperçus du panneau debug.
    readonly Canvas[] canvases = new Canvas[4];
    readonly CanvasGroup[] groupes = new CanvasGroup[4];
    readonly RawImage[] images = new RawImage[4];

    VideoPlayer lecteur;
    RenderTexture imageVideo;
    Texture2D bruit;
    Color32[] pixelsBruit;
    AudioSource son;
    bool montre;

    /// <summary>Crée la statique, cachée, et commence à préparer la vidéo.</summary>
    public static EcranStatique Preparer(VideoClip video, AudioClip audio, float volume)
    {
        var objet = new GameObject("Statique (après le jumpscare)");
        var ecran = objet.AddComponent<EcranStatique>();
        ecran.Construire(video, audio, volume);
        return ecran;
    }

    /// <summary>La statique sur les deux écrans, d'un coup, avec son bruit.</summary>
    public void Montrer()
    {
        montre = true;
        foreach (CanvasGroup groupe in groupes)
        {
            if (groupe != null) groupe.alpha = 1f;
        }
        if (lecteur != null) lecteur.Play();
        if (son != null) son.Play();
        Rafraichir();
    }

    /// <summary>
    /// La statique s'efface en fondu (image ET son) pendant « duree » secondes : on voit apparaître ce qui est dessous
    /// (ex. l'écran « vous avez perdu »). Puis l'objet se détruit.
    /// </summary>
    public System.Collections.IEnumerator Disparaitre(float duree)
    {
        float debut = Time.unscaledTime;
        float volumeDepart = son != null ? son.volume : 0f;
        SortieSon sortie = GetComponent<SortieSon>();
        if (sortie != null) sortie.enabled = false;   // c'est le fondu qui règle le volume, maintenant
        while (true)
        {
            float t = duree > 0f ? Mathf.Clamp01((Time.unscaledTime - debut) / duree) : 1f;
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
            foreach (CanvasGroup groupe in groupes)
            {
                if (groupe != null) groupe.alpha = alpha;
            }
            if (son != null) son.volume = volumeDepart * alpha;
            if (t >= 1f) break;
            yield return null;
        }
        Destroy(gameObject);
    }

    void Construire(VideoClip video, AudioClip audio, float volume)
    {
        imageVideo = new RenderTexture(854, 480, 0) { name = "Statique (vidéo)" };
        imageVideo.Create();

        bruit = new Texture2D(214, 120, TextureFormat.RGBA32, false)
        {
            name = "Statique (dessinée)",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        pixelsBruit = new Color32[bruit.width * bruit.height];

        if (video != null)
        {
            lecteur = gameObject.AddComponent<VideoPlayer>();
            lecteur.playOnAwake = false;
            lecteur.source = VideoSource.VideoClip;
            lecteur.clip = video;
            lecteur.isLooping = true;
            lecteur.renderMode = VideoRenderMode.RenderTexture;
            lecteur.targetTexture = imageVideo;
            lecteur.audioOutputMode = VideoAudioOutputMode.None;   // le son passe par SortieSon (les deux enceintes)
            lecteur.skipOnDrop = true;
            lecteur.Prepare();
        }
        else
        {
            Debug.LogWarning("[Statique] Pas de vidéo (Assets/Resources/Video/statique.mp4) : statique dessinée à la place.");
        }

        if (audio != null)
        {
            son = gameObject.AddComponent<AudioSource>();
            son.playOnAwake = false;
            son.loop = true;
            son.clip = audio;
            var sortie = gameObject.AddComponent<SortieSon>();
            sortie.espace = Espace.LesDeux;
            sortie.volume = volume;
            sortie.Appliquer();
        }

        for (int ecran = 0; ecran < 2; ecran++)
        {
            var canvasObjet = new GameObject(ecran == 0 ? "Statique — chambre" : "Statique — corridor");
            canvasObjet.transform.SetParent(transform, false);

            var canvas = canvasObjet.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1500;   // par-dessus l'écran titre (1000), sous le panneau opérateur (2000)
            canvases[ecran] = canvas;

            var echelle = canvasObjet.AddComponent<CanvasScaler>();
            echelle.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            echelle.referenceResolution = new Vector2(1920f, 1080f);

            groupes[ecran] = canvasObjet.AddComponent<CanvasGroup>();
            groupes[ecran].alpha = 0f;   // cachée jusqu'à Montrer()
            groupes[ecran].blocksRaycasts = false;
            groupes[ecran].interactable = false;

            var image = new GameObject("Image", typeof(RectTransform)).AddComponent<RawImage>();
            image.transform.SetParent(canvasObjet.transform, false);
            image.raycastTarget = false;
            image.color = Color.white;
            image.texture = bruit;
            RectTransform zone = image.rectTransform;
            zone.anchorMin = Vector2.zero;
            zone.anchorMax = Vector2.one;
            zone.offsetMin = zone.offsetMax = Vector2.zero;
            images[ecran] = image;
        }

        // Les aperçus du panneau debug : une copie de chaque écran.
        for (int ecran = 0; ecran < 2; ecran++)
        {
            int copie = ecran + 2;
            Canvas canvas = Instantiate(canvases[ecran], transform);
            canvas.name = canvases[ecran].name + " (aperçu)";
            canvases[copie] = canvas;
            groupes[copie] = canvas.GetComponent<CanvasGroup>();
            images[copie] = canvas.GetComponentInChildren<RawImage>(true);
            ActiverEcrans.MontrerDansApercu(canvas, ecran == 0 ? ActiverEcrans.Role.Chambre : ActiverEcrans.Role.Corridor);
        }

        SuivreEcrans();
        ActiverEcrans.Change += SuivreEcrans;
    }

    void SuivreEcrans()
    {
        if (canvases[0] != null) canvases[0].targetDisplay = ActiverEcrans.Ecran(ActiverEcrans.Role.Chambre);
        if (canvases[1] != null) canvases[1].targetDisplay = ActiverEcrans.Ecran(ActiverEcrans.Role.Corridor);
    }

    bool VideoPrete => lecteur != null && lecteur.isPlaying && lecteur.frame > 0;

    void Update()
    {
        if (montre) Rafraichir();
    }

    /// <summary>La vidéo si elle a une image, sinon une statique dessinée au hasard (nouvelle à chaque image).</summary>
    void Rafraichir()
    {
        Texture texture = VideoPrete ? imageVideo : (Texture)bruit;
        if (!VideoPrete)
        {
            for (int i = 0; i < pixelsBruit.Length; i++)
            {
                byte v = (byte)Random.Range(0, 256);
                pixelsBruit[i] = new Color32(v, v, v, 255);
            }
            bruit.SetPixels32(pixelsBruit);
            bruit.Apply(false);
        }
        foreach (RawImage image in images)
        {
            if (image != null && image.texture != texture) image.texture = texture;
        }
    }

    void OnDestroy()
    {
        ActiverEcrans.Change -= SuivreEcrans;
        if (imageVideo != null) { imageVideo.Release(); Destroy(imageVideo); }
        if (bruit != null) Destroy(bruit);
    }
}

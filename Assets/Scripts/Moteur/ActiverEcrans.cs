using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Les 3 écrans de l'expérience, et ce qui s'affiche sur chacun :
///   Chambre  : Room Camera     → l'écran du VISITEUR (la pièce)
///   Corridor : Corridor Camera → l'écran du LOCATAIRE (le corridor)
///   Debug    : le panneau opérateur, TOUJOURS ouvert (l'iPad, en Sidecar)
///
/// macOS numérote les écrans lui-même (l'écran principal = écran 1), et l'ordre peut changer quand on
/// rebranche un écran ou l'iPad. On choisit donc les écrans pendant que le jeu roule, et le choix est
/// retenu d'un lancement à l'autre (PlayerPrefs). Les touches sont lues par PanneauOperateur
/// (clavier de l'iPad avec Control; entre parenthèses, la touche du clavier du Mac) :
///   Ctrl+I (F2)   identifier les écrans (gros numéro + rôle sur chaque écran, 4 s)
///   Ctrl+X (F3)   échanger chambre ↔ corridor
///   Ctrl+D (F4)   envoyer le debug à l'écran suivant (l'écran qui y était prend son ancienne place)
///   Ctrl+A (F6)   aperçus de la chambre et du corridor sur le panneau opérateur (oui / non)
///   Ctrl+0        écrans par défaut : chambre 1, corridor 2, debug 3
///
/// LA SCÈNE N'EST JAMAIS MODIFIÉE : Room Camera reste sur le Display 1 et Corridor Camera sur le Display 2
/// (les menus « La Porte → … » s'en servent). Les caméras sont placées seulement quand le jeu roule.
///
/// Moins de 3 écrans branchés (ex. : l'iPad n'est pas connecté) : pas d'écran debug,
/// le panneau revient sur l'écran de la chambre avec Ctrl+O (ou F1), comme avant.
///
/// Dans l'éditeur, on fait comme s'il y avait 3 écrans : choisir Display 1, 2 ou 3 en haut de la fenêtre Game
/// (ou ouvrir une 2e fenêtre Game).
/// </summary>
public class ActiverEcrans : MonoBehaviour
{
    public enum Role { Chambre, Corridor, Debug }

    [Tooltip("La caméra de la pièce (visiteur). Vide = « Room Camera », trouvée toute seule.")]
    public Camera cameraChambre;

    [Tooltip("La caméra du corridor (locataire). Vide = « Corridor Camera », trouvée toute seule.")]
    public Camera cameraCorridor;

    [Tooltip("Combien de secondes le numéro et le rôle restent affichés sur chaque écran (Ctrl+I, ou après un changement).")]
    public float dureeIdentification = 4f;

    [Tooltip("Taille MAXIMUM des aperçus en direct montrés dans le panneau opérateur (en pixels). Plus petit = moins de travail pour l'ordi.\n" +
             "Chaque aperçu prend la forme de l'écran de son joueur (16:9, 16:10, 4:3...) dans cette taille : même cadrage que sur l'écran.")]
    public Vector2Int tailleApercus = new Vector2Int(640, 360);

    /// <summary>Les écrans ont changé (Ctrl+X, Ctrl+D, Ctrl+0, Ctrl+A) : l'écran titre et le panneau suivent.</summary>
    public static event Action Change;

    const string CleChambre = "LaPorte.Ecran.Chambre";
    const string CleCorridor = "LaPorte.Ecran.Corridor";
    const string CleDebug = "LaPorte.Ecran.Debug";
    const string CleApercus = "LaPorte.Ecran.Apercus";

    // Numéros d'écran de Unity : 0 = Display 1. « static » = survit au rechargement de la scène.
    static int ecranChambre, ecranCorridor, ecranDebug;
    static bool apercus;
    static bool charge;
    static bool dejaAnnonce;

    static ActiverEcrans instance;

    Camera cameraDebug;
    Camera apercuChambre, apercuCorridor;
    Camera remplacementChambre, remplacementCorridor;   // ex. les caméras du jumpscare : les aperçus les suivent
    RenderTexture textureChambre, textureCorridor;
    GameObject identification;

    // Les copies de l'écran titre, de l'écran de fin... dessinées DANS les aperçus (voir MontrerDansApercu).
    static readonly List<(Canvas canvas, Role role)> canvasApercus = new List<(Canvas canvas, Role role)>();


    // ======================= POUR LES AUTRES SCRIPTS =======================

    /// <summary>Combien d'écrans on peut utiliser. Dans l'éditeur : 3 (Display 1 à 3 de la fenêtre Game).</summary>
    public static int NombreEcrans => Application.isEditor ? 3 : Display.displays.Length;

    /// <summary>true s'il y a un écran pour le debug (au moins 3 écrans branchés).</summary>
    public static bool DebugDisponible
    {
        get { Charger(); return ecranDebug >= 0; }
    }

    /// <summary>Le numéro d'écran de Unity (0 = Display 1) d'un rôle. -1 = pas d'écran (debug seulement).</summary>
    public static int Ecran(Role role)
    {
        Charger();
        switch (role)
        {
            case Role.Chambre: return ecranChambre;
            case Role.Corridor: return ecranCorridor;
            default: return ecranDebug;
        }
    }

    /// <summary>true si les aperçus de la chambre et du corridor sont affichés dans le panneau opérateur
    /// (l'écran debug, et le panneau de la chambre quand il est ouvert avec Ctrl+O).</summary>
    public static bool Apercus
    {
        get { Charger(); return apercus; }
    }

    /// <summary>L'image en direct de la chambre ou du corridor (null s'il n'y en a pas).</summary>
    public static Texture Apercu(Role role)
    {
        if (instance == null) return null;
        if (role == Role.Chambre) return instance.textureChambre;
        if (role == Role.Corridor) return instance.textureCorridor;
        return null;
    }

    /// <summary>La caméra de la chambre ou du corridor (l'œilleton du joueur). null avant qu'elle soit trouvée.</summary>
    public static Camera CameraDe(Role role)
    {
        if (instance == null) return null;
        if (role == Role.Chambre) return instance.cameraChambre;
        if (role == Role.Corridor) return instance.cameraCorridor;
        return null;
    }

    /// <summary>
    /// Une AUTRE caméra montre ce rôle sur son écran (ex. : les caméras du jumpscare remplacent celles des joueurs) :
    /// les aperçus du panneau debug la suivent, tant qu'elle est allumée. null = la caméra normale.
    /// Le rechargement de la scène (recommencer) remet les caméras normales.
    /// </summary>
    public static void MontrerCamera(Role role, Camera camera)
    {
        if (instance == null) return;
        if (role == Role.Chambre) instance.remplacementChambre = camera;
        else if (role == Role.Corridor) instance.remplacementCorridor = camera;
    }

    /// <summary>
    /// Dessine ce Canvas DANS l'aperçu d'un rôle (panneau debug), par-dessus l'image filmée, comme un Canvas
    /// « Overlay » par-dessus la scène sur l'écran du joueur. Les aperçus montrent ainsi EXACTEMENT ce que les joueurs
    /// voient : l'écran titre, l'écran de fin, l'identification (Ctrl+I). On donne une COPIE du Canvas de l'écran
    /// (Instantiate) : elle est passée en « Screen Space - Camera » sur la caméra de l'aperçu, et suivie toute seule.
    /// Détruire la copie suffit pour l'enlever.
    /// </summary>
    public static void MontrerDansApercu(Canvas canvas, Role role)
    {
        if (canvas == null) return;
        canvas.enabled = false;   // caché tant que l'aperçu ne tourne pas (sans caméra, Unity le mettrait sur l'écran 1)
        canvasApercus.Add((canvas, role));
        if (instance != null) instance.LierCanvasApercus();
    }

    /// <summary>Texte du genre « Chambre → écran 2 · Corridor → écran 1 · Debug → écran 3 (3 écrans) ».</summary>
    public static string Description()
    {
        Charger();
        string debug = ecranDebug >= 0 ? $"écran {ecranDebug + 1}" : "aucun (moins de 3 écrans branchés)";
        string combien = Application.isEditor
            ? "éditeur : Display 1 à 3 de la fenêtre Game"
            : $"{Display.displays.Length} écran(s) détecté(s)";
        return $"Chambre → écran {ecranChambre + 1}   ·   Corridor → écran {ecranCorridor + 1}   ·   Debug → {debug}\n({combien})";
    }

    /// <summary>Ctrl+X (F3) : la chambre et le corridor échangent leurs écrans.</summary>
    public static void EchangerChambreCorridor()
    {
        Charger();
        if (NombreEcrans < 2) return;

        (ecranChambre, ecranCorridor) = (ecranCorridor, ecranChambre);
        Annoncer("chambre ↔ corridor");
    }

    /// <summary>Ctrl+D (F4) : le debug passe à l'écran suivant; le rôle qui était sur cet écran prend l'ancienne place du debug.</summary>
    public static void DebugEcranSuivant()
    {
        Charger();
        if (ecranDebug < 0) return;

        int ancien = ecranDebug;
        int suivant = (ecranDebug + 1) % NombreEcrans;
        if (ecranChambre == suivant) ecranChambre = ancien;
        else if (ecranCorridor == suivant) ecranCorridor = ancien;
        ecranDebug = suivant;
        Annoncer("debug → écran suivant");
    }

    /// <summary>Ctrl+0 : chambre 1, corridor 2, debug 3.</summary>
    public static void ParDefaut()
    {
        Charger();
        ecranChambre = 0;
        ecranCorridor = 1;
        ecranDebug = NombreEcrans >= 3 ? 2 : -1;
        Annoncer("écrans par défaut");
    }

    /// <summary>Ctrl+A (F6) : montrer ou cacher les aperçus en direct dans le panneau opérateur.</summary>
    public static void BasculerApercus()
    {
        Charger();
        apercus = !apercus;
        PlayerPrefs.SetInt(CleApercus, apercus ? 1 : 0);
        PlayerPrefs.Save();
        Debug.Log($"[Écrans] Aperçus dans le panneau : {(apercus ? "oui" : "non")}.");
        Change?.Invoke();
    }

    /// <summary>Ctrl+I (F2) : affiche le numéro et le rôle de chaque écran pendant quelques secondes.</summary>
    public static void Identifier()
    {
        if (instance != null) instance.MontrerIdentification();
    }


    // ======================= FONCTIONNEMENT INTERNE =======================

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        Charger();
        TrouverCameras();
        CreerCameraDebug();
        CreerApercus();
        Appliquer();

        if (!dejaAnnonce)
        {
            dejaAnnonce = true;
            Debug.Log($"[Écrans] {Display.displays.Length} écran(s) détecté(s). {Description().Replace('\n', ' ')}");
        }
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;

        // La scène se recharge : on libère les images des aperçus (elles sont recréées au prochain chargement).
        LibererTexture(textureChambre);
        LibererTexture(textureCorridor);
    }

    void LateUpdate()
    {
        // Les aperçus copient leur caméra à chaque image (position, champ de vision...), juste avant le rendu.
        // Ils tournent seulement quand un panneau peut les montrer : l'écran debug, ou le panneau de la chambre (Ctrl+O).
        // Ils filment la caméra VRAIMENT affichée sur l'écran (ex. : celles du jumpscare, voir MontrerCamera).
        bool actifs = apercus && (ecranDebug >= 0 || PanneauOperateur.OuvertSurLaChambre);
        Suivre(apercuChambre, CameraAffichee(remplacementChambre, cameraChambre), ref textureChambre, actifs);
        Suivre(apercuCorridor, CameraAffichee(remplacementCorridor, cameraCorridor), ref textureCorridor, actifs);
        LierCanvasApercus();
    }

    /// <summary>Accroche chaque copie (écran titre, écran de fin...) à la caméra de son aperçu, juste devant l'objectif.</summary>
    void LierCanvasApercus()
    {
        for (int i = canvasApercus.Count - 1; i >= 0; i--)
        {
            (Canvas canvas, Role role) = canvasApercus[i];
            if (canvas == null)
            {
                canvasApercus.RemoveAt(i);   // détruit (fin du fondu, scène rechargée...)
                continue;
            }

            Camera camera = role == Role.Chambre ? apercuChambre : role == Role.Corridor ? apercuCorridor : null;
            bool visible = camera != null && camera.enabled;
            if (canvas.enabled != visible) canvas.enabled = visible;
            if (!visible) continue;

            if (canvas.renderMode != RenderMode.ScreenSpaceCamera) canvas.renderMode = RenderMode.ScreenSpaceCamera;
            if (canvas.worldCamera != camera) canvas.worldCamera = camera;

            // Collé à l'objectif : aucun objet du décor ne peut passer devant (le fond noir couvre toute l'image).
            float distance = camera.nearClipPlane * 1.05f + 0.001f;
            if (!Mathf.Approximately(canvas.planeDistance, distance)) canvas.planeDistance = distance;
        }
    }

    static Camera CameraAffichee(Camera remplacement, Camera normale)
    {
        return remplacement != null && remplacement.isActiveAndEnabled ? remplacement : normale;
    }

    /// <summary>Lit les écrans retenus (une seule fois par lancement), puis les corrige s'ils ne marchent plus.</summary>
    static void Charger()
    {
        if (charge) return;
        charge = true;

        ecranChambre = PlayerPrefs.GetInt(CleChambre, 0);
        ecranCorridor = PlayerPrefs.GetInt(CleCorridor, 1);
        ecranDebug = PlayerPrefs.GetInt(CleDebug, 2);
        apercus = PlayerPrefs.GetInt(CleApercus, 1) == 1;
        Corriger();
    }

    /// <summary>
    /// Remet les écrans par défaut s'ils ne correspondent plus aux écrans branchés.
    /// Ne change PAS ce qui est retenu : avec l'iPad rebranché au prochain lancement, on retrouve son choix.
    /// </summary>
    static void Corriger()
    {
        int n = NombreEcrans;

        if (n >= 3)
        {
            bool valide = Dans(ecranChambre, n) && Dans(ecranCorridor, n) && Dans(ecranDebug, n)
                          && ecranChambre != ecranCorridor && ecranChambre != ecranDebug && ecranCorridor != ecranDebug;
            if (!valide)
            {
                ecranChambre = 0;
                ecranCorridor = 1;
                ecranDebug = 2;
            }
        }
        else if (n == 2)
        {
            bool valide = Dans(ecranChambre, 2) && Dans(ecranCorridor, 2) && ecranChambre != ecranCorridor;
            if (!valide)
            {
                ecranChambre = 0;
                ecranCorridor = 1;
            }
            ecranDebug = -1;
        }
        else
        {
            // Un seul écran : la chambre, comme avant (le corridor n'est pas visible).
            ecranChambre = 0;
            ecranCorridor = 1;
            ecranDebug = -1;
        }
    }

    static bool Dans(int ecran, int nombre) => ecran >= 0 && ecran < nombre;

    /// <summary>Retient le choix, l'applique tout de suite et le montre sur les écrans.</summary>
    static void Annoncer(string quoi)
    {
        PlayerPrefs.SetInt(CleChambre, ecranChambre);
        PlayerPrefs.SetInt(CleCorridor, ecranCorridor);
        if (ecranDebug >= 0) PlayerPrefs.SetInt(CleDebug, ecranDebug);   // sans iPad, on garde son écran pour la prochaine fois
        PlayerPrefs.Save();

        Debug.Log($"[Écrans] {quoi} : {Description().Replace('\n', ' ')}");

        if (instance != null)
        {
            instance.Appliquer();
            instance.MontrerIdentification();
        }
        Change?.Invoke();
    }

    /// <summary>Allume les écrans utilisés et envoie chaque caméra sur son écran.</summary>
    void Appliquer()
    {
        ActiverSiBesoin(ecranChambre);
        ActiverSiBesoin(ecranCorridor);
        ActiverSiBesoin(ecranDebug);

        if (cameraChambre != null) cameraChambre.targetDisplay = ecranChambre;
        if (cameraCorridor != null) cameraCorridor.targetDisplay = ecranCorridor;

        if (cameraDebug != null)
        {
            cameraDebug.enabled = ecranDebug >= 0;
            if (ecranDebug >= 0) cameraDebug.targetDisplay = ecranDebug;
        }
    }

    /// <summary>Dans le build, un écran (autre que le 1er) doit être « activé » une fois pour que Unity dessine dessus.</summary>
    static void ActiverSiBesoin(int ecran)
    {
        if (Application.isEditor) return;
        if (ecran <= 0 || ecran >= Display.displays.Length) return;
        if (!Display.displays[ecran].active) Display.displays[ecran].Activate();
    }

    void TrouverCameras()
    {
        if (cameraChambre != null && cameraCorridor != null) return;

        Camera[] cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Camera camera in cameras)
        {
            if (cameraChambre == null && camera.name == "Room Camera") cameraChambre = camera;
            if (cameraCorridor == null && camera.name == "Corridor Camera") cameraCorridor = camera;
        }

        // Pas trouvées par leur nom : on prend celles que la scène met sur le Display 1 et le Display 2.
        foreach (Camera camera in cameras)
        {
            if (cameraChambre == null && camera.targetDisplay == 0 && camera != cameraCorridor) cameraChambre = camera;
            if (cameraCorridor == null && camera.targetDisplay == 1 && camera != cameraChambre) cameraCorridor = camera;
        }

        if (cameraChambre == null) Debug.LogWarning("[Écrans] Caméra de la chambre introuvable : la glisser dans « Camera Chambre » sur Jeu → ActiverEcrans.");
        if (cameraCorridor == null) Debug.LogWarning("[Écrans] Caméra du corridor introuvable : la glisser dans « Camera Corridor » sur Jeu → ActiverEcrans.");
    }

    /// <summary>
    /// Une caméra qui ne filme rien, pour l'écran debug (le panneau est dessiné par-dessus).
    /// Placée très loin de tout : RefletIndice choisit la caméra la plus proche de la clé.
    /// </summary>
    void CreerCameraDebug()
    {
        var objet = new GameObject("Caméra debug (créée par ActiverEcrans)");
        objet.transform.position = new Vector3(0f, -10000f, 0f);

        cameraDebug = objet.AddComponent<Camera>();
        cameraDebug.cullingMask = 0;
        cameraDebug.clearFlags = CameraClearFlags.SolidColor;
        cameraDebug.backgroundColor = Color.black;
        cameraDebug.depth = -50f;
        cameraDebug.enabled = false;   // allumée par Appliquer() s'il y a un écran debug
    }

    /// <summary>Deux caméras qui copient la chambre et le corridor dans de petites images, pour le panneau opérateur.</summary>
    void CreerApercus()
    {
        textureChambre = CreerTexture("Aperçu chambre");
        textureCorridor = CreerTexture("Aperçu corridor");
        apercuChambre = CreerCameraApercu("Aperçu chambre (créé par ActiverEcrans)");
        apercuCorridor = CreerCameraApercu("Aperçu corridor (créé par ActiverEcrans)");
    }

    RenderTexture CreerTexture(string nom)
    {
        var texture = new RenderTexture(Mathf.Max(64, tailleApercus.x), Mathf.Max(64, tailleApercus.y), 24);
        texture.name = nom;
        texture.Create();
        return texture;
    }

    static Camera CreerCameraApercu(string nom)
    {
        var objet = new GameObject(nom);
        var camera = objet.AddComponent<Camera>();
        camera.enabled = false;   // allumée par Suivre(), seulement après avoir copié sa caméra
        return camera;
    }

    void Suivre(Camera apercu, Camera source, ref RenderTexture texture, bool actif)
    {
        if (apercu == null) return;

        bool afficher = actif && source != null && source.isActiveAndEnabled;
        if (afficher)
        {
            Ajuster(ref texture, source);    // la forme de l'écran du joueur
            apercu.CopyFrom(source);         // réglages ET position de la vraie caméra
            apercu.targetTexture = texture;  // ... mais dans la petite image, pas sur un écran
        }
        apercu.enabled = afficher;
    }

    /// <summary>
    /// L'image de l'aperçu prend la FORME de l'écran du joueur (16:9, 16:10, 4:3...), dans la taille « Taille Apercus » :
    /// même cadrage que sur l'écran, et l'écran titre s'y place pareil. Refaite seulement quand la forme change
    /// (autre écran avec Ctrl+X, fenêtre Game redimensionnée...).
    /// </summary>
    void Ajuster(ref RenderTexture texture, Camera source)
    {
        float ratio = source.pixelWidth > 0 && source.pixelHeight > 0 ? (float)source.pixelWidth / source.pixelHeight : 16f / 9f;
        int largeurMax = Mathf.Max(64, tailleApercus.x);
        int hauteurMax = Mathf.Max(64, tailleApercus.y);

        int largeur = largeurMax;
        int hauteur = Mathf.RoundToInt(largeurMax / ratio);
        if (hauteur > hauteurMax)
        {
            hauteur = hauteurMax;
            largeur = Mathf.RoundToInt(hauteurMax * ratio);
        }
        largeur = Mathf.Max(16, largeur);
        hauteur = Mathf.Max(16, hauteur);

        if (texture != null && texture.width == largeur && texture.height == hauteur) return;

        string nom = texture != null ? texture.name : "Aperçu";
        LibererTexture(texture);
        texture = new RenderTexture(largeur, hauteur, 24) { name = nom };
        texture.Create();
    }

    static void LibererTexture(RenderTexture texture)
    {
        if (texture == null) return;
        texture.Release();
        Destroy(texture);
    }


    // ======================= IDENTIFICATION (Ctrl+I) =======================

    void MontrerIdentification()
    {
        StopAllCoroutines();
        if (identification != null) Destroy(identification);

        identification = new GameObject("Identification des écrans (Ctrl+I)");
        Font police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        Canvas chambre = AjouterEtiquette(identification.transform, police, ecranChambre, "CHAMBRE", "visiteur");
        Canvas corridor = AjouterEtiquette(identification.transform, police, ecranCorridor, "CORRIDOR", "locataire");
        if (ecranDebug >= 0) AjouterEtiquette(identification.transform, police, ecranDebug, "DEBUG", "panneau opérateur");

        // Les mêmes étiquettes dans les aperçus du panneau debug (ils montrent exactement les écrans des joueurs).
        MontrerDansApercu(Instantiate(chambre, identification.transform), Role.Chambre);
        MontrerDansApercu(Instantiate(corridor, identification.transform), Role.Corridor);

        StartCoroutine(RetirerApres(identification, dureeIdentification));
    }

    static Canvas AjouterEtiquette(Transform parent, Font police, int ecran, string role, string qui)
    {
        var canvasObjet = new GameObject($"Écran {ecran + 1} : {role}");
        canvasObjet.transform.SetParent(parent, false);

        var canvas = canvasObjet.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.targetDisplay = ecran;
        canvas.sortingOrder = 5000;   // par-dessus tout, même le panneau et l'écran titre

        var echelle = canvasObjet.AddComponent<CanvasScaler>();
        echelle.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        echelle.referenceResolution = new Vector2(1920f, 1080f);
        echelle.matchWidthOrHeight = 1f;

        var fondObjet = new GameObject("Fond", typeof(RectTransform));
        fondObjet.transform.SetParent(canvasObjet.transform, false);
        var fond = fondObjet.AddComponent<Image>();
        fond.color = new Color(0f, 0f, 0f, 0.75f);
        fond.raycastTarget = false;
        var zoneFond = fond.rectTransform;
        zoneFond.anchorMin = Vector2.zero;
        zoneFond.anchorMax = Vector2.one;
        zoneFond.offsetMin = Vector2.zero;
        zoneFond.offsetMax = Vector2.zero;

        var texteObjet = new GameObject("Texte", typeof(RectTransform));
        texteObjet.transform.SetParent(canvasObjet.transform, false);
        var texte = texteObjet.AddComponent<Text>();
        texte.font = police;
        texte.supportRichText = true;
        texte.text = $"<size=260><b>ÉCRAN {ecran + 1}</b></size>\n<size=120>{role}</size>\n<size=60>{qui}</size>";
        texte.fontSize = 60;
        texte.color = Color.white;
        texte.alignment = TextAnchor.MiddleCenter;
        texte.horizontalOverflow = HorizontalWrapMode.Overflow;
        texte.verticalOverflow = VerticalWrapMode.Overflow;
        texte.raycastTarget = false;
        texte.rectTransform.sizeDelta = new Vector2(1800f, 900f);
        return canvas;
    }

    static IEnumerator RetirerApres(GameObject objet, float secondes)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, secondes));
        if (objet != null) Destroy(objet);
    }
}

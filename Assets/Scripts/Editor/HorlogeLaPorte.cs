using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Menu « La Porte → Brancher l'horloge » : l'horloge de la chambre, faite dans Blender (dans Couloir.blend) :
///   Horloge_Cadre   le boîtier gris
///   Horloge_Ecran   l'écran noir : un plan (dans un creux du cadre, ou juste devant lui) ou un mince bloc
///
/// Le menu leur met des matériaux PSX (gris clair, noir), crée le matériau des chiffres (rouge, émissif),
/// et ajoute HorlogeCompteARebours sur l'écran : quand le jeu roule, ce script dessine les chiffres
/// (7 segments) et montre le temps qui reste au monstre (02:00 → 00:00).
///
/// Les matériaux sont des fichiers (Assets/Materials/Horloge) : le build garde ainsi la version « émissive » du shader.
/// Le menu ne les écrase pas s'ils existent déjà (on peut changer leurs couleurs à la main).
/// </summary>
public static class HorlogeLaPorte
{
    const string Dossier = "Assets/Materials/Horloge";
    const string CheminModele = "Assets/Materials/Key.mat";   // un matériau PSXLit du projet, sans tremblement PSX
    const string Titre = "La Porte — l'horloge";

    [MenuItem("La Porte/Brancher l'horloge")]
    public static void Brancher()
    {
        var rapport = new List<string>();
        Transform ecran = Trouver("Horloge_Ecran");
        Transform cadre = Trouver("Horloge_Cadre");
        if (ecran == null)
        {
            string message = "Pas d'horloge dans la scène.\n\n" +
                             "Dans Couloir.blend : un cube « Horloge_Cadre » et un plan (ou un mince bloc) « Horloge_Ecran » devant " +
                             "(guide, section 10, « L'horloge de la chambre »). Exporter Couloir.fbx avec le préréglage, puis refaire ce menu.";
            Debug.LogWarning("[Horloge] " + message);
            EditorUtility.DisplayDialog(Titre, message, "OK");
            return;
        }
        if (ecran.GetComponent<MeshFilter>() == null)
        {
            EditorUtility.DisplayDialog(Titre, "« Horloge_Ecran » n'a pas de maillage (MeshFilter) : vérifier l'export de Blender.", "OK");
            return;
        }

        Material modele = AssetDatabase.LoadAssetAtPath<Material>(CheminModele);
        if (!AssetDatabase.IsValidFolder(Dossier)) AssetDatabase.CreateFolder("Assets/Materials", "Horloge");

        Material matCadre = Materiau("Horloge_Cadre", modele, new Color(0.78f, 0.78f, 0.76f), Color.black, false, rapport);
        Material matEcran = Materiau("Horloge_Ecran", modele, new Color(0.015f, 0.015f, 0.015f), Color.black, false, rapport);
        Material matSegments = Materiau("Horloge_Segments", modele, new Color(1f, 0.06f, 0.04f), new Color(1.6f, 0.1f, 0.064f), true, rapport);

        if (cadre != null) Mettre(cadre, matCadre, rapport);
        else rapport.Add("• Pas de « Horloge_Cadre » : seul l'écran est branché (le devant sera trouvé avec la caméra de la chambre)");
        Mettre(ecran, matEcran, rapport);

        HorlogeCompteARebours horloge = ecran.GetComponent<HorlogeCompteARebours>();
        if (horloge == null)
        {
            horloge = Undo.AddComponent<HorlogeCompteARebours>(ecran.gameObject);
            rapport.Add("✔ HorlogeCompteARebours ajouté sur « Horloge_Ecran » (les chiffres apparaissent quand le jeu roule)");
        }
        Undo.RecordObject(horloge, "Brancher l'horloge");
        horloge.materiauSegments = matSegments;
        horloge.cadre = cadre;
        PrefabUtility.RecordPrefabInstancePropertyModifications(horloge);

        EditorSceneManager.MarkSceneDirty(ecran.gameObject.scene);
        rapport.Add(Visibilite(ecran));
        rapport.Add("Tester : Play. L'horloge montre 02:00, puis le compte à rebours quand le monstre commence ses avancées.");
        rapport.Add("Puis Ctrl+S.");

        string texte = string.Join("\n", rapport);
        Debug.Log("[Horloge] Brancher l'horloge :\n" + texte);
        EditorUtility.DisplayDialog(Titre, texte, "OK");
    }

    /// <summary>
    /// Quelle part de la largeur de l'écran de la chambre l'horloge prend (Room Camera, image 16:9).
    /// Cette caméra est un œilleton très grand angle (125° en hauteur) : au centre, tout paraît petit.
    /// </summary>
    static string Visibilite(Transform ecran)
    {
        GameObject objetCamera = GameObject.Find("Room Camera");
        Camera camera = objetCamera != null ? objetCamera.GetComponent<Camera>() : null;
        Mesh maillage = ecran.GetComponent<MeshFilter>().sharedMesh;
        if (camera == null || maillage == null) return "• Pas de « Room Camera » : impossible de mesurer si l'horloge se lit bien";

        Matrix4x4 projection = Matrix4x4.Perspective(camera.fieldOfView, 16f / 9f, camera.nearClipPlane, camera.farClipPlane)
                               * camera.worldToCameraMatrix;
        Bounds b = maillage.bounds;
        float minX = float.MaxValue, maxX = float.MinValue;
        bool derriere = false, dehors = false;
        for (int i = 0; i < 8; i++)
        {
            Vector3 signe = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
            Vector4 p = ecran.TransformPoint(b.center + Vector3.Scale(b.extents, signe));
            p.w = 1f;
            Vector4 clip = projection * p;
            if (clip.w <= 0.0001f) { derriere = true; continue; }
            float x = clip.x / clip.w, y = clip.y / clip.w;
            if (Mathf.Abs(x) > 1f || Mathf.Abs(y) > 1f) dehors = true;
            minX = Mathf.Min(minX, x);
            maxX = Mathf.Max(maxX, x);
        }
        if (derriere) return "⚠ L'horloge n'est PAS devant la caméra de la chambre : le visiteur ne la verra pas";
        float part = (maxX - minX) * 0.5f * 100f;
        string ou = dehors ? " (une partie sort de l'image)" : "";
        if (part >= 8f) return $"✔ Vue de la chambre : l'horloge fait {part:0} % de la largeur de l'écran{ou} : bien lisible";
        if (part >= 5f) return $"• Vue de la chambre : l'horloge fait {part:0} % de la largeur de l'écran{ou} : lisible, mais petite (8 % et plus, c'est mieux)";
        return $"⚠ Vue de la chambre : l'horloge fait seulement {part:0} % de la largeur de l'écran{ou} : trop petite pour lire les chiffres. " +
               "La rapprocher de la caméra ou l'agrandir dans Blender (largeur ≈ 0,55 × la distance à la caméra), puis refaire ce menu";
    }

    static Transform Trouver(string nom)
    {
        return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .FirstOrDefault(t => t.name == nom && t.gameObject.scene.IsValid());
    }

    /// <summary>Un matériau PSXLit dans Assets/Materials/Horloge, créé s'il n'existe pas (sinon gardé tel quel).</summary>
    static Material Materiau(string nom, Material modele, Color couleur, Color lueur, bool deuxFaces, List<string> rapport)
    {
        string chemin = $"{Dossier}/{nom}.mat";
        Material existant = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (existant != null) return existant;

        Shader psx = Shader.Find("PSX/PSXLit");
        Material m = modele != null ? new Material(modele) : new Material(psx);
        m.name = nom;
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        if (m.HasProperty("_EmissionTexture")) m.SetTexture("_EmissionTexture", null);
        if (m.HasProperty("_MainColor")) m.SetColor("_MainColor", couleur);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", lueur);
        if (lueur.maxColorComponent > 0.0001f) m.EnableKeyword("_EMISSION");
        else m.DisableKeyword("_EMISSION");
        if (m.HasProperty("_PrecisionGeometryOverrideMode")) m.SetFloat("_PrecisionGeometryOverrideMode", 1f);   // pas de tremblement PSX
        if (deuxFaces && m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);

        AssetDatabase.CreateAsset(m, chemin);
        rapport.Add($"✔ {chemin} créé");
        return m;
    }

    static void Mettre(Transform objet, Material materiau, List<string> rapport)
    {
        Renderer rendu = objet.GetComponent<Renderer>();
        if (rendu == null)
        {
            rapport.Add($"• « {objet.name} » n'a pas de Renderer : rien à changer");
            return;
        }
        Undo.RecordObject(rendu, "Brancher l'horloge");
        Material[] materiaux = rendu.sharedMaterials;
        for (int i = 0; i < materiaux.Length; i++) materiaux[i] = materiau;
        if (materiaux.Length == 0) materiaux = new[] { materiau };
        rendu.sharedMaterials = materiaux;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rendu);
        rapport.Add($"✔ « {objet.name} » : matériau {materiau.name}");
    }
}

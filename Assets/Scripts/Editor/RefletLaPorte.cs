using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HauntedPSX.RenderPipelines.PSX.Editor;

/// <summary>
/// Menu « La Porte → Ajouter le reflet sur la clé ».
///
/// Met un reflet sur le dessus de la clé PENDUE À SA CORDE (« Clé du concierge », CleSurCorde), avec le script
/// RefletIndice (qui suit la clé, et ne flashe que quand elle pend, visible), et le matériau Assets/Materials/Reflet.mat
/// (PSX non éclairé, additif : le noir est invisible).
/// S'il reste le reflet de l'ancienne clé du décor (« Key », cachée), il est déplacé sur la clé pendue avec ses réglages.
/// Sans clé pendue dans la scène : le reflet va sur « Key ».
///
/// Marche aussi pour un autre objet : le SÉLECTIONNER dans la Hierarchy avant de lancer le menu.
/// Annulable avec Ctrl+Z. Ensuite : déplacer l'objet du reflet à l'endroit voulu sur la clé, puis Ctrl+S.
/// </summary>
public static class RefletLaPorte
{
    const string NomCle = "Key";
    const string CheminMateriau = "Assets/Materials/Reflet.mat";

    [MenuItem("La Porte/Ajouter le reflet sur la clé")]
    static void Ajouter()
    {
        GameObject cible = Selection.activeGameObject;
        if (cible == null || cible.GetComponentInChildren<Renderer>(true) == null || cible.GetComponent<RefletIndice>() != null)
        {
            CleSurCorde pendue = Object.FindFirstObjectByType<CleSurCorde>(FindObjectsInactive.Include);
            cible = pendue != null ? pendue.gameObject : TrouverDansLaScene(NomCle);
        }

        if (cible == null)
        {
            EditorUtility.DisplayDialog("La Porte",
                $"Aucun objet « {NomCle} » dans la scène, et rien de sélectionné.\n" +
                "Sélectionnez l'objet qui doit briller dans la Hierarchy, puis refaites le menu.", "OK");
            return;
        }

        RefletIndice[] reflets = Object.FindObjectsByType<RefletIndice>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (RefletIndice existant in reflets)
        {
            if (existant.suivre == cible.transform)
            {
                Selection.activeGameObject = existant.gameObject;
                EditorUtility.DisplayDialog("La Porte",
                    $"« {cible.name} » a déjà un reflet : « {existant.name} » (sélectionné). Rien n'a été changé.", "OK");
                return;
            }
        }

        Bounds bornes = Bornes(cible);

        Undo.SetCurrentGroupName("Ajouter le reflet");
        int groupeUndo = Undo.GetCurrentGroup();

        // L'ancien reflet de la clé du décor (« Key ») : déplacé sur la clé pendue, avec ses réglages.
        RefletIndice ancien = null;
        if (cible.GetComponent<CleSurCorde>() != null)
        {
            foreach (RefletIndice existant in reflets)
            {
                if (existant.suivre != null && existant.suivre.name == NomCle) { ancien = existant; break; }
            }
        }

        GameObject objet;
        RefletIndice reflet;
        if (ancien != null)
        {
            objet = ancien.gameObject;
            reflet = ancien;
            Undo.RecordObject(objet, "Déplacer le reflet");
            Undo.RecordObject(objet.transform, "Déplacer le reflet");
            Undo.RecordObject(reflet, "Déplacer le reflet");
            objet.name = $"Reflet ({cible.name})";
        }
        else
        {
            objet = new GameObject($"Reflet ({cible.name})");
            Undo.RegisterCreatedObjectUndo(objet, "Créer le reflet");
            reflet = objet.AddComponent<RefletIndice>();
        }

        objet.transform.position = new Vector3(bornes.center.x, bornes.max.y, bornes.center.z);   // sur le dessus
        reflet.suivre = cible.transform;
        if (reflet.materiau == null) reflet.materiau = Materiau();
        EditorUtility.SetDirty(reflet);

        Undo.CollapseUndoOperations(groupeUndo);
        Selection.activeGameObject = objet;
        EditorSceneManager.MarkSceneDirty(objet.scene);

        Debug.Log($"[Reflet] ✔ « {objet.name} » {(ancien != null ? "déplacé (ancien reflet de « Key », mêmes réglages)" : "créé")} sur « {cible.name} ». " +
                  "Déplacez-le à l'endroit voulu sur l'objet (l'étoile jaune), réglez-le dans l'Inspector, puis Ctrl+S.", objet);
    }

    static GameObject TrouverDansLaScene(string nom)
    {
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == nom && t.gameObject.scene.IsValid()) return t.gameObject;
        }
        return null;
    }

    /// <summary>
    /// La boîte de l'objet dans le monde, calculée à partir de ses maillages : marche aussi pour un objet caché
    /// (la clé pendue l'est jusqu'à l'étape Fin; les Renderer cachés n'ont pas de boîte).
    /// </summary>
    static Bounds Bornes(GameObject objet)
    {
        bool trouve = false;
        Bounds bornes = new Bounds(objet.transform.position, Vector3.one * 0.1f);

        foreach (MeshFilter filtre in objet.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filtre.sharedMesh == null) continue;
            Bounds local = filtre.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 coin = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 monde = filtre.transform.TransformPoint(coin);
                if (!trouve) { bornes = new Bounds(monde, Vector3.zero); trouve = true; }
                else bornes.Encapsulate(monde);
            }
        }
        return bornes;
    }

    /// <summary>Matériau PSX non éclairé, transparent ADDITIF. S'il existe déjà, il est réutilisé tel quel.</summary>
    static Material Materiau()
    {
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriau);
        if (materiau != null) return materiau;

        materiau = new Material(Shader.Find("PSX/PSXLit"));
        materiau.SetColor("_MainColor", Color.white);
        materiau.SetFloat("_LightingMode", (float)PSXMaterialUtils.LightingMode.Unlit);
        materiau.SetFloat("_Surface", (float)PSXMaterialUtils.SurfaceType.Transparent);
        materiau.SetFloat("_Blend", (float)PSXMaterialUtils.BlendMode.Additive);
        materiau.SetFloat("_VertexColorMode", (float)PSXMaterialUtils.VertexColorMode.Disabled);
        materiau.SetFloat("_FogWeight", 0f);
        materiau.SetFloat("_AffineTextureWarpingWeight", 0f);
        PSXMaterialUtils.SetMaterialKeywords(materiau);

        AssetDatabase.CreateAsset(materiau, CheminMateriau);
        AssetDatabase.SaveAssets();
        return materiau;
    }
}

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
///
/// Menu « La Porte → Ajouter le reflet sur la clé de la chambre » : la clé sur la table (« Cle De La Scene » de
/// MonstreDirecteur, ou « Key »), sans dépendre de la sélection. Elle flashe tant qu'elle se voit, aussi dans la
/// main du monstre, et s'arrête quand il l'emporte (elle est cachée).
/// </summary>
public static class RefletLaPorte
{
    const string NomCle = "Key";
    const string NomRefletChambre = "Reflet (Clé de la chambre)";
    const string CheminMateriau = "Assets/Materials/Reflet.mat";

    [MenuItem("La Porte/Ajouter le reflet sur la clé")]
    static void Ajouter()
    {
        GameObject cible = Selection.activeGameObject;
        string refus = cible == null ? "rien n'est sélectionné dans la Hierarchy"
                     : cible.GetComponentInChildren<Renderer>(true) == null ? $"« {cible.name} » n'a aucun Renderer"
                     : cible.GetComponent<RefletIndice>() != null ? $"« {cible.name} » est déjà un reflet"
                     : null;
        if (refus != null)
        {
            CleSurCorde pendue = Object.FindFirstObjectByType<CleSurCorde>(FindObjectsInactive.Include);
            cible = pendue != null ? pendue.gameObject : TrouverDansLaScene(NomCle);
            if (cible != null)
                Debug.Log($"[Reflet] Sélection ignorée ({refus}). Le reflet vise « {cible.name} ». " +
                          "Pour la clé de la table, utiliser « La Porte → Ajouter le reflet sur la clé de la chambre ».", cible);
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

        // L'ancien reflet de la clé du décor (« Key », cachée) : déplacé sur la clé pendue, avec ses réglages.
        // Jamais celui de la clé de la chambre (affichée, celle que le monstre prend) : il reste à sa place.
        RefletIndice ancien = null;
        if (cible.GetComponent<CleSurCorde>() != null)
        {
            Transform cleChambre = CleDeLaChambre();
            foreach (RefletIndice existant in reflets)
            {
                if (existant.suivre != null && existant.suivre.name == NomCle
                    && existant.suivre != cleChambre && !existant.suivre.gameObject.activeSelf) { ancien = existant; break; }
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

    [MenuItem("La Porte/Ajouter le reflet sur la clé de la chambre")]
    static void AjouterSurLaCleDeLaChambre()
    {
        Transform cle = CleDeLaChambre();
        if (cle == null)
        {
            EditorUtility.DisplayDialog("La Porte",
                "Clé de la chambre introuvable.\n" +
                "Lancez d'abord « La Porte → Brancher le monstre » (il remplit « Cle De La Scene » sur MonstreDirecteur), " +
                "puis refaites ce menu.", "OK");
            return;
        }

        RefletIndice[] reflets = Object.FindObjectsByType<RefletIndice>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (RefletIndice existant in reflets)
        {
            if (existant.suivre == cle)
            {
                Selection.activeGameObject = existant.gameObject;
                EditorUtility.DisplayDialog("La Porte",
                    $"La clé de la chambre (« {cle.name} ») a déjà un reflet, « {existant.name} » (sélectionné). Rien n'a été changé.", "OK");
                return;
            }
        }

        Bounds bornes = Bornes(cle.gameObject);
        Vector3 dessus = new Vector3(bornes.center.x, bornes.max.y, bornes.center.z);

        // Un reflet fait pour la chambre (son nom le dit) mais branché sur une autre clé : il est réparé, mêmes réglages.
        RefletIndice aReparer = null;
        foreach (RefletIndice existant in reflets)
        {
            if (existant.name.ToLowerInvariant().Contains("chambre")) { aReparer = existant; break; }
        }

        Undo.SetCurrentGroupName("Ajouter le reflet sur la clé de la chambre");
        int groupeUndo = Undo.GetCurrentGroup();

        GameObject objet;
        RefletIndice reflet;
        string bilan;
        if (aReparer != null)
        {
            objet = aReparer.gameObject;
            reflet = aReparer;
            Undo.RecordObject(objet, "Réparer le reflet");
            Undo.RecordObject(objet.transform, "Réparer le reflet");
            Undo.RecordObject(reflet, "Réparer le reflet");
            string avant = reflet.suivre != null ? reflet.suivre.name : "rien";
            // Déjà placé sur la clé (à moins de 30 cm du dessus) : il reste là. Sinon il va sur le dessus.
            bool garde = Vector3.Distance(objet.transform.position, dessus) <= 0.3f;
            if (!garde) objet.transform.position = dessus;
            bilan = $"réparé (il suivait « {avant} »{(garde ? ", gardé à sa place" : ", mis sur le dessus de la clé")})";
        }
        else
        {
            objet = new GameObject(NomRefletChambre);
            Undo.RegisterCreatedObjectUndo(objet, "Créer le reflet");
            reflet = objet.AddComponent<RefletIndice>();
            objet.transform.position = dessus;

            // Mêmes réglages que le reflet déjà dans la scène (celui du concierge), pour que les deux clés flashent pareil.
            RefletIndice modele = reflets.Length > 0 ? reflets[0] : null;
            if (modele != null)
            {
                reflet.actif = modele.actif;
                reflet.vitesse = modele.vitesse;
                reflet.repetitions = modele.repetitions;
                reflet.intervalle = modele.intervalle;
                reflet.tailleEtoile = modele.tailleEtoile;
                reflet.couleur = modele.couleur;
                reflet.brillance = modele.brillance;
                reflet.materiau = modele.materiau;
            }
            bilan = modele != null ? $"créé (réglages copiés de « {modele.name} »)" : "créé";
        }

        objet.name = NomRefletChambre;
        reflet.suivre = cle;
        if (reflet.materiau == null) reflet.materiau = Materiau();
        EditorUtility.SetDirty(reflet);

        Undo.CollapseUndoOperations(groupeUndo);
        Selection.activeGameObject = objet;
        EditorSceneManager.MarkSceneDirty(objet.scene);

        Debug.Log($"[Reflet] ✔ « {objet.name} » {bilan} sur la clé de la chambre « {cle.name} ». " +
                  "Au besoin, déplacez l'étoile jaune sur la clé dans la vue Scene, puis Ctrl+S.", objet);
    }

    /// <summary>La clé sur la table de la chambre : « Cle De La Scene » de MonstreDirecteur, sinon « Key » (pas la clé pendue).</summary>
    static Transform CleDeLaChambre()
    {
        MonstreDirecteur monstre = Object.FindFirstObjectByType<MonstreDirecteur>(FindObjectsInactive.Include);
        if (monstre != null && monstre.cleDeLaScene != null) return monstre.cleDeLaScene;

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == NomCle && t.gameObject.scene.IsValid() && t.GetComponent<CleSurCorde>() == null) return t;
        }
        return null;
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

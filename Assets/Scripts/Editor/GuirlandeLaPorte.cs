using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HauntedPSX.RenderPipelines.PSX.Editor;

/// <summary>
/// Menu « La Porte → Faire la guirlande ».
///
/// Transforme un fil (FilElectrique) en guirlande : ajoute le script Guirlande (les ampoules, réparties sur le fil),
/// crée le matériau du verre (Assets/Materials/Guirlande verre.mat, PSX non éclairé : la couleur vient du script),
/// et branche la guirlande sur l'étape « 1 - Énigme des couleurs ».
///
/// Le fil visé : celui SÉLECTIONNÉ dans la Hierarchy, sinon le seul fil de la scène.
/// Annulable avec Ctrl+Z. Ensuite : régler le nombre d'ampoules sur le script Guirlande, puis Ctrl+S.
/// </summary>
public static class GuirlandeLaPorte
{
    const string NomObjet = "Guirlande";
    const string CheminVerre = "Assets/Materials/Guirlande verre.mat";

    [MenuItem("La Porte/Faire la guirlande")]
    static void Faire()
    {
        FilElectrique fil = FilVise(out string probleme);
        if (fil == null)
        {
            EditorUtility.DisplayDialog("La Porte", probleme, "OK");
            return;
        }

        Guirlande existante = fil.GetComponent<Guirlande>();
        Undo.SetCurrentGroupName("Faire la guirlande");
        int groupeUndo = Undo.GetCurrentGroup();

        Guirlande guirlande = existante != null ? existante : Undo.AddComponent<Guirlande>(fil.gameObject);
        Undo.RecordObject(guirlande, "Faire la guirlande");
        if (guirlande.materiauVerre == null) guirlande.materiauVerre = Verre();
        EditorUtility.SetDirty(guirlande);

        string ancienNom = fil.gameObject.name;
        if (ancienNom != NomObjet)
        {
            Undo.RecordObject(fil.gameObject, "Faire la guirlande");
            fil.gameObject.name = NomObjet;
        }

        string branchement = "⚠ Étape EtapeEnigmeCouleurs introuvable : la guirlande ne réagira pas aux couleurs.";
        EtapeEnigmeCouleurs etape = Object.FindFirstObjectByType<EtapeEnigmeCouleurs>(FindObjectsInactive.Include);
        if (etape != null)
        {
            Undo.RecordObject(etape, "Faire la guirlande");
            etape.guirlande = guirlande;
            EditorUtility.SetDirty(etape);
            branchement = $"✔ Branchée sur « {etape.name} ».";
        }

        Undo.CollapseUndoOperations(groupeUndo);
        EditorSceneManager.MarkSceneDirty(fil.gameObject.scene);
        Selection.activeGameObject = fil.gameObject;

        Debug.Log($"[Guirlande] ✔ « {ancienNom} » {(existante != null ? "était déjà une guirlande (mise à jour)" : "est maintenant une guirlande")} " +
                  $"({guirlande.nombreAmpoules} ampoules). {branchement} " +
                  "Réglez « Nombre Ampoules » sur le script Guirlande, cochez « Apercu Allumees » pour voir les couleurs hors Play, puis Ctrl+S.",
                  fil.gameObject);
    }

    /// <summary>Le fil sélectionné, sinon le seul fil de la scène.</summary>
    static FilElectrique FilVise(out string probleme)
    {
        probleme = null;
        GameObject selection = Selection.activeGameObject;
        if (selection != null)
        {
            FilElectrique choisi = selection.GetComponentInParent<FilElectrique>(true);
            if (choisi != null) return choisi;
        }

        FilElectrique[] fils = Object.FindObjectsByType<FilElectrique>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (fils.Length == 1) return fils[0];

        probleme = fils.Length == 0
            ? "Aucun fil (FilElectrique) dans la scène.\nLancez d'abord « La Porte → Brancher le fil de la lampe », placez ses points, puis refaites ce menu."
            : $"Il y a {fils.Length} fils dans la scène. Sélectionnez celui qui doit devenir la guirlande dans la Hierarchy, puis refaites ce menu.";
        return null;
    }

    /// <summary>Le verre : PSX non éclairé, opaque. Sa couleur (_MainColor) est réglée ampoule par ampoule par Guirlande.</summary>
    static Material Verre()
    {
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(CheminVerre);
        if (materiau != null) return materiau;

        materiau = new Material(Shader.Find("PSX/PSXLit"));
        materiau.SetColor("_MainColor", Color.white);
        materiau.SetFloat("_LightingMode", (float)PSXMaterialUtils.LightingMode.Unlit);
        materiau.SetFloat("_Surface", (float)PSXMaterialUtils.SurfaceType.Opaque);
        materiau.SetFloat("_VertexColorMode", (float)PSXMaterialUtils.VertexColorMode.Disabled);
        materiau.SetFloat("_FogWeight", 0f);   // reste vive au fond de la pièce
        PSXMaterialUtils.SetMaterialKeywords(materiau);

        AssetDatabase.CreateAsset(materiau, CheminVerre);
        AssetDatabase.SaveAssets();
        return materiau;
    }
}

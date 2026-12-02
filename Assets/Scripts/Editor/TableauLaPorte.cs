using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu « La Porte → Tableau phosphorescent ».
///
/// Crée l'objet « Tableau phosphorescent » (LueurDansLeNoir) qui commande Assets/Materials/Cadre.mat :
/// le tableau brille seulement dans le noir (texture Lamp-hint_Emission : la lampe, la flèche, les plafonniers),
/// et pas du tout quand une lumière l'éclaire.
/// Déjà là : le menu le sélectionne seulement. Annulable avec Ctrl+Z. Ensuite : Ctrl+S.
/// </summary>
public static class TableauLaPorte
{
    const string CheminMateriau = "Assets/Materials/Cadre.mat";

    [MenuItem("La Porte/Tableau phosphorescent")]
    static void Ajouter()
    {
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriau);
        if (materiau == null)
        {
            EditorUtility.DisplayDialog("La Porte", $"« {CheminMateriau} » introuvable.", "OK");
            return;
        }

        foreach (LueurDansLeNoir existant in Object.FindObjectsByType<LueurDansLeNoir>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (existant.materiau != materiau) continue;
            Selection.activeGameObject = existant.gameObject;
            EditorUtility.DisplayDialog("La Porte", $"Le tableau a déjà sa lueur : « {existant.name} » (sélectionné).", "OK");
            return;
        }

        var objet = new GameObject("Tableau phosphorescent");
        Undo.RegisterCreatedObjectUndo(objet, "Tableau phosphorescent");
        LueurDansLeNoir lueur = objet.AddComponent<LueurDansLeNoir>();
        lueur.materiau = materiau;

        Selection.activeGameObject = objet;
        EditorSceneManager.MarkSceneDirty(objet.scene);
        Debug.Log("[Lueur] ✔ « Tableau phosphorescent » créé : le tableau brille seulement dans le noir. " +
                  "En Play, régler Seuil Noir / Seuil Eclaire avec « Lumiere Mesuree », puis Ctrl+S.", objet);
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Menu « La Porte → Build Mac (Téléchargements) » : fait le build Mac en un clic, sans fenêtre « Enregistrer sous ».
///
///   Où : ~/Downloads/La-Porte-Build/La Porte.app (remplacé à chaque build).
///   Quoi : les scènes cochées dans Build Profiles → Scene List, pour la plateforme active (macOS).
///
/// À la fin, le Finder s'ouvre sur l'app. Le résultat (réussi ou erreurs) est écrit dans la Console.
/// </summary>
public static class BuildLaPorte
{
    const string NomApp = "La Porte.app";

    static string Dossier => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "La-Porte-Build");

    [MenuItem("La Porte/Build Mac (Téléchargements)")]
    public static void BuildMac()
    {
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("Build La Porte", "Aucune scène cochée dans Build Profiles → Scene List.", "OK");
            return;
        }

        Directory.CreateDirectory(Dossier);
        string chemin = Path.Combine(Dossier, NomApp);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = chemin,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None,
        };

        Debug.Log($"[Build] Build Mac de {string.Join(", ", scenes)} → {chemin}");
        BuildReport rapport = BuildPipeline.BuildPlayer(options);
        BuildSummary resume = rapport.summary;

        if (resume.result == BuildResult.Succeeded)
        {
            Debug.Log($"[Build] RÉUSSI en {resume.totalTime.TotalSeconds:0} s · {resume.totalSize / (1024f * 1024f):0} Mo → {chemin}");
            EditorUtility.RevealInFinder(chemin);
        }
        else
        {
            Debug.LogError($"[Build] {resume.result} : {resume.totalErrors} erreur(s). Voir les messages rouges juste au-dessus dans la Console.");
        }
    }
}

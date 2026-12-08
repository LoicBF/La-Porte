using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HauntedPSX.RenderPipelines.PSX.Editor;

/// <summary>
/// Menu « La Porte → Brancher le fil de la lampe ».
///
/// Crée « Fil de la lampe » (script FilElectrique) : un fil électrique de la prise (« Outlet ») au pied de la lampe sur pied.
///   - la fiche est enfoncée dans la prise du BAS;
///   - le fil tombe le long du mur (devant la plinthe), puis fait une petite courbe sur le plancher jusqu'au pied de la lampe;
///   - le bout du fil est un enfant de la lampe : il suit la lampe quand elle tremble (heurtoir);
///   - matériau Assets/Materials/Fil.mat (PSX, presque noir). Pour changer la couleur : son Main Color.
///
/// S'il y a déjà un fil, le menu propose de le refaire (le trajet est recalculé, ex. après avoir déplacé la lampe).
/// Annulable avec Ctrl+Z. Ensuite : déplacer les points si besoin, puis Ctrl+S.
/// </summary>
public static class FilLaPorte
{
    const string NomFil = "Fil de la lampe";
    const string NomFiche = "Fiche (dans la prise)";
    const string NomBout = "Bout du fil (dans le pied de la lampe)";
    const string NomPrise = "Outlet";
    const string NomLampe = "Lamp";
    const string CheminMateriau = "Assets/Materials/Fil.mat";
    static readonly Color CouleurFil = new Color(0.09f, 0.085f, 0.08f);

    /// <summary>La fiche va dans la prise du BAS : à 17 % de la hauteur de la plaque sous son centre.</summary>
    const float PriseDuBas = 0.17f;

    /// <summary>Le fil tombe à 4 mm devant la fiche : assez loin du mur pour passer devant la plinthe.</summary>
    const float DevantLaFiche = 0.004f;

    /// <summary>Quand le fil touche le plancher, il s'éloigne du mur de 3 cm.</summary>
    const float SurLePlancher = 0.03f;

    /// <summary>Sur le plancher, le fil arrive au pied de la lampe à 3 cm de son bord, puis entre dedans.</summary>
    const float AvantLePied = 0.03f;


    [MenuItem("La Porte/Brancher le fil de la lampe")]
    static void Brancher()
    {
        FilElectrique ancien = FilDeLaLampe();   // jamais la guirlande (un fil avec le script Guirlande)
        if (ancien != null && !EditorUtility.DisplayDialog("La Porte",
                $"La scène a déjà un fil (« {ancien.name} »).\n\n" +
                "Le refaire ? Son trajet sera recalculé : si vous avez déplacé ses points, ces changements seront perdus.",
                "Refaire le fil", "Annuler"))
        {
            return;
        }

        if (!BornesDe(NomPrise, out Bounds prise))
        {
            EditorUtility.DisplayDialog("La Porte", $"Prise « {NomPrise} » introuvable dans la scène. Rien n'a été changé.", "OK");
            return;
        }

        Renderer lampe = RenduDeLaLampe(out Transform ancre);
        if (lampe == null)
        {
            EditorUtility.DisplayDialog("La Porte",
                $"Lampe introuvable (ni script LampeSurPied, ni objet « {NomLampe} » avec un modèle). Rien n'a été changé.", "OK");
            return;
        }

        List<string> avertissements = new List<string>();
        List<Vector3> pied = PiedDeLaLampe(lampe, out Vector3 centrePied);
        float plancher = centrePied.y;

        Undo.SetCurrentGroupName("Brancher le fil de la lampe");
        int groupeUndo = Undo.GetCurrentGroup();

        if (ancien != null) Effacer(ancien);
        foreach (Transform vieux in ancre.GetComponentsInChildren<Transform>(true))
        {
            if (vieux != null && vieux.name == NomBout) Undo.DestroyObjectImmediate(vieux.gameObject);
        }

        GameObject objet = new GameObject(NomFil, typeof(MeshFilter), typeof(MeshRenderer));
        objet.GetComponent<MeshRenderer>().sharedMaterial = Materiau(lampe);
        FilElectrique fil = objet.AddComponent<FilElectrique>();
        float rayon = fil.rayon;

        // La prise : sa face avant (son axe le plus mince, du côté de la lampe), et la prise du bas.
        Vector3 axe = prise.size.x < prise.size.z ? Vector3.right : Vector3.forward;
        if (Vector3.Dot(Horizontal(centrePied - prise.center), axe) < 0f) axe = -axe;
        Vector3 face = prise.center + axe * Vector3.Dot(prise.extents, Abs(axe));
        Vector3 douille = face - Vector3.up * (PriseDuBas * prise.size.y);

        // Le fil tombe tout droit devant la fiche, jusqu'à 7 cm du plancher...
        Vector3 devant = douille + axe * (fil.tailleFiche.z + DevantLaFiche);
        List<Vector3> trajet = new List<Vector3>();
        float haut = Mathf.Max(douille.y - 0.07f, plancher + 0.09f);
        trajet.Add(Hauteur(devant, haut));
        if (haut - (plancher + 0.07f) > 0.03f) trajet.Add(Hauteur(devant, plancher + 0.07f));

        // ... se couche sur le plancher en s'écartant un peu du mur...
        Vector3 atterrissage = Hauteur(devant + axe * SurLePlancher, plancher + rayon + 0.002f);
        trajet.Add(atterrissage);

        // ... et va au pied de la lampe, du côté de la prise.
        Vector3 versPrise = Horizontal(atterrissage - centrePied);
        Vector3 direction = versPrise.sqrMagnitude > 1e-6f ? versPrise.normalized : axe;
        float rayonPied = Support(pied, centrePied, direction);
        if (versPrise.magnitude < rayonPied + 0.01f)
        {
            avertissements.Add("⚠ La lampe est collée sur la prise : le fil passe peut-être dans son pied. Vérifiez les points.");
        }

        Vector3 auPied = Hauteur(centrePied + direction * (rayonPied + AvantLePied), plancher + rayon);
        Vector3 bout = Hauteur(centrePied + direction * (rayonPied * 0.75f), plancher + 0.015f);

        // Une petite courbe sur le plancher (un vrai fil n'est jamais tendu), du côté opposé au mur.
        Vector3 surLePlancher = Horizontal(auPied - atterrissage);
        if (surLePlancher.magnitude > 0.06f)
        {
            Vector3 cote = Vector3.Cross(Vector3.up, surLePlancher.normalized);
            if (Vector3.Dot(cote, axe) < 0f) cote = -cote;
            Vector3 courbe = (atterrissage + auPied) * 0.5f + cote * Mathf.Min(0.04f, surLePlancher.magnitude * 0.4f);

            Vector3 depuisLePied = Horizontal(courbe - centrePied);
            float minimum = Support(pied, centrePied, depuisLePied.normalized) + 0.02f;
            if (depuisLePied.magnitude < minimum) courbe = centrePied + depuisLePied.normalized * minimum;
            trajet.Add(Hauteur(courbe, plancher + rayon));
        }
        trajet.Add(auPied);

        // Les points : la fiche, le trajet (enfants du fil), puis le bout (enfant de la lampe : il suit quand elle tremble).
        List<Transform> points = new List<Transform>();
        points.Add(Enfant(objet.transform, NomFiche, douille, Quaternion.LookRotation(axe, Vector3.up)));
        for (int i = 0; i < trajet.Count; i++)
        {
            points.Add(Enfant(objet.transform, $"Point {i + 1}", trajet[i], Quaternion.identity));
        }
        Transform boutDuFil = Enfant(ancre, NomBout, bout, Quaternion.LookRotation(-direction, Vector3.up));
        points.Add(boutDuFil);

        fil.points = points.ToArray();
        fil.Construire();

        Undo.RegisterCreatedObjectUndo(objet, "Créer le fil");
        Undo.RegisterCreatedObjectUndo(boutDuFil.gameObject, "Créer le bout du fil");
        Undo.CollapseUndoOperations(groupeUndo);

        EditorSceneManager.MarkSceneDirty(objet.scene);
        Selection.activeGameObject = objet;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();

        string rapport = $"✔ Fil branché : la fiche est dans la prise du bas de « {NomPrise} », le bout entre dans le pied de « {lampe.name} » " +
                         $"({trajet.Count} points entre les deux).";
        if (avertissements.Count > 0) rapport += "\n" + string.Join("\n", avertissements);

        EditorUtility.DisplayDialog("La Porte — fil branché",
            rapport + "\n\n" +
            $"Changer le trajet : sélectionner « Point 1 », « Point 2 »... (enfants de « {NomFil} ») et les déplacer. Le fil suit.\n" +
            $"Le bout est un enfant de la lampe : il suit la lampe quand elle tremble.\n" +
            $"Épaisseur : « Rayon » sur « {NomFil} ». Couleur : Main Color de {CheminMateriau}.\n\n" +
            "Sauvegardez la scène (Ctrl+S).", "OK");
    }


    // ---------- La lampe ----------

    /// <summary>
    /// Le modèle de la lampe (celui de LampeSurPied, sinon l'objet « Lamp »),
    /// et l'objet qui bouge quand elle tremble (son Animator) : le bout du fil y sera accroché.
    /// </summary>
    static Renderer RenduDeLaLampe(out Transform ancre)
    {
        ancre = null;
        Renderer rendu = null;

        LampeSurPied lampe = Object.FindFirstObjectByType<LampeSurPied>(FindObjectsInactive.Include);
        if (lampe != null && lampe.lumiere != null)
        {
            rendu = lampe.lumiere.GetComponentInParent<Renderer>(true);
            Animator animateur = lampe.animateur != null ? lampe.animateur : lampe.lumiere.GetComponentInParent<Animator>(true);
            if (animateur != null) ancre = animateur.transform;
        }

        if (rendu == null)
        {
            foreach (Transform objet in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (objet.name == NomLampe && objet.TryGetComponent(out Renderer trouve))
                {
                    rendu = trouve;
                    break;
                }
            }
        }

        if (rendu != null && ancre == null) ancre = rendu.transform;
        return rendu;
    }

    /// <summary>Les sommets du bas de la lampe (à 1 cm du plancher ou moins), dans le monde, et leur centre (au plancher).</summary>
    static List<Vector3> PiedDeLaLampe(Renderer lampe, out Vector3 centre)
    {
        List<Vector3> pied = new List<Vector3>();

        Mesh maillage = null;
        if (lampe is SkinnedMeshRenderer peau) maillage = peau.sharedMesh;
        else if (lampe.TryGetComponent(out MeshFilter filtre)) maillage = filtre.sharedMesh;

        if (maillage != null)
        {
            Vector3[] sommets = maillage.vertices;
            float bas = float.MaxValue;
            for (int i = 0; i < sommets.Length; i++)
            {
                sommets[i] = lampe.transform.TransformPoint(sommets[i]);
                bas = Mathf.Min(bas, sommets[i].y);
            }
            foreach (Vector3 sommet in sommets)
            {
                if (sommet.y < bas + 0.01f) pied.Add(sommet);
            }
        }

        if (pied.Count == 0)
        {
            Bounds bornes = lampe.bounds;
            Vector3 min = bornes.min;
            Vector3 max = bornes.max;
            pied.Add(new Vector3(min.x, min.y, min.z));
            pied.Add(new Vector3(max.x, min.y, min.z));
            pied.Add(new Vector3(min.x, min.y, max.z));
            pied.Add(new Vector3(max.x, min.y, max.z));
        }

        centre = Vector3.zero;
        float plancher = float.MaxValue;
        foreach (Vector3 sommet in pied)
        {
            centre += sommet;
            plancher = Mathf.Min(plancher, sommet.y);
        }
        centre /= pied.Count;
        centre.y = plancher;
        return pied;
    }

    /// <summary>Jusqu'où va le pied de la lampe dans cette direction (sur le plancher), depuis son centre.</summary>
    static float Support(List<Vector3> pied, Vector3 centre, Vector3 direction)
    {
        float plusLoin = 0f;
        foreach (Vector3 sommet in pied)
        {
            plusLoin = Mathf.Max(plusLoin, Vector3.Dot(Horizontal(sommet - centre), direction));
        }
        return plusLoin;
    }


    // ---------- Création ----------

    static Transform Enfant(Transform parent, string nom, Vector3 position, Quaternion rotation)
    {
        GameObject objet = new GameObject(nom);
        objet.transform.SetParent(parent, false);
        objet.transform.SetPositionAndRotation(position, rotation);
        return objet.transform;
    }

    /// <summary>Le fil de la lampe : un FilElectrique qui n'est PAS la guirlande. Null s'il n'y en a pas.</summary>
    public static FilElectrique FilDeLaLampe()
    {
        foreach (FilElectrique fil in Object.FindObjectsByType<FilElectrique>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (fil.GetComponent<Guirlande>() == null) return fil;
        }
        return null;
    }

    /// <summary>Enlève l'ancien fil et son bout (accroché à la lampe).</summary>
    static void Effacer(FilElectrique ancien)
    {
        if (ancien.points != null)
        {
            foreach (Transform point in ancien.points)
            {
                if (point != null && point.name == NomBout && !point.IsChildOf(ancien.transform))
                {
                    Undo.DestroyObjectImmediate(point.gameObject);
                }
            }
        }
        Undo.DestroyObjectImmediate(ancien.gameObject);
    }

    /// <summary>
    /// Matériau PSX presque noir, sans texture, éclairé comme le reste de la pièce.
    /// S'il existe déjà, il est réutilisé tel quel (vos réglages sont gardés).
    /// </summary>
    static Material Materiau(Renderer lampe)
    {
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriau);
        if (materiau != null) return materiau;

        Shader shader = Shader.Find("PSX/PSXLit");
        if (shader == null && lampe.sharedMaterial != null) shader = lampe.sharedMaterial.shader;
        if (shader == null) return null;

        materiau = new Material(shader);
        materiau.SetColor("_MainColor", CouleurFil);
        PSXMaterialUtils.SetMaterialKeywords(materiau);

        AssetDatabase.CreateAsset(materiau, CheminMateriau);
        AssetDatabase.SaveAssets();
        return materiau;
    }


    // ---------- Outils ----------

    /// <summary>Les bornes (dans le monde) de tous les Renderers de l'objet nommé ainsi.</summary>
    static bool BornesDe(string nom, out Bounds bornes)
    {
        bornes = default;

        foreach (Transform objet in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (objet.name != nom) continue;

            bool trouve = false;
            foreach (Renderer rendu in objet.GetComponentsInChildren<Renderer>())
            {
                if (rendu is ParticleSystemRenderer) continue;   // les étincelles de la prise
                if (!trouve) { bornes = rendu.bounds; trouve = true; }
                else bornes.Encapsulate(rendu.bounds);
            }
            if (trouve) return true;
        }
        return false;
    }

    static Vector3 Horizontal(Vector3 v) => new Vector3(v.x, 0f, v.z);

    static Vector3 Hauteur(Vector3 v, float y) => new Vector3(v.x, y, v.z);

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}

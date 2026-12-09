using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Menu « La Porte → Brancher le monstre » : branche la livraison de Loïc SANS la modifier.
///
///   Assets/Model/Monstre.fbx               le monstre, son squelette et toutes ses animations
///   Assets/Model/Monstre_animations.json   la liste des animations (boucles, marqueurs) écrite par son script d'export
///   Assets/Textures/Monstre.png            (optionnel) la texture du monstre; sans elle, il est gris
///
/// Ce menu :
///   1. règle l'import du FBX à partir du JSON (Generic, pas de root motion, une animation par action de Blender,
///      boucles, marqueurs → Animation Events « Marqueur »), avec Monstre.mat et Key.mat (la clé);
///   2. crée Assets/Animation/Monstre/Monstre.controller (un état par animation : MonstreAnime les joue par leur nom);
///   3. crée dans la scène (si ce n'est pas déjà fait) :
///        Monstre                      MonstreDirecteur (intro, avancées, victoire, jumpscare) + PorteQuiSouvre
///        ├── Monstre (couloir)        le FBX à (0, 0, 0) : ses animations le placent elles-mêmes (caché au départ)
///        │     └── ses sons           pas, intro, marqueurs : des AudioSources SUR lui (SonDuMonstre : elles suivent
///        │                            son bassin, le volume baisse quand il s'éloigne de l'œilleton), dans sa pièce (SortieSon)
///        ├── Monstre (chambre)        idem (+ la prise de la clé)
///        └── Jumpscare (boîte noire)  loin du décor (X = -20) : le monstre (ses sons à plein volume), 2 caméras (une par écran),
///                                     une lumière, la boîte
///   4. trouve la porte de la chambre (« Door ») et sa charnière : elle s'ouvre pendant le noir de l'intro.
///
/// On peut le refaire sans danger (ex. nouvelle livraison de Loïc) : les réglages faits à la main sur
/// « Monstre → MonstreDirecteur » sont gardés, rien n'est déplacé.
/// </summary>
public static class MonstreLaPorte
{
    const string CheminFbx = "Assets/Model/Monstre.fbx";
    const string CheminJson = "Assets/Model/Monstre_animations.json";
    const string CheminTexture = "Assets/Textures/Monstre.png";
    const string CheminMateriau = "Assets/Materials/Monstre.mat";
    const string CheminMateriauNoir = "Assets/Materials/Jumpscare_Noir.mat";
    const string CheminMateriauCle = "Assets/Materials/Key.mat";
    const string DossierAnimation = "Assets/Animation/Monstre";
    const string CheminControleur = DossierAnimation + "/Monstre.controller";
    const string DossierSons = "Assets/Audio";
    const string EtatCache = "(caché)";

    const string NomGroupe = "Monstre";
    const string NomCouloir = "Monstre (couloir)";
    const string NomChambre = "Monstre (chambre)";
    const string NomSons = "Sons du monstre";
    const string NomJumpscare = "Jumpscare (boîte noire)";
    const string NomMonstreJumpscare = "Monstre (jumpscare)";

    // Le jumpscare de Loïc (notes de livraison et fichier Blender), en coordonnées Unity.
    static readonly Vector3 CentreBoite = new Vector3(-20f, 2f, 0f);
    static readonly Vector3 TailleBoite = new Vector3(6f, 4f, 6f);
    static readonly Vector3 PositionCameraJumpscare = new Vector3(-20f, 1.6f, 2f);
    static readonly Vector3 PositionLumiereJumpscare = new Vector3(-20f, 1.9f, 2.6f);
    const float AngleCameraJumpscare = 90f;   // vertical : celui de CAM_Jumpscare dans le fichier de Loïc

    const string Annuler = "Brancher le monstre";

    // ---------- Le JSON de Loïc (seulement ce dont on a besoin) ----------

    [Serializable] class Marqueur { public string nom; public float frame; public float temps_s; }

    [Serializable]
    class ClipJson
    {
        public string nom;
        public string clip_fbx;
        public bool boucle;
        public float duree_s;
        public Marqueur[] marqueurs;
    }

    [Serializable] class Livraison { public int contrat; public float fps; public string armature; public ClipJson[] clips; }


    [MenuItem("La Porte/Brancher le monstre")]
    public static void Brancher()
    {
        AssetDatabase.Refresh();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(CheminFbx) == null)
        {
            Message($"« {CheminFbx} » introuvable.\n\nCopier la livraison de Loïc : Monstre.fbx et Monstre_animations.json dans Assets/Model.");
            return;
        }
        TextAsset texteJson = AssetDatabase.LoadAssetAtPath<TextAsset>(CheminJson);
        if (texteJson == null)
        {
            Message($"« {CheminJson} » introuvable.\n\nIl est créé par le script d'export de Loïc, à côté de Monstre.fbx : le copier dans Assets/Model.");
            return;
        }
        Livraison livraison = JsonUtility.FromJson<Livraison>(texteJson.text);
        if (livraison == null || livraison.clips == null || livraison.clips.Length == 0)
        {
            Message("Monstre_animations.json ne contient aucune animation.");
            return;
        }

        List<string> rapport = new List<string>();

        // --- 1. Matériaux, puis l'import du FBX ---
        Material materiau = MateriauMonstre(rapport);
        Material materiauCle = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriauCle);
        Material materiauNoir = MateriauNoir();
        if (!RegleImport(livraison, materiau, materiauCle, rapport)) { Message(string.Join("\n", rapport)); return; }

        // --- 2. Animator Controller ---
        List<AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(CheminFbx).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToList();
        AnimatorController controleur = CreerControleur(clips, rapport);
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(CheminFbx).OfType<Avatar>().FirstOrDefault();

        // --- 3. La scène ---
        Undo.SetCurrentGroupName(Annuler);
        int groupeUndo = Undo.GetCurrentGroup();

        Transform groupe = TetesLaPorte.TrouverDansLaScene(NomGroupe);
        if (groupe == null || groupe.GetComponent<MonstreDirecteur>() == null && groupe.parent != null)
        {
            GameObject nouveau = new GameObject(NomGroupe);
            Undo.RegisterCreatedObjectUndo(nouveau, Annuler);
            groupe = nouveau.transform;
            rapport.Add($"✔ « {NomGroupe} » ajouté à la scène");
        }
        MonstreDirecteur directeur = Composant<MonstreDirecteur>(groupe.gameObject);
        Undo.RecordObject(directeur, Annuler);

        // Tous ses sons sortent de LUI : une AudioSource sur chaque monstre, qui suit son bassin (SonDuMonstre).
        // Les anciennes, rangées dans « Sons du monstre » (immobiles, au centre de la scène), sont déplacées sur lui
        // (leurs réglages, ex. le Volume du SortieSon, sont gardés).
        ancienGroupeSons = groupe.Find(NomSons);
        sonsDeplaces = 0;
        AudioEvent pas = AudioEventPas(rapport);

        MonstreAnime couloir = Instance(groupe, NomCouloir, controleur, avatar, pas, "Pas (corridor)", Espace.Corridor, false, rapport);
        MonstreAnime chambre = Instance(groupe, NomChambre, controleur, avatar, pas, "Pas (chambre)", Espace.Chambre, false, rapport);

        GameObject jumpscare = CreerJumpscare(groupe, materiauNoir, out Camera[] cameras, rapport);
        // Le jumpscare : plein volume (il surgit droit sur la caméra, ça doit frapper fort).
        MonstreAnime monstreJumpscare = Instance(jumpscare.transform, NomMonstreJumpscare, controleur, avatar, pas,
            "Pas (jumpscare)", Espace.LesDeux, true, rapport);

        directeur.monstreCouloir = couloir;
        directeur.monstreChambre = chambre;
        directeur.monstreJumpscare = monstreJumpscare;
        directeur.decorJumpscare = jumpscare;
        directeur.camerasJumpscare = cameras;
        directeur.sonIntroCouloir = SourceSur(couloir, "Intro (corridor)", SonParNom("intro-monstre-corridor", rapport), Espace.Corridor, false);
        directeur.sonIntroChambre = SourceSur(chambre, "Intro (chambre)", SonParNom("intro-monstre-chambre", rapport), Espace.Chambre, false);
        directeur.porteChambre = BrancherPorte(groupe.gameObject, rapport);

        // Les marqueurs son_xxx de chaque monstre → le fichier « xxx » dans Assets/Audio, sur ce monstre.
        HashSet<string> noms = new HashSet<string>(livraison.clips.Select(c => c.nom));
        BrancherMarqueurs(couloir, ClipsDuCouloir(directeur), livraison, Espace.Corridor, "corridor", false, rapport);
        BrancherMarqueurs(chambre, ClipsDeLaChambre(directeur), livraison, Espace.Chambre, "chambre", false, rapport);
        AudioSource[] sonsJumpscare = BrancherMarqueurs(monstreJumpscare, new[] { directeur.clipJumpscare }, livraison,
            Espace.LesDeux, "jumpscare", true, rapport);
        directeur.sonJumpscare = sonsJumpscare.FirstOrDefault();
        couloir.jouerLesPas = directeur.pasDesMarqueursDeLoic;
        chambre.jouerLesPas = directeur.pasDesMarqueursDeLoic;
        BrancherCle(directeur, rapport);
        EditorUtility.SetDirty(directeur);
        RangerLAncienGroupeDeSons(rapport);

        VerifierNoms(directeur, noms, rapport);

        Undo.CollapseUndoOperations(groupeUndo);
        EditorSceneManager.MarkSceneDirty(groupe.gameObject.scene);
        Selection.activeGameObject = groupe.gameObject;

        rapport.Add("");
        rapport.Add($"{livraison.clips.Length} animations de Loïc branchées. Ctrl+S pour garder la scène.");
        rapport.Add("Tester : Play, Ctrl+N (passer l'écran titre), regarder les deux écrans. Ctrl+M : le monstre avance, Ctrl+J : jumpscare.");
        Message(string.Join("\n", rapport));
    }

    // ---------------------------------------------------------------- Import

    static bool RegleImport(Livraison livraison, Material materiau, Material materiauCle, List<string> rapport)
    {
        ModelImporter import = (ModelImporter)AssetImporter.GetAtPath(CheminFbx);
        import.globalScale = 1f;
        import.useFileScale = true;
        import.bakeAxisConversion = false;   // comme Couloir.fbx : le monstre tombe pile dans le décor
        import.importBlendShapes = false;
        import.importCameras = false;
        import.importLights = false;
        import.animationType = ModelImporterAnimationType.Generic;
        import.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        import.motionNodeName = "";          // pas de root motion : chaque animation place le monstre elle-même
        import.optimizeGameObjects = false;
        import.importAnimation = true;
        import.animationCompression = ModelImporterAnimationCompression.Off;   // précision : les clés devant l'œilleton
        import.resampleCurves = true;

        import.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        import.materialLocation = ModelImporterMaterialLocation.InPrefab;
        if (materiau != null) import.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Monstre"), materiau);
        if (materiauCle != null) import.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Key"), materiauCle);

        ModelImporterClipAnimation[] prises = import.defaultClipAnimations;
        if (prises.Length == 0)
        {
            rapport.Add("✘ Monstre.fbx ne contient aucune animation (vérifier l'export de Loïc).");
            return false;
        }

        // Ce qui a été fait à la main dans l'import est GARDÉ :
        //   - les Animation Events ajoutés (ex. des pas « Pas », comme pour le concierge);
        //   - les marqueurs de Loïc DÉPLACÉS (ex. les pas de Debut_Piece remis sur ses pieds). Pour le savoir, le menu
        //     retient dans l'import (userData) les marqueurs qu'il a écrits la dernière fois.
        // Les marqueurs que personne n'a touchés sont refaits à partir du JSON (ils suivent les livraisons de Loïc).
        Dictionary<string, AnimationEvent[]> aLaMain = new Dictionary<string, AnimationEvent[]>();
        Dictionary<string, AnimationEvent[]> marqueursActuels = new Dictionary<string, AnimationEvent[]>();
        foreach (ModelImporterClipAnimation ancienne in import.clipAnimations)
        {
            AnimationEvent[] tous = ancienne.events ?? new AnimationEvent[0];
            AnimationEvent[] garder = tous.Where(e => e.functionName != nameof(MonstreAnime.Marqueur)).ToArray();
            if (garder.Length > 0) aLaMain[ancienne.name] = garder;
            marqueursActuels[ancienne.name] = tous.Where(e => e.functionName == nameof(MonstreAnime.Marqueur)).ToArray();
        }
        Dictionary<string, string> ecritsLaDerniereFois = LireSignatures(import.userData);
        Dictionary<string, string> ecritsCetteFois = new Dictionary<string, string>();

        List<ModelImporterClipAnimation> clips = new List<ModelImporterClipAnimation>();
        foreach (ClipJson c in livraison.clips)
        {
            ModelImporterClipAnimation prise = prises.FirstOrDefault(p => p.takeName == c.clip_fbx)
                                              ?? prises.FirstOrDefault(p => p.takeName.EndsWith("|" + c.nom));
            if (prise == null)
            {
                rapport.Add($"✘ « {c.nom} » est dans le JSON mais pas dans Monstre.fbx");
                continue;
            }
            prise.name = c.nom;
            prise.loopTime = c.boucle;
            prise.loopPose = false;   // Loïc fait la dernière image pareille à la première
            AnimationEvent[] gardes = aLaMain.TryGetValue(c.nom, out AnimationEvent[] trouves) ? trouves : new AnimationEvent[0];

            AnimationEvent[] deLoic = Evenements(c, rapport);
            AnimationEvent[] marqueursDuClip = deLoic;
            if (marqueursActuels.TryGetValue(c.nom, out AnimationEvent[] actuels) && actuels.Length > 0)
            {
                // Pas encore de trace (1re fois avec ce menu) : on compare avec le JSON.
                string reference = ecritsLaDerniereFois.TryGetValue(c.nom, out string ecrit) ? ecrit : Signature(deLoic);
                if (Signature(actuels) != reference)
                {
                    marqueursDuClip = actuels;
                    rapport.Add($"• « {c.nom} » : les marqueurs de Loïc ont été déplacés à la main dans l'import : gardés tels quels ({actuels.Length}). " +
                                "Pour revenir aux siens : les supprimer dans l'import, puis refaire le menu.");
                }
            }
            ecritsCetteFois[c.nom] = Signature(deLoic);

            prise.events = marqueursDuClip.Concat(gardes).OrderBy(e => e.time).ToArray();
            clips.Add(prise);
        }
        import.userData = EcrireSignatures(ecritsCetteFois);
        import.clipAnimations = clips.ToArray();
        import.SaveAndReimport();

        int boucles = livraison.clips.Count(c => c.boucle);
        int marqueurs = clips.Sum(c => c.events.Count(e => e.functionName == nameof(MonstreAnime.Marqueur)));
        int ajoutes = clips.Sum(c => c.events.Count(e => e.functionName != nameof(MonstreAnime.Marqueur)));
        rapport.Add($"✔ Import de Monstre.fbx : Generic, {clips.Count} animations ({boucles} en boucle), {marqueurs} marqueurs" +
                    (ajoutes > 0 ? $", {ajoutes} événement(s) ajouté(s) à la main gardé(s)" : ""));
        return true;
    }

    // Ce que le menu a écrit la dernière fois (dans le userData de l'import) : « La Porte, marqueurs|clip=signature;clip=signature ».
    const string EnteteSignatures = "La Porte, marqueurs|";

    static string Signature(IEnumerable<AnimationEvent> marqueurs) =>
        string.Join(",", marqueurs.OrderBy(e => e.time)
                                  .Select(e => e.stringParameter + "@" + e.time.ToString("0.0000", CultureInfo.InvariantCulture)));

    static Dictionary<string, string> LireSignatures(string userData)
    {
        Dictionary<string, string> signatures = new Dictionary<string, string>();
        if (string.IsNullOrEmpty(userData) || !userData.StartsWith(EnteteSignatures)) return signatures;
        foreach (string paire in userData.Substring(EnteteSignatures.Length).Split(';'))
        {
            int egal = paire.IndexOf('=');
            if (egal > 0) signatures[paire.Substring(0, egal)] = paire.Substring(egal + 1);
        }
        return signatures;
    }

    static string EcrireSignatures(Dictionary<string, string> signatures) =>
        EnteteSignatures + string.Join(";", signatures.Select(p => p.Key + "=" + p.Value));

    /// <summary>Les marqueurs de Loïc → Animation Events « Marqueur » (temps entre 0 et 1 dans l'animation).</summary>
    static AnimationEvent[] Evenements(ClipJson c, List<string> rapport)
    {
        List<AnimationEvent> liste = new List<AnimationEvent>();
        if (c.marqueurs == null || c.duree_s <= 0f) return liste.ToArray();

        foreach (Marqueur m in c.marqueurs)
        {
            if (m.temps_s < -0.001f || m.temps_s > c.duree_s + 0.001f)
            {
                rapport.Add($"• « {c.nom} » : marqueur « {m.nom} » à {m.temps_s:0.00} s, après la fin de l'animation ({c.duree_s:0.00} s) : ignoré");
                continue;
            }
            liste.Add(new AnimationEvent
            {
                functionName = nameof(MonstreAnime.Marqueur),
                stringParameter = m.nom,
                // Jamais pile à 0 : un événement à 0 peut être sauté au tout premier affichage.
                time = Mathf.Clamp(m.temps_s / c.duree_s, 0.001f, 0.999f),
            });
        }
        return liste.ToArray();
    }

    // ---------------------------------------------------------------- Matériaux

    static Material MateriauMonstre(List<string> rapport)
    {
        TextureImporter importTexture = AssetImporter.GetAtPath(CheminTexture) as TextureImporter;
        if (importTexture != null)
        {
            importTexture.filterMode = FilterMode.Point;
            importTexture.mipmapEnabled = false;
            importTexture.textureCompression = TextureImporterCompression.Uncompressed;
            importTexture.SaveAndReimport();
        }
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(CheminTexture);

        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriau);
        bool nouveau = materiau == null;
        if (nouveau)
        {
            materiau = CopieDuMateriauCle();
            AssetDatabase.CreateAsset(materiau, CheminMateriau);
            rapport.Add($"✔ {CheminMateriau} créé (même shader PSX que le décor)");
        }

        if (texture != null)
        {
            if (materiau.mainTexture != texture)
            {
                materiau.mainTexture = texture;
                if (materiau.HasProperty("_MainColor")) materiau.SetColor("_MainColor", Color.white);
                rapport.Add("✔ Texture Monstre.png sur le monstre");
            }
        }
        else
        {
            if (nouveau)
            {
                materiau.mainTexture = null;
                if (materiau.HasProperty("_MainColor")) materiau.SetColor("_MainColor", new Color(0.42f, 0.39f, 0.36f));
            }
            rapport.Add(materiau.mainTexture != null
                ? $"• {CheminMateriau} garde sa texture « {materiau.mainTexture.name} » (pas de {CheminTexture})"
                : $"• Pas encore de texture ({CheminTexture}) : le monstre est gris. Quand Loïc la livre, la mettre là et refaire le menu.");
        }
        EditorUtility.SetDirty(materiau);
        return materiau;
    }

    static Material MateriauNoir()
    {
        Material noir = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriauNoir);
        if (noir != null) return noir;

        noir = CopieDuMateriauCle();
        noir.mainTexture = null;
        if (noir.HasProperty("_MainColor")) noir.SetColor("_MainColor", Color.black);
        AssetDatabase.CreateAsset(noir, CheminMateriauNoir);
        return noir;
    }

    static Material CopieDuMateriauCle()
    {
        Material modele = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriauCle);
        return modele != null ? new Material(modele) : new Material(Shader.Find("Standard"));
    }

    // ---------------------------------------------------------------- Animator

    static AnimatorController CreerControleur(List<AnimationClip> clips, List<string> rapport)
    {
        TetesLaPorte.CreerDossier(DossierAnimation);
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(CheminControleur) != null) AssetDatabase.DeleteAsset(CheminControleur);

        AnimatorController controleur = AnimatorController.CreateAnimatorControllerAtPath(CheminControleur);
        AnimatorStateMachine machine = controleur.layers[0].stateMachine;

        // Au départ : aucun mouvement (le monstre est caché tant que MonstreDirecteur ne joue rien).
        AnimatorState cache = machine.AddState(EtatCache);
        machine.defaultState = cache;

        foreach (AnimationClip clip in clips.OrderBy(c => c.name))
        {
            AnimatorState etat = machine.AddState(clip.name);
            etat.motion = clip;
        }
        AssetDatabase.SaveAssets();
        rapport.Add($"✔ {CheminControleur} : un état par animation ({clips.Count})");
        return controleur;
    }

    // ---------------------------------------------------------------- Scène : les monstres

    static MonstreAnime Instance(Transform parent, string nom, AnimatorController controleur, Avatar avatar, AudioEvent pas,
                                 string nomSourcePas, Espace espace, bool pleinVolume, List<string> rapport)
    {
        Transform existant = parent.Find(nom);
        GameObject objet;
        if (existant != null)
        {
            objet = existant.gameObject;
        }
        else
        {
            GameObject modele = AssetDatabase.LoadAssetAtPath<GameObject>(CheminFbx);
            objet = (GameObject)PrefabUtility.InstantiatePrefab(modele, parent.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(objet, Annuler);
            objet.name = nom;
            Undo.SetTransformParent(objet.transform, parent, Annuler);
            rapport.Add($"✔ « {nom} » ajouté (caché jusqu'à ce que le monstre apparaisse)");
        }
        // Toujours à l'origine : les animations ont été faites dans le décor, elles placent le monstre elles-mêmes.
        Undo.RecordObject(objet.transform, Annuler);
        objet.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        objet.transform.localScale = Vector3.one;

        Animator animateur = Composant<Animator>(objet);
        Undo.RecordObject(animateur, Annuler);
        animateur.runtimeAnimatorController = controleur;
        if (avatar != null) animateur.avatar = avatar;
        animateur.applyRootMotion = false;
        animateur.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // Les animations l'emmènent loin de l'endroit où il a été modélisé : ses bornes doivent le suivre,
        // sinon Unity croit qu'il est hors du champ et ne le dessine pas.
        foreach (SkinnedMeshRenderer rendu in objet.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Undo.RecordObject(rendu, Annuler);
            rendu.updateWhenOffscreen = true;
        }
        // Sa clé à lui reste cachée : il prend la vraie clé de la scène (MonstreDirecteur → Cle De La Scene).
        foreach (Renderer rendu in objet.GetComponentsInChildren<Renderer>(true))
        {
            if (rendu.gameObject.name != MonstreAnime.NomSaCle) continue;
            Undo.RecordObject(rendu, Annuler);
            rendu.enabled = false;
        }

        MonstreAnime monstre = Composant<MonstreAnime>(objet);
        Undo.RecordObject(monstre, Annuler);
        monstre.animateur = animateur;
        monstre.cacherSaCle = true;

        // Ses pas sortent de lui (SonDuMonstre) : ils suivent son bassin et baissent quand il s'éloigne.
        SonsDePas sonsDePas = Composant<SonsDePas>(objet);
        Undo.RecordObject(sonsDePas, Annuler);
        sonsDePas.pas = pas;
        sonsDePas.source = SourceSur(monstre, nomSourcePas, null, espace, pleinVolume);
        sonsDePas.detecterLesPieds = false;   // rig Generic : les pas viennent des marqueurs son_pas
        monstre.pas = sonsDePas;

        Undo.RecordObject(objet, Annuler);
        objet.SetActive(false);
        return monstre;
    }

    static string[] ClipsDuCouloir(MonstreDirecteur d)
    {
        List<string> noms = new List<string> { d.introCouloir };
        foreach (MonstreDirecteur.Avancee a in d.avancees) { noms.Add(a.couloir); noms.Add(a.couloirEnsuite); }
        return noms.Where(n => !string.IsNullOrEmpty(n)).ToArray();
    }

    static string[] ClipsDeLaChambre(MonstreDirecteur d)
    {
        List<string> noms = new List<string> { d.introChambre, d.clipCle };
        foreach (MonstreDirecteur.Avancee a in d.avancees) { noms.Add(a.chambre); noms.Add(a.chambreEnsuite); }
        return noms.Where(n => !string.IsNullOrEmpty(n)).ToArray();
    }

    /// <summary>
    /// Les marqueurs son_xxx (sauf son_pas) des animations de ce monstre : une AudioSource avec le fichier « xxx »
    /// (trouvé par son nom dans Assets/Audio), posée SUR ce monstre (SonDuMonstre), dans sa pièce.
    /// </summary>
    static AudioSource[] BrancherMarqueurs(MonstreAnime monstre, string[] clips, Livraison livraison,
                                           Espace espace, string piece, bool pleinVolume, List<string> rapport)
    {
        HashSet<string> marqueurs = new HashSet<string>();
        foreach (ClipJson c in livraison.clips.Where(c => clips.Contains(c.nom)))
        {
            if (c.marqueurs == null) continue;
            foreach (Marqueur m in c.marqueurs)
            {
                if (m.nom.StartsWith("son_") && !m.nom.StartsWith("son_pas")) marqueurs.Add(m.nom);
            }
        }

        List<MonstreAnime.SonDeMarqueur> branches = new List<MonstreAnime.SonDeMarqueur>();
        List<AudioSource> sources = new List<AudioSource>();
        foreach (string marqueur in marqueurs.OrderBy(m => m))
        {
            string fichier = marqueur.Substring("son_".Length);
            AudioClip clip = SonParNom(fichier, null) ?? SonParNom(fichier.Replace('_', '-'), null);
            if (clip == null)
            {
                rapport.Add($"✘ Marqueur « {marqueur} » ({piece}) : pas de fichier « {fichier} » dans {DossierSons}. Pas de son pour l'instant.");
                continue;
            }
            AudioSource source = SourceSur(monstre, $"{marqueur} ({piece})", clip, espace, pleinVolume);
            branches.Add(new MonstreAnime.SonDeMarqueur { marqueur = marqueur, source = source });
            sources.Add(source);
            rapport.Add($"✔ Marqueur « {marqueur} » → {clip.name} ({piece})");
        }

        Undo.RecordObject(monstre, Annuler);
        monstre.sons = branches.ToArray();
        EditorUtility.SetDirty(monstre);
        return sources.ToArray();
    }

    static void VerifierNoms(MonstreDirecteur d, HashSet<string> noms, List<string> rapport)
    {
        List<string> utilises = new List<string>(ClipsDuCouloir(d));
        utilises.AddRange(ClipsDeLaChambre(d));   // (avec la clé)
        utilises.Add(d.clipJumpscare);
        foreach (string nom in utilises.Where(n => !string.IsNullOrEmpty(n)).Distinct())
        {
            if (!noms.Contains(nom)) rapport.Add($"✘ « {nom} » (sur MonstreDirecteur) n'existe pas dans Monstre.fbx : corriger le nom");
        }
        foreach (string nom in noms.Where(n => !utilises.Contains(n)).OrderBy(n => n))
        {
            rapport.Add($"• Animation pas utilisée pour l'instant : « {nom} »");
        }
    }

    // ---------------------------------------------------------------- La clé de la table

    /// <summary>
    /// La clé de la scène (« Key », sur la table de la chambre) : il la prend après l'énigme des couleurs.
    /// On la place là où la main du monstre se referme dans l'animation de Loïc, et on calcule le moment où il l'attrape.
    /// </summary>
    static void BrancherCle(MonstreDirecteur directeur, List<string> rapport)
    {
        Undo.RecordObject(directeur, Annuler);

        // L'ancienne version la mettait dans les avancées (toutes les 30 s) : maintenant, c'est après les couleurs.
        foreach (MonstreDirecteur.Avancee a in directeur.avancees)
        {
            if (a == null || a.chambre != directeur.clipCle) continue;
            a.chambre = "";
            a.chambreEnsuite = "";
            rapport.Add($"• « {directeur.clipCle} » retirée des avancées : il prend la clé après l'énigme des couleurs");
        }

        directeur.sonPriseCle = SourceSur(directeur.monstreChambre, "Prise de la clé (chambre)", SonParNom("cle-prendre", rapport),
            Espace.Chambre, false);

        Transform cle = TetesLaPorte.TrouverDansLaScene("Key");
        Renderer rendu = cle != null ? cle.GetComponent<Renderer>() : null;
        if (rendu == null)
        {
            rapport.Add("✘ Pas de clé « Key » dans la scène (celle de la table de la chambre) : il ne prendra rien");
            return;
        }
        directeur.cleDeLaScene = cle;

        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(CheminFbx).OfType<AnimationClip>()
            .FirstOrDefault(c => c.name == directeur.clipCle);
        if (clip == null)
        {
            rapport.Add($"✘ Pas d'animation « {directeur.clipCle} » dans Monstre.fbx : il ne prendra pas la clé");
            return;
        }

        // Dans l'animation de Loïc : où est sa clé avant qu'il la prenne, et à quel moment sa main l'emporte.
        GameObject essai = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CheminFbx));
        essai.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            Transform saCle = essai.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == MonstreAnime.NomSaCle);
            MeshFilter forme = saCle != null ? saCle.GetComponent<MeshFilter>() : null;
            if (forme == null || forme.sharedMesh == null)
            {
                rapport.Add($"✘ Pas de « {MonstreAnime.NomSaCle} » dans Monstre.fbx : impossible de savoir où il prend la clé");
                return;
            }

            clip.SampleAnimation(essai, 0f);
            Vector3 surLaTable = saCle.TransformPoint(forme.sharedMesh.bounds.center);
            float image = 1f / Mathf.Max(1f, clip.frameRate);
            float prise = clip.length;
            for (float t = image; t <= clip.length + 0.0001f; t += image)
            {
                clip.SampleAnimation(essai, t);
                if ((saCle.TransformPoint(forme.sharedMesh.bounds.center) - surLaTable).magnitude > 0.005f)
                {
                    prise = t - image;   // la dernière image où elle est encore sur la table : sa main est dessus
                    break;
                }
            }
            directeur.momentPriseCle = prise;

            // La clé de la scène, exactement là où il la prend (même table, même hauteur).
            Vector3 ecart = surLaTable - rendu.bounds.center;
            if (ecart.magnitude > 0.01f)
            {
                Undo.RecordObject(cle, Annuler);
                cle.position += ecart;
                rapport.Add($"✔ Ta clé (« {Chemin(cle)} ») déplacée de {ecart.magnitude * 100f:0} cm sur la table : là où sa main la prend");
            }
            rapport.Add($"✔ La clé : sa main l'attrape à {prise:0.00} s dans « {clip.name} », puis elle part avec lui");
        }
        finally
        {
            Object.DestroyImmediate(essai);
        }
        BrancherEtapeIndices(rapport);
    }

    /// <summary>
    /// L'étape juste après l'énigme des couleurs (« 2 - Indices ») : le monstre prend d'abord la clé sur la table
    /// encore vide, puis les têtes et les journaux tombent (sinon un journal tombe sur la clé).
    /// </summary>
    static void BrancherEtapeIndices(List<string> rapport)
    {
        GestionnaireEtapes jeu = Object.FindFirstObjectByType<GestionnaireEtapes>(FindObjectsInactive.Include);
        Etape[] etapes = jeu != null ? jeu.GetComponentsInChildren<Etape>(false) : new Etape[0];
        int couleurs = Array.FindIndex(etapes, e => e is EtapeEnigmeCouleurs);
        EtapeTimeline indices = couleurs >= 0 && couleurs + 1 < etapes.Length ? etapes[couleurs + 1] as EtapeTimeline : null;
        if (indices == null)
        {
            rapport.Add("✘ Pas d'étape Timeline juste après l'énigme des couleurs : cocher « Monstre Prend La Cle Avant » " +
                        "à la main sur l'étape des indices");
            return;
        }
        if (!indices.monstrePrendLaCleAvant)
        {
            Undo.RecordObject(indices, Annuler);
            indices.monstrePrendLaCleAvant = true;
            EditorUtility.SetDirty(indices);
        }
        rapport.Add($"✔ « {indices.name} » : quand les couleurs sont réussies, il prend d'abord la clé sur la table encore vide, " +
                    "PUIS les têtes et les journaux tombent");
    }

    static string Chemin(Transform t)
    {
        string chemin = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) chemin = p.name + "/" + chemin;
        return chemin;
    }

    // ---------------------------------------------------------------- Scène : le jumpscare

    static GameObject CreerJumpscare(Transform groupe, Material noir, out Camera[] cameras, List<string> rapport)
    {
        Transform existant = groupe.Find(NomJumpscare);
        Transform racine = existant;
        if (racine == null)
        {
            GameObject objet = new GameObject(NomJumpscare);
            Undo.RegisterCreatedObjectUndo(objet, Annuler);
            Undo.SetTransformParent(objet.transform, groupe, Annuler);
            objet.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            racine = objet.transform;
            rapport.Add($"✔ « {NomJumpscare} » ajouté (X = -20, loin du décor; caché jusqu'au jumpscare)");
        }

        // La boîte noire de Loïc : 6 × 4 × 6 m, AVEC un plancher (les jambes du monstre restent dessous).
        Transform boite = Enfant(racine, "Boîte", Vector3.zero);
        float e = 0.1f;
        Vector3 c = CentreBoite, t = TailleBoite;
        Mur(boite, "Plancher", new Vector3(c.x, c.y - t.y / 2f - e / 2f, c.z), new Vector3(t.x + 2 * e, e, t.z + 2 * e), noir);
        Mur(boite, "Plafond", new Vector3(c.x, c.y + t.y / 2f + e / 2f, c.z), new Vector3(t.x + 2 * e, e, t.z + 2 * e), noir);
        Mur(boite, "Mur gauche", new Vector3(c.x - t.x / 2f - e / 2f, c.y, c.z), new Vector3(e, t.y, t.z + 2 * e), noir);
        Mur(boite, "Mur droit", new Vector3(c.x + t.x / 2f + e / 2f, c.y, c.z), new Vector3(e, t.y, t.z + 2 * e), noir);
        Mur(boite, "Mur du fond", new Vector3(c.x, c.y, c.z - t.z / 2f - e / 2f), new Vector3(t.x, t.y, e), noir);
        Mur(boite, "Mur derrière", new Vector3(c.x, c.y, c.z + t.z / 2f + e / 2f), new Vector3(t.x, t.y, e), noir);

        // La lumière : derrière la caméra, vers le monstre.
        if (racine.Find("Lumière") == null)
        {
            GameObject objet = new GameObject("Lumière");
            Undo.RegisterCreatedObjectUndo(objet, Annuler);
            Undo.SetTransformParent(objet.transform, racine, Annuler);
            objet.transform.SetPositionAndRotation(PositionLumiereJumpscare, Quaternion.LookRotation(Vector3.back));
            Light lumiere = objet.AddComponent<Light>();
            lumiere.type = LightType.Spot;
            lumiere.range = 8f;
            lumiere.spotAngle = 80f;
            lumiere.intensity = 1.2f;   // plus fort, le monstre devient tout blanc (testé)
            lumiere.color = Color.white;
        }

        // Deux caméras (une par écran), réglées comme celle du corridor.
        Transform reference = TetesLaPorte.TrouverDansLaScene("Corridor Camera");
        Camera modele = reference != null ? reference.GetComponent<Camera>() : null;
        cameras = new Camera[2];
        string[] noms = { "Caméra jumpscare (chambre)", "Caméra jumpscare (corridor)" };
        for (int i = 0; i < 2; i++)
        {
            Transform existante = racine.Find(noms[i]);
            Camera camera = existante != null ? existante.GetComponent<Camera>() : null;
            if (camera == null)
            {
                GameObject objet = new GameObject(noms[i]);
                Undo.RegisterCreatedObjectUndo(objet, Annuler);
                Undo.SetTransformParent(objet.transform, racine, Annuler);
                objet.transform.SetPositionAndRotation(PositionCameraJumpscare, Quaternion.LookRotation(Vector3.back));
                camera = objet.AddComponent<Camera>();
                if (modele != null) camera.CopyFrom(modele);
                objet.transform.SetPositionAndRotation(PositionCameraJumpscare, Quaternion.LookRotation(Vector3.back));
                camera.fieldOfView = AngleCameraJumpscare;
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = 30f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.depth = (modele != null ? modele.depth : 0f) + 10f;
                camera.targetDisplay = i;
            }
            Undo.RecordObject(camera, Annuler);
            camera.enabled = false;   // MonstreDirecteur les allume au jumpscare, sur l'écran de chaque pièce
            cameras[i] = camera;
        }

        Undo.RecordObject(racine.gameObject, Annuler);
        racine.gameObject.SetActive(false);
        return racine.gameObject;
    }

    static void Mur(Transform parent, string nom, Vector3 position, Vector3 taille, Material materiau)
    {
        if (parent.Find(nom) != null) return;
        GameObject mur = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(mur, Annuler);
        mur.name = nom;
        Object.DestroyImmediate(mur.GetComponent<Collider>());
        Undo.SetTransformParent(mur.transform, parent, Annuler);
        mur.transform.SetPositionAndRotation(position, Quaternion.identity);
        mur.transform.localScale = taille;
        mur.GetComponent<MeshRenderer>().sharedMaterial = materiau;
    }

    // ---------------------------------------------------------------- Scène : la porte de la chambre

    static PorteQuiSouvre BrancherPorte(GameObject groupe, List<string> rapport)
    {
        Transform porte = TetesLaPorte.TrouverDansLaScene("Door");
        Renderer rendu = porte != null ? porte.GetComponent<Renderer>() : null;
        if (rendu == null)
        {
            rapport.Add("✘ Porte de la chambre (« Door » du modèle Couloir) introuvable : elle ne s'ouvrira pas");
            return null;
        }

        // La charnière : le bout de la porte le plus loin de la poignée.
        Bounds b = rendu.bounds;
        Transform poignee = TetesLaPorte.TrouverDansLaScene("Handle");
        Vector3 cotePoignee = poignee != null ? poignee.position : b.center;
        Vector3 charniere, bout;
        if (b.size.z >= b.size.x)
        {
            bool charniereAuMin = Mathf.Abs(cotePoignee.z - b.min.z) > Mathf.Abs(cotePoignee.z - b.max.z);
            charniere = new Vector3(b.center.x, b.min.y, charniereAuMin ? b.min.z : b.max.z);
            bout = new Vector3(b.center.x, b.min.y, charniereAuMin ? b.max.z : b.min.z);
        }
        else
        {
            bool charniereAuMin = Mathf.Abs(cotePoignee.x - b.min.x) > Mathf.Abs(cotePoignee.x - b.max.x);
            charniere = new Vector3(charniereAuMin ? b.min.x : b.max.x, b.min.y, b.center.z);
            bout = new Vector3(charniereAuMin ? b.max.x : b.min.x, b.min.y, b.center.z);
        }

        // Le sens : vers l'intérieur de la chambre (vers la caméra de la chambre), pas vers le monstre.
        Transform camera = TetesLaPorte.TrouverDansLaScene("Room Camera");
        Vector3 interieur = camera != null ? camera.position : Vector3.zero;
        float angle = 95f;
        Vector3 bras = bout - charniere;
        Vector3 versPlus = charniere + Quaternion.AngleAxis(angle, Vector3.up) * bras;
        Vector3 versMoins = charniere + Quaternion.AngleAxis(-angle, Vector3.up) * bras;
        if (Vector3.Distance(versMoins, interieur) < Vector3.Distance(versPlus, interieur)) angle = -angle;

        PorteQuiSouvre ouvre = Composant<PorteQuiSouvre>(groupe);
        Undo.RecordObject(ouvre, Annuler);
        List<Transform> pieces = new List<Transform> { porte };
        if (poignee != null && !poignee.IsChildOf(porte)) pieces.Add(poignee);
        ouvre.pieces = pieces.ToArray();
        ouvre.charniere = charniere;
        if (Mathf.Abs(ouvre.angle) < 1f || Mathf.Sign(ouvre.angle) != Mathf.Sign(angle)) ouvre.angle = angle;
        EditorUtility.SetDirty(ouvre);
        rapport.Add($"✔ Porte de la chambre : s'ouvre de {Mathf.Abs(ouvre.angle):0}° vers l'intérieur pendant le noir de l'intro");
        return ouvre;
    }

    // ---------------------------------------------------------------- Sons

    static Transform ancienGroupeSons;   // « Sons du monstre » (ancienne version du menu) : ses sources sont déplacées sur les monstres
    static int sonsDeplaces;

    /// <summary>
    /// Une AudioSource (sans lecture automatique) SUR le monstre, dans la pièce voulue : un enfant du monstre avec
    /// SortieSon (la pièce) et SonDuMonstre (il suit son bassin, le volume baisse avec la distance à l'œilleton).
    /// Réutilisée si elle est déjà sur lui; déplacée depuis l'ancien « Sons du monstre » si elle y était (réglages gardés).
    /// </summary>
    static AudioSource SourceSur(MonstreAnime monstre, string nom, AudioClip clip, Espace espace, bool pleinVolume)
    {
        if (monstre == null) return null;
        Transform parent = monstre.transform;
        Transform existant = parent.Find(nom);
        if (existant == null && ancienGroupeSons != null)
        {
            existant = ancienGroupeSons.Find(nom);
            if (existant != null)
            {
                Undo.SetTransformParent(existant, parent, Annuler);
                sonsDeplaces++;
            }
        }

        GameObject objet;
        if (existant != null) objet = existant.gameObject;
        else
        {
            objet = new GameObject(nom);
            Undo.RegisterCreatedObjectUndo(objet, Annuler);
            Undo.SetTransformParent(objet.transform, parent, Annuler);
        }
        Undo.RecordObject(objet.transform, Annuler);
        objet.transform.localPosition = Vector3.zero;   // au Play, SonDuMonstre le met sur son bassin

        AudioSource source = Composant<AudioSource>(objet);
        Undo.RecordObject(source, Annuler);
        if (clip != null || source.clip == null) source.clip = clip;
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;

        SortieSon sortie = Composant<SortieSon>(objet);
        Undo.RecordObject(sortie, Annuler);
        sortie.espace = espace;

        SonDuMonstre suit = Composant<SonDuMonstre>(objet);
        Undo.RecordObject(suit, Annuler);
        suit.pleinVolume = pleinVolume;
        EditorUtility.SetDirty(suit);
        return source;
    }

    /// <summary>L'ancien « Sons du monstre » : vide maintenant que ses sons sont sur les monstres, il est retiré.</summary>
    static void RangerLAncienGroupeDeSons(List<string> rapport)
    {
        if (sonsDeplaces > 0) rapport.Add($"✔ {sonsDeplaces} son(s) déplacé(s) de « {NomSons} » sur les monstres (leurs réglages sont gardés)");
        if (ancienGroupeSons == null) return;

        if (ancienGroupeSons.childCount == 0)
        {
            Undo.DestroyObjectImmediate(ancienGroupeSons.gameObject);
            rapport.Add($"✔ « {NomSons} » retiré : tous les sons du monstre sortent maintenant de lui (SonDuMonstre)");
        }
        else
        {
            List<string> restes = new List<string>();
            foreach (Transform enfant in ancienGroupeSons) restes.Add(enfant.name);
            rapport.Add($"• « {NomSons} » gardé : il contient encore {string.Join(", ", restes)} (plus utilisé par le menu : à supprimer à la main s'il ne sert plus)");
        }
        ancienGroupeSons = null;
    }

    /// <summary>Le fichier « fichier » (sans extension, majuscules ignorées) dans Assets/Audio.</summary>
    static AudioClip SonParNom(string fichier, List<string> rapport)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { DossierSons }))
        {
            string chemin = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(chemin), fichier, StringComparison.OrdinalIgnoreCase))
            {
                return AssetDatabase.LoadAssetAtPath<AudioClip>(chemin);
            }
        }
        if (rapport != null) rapport.Add($"✘ Son « {fichier} » introuvable dans {DossierSons} : pas de son pour l'instant");
        return null;
    }

    static AudioEvent AudioEventPas(List<string> rapport)
    {
        foreach (string guid in AssetDatabase.FindAssets("Monstre_Pas t:AudioEvent"))
        {
            AudioEvent evenement = AssetDatabase.LoadAssetAtPath<AudioEvent>(AssetDatabase.GUIDToAssetPath(guid));
            if (evenement != null) return evenement;
        }
        rapport.Add("✘ Monstre_Pas.asset introuvable : faire « La Porte → Brancher les sons », puis refaire ce menu");
        return null;
    }

    // ---------------------------------------------------------------- Outils

    static T Composant<T>(GameObject objet) where T : Component
    {
        T composant = objet.GetComponent<T>();
        return composant != null ? composant : Undo.AddComponent<T>(objet);
    }

    static Transform Enfant(Transform parent, string nom, Vector3 position)
    {
        Transform enfant = parent.Find(nom);
        if (enfant != null) return enfant;

        GameObject objet = new GameObject(nom);
        Undo.RegisterCreatedObjectUndo(objet, Annuler);
        Undo.SetTransformParent(objet.transform, parent, Annuler);
        objet.transform.SetPositionAndRotation(position, Quaternion.identity);
        return objet.transform;
    }

    static void Message(string texte)
    {
        Debug.Log("[Monstre] " + texte);
        EditorUtility.DisplayDialog("La Porte — le monstre", texte, "OK");
    }
}

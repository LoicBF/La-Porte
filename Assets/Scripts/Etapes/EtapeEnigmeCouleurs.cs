using UnityEngine;

/// <summary>
/// Partie A (étapes 1 à 3 du document) : l'énigme des couleurs.
///
///   Locataire : la poignée promène la lumière dans le corridor;
///               l'interrupteur révèle l'ordre des couleurs (et allume la lampe du visiteur).
///   Visiteur  : le heurtoir change la couleur de la lampe;
///               la sonnette sélectionne la couleur affichée.
///
/// Réussie quand les couleurs sont sélectionnées dans le bon ordre (ReglagesJeu → ordreCouleurs,
/// tiré au hasard à chaque partie si « Couleurs Au Hasard » est coché).
/// Une mauvaise couleur → la lampe clignote 3 fois et on recommence la combinaison du début.
/// La guirlande (optionnelle) montre la progression : chaque bonne couleur s'allume sur ses ampoules.
/// </summary>
public class EtapeEnigmeCouleurs : Etape
{
    public LampeSurPied lampe;

    [Tooltip("Optionnel : la guirlande où chaque bonne couleur s'allume, dans l'ordre. Vide = trouvée toute seule s'il y en a une.")]
    public Guirlande guirlande;

    [Header("Après l'énigme")]
    [Tooltip("Une fois la combinaison réussie (ou l'étape sautée), la lampe prend cette couleur et la GARDE :\n" +
             "le heurtoir la fait encore trembler, mais ne change plus sa couleur. Le nom dans ReglagesJeu → Couleurs Lampe.\n" +
             "Vide = la lampe continue de changer de couleur.")]
    public string couleurApresReussite = "Mauve";

    [Header("Sons (optionnels)")]
    public AudioSource sonBonneCouleur;
    [Tooltip("Erreur au 1er choix de la combinaison.")]
    public AudioSource sonMauvaiseCouleur;
    [Tooltip("Erreur APRÈS au moins une bonne couleur : le visiteur perd sa progression. Vide = « Son Mauvaise Couleur ».")]
    public AudioSource sonMauvaiseCombinaison;
    public AudioSource sonReussite;

    int progression;             // combien de bonnes couleurs ont été sélectionnées de suite


    void Awake()
    {
        // Filet de sécurité : si le lien a été perdu dans la scène, on retrouve la lampe tout seul.
        if (lampe == null)
        {
            lampe = FindAnyObjectByType<LampeSurPied>();

            if (lampe != null) Debug.LogWarning($"[{Nom}] Champ « Lampe » vide : « {lampe.name} » trouvée automatiquement. Pensez à la rebrancher dans la scène.");
            else Debug.LogError($"[{Nom}] Aucune LampeSurPied dans la scène : l'énigme des couleurs ne peut pas fonctionner.");
        }

        if (guirlande == null) guirlande = FindAnyObjectByType<Guirlande>();   // optionnelle : pas d'erreur s'il n'y en a pas
    }

    protected override void Entrer()
    {
        progression = 0;
        if (guirlande != null) guirlande.Eteindre(true);
    }

    public override void QuandSonnette()
    {
        if (lampe == null) return;        // erreur déjà signalée (et affichée dans le panneau F1)
        if (!lampe.EstAllumee) return;   // condition du document : la lampe doit être allumée

        int[] ordre = ReglagesJeu.Instance.ordreCouleurs;
        if (ordre.Length == 0)
        {
            Debug.LogError("[Énigme des couleurs] ReglagesJeu → ordreCouleurs est vide!");
            return;
        }

        int couleurAttendue = ordre[progression];

        if (lampe.IndexCouleur == couleurAttendue)
        {
            progression++;
            if (guirlande != null) guirlande.Allumer(progression - 1, ordre.Length, ReglagesJeu.Instance.Couleur(couleurAttendue));

            if (progression >= ordre.Length)
            {
                JouerSon(sonReussite);
                lampe.Clignoter(4, 0.1f);
                if (guirlande != null) guirlande.Reussite(4, 0.1f);   // clignote avec la lampe, puis s'éteint
                FixerLaCouleur();
                Terminer();
            }
            else
            {
                JouerSon(sonBonneCouleur);
                lampe.Clignoter(1, 0.15f);
            }
        }
        else
        {
            bool perdSaProgression = progression > 0;
            progression = 0;
            JouerSon(perdSaProgression && sonMauvaiseCombinaison != null ? sonMauvaiseCombinaison : sonMauvaiseCouleur);
            lampe.Clignoter(3, 0.1f);
            if (guirlande != null) guirlande.Erreur(3, 0.1f);   // les couleurs déjà allumées clignotent puis s'éteignent
        }
    }

    /// <summary>On saute l'énigme : la lampe prend tout de suite sa couleur finale.</summary>
    public override void AppliquerEtatFinal()
    {
        FixerLaCouleur();
        if (guirlande != null) guirlande.Eteindre(true);   // après l'énigme, la guirlande reste éteinte
    }

    void FixerLaCouleur()
    {
        if (lampe != null && !string.IsNullOrEmpty(couleurApresReussite)) lampe.FixerCouleur(couleurApresReussite);
    }

    public override string InfoOperateur()
    {
        if (lampe == null) return "<color=#ff7070>Assigner la LampeSurPied sur cette étape!</color>";

        ReglagesJeu reglages = ReglagesJeu.Instance;
        string etatLampe = lampe.EstAllumee ? "allumée" : "<color=#ff7070>FERMÉE</color>";

        return $"Progression : {progression} / {reglages.ordreCouleurs.Length}\n" +
               $"Solution : {reglages.TexteOrdreCouleurs()}\n" +
               $"Lampe : {etatLampe}, couleur affichée : {reglages.NomCouleur(lampe.IndexCouleur)}" +
               (guirlande != null ? $"\nGuirlande : {guirlande.NombreAmpoules} ampoules" : "");
    }
}

using UnityEngine;

/// <summary>
/// Étape 0 : l'installation attend les joueurs. Tout est remis à neuf (la scène vient d'être rechargée).
///
/// L'ÉCRAN TITRE est affiché sur les deux écrans (fond noir, logo qui bat comme un cœur, petit texte).
/// L'expérience démarre quand les DEUX joueurs agissent ENSEMBLE :
///   le locataire bascule l'interrupteur ET le visiteur sonne, à moins de « Fenetre Secondes » d'écart
///   (peu importe lequel commence). Les deux écrans font alors un fondu vers la scène.
/// L'opérateur peut aussi démarrer avec Page Down.
///
/// Pendant l'écran titre ET le fondu, les objets sont en pause (Capteurs.EnPause) : rien ne change dans le décor,
/// aucun son d'objet. Seul l'écran titre entend l'interrupteur et la sonnette (le logo fait un battement plus fort).
/// </summary>
public class EtapeAttente : Etape, IApercuEcranTitre
{
    [Tooltip("Coché : les joueurs démarrent avec l'interrupteur + la sonnette en même temps.\n" +
             "Décoché : seul l'opérateur peut démarrer (Ctrl+N ou Page Down).")]
    public bool demarrerAuPremierContact = true;

    [Tooltip("COCHÉ : UN coup de sonnette suffit pour commencer (l'interrupteur ne compte pas).\n" +
             "DÉCOCHÉ : il faut l'interrupteur ET la sonnette en même temps (voir « Fenetre Secondes »).")]
    public bool sonnetteSeule = true;

    [Tooltip("Le texte de l'écran titre quand « Sonnette Seule » est coché (remplace « Texte » plus bas).")]
    [TextArea(2, 3)]
    public string texteSonnetteSeule = "Sonnez pour commencer\nL'interrupteur doit être vers le haut";

    [Tooltip("Le texte affiché à la place quand l'interrupteur est VERS LE BAS : la sonnette ne démarre pas tant qu'il n'est pas remonté.")]
    [TextArea(2, 3)]
    public string texteInterrupteurEnBas = "Mettez l'interrupteur vers le haut\npuis sonnez pour commencer";

    [Tooltip("Écart maximum (secondes) entre la bascule de l'interrupteur et le coup de sonnette pour que ça compte « en même temps ».")]
    public float fenetreSecondes = 1.5f;

    [Tooltip("Adresse OSC envoyée avec 0 pour reverrouiller la porte. Laisser vide s'il n'y a pas de serrure électrique.")]
    public string adresseOscPorte = "";

    [Header("Écran titre")]
    [Tooltip("Décocher pour ne pas afficher d'écran titre : la scène est visible pendant l'attente, et les objets y réagissent.")]
    public bool afficherEcranTitre = true;
    public EcranTitre.Reglages ecranTitre = new EcranTitre.Reglages();

    public enum TexteApercu { Depart, InterrupteurEnBas }

    [Header("Aperçu (hors Play)")]
    [Tooltip("Coché : l'écran titre s'affiche dans la vue Game, hors Play, et change TOUT DE SUITE quand on modifie ses réglages.\n" +
             "Le cercle rouge = ce qu'on voit par l'œillet (Zone Oeillet). Ne change rien au jeu (il disparaît au Play).\n" +
             "Décocher pour revoir la scène dans la vue Game.")]
    public bool apercuEcranTitre = false;

    [Tooltip("Le texte montré dans l'aperçu : celui du départ, ou celui qui s'affiche quand l'interrupteur est vers le bas.")]
    public TexteApercu texteDeLApercu = TexteApercu.Depart;

    EcranTitre ecran;
    float heureInterrupteur = float.NegativeInfinity;
    float heureSonnette = float.NegativeInfinity;
    bool demarre;
    bool abonne;

    /// <summary>Le texte que l'écran titre montre au départ (Sonnette Seule : le texte court).</summary>
    string TexteDeDepart => sonnetteSeule && !string.IsNullOrWhiteSpace(texteSonnetteSeule) ? texteSonnetteSeule : ecranTitre.texte;

#if UNITY_EDITOR
    void OnValidate()
    {
        // Pas pendant OnValidate lui-même (Unity interdit d'y créer ou détruire des objets) : juste après.
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) RafraichirApercu(); };
    }
#endif

    public void RafraichirApercu()
    {
        string texte = texteDeLApercu == TexteApercu.InterrupteurEnBas ? texteInterrupteurEnBas : TexteDeDepart;
        EcranTitre.MontrerApercu(this, ecranTitre, texte, false, ApercuVoulu);
    }

    public bool ApercuVoulu => apercuEcranTitre && afficherEcranTitre && gameObject.activeInHierarchy;

    protected override void Entrer()
    {
        Capteurs.EnvoyerOSC(adresseOscPorte, 0f);

        demarre = false;
        heureInterrupteur = heureSonnette = float.NegativeInfinity;

        // Pendant la pause, les capteurs n'envoient que ces deux événements-là.
        Capteurs.SonnetteEnPause += QuandSonnette;
        Capteurs.InterrupteurEnPause += GesteInterrupteur;
        abonne = true;

        if (afficherEcranTitre)
        {
            // Sonnette seule : le texte court. (Remis tout de suite : le réglage « Texte » de l'Inspector ne change pas.)
            string texte = ecranTitre.texte;
            ecranTitre.texte = TexteDeDepart;
            ecran = EcranTitre.Creer(ecranTitre);
            ecranTitre.texte = texte;
        }
    }

    protected override void Sortir()
    {
        Desabonner();

        // Réussie par les joueurs OU sautée par l'opérateur (Page Down) : les deux écrans font le fondu.
        // Les objets restent en pause jusqu'à la fin du fondu.
        if (ecran != null) ecran.Disparaitre();
        ecran = null;
    }

    void OnDestroy() => Desabonner();   // scène rechargée pendant l'écran titre

    void Desabonner()
    {
        if (!abonne) return;
        Capteurs.SonnetteEnPause -= QuandSonnette;
        Capteurs.InterrupteurEnPause -= GesteInterrupteur;
        abonne = false;
    }

    // Sans écran titre (pas de pause), les gestes arrivent par le chemin normal.
    public override void QuandSonnette()
    {
        heureSonnette = Time.time;
        if (sonnetteSeule)
        {
            if (demarre) return;
            if (!demarrerAuPremierContact || InterrupteurEnBas)
            {
                if (InterrupteurEnBas) Debug.Log("[Étapes] Sonnette, mais l'interrupteur est vers le BAS : on attend qu'il soit remonté.");
                if (ecran != null) ecran.Coup();
                return;
            }
            Demarrer("Sonnette (interrupteur vers le haut) : l'expérience commence.");
            return;
        }
        Verifier();
    }

    public override void QuandInterrupteur(bool allume) => GesteInterrupteur();

    /// <summary>true seulement si TouchDesigner dit que l'interrupteur est vers le bas (au clavier, sans matériel : false).</summary>
    static bool InterrupteurEnBas => Capteurs.InterrupteurEnHaut == false;

    void Update()   // seulement pendant cette étape (le gestionnaire désactive les autres)
    {
        // L'écran titre dit quoi faire : remonter l'interrupteur, ou sonner.
        if (ecran != null && sonnetteSeule && !demarre)
            ecran.ChangerTexte(InterrupteurEnBas ? texteInterrupteurEnBas : texteSonnetteSeule);
    }

    void GesteInterrupteur()
    {
        heureInterrupteur = Time.time;
        if (sonnetteSeule) return;   // seule la sonnette démarre
        Verifier();
    }

    void Verifier()
    {
        if (demarre) return;

        bool ensemble = Mathf.Abs(heureInterrupteur - heureSonnette) <= fenetreSecondes;
        if (!ensemble || !demarrerAuPremierContact)
        {
            if (ecran != null) ecran.Coup();   // un des deux a fait sa part : on attend l'autre
            return;
        }

        Demarrer("Interrupteur + sonnette ensemble : l'expérience commence.");
    }

    void Demarrer(string message)
    {
        demarre = true;
        Debug.Log($"[Étapes] {message}");

        // Avec l'écran titre, le jeu est déjà en mode lumières (la pause empêche l'interrupteur de le changer).
        // Sans écran titre, on y revient ici. Avant Terminer() : « demarre » ignore l'événement qui en découle.
        Capteurs.ForcerModeLumieres();
        Terminer();
    }

    public override string InfoOperateur()
    {
        string pause = Capteurs.EnPause ? "\nObjets en pause (écran titre) : ni lumières ni sons d'objets." : "";

        if (!demarrerAuPremierContact) return "En attente des joueurs : appuyer sur Ctrl+N (ou Page Down) pour démarrer." + pause;

        if (sonnetteSeule)
            return "En attente des joueurs : un coup de SONNETTE démarre (S au clavier), ou Ctrl+N (Page Down).\n" +
                   (InterrupteurEnBas ? "<color=#ff7070>Interrupteur vers le BAS : la sonnette ne démarre pas tant qu'il n'est pas remonté.</color>"
                                      : "Interrupteur vers le haut : OK.") + pause;

        return "En attente des joueurs : interrupteur ET sonnette à moins de " +
               $"{fenetreSecondes:0.#} s d'écart (L puis S au clavier), ou Ctrl+N (Page Down).\n" +
               $"Interrupteur : {Depuis(heureInterrupteur)} · Sonnette : {Depuis(heureSonnette)}" + pause;
    }

    static string Depuis(float heure)
    {
        return float.IsNegativeInfinity(heure) ? "pas encore" : $"il y a {Time.time - heure:0.0} s";
    }
}

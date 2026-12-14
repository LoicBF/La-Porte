using UnityEngine;

/// <summary>
/// Étape 0 : l'installation attend les joueurs. Tout est remis à neuf (la scène vient d'être rechargée).
///
/// L'ÉCRAN TITRE est affiché sur les deux écrans (fond noir, logo qui bat comme un cœur, petit texte).
///
/// AVEC « Indicateurs Joueurs » (par défaut) : chaque écran montre deux pastilles, « Vous » et « L'autre joueur »,
/// rouges, qui deviennent vertes quand le joueur est prêt, et un texte qui dit à CE joueur quoi faire :
///   Locataire (écran du corridor) : prêt quand l'interrupteur est VERS LE HAUT, après l'avoir bougé (Geste Interrupteur).
///   Visiteur (écran de la chambre) : prêt pendant « Duree Sonnette » secondes après un coup de sonnette.
///   Le jeu démarre dès que les deux pastilles sont vertes en même temps.
///
/// SANS « Indicateurs Joueurs » (l'ancien départ) : l'expérience démarre quand les DEUX joueurs agissent ENSEMBLE :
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

    [Header("Départ avec les pastilles des deux joueurs")]
    [Tooltip("COCHÉ : chaque écran montre deux pastilles, « Vous » et « L'autre joueur », rouges puis vertes quand le joueur est prêt,\n" +
             "et un texte propre à chaque joueur. Le jeu démarre quand les deux sont verts en même temps.\n" +
             "Remplace « Sonnette Seule » et « Fenetre Secondes ». DÉCOCHÉ : l'ancien départ.")]
    public bool indicateursJoueurs = true;

    [Tooltip("Combien de secondes le visiteur reste prêt (vert) après un coup de sonnette.\n" +
             "Si le locataire n'est pas prêt avant la fin, le visiteur redevient rouge et doit sonner de nouveau.")]
    public float dureeSonnette = 5f;

    [Tooltip("COCHÉ : le locataire doit BOUGER l'interrupteur pendant l'écran titre (s'il est déjà vers le haut : le baisser puis le remonter).\n" +
             "DÉCOCHÉ : vers le haut suffit.\n" +
             "Dans les deux cas il doit finir VERS LE HAUT : le jeu commence toujours en mode lumières, synchronisé avec l'Arduino.")]
    public bool gesteInterrupteur = true;

    [Tooltip("Coché : le texte du visiteur qui attend montre les secondes qu'il lui reste, ex. « (4) ».")]
    public bool afficherDecompte = true;

    public string etiquetteVous = "Vous";
    public string etiquetteAutre = "L'autre joueur";

    [Tooltip("Locataire (écran du corridor) : l'interrupteur est vers le bas.")]
    [TextArea(1, 3)] public string texteLocataireMonter = "Montez l'interrupteur pour commencer";
    [Tooltip("Locataire : l'interrupteur est déjà vers le haut, mais il ne l'a pas encore bougé (Geste Interrupteur).")]
    [TextArea(1, 3)] public string texteLocataireGeste = "Baissez puis remontez l'interrupteur pour commencer";
    [Tooltip("Locataire : prêt, il attend le visiteur.")]
    [TextArea(1, 3)] public string texteLocatairePret = "Attendez l'autre joueur, de l'autre côté de la porte";
    [Tooltip("Visiteur (écran de la chambre) : il n'a pas encore sonné.")]
    [TextArea(1, 3)] public string texteVisiteurSonner = "Sonnez pour commencer";
    [Tooltip("Visiteur : il a sonné, il attend le locataire (le décompte s'ajoute à la fin).")]
    [TextArea(1, 3)] public string texteVisiteurPret = "Attendez l'autre joueur, de l'autre côté de la porte";
    [Tooltip("Les deux écrans, quand les deux joueurs sont prêts (pendant le fondu vers la scène).")]
    [TextArea(1, 3)] public string texteDepart = "C'est parti !";

    [Tooltip("La couleur de la consigne (le texte que le joueur doit lire). Ambre : bien visible sur le noir, et différente du rouge et du vert des pastilles.")]
    public Color couleurConsigne = new Color(1f, 0.8f, 0.25f, 1f);

    [Tooltip("La couleur des noms sous les pastilles (« Vous », « L'autre joueur »).")]
    public Color couleurEtiquettes = Color.white;

    [Tooltip("Le texte de la consigne, par rapport à « Taille Texte » de l'écran titre (1,2 = 20 % plus gros).\n" +
             "Tout doit tenir dans le cercle de l'œillet : plus gros = le reste rapetisse un peu.")]
    [Range(0.5f, 2f)] public float agrandirTexte = 1.35f;

    [Tooltip("Les noms sous les pastilles, par rapport au texte de la consigne (1 = même taille).")]
    [Range(0.3f, 1.2f)] public float tailleEtiquettes = 0.75f;

    [Tooltip("Le logo sur CET écran (avec les pastilles), par rapport à « Taille Logo » : plus petit = plus de place pour le texte dans l'œillet.")]
    [Range(0.3f, 1f)] public float tailleLogoAvecPastilles = 0.7f;

    [Tooltip("Le vide entre le contenu et le bord de l'œillet sur CET écran (remplace « Marge Oeillet » de l'écran titre).\n" +
             "Plus petit = tout est plus gros, mais plus proche du bord du cercle.")]
    [Range(0f, 0.35f)] public float margeOeilletAvecPastilles = 0.05f;

    [Header("Son quand un joueur devient prêt")]
    [Tooltip("Joué SEULEMENT du côté du joueur qui vient d'agir : enceinte de la chambre pour le visiteur (sonnette),\n" +
             "enceinte du corridor pour le locataire (interrupteur). Voir Sons → ReglagesSons pour la gauche / droite.\n" +
             "Vide = Assets/Resources/Sons/joueur-pret.wav (une copie de « bonne-couleur » de Gabriel).")]
    public AudioClip sonPret;

    [Range(0f, 1f)] public float volumeSonPret = 0.8f;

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
    bool vuEnBas;            // l'interrupteur a été vers le bas pendant cet écran titre (le « geste » du locataire)
    bool locataireAvant;     // pour un battement plus fort quand le locataire devient prêt
    AudioSource sonChambre, sonCorridor;   // le son « prêt », un par côté (SortieSon : gauche / droite)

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
        if (indicateursJoueurs)
        {
            string texteJoueurs = texteDeLApercu == TexteApercu.InterrupteurEnBas ? texteLocataireMonter : texteVisiteurSonner;
            EcranTitre.MontrerApercu(this, ecranTitre, texteJoueurs, false, ApercuVoulu, Joueurs());
            return;
        }
        string texte = texteDeLApercu == TexteApercu.InterrupteurEnBas ? texteInterrupteurEnBas : TexteDeDepart;
        EcranTitre.MontrerApercu(this, ecranTitre, texte, false, ApercuVoulu);
    }

    public bool ApercuVoulu => apercuEcranTitre && afficherEcranTitre && gameObject.activeInHierarchy;

    protected override void Entrer()
    {
        Capteurs.EnvoyerOSC(adresseOscPorte, 0f);

        demarre = false;
        heureInterrupteur = heureSonnette = float.NegativeInfinity;
        vuEnBas = Capteurs.InterrupteurEnHaut == false;
        locataireAvant = false;

        // Pendant la pause, les capteurs n'envoient que ces deux événements-là.
        Capteurs.SonnetteEnPause += QuandSonnette;
        Capteurs.InterrupteurEnPause += GesteInterrupteur;
        abonne = true;

        if (afficherEcranTitre && indicateursJoueurs)
        {
            ecran = EcranTitre.Creer(ecranTitre, joueurs: Joueurs());
            PreparerSons();
            locataireAvant = LocatairePret;   // déjà prêt en arrivant : pas de son (il n'a rien fait)
            MettreAJourJoueurs();
        }
        else if (afficherEcranTitre)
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
        if (indicateursJoueurs)
        {
            if (demarre) return;
            heureSonnette = Time.time;   // le visiteur est prêt pendant « Duree Sonnette » secondes
            if (ecran != null) ecran.Coup();
            JouerPret(sonChambre);       // seulement dans l'enceinte du visiteur
            if (!LocatairePret) Debug.Log("[Étapes] Sonnette : le visiteur est prêt, on attend le locataire (interrupteur).");
            MettreAJourJoueurs();        // démarre tout de suite si le locataire est déjà prêt
            return;
        }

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
        if (indicateursJoueurs)
        {
            MettreAJourJoueurs();
            return;
        }

        // L'écran titre dit quoi faire : remonter l'interrupteur, ou sonner.
        if (ecran != null && sonnetteSeule && !demarre)
            ecran.ChangerTexte(InterrupteurEnBas ? texteInterrupteurEnBas : texteSonnetteSeule);
    }

    // ---------- Le départ avec les pastilles des deux joueurs ----------

    EcranTitre.Joueurs Joueurs() => new EcranTitre.Joueurs
    {
        etiquettes = new[] { etiquetteVous, etiquetteAutre },
        textesAMesurer = TextesPossibles(),
        echelleLogo = tailleLogoAvecPastilles,
        echelleTexte = agrandirTexte,
        echelleEtiquettes = tailleEtiquettes,
        margeOeillet = margeOeilletAvecPastilles,
        couleurTexte = couleurConsigne,
        couleurEtiquettes = couleurEtiquettes,
    };

    /// <summary>Le locataire est prêt : interrupteur vers le haut (et, avec Geste Interrupteur, après l'avoir bougé).</summary>
    bool LocatairePret => Capteurs.InterrupteurEnHaut == true && (!gesteInterrupteur || vuEnBas);

    /// <summary>Le visiteur est prêt pendant « Duree Sonnette » secondes après son coup de sonnette.</summary>
    bool VisiteurPret => Time.time - heureSonnette <= dureeSonnette;

    float SecondesVisiteur => Mathf.Max(0f, dureeSonnette - (Time.time - heureSonnette));

    /// <summary>Tous les textes que l'écran peut montrer : sa mise en page réserve la place du plus long.</summary>
    string[] TextesPossibles() => new[]
    {
        texteLocataireMonter, texteLocataireGeste, texteLocatairePret, texteVisiteurSonner,
        afficherDecompte ? $"{texteVisiteurPret} ({Mathf.CeilToInt(dureeSonnette)})" : texteVisiteurPret, texteDepart,
    };

    string TexteLocataire(bool pret)
    {
        if (pret) return texteLocatairePret;
        return Capteurs.InterrupteurEnHaut == true ? texteLocataireGeste : texteLocataireMonter;
    }

    string TexteVisiteur(bool pret)
    {
        if (!pret) return texteVisiteurSonner;
        return afficherDecompte ? $"{texteVisiteurPret} ({Mathf.Max(1, Mathf.CeilToInt(SecondesVisiteur))})" : texteVisiteurPret;
    }

    /// <summary>Chaque image : les pastilles, le texte de chaque joueur, et le départ quand les deux sont prêts.</summary>
    void MettreAJourJoueurs()
    {
        if (demarre) return;
        if (Capteurs.InterrupteurEnHaut == false) vuEnBas = true;

        bool locataire = LocatairePret;
        bool visiteur = VisiteurPret;
        if (locataire && !locataireAvant)
        {
            if (ecran != null) ecran.Coup();
            JouerPret(sonCorridor);      // seulement dans l'enceinte du locataire
        }
        locataireAvant = locataire;

        if (ecran != null)
        {
            ecran.MontrerJoueurs(visiteur, locataire);
            ecran.ChangerTexte(EcranTitre.Corridor, TexteLocataire(locataire));
            ecran.ChangerTexte(EcranTitre.Chambre, TexteVisiteur(visiteur));
        }

        if (locataire && visiteur && demarrerAuPremierContact)
            Demarrer("Les deux joueurs sont prêts (interrupteur vers le haut + sonnette) : l'expérience commence.");
    }

    /// <summary>Deux AudioSource enfants de l'étape, une par côté : SortieSon envoie chacune dans son enceinte.</summary>
    void PreparerSons()
    {
        AudioClip clip = sonPret != null ? sonPret : Resources.Load<AudioClip>("Sons/joueur-pret");
        if (clip == null) { Debug.LogWarning("[Étapes] Pas de son « prêt » (Assets/Resources/Sons/joueur-pret.wav introuvable)."); return; }
        if (sonChambre == null) sonChambre = CreerSon("Son prêt (chambre, visiteur)", Espace.Chambre);
        if (sonCorridor == null) sonCorridor = CreerSon("Son prêt (corridor, locataire)", Espace.Corridor);
        sonChambre.clip = sonCorridor.clip = clip;
    }

    AudioSource CreerSon(string nom, Espace espace)
    {
        var objet = new GameObject(nom);
        objet.transform.SetParent(transform, false);
        var source = objet.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        var sortie = objet.AddComponent<SortieSon>();
        sortie.espace = espace;
        sortie.Appliquer();
        return source;
    }

    void JouerPret(AudioSource source)
    {
        if (source == null || source.clip == null) return;
        SortieSon sortie = source.GetComponent<SortieSon>();
        if (sortie != null) sortie.Appliquer();   // la bonne enceinte et le volume de la pièce, tout de suite
        source.PlayOneShot(source.clip, volumeSonPret);
    }

    void GesteInterrupteur()
    {
        heureInterrupteur = Time.time;
        if (indicateursJoueurs) return;   // les pastilles lisent la position de l'interrupteur à chaque image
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

        // Les deux pastilles vertes et « C'est parti ! » pendant le fondu vers la scène.
        if (ecran != null && indicateursJoueurs)
        {
            ecran.MontrerJoueurs(true, true);
            ecran.ChangerTexte(texteDepart);
            ecran.Coup();
        }

        // Avec l'écran titre, le jeu est déjà en mode lumières (la pause empêche l'interrupteur de le changer).
        // Sans écran titre, on y revient ici. Avant Terminer() : « demarre » ignore l'événement qui en découle.
        Capteurs.ForcerModeLumieres();
        Terminer();
    }

    public override string InfoOperateur()
    {
        string pause = Capteurs.EnPause ? "\nObjets en pause (écran titre) : ni lumières ni sons d'objets." : "";

        if (!demarrerAuPremierContact) return "En attente des joueurs : appuyer sur Ctrl+N (ou Page Down) pour démarrer." + pause;

        if (indicateursJoueurs)
        {
            string locataire = LocatairePret ? "<color=#70ff90>PRÊT</color>"
                             : Capteurs.InterrupteurEnHaut == null ? "interrupteur inconnu (TouchDesigner ?)"
                             : Capteurs.InterrupteurEnHaut == true ? "en haut, doit le baisser puis le remonter"
                             : "interrupteur vers le BAS";
            string visiteur = VisiteurPret ? $"<color=#70ff90>PRÊT</color> (encore {SecondesVisiteur:0.0} s)" : "pas encore sonné";
            return "En attente des joueurs (pastilles) : interrupteur vers le haut + sonnette, à moins de " +
                   $"{dureeSonnette:0.#} s d'écart. Clavier : L (deux fois) puis S. Ou Ctrl+N (Page Down).\n" +
                   $"Locataire : {locataire} · Visiteur : {visiteur}" + pause;
        }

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

using UnityEngine;

/// <summary>Une couleur avec un nom lisible (affiché dans le panneau opérateur).</summary>
[System.Serializable]
public class CouleurNommee
{
    public string nom;
    public Color couleur = Color.white;

    public CouleurNommee() { }

    public CouleurNommee(string nom, Color couleur)
    {
        this.nom = nom;
        this.couleur = couleur;
    }
}

/// <summary>Une tête : ce qui la distingue (écrit dans le journal), son numéro et son modèle 3D.</summary>
[System.Serializable]
public class Tete
{
    [Tooltip("Ce qui la distingue des autres têtes. C'est le nom écrit dans le journal.")]
    public string description;

    [Tooltip("Son numéro dans le journal. Le code du numpad = les numéros des 2 têtes tombées, dans l'ordre de chute (4 chiffres).\n" +
             "DEUX chiffres (10 à 99), différent pour chaque tête. Pas de 0 au début : il disparaîtrait du code envoyé à TouchDesigner.")]
    public string numero;

    [Tooltip("Le prefab de la tête (Assets/Prefabs/Tetes). Seules les têtes tirées au hasard sont créées pendant le jeu.\n" +
             "Le menu « La Porte → Finaliser les têtes » les assigne tout seul.")]
    public GameObject modele;

    public Tete() { }

    public Tete(string description, string numero)
    {
        this.description = description;
        this.numero = numero;
    }
}

/// <summary>
/// TOUT ce qu'on peut ajuster dans les énigmes, au même endroit.
/// On change les solutions ici, sans toucher au code.
/// </summary>
public class ReglagesJeu : MonoBehaviour
{
    public static ReglagesJeu Instance { get; private set; }

    [Header("Énigme des couleurs (Partie A)")]
    [Tooltip("Les couleurs que le heurtoir fait défiler sur la lampe sur pied, dans l'ordre.\n" +
             "Remplacées au lancement par « Couleurs Hex » (plus bas) si cette liste-là n'est pas vide.")]
    public CouleurNommee[] couleursLampe =
    {
        new CouleurNommee("Bleu",  new Color(0.20f, 0.45f, 0.85f)),
        new CouleurNommee("Rouge", new Color(0.90f, 0.25f, 0.25f)),
        new CouleurNommee("Vert",  new Color(0.25f, 0.75f, 0.45f)),
    };

    [Tooltip("LES COULEURS DE LA LED DE L'ARDUINO, en hexadécimal, DANS LE MÊME ORDRE que « colors[] » dans le code Arduino\n" +
             "(arduino_colors.ino). Elles REMPLACENT « Couleurs Lampe » ci-dessus au lancement du jeu : la lampe de Unity\n" +
             "et la LED passent par les mêmes couleurs, dans le même ordre.\n" +
             "ATTENTION : la LED est à ANODE COMMUNE, l'Arduino écrit donc l'INVERSE de chaque couleur (255 − la valeur) :\n" +
             "   Bleu #3373D9 = {51, 115, 217} dans Unity → {204, 140, 38} dans l'Arduino (255 − 51, 255 − 115, 255 − 217).\n" +
             "Changer une couleur = la changer ICI et dans l'Arduino (même place, valeurs inversées).\n" +
             "AUTANT de couleurs ici que dans l'Arduino (3 : Bleu, Rouge, Vert), sinon la lampe et la LED ne suivent plus.\n" +
             "VIDE = on garde « Couleurs Lampe » telles quelles.")]
    public string[] couleursHex = { "#3373D9", "#E64040", "#40BF73" };

    [Tooltip("Le nom de chaque couleur de « Couleurs Hex » (même place). Affiché dans le panneau opérateur.")]
    public string[] nomsCouleursHex = { "Bleu", "Rouge", "Vert" };

    [Tooltip("La bonne combinaison : le numéro de chaque couleur dans la liste ci-dessus (0 = la première).\n" +
             "C'est aussi l'ordre affiché sur les lumières du corridor.\n" +
             "Avec « Couleurs Au Hasard » coché, seul le NOMBRE de couleurs compte ici (une par lumière du code) :\n" +
             "les couleurs elles-mêmes sont tirées au hasard à chaque partie (toutes différentes; avec 3 couleurs\n" +
             "et 3 lumières, ce sont les 3 couleurs dans un ordre au hasard).")]
    public int[] ordreCouleurs = { 0, 2, 1 };   // Bleu → Vert → Rouge (si pas au hasard)

    [Tooltip("Coché : à chaque partie, la combinaison est tirée au hasard (des couleurs toutes différentes),\n" +
             "pour que ce ne soit pas toujours la même. Décoché : on garde « Ordre Couleurs » tel quel.")]
    public bool couleursAuHasard = true;

    [Header("Les têtes et le code du numpad (Partie A ét. 4 + Partie B)")]
    [Tooltip("Les têtes possibles. À chaque partie, 2 sont choisies au hasard : ce sont elles qui tombent, dans un ordre au hasard.\n" +
             "Chaque tête a un numéro à 2 chiffres : 2 têtes = un code à 4 chiffres.\n" +
             "Le journal montre toutes les têtes avec leur numéro : celles qui ne tombent pas servent de leurres.")]
    public Tete[] tetes =
    {
        new Tete("Moustachu", "47"),
        new Tete("Chauve",    "73"),
        new Tete("Afro",      "25"),
        new Tete("Lunettes",  "91"),
        new Tete("Rousse",    "58"),
    };

    [Header("Code de l'Arduino (les têtes suivent le code que l'Arduino a tiré)")]
    [Tooltip("COCHÉ : c'est l'ARDUINO qui choisit le code (changeCode, ex. 9147) et l'envoie par TouchDesigner sur /code_tetes.\n" +
             "Unity fait tomber les têtes de ce code, dans cet ordre (91 puis 47), et les journaux suivent.\n" +
             "Si le code change avant que les têtes tombent (touche * du keypad), Unity refait les têtes.\n" +
             "Tant qu'aucun code n'est arrivé (ex. test au clavier) : « Tetes Fixes », sinon au hasard, comme avant.\n" +
             "DÉCOCHÉ : Unity ignore le code de l'Arduino.")]
    public bool codeDeLArduino = true;

    [Header("Têtes fixes (ex. générale : code 9147 dans l'Arduino)")]
    [Tooltip("COCHÉ : toujours les mêmes 2 têtes, dans cet ordre (« 1re Tete » puis « 2e Tete ») : le code est toujours le même.\n" +
             "DÉCOCHÉ : 2 têtes au hasard à chaque partie (le code change).\n" +
             "À changer AVANT de lancer Play : le jeu le lit au chargement de la scène.")]
    public bool tetesFixes = true;

    [Tooltip("Le numéro de la tête qui tombe EN PREMIER (un numéro de la liste « Tetes » ci-dessus). 91 = Lunettes.")]
    public string premiereTete = "91";

    [Tooltip("Le numéro de la tête qui tombe EN DEUXIÈME (un numéro de la liste « Tetes » ci-dessus). 47 = Moustachu.\n" +
             "Code = 1re tête puis 2e tête : 91 + 47 = 9147.")]
    public string deuxiemeTete = "47";

    /// <summary>Combien de têtes tombent à chaque partie (il faut au moins autant d'emplacements sur « Têtes qui tombent »).</summary>
    public const int NombreDeTetesQuiTombent = 2;

    /// <summary>
    /// Combien de journaux tombent sur la table à l'étape 2 : ceux des têtes tombées + des leurres
    /// (les journaux d'autres têtes, au hasard), pour qu'on doive trouver les bons visages.
    /// Après l'avoir changé : menu « La Porte → Brancher les journaux » (il ajoute les places sur la table).
    /// </summary>
    public const int NombreDeJournauxSurLaTable = 4;

    /// <summary>Combien de chiffres a le numéro de chaque tête (2 têtes × 2 chiffres = un code à 4 chiffres).</summary>
    public const int ChiffresParTete = 2;

    /// <summary>Les têtes tombées cette partie (leur place dans « tetes »), dans l'ordre de chute.</summary>
    public int[] TetesTombees { get; private set; } = new int[0];

    /// <summary>
    /// Le code à entrer sur le numpad cette partie : les numéros des têtes tombées, dans l'ordre de chute (ex. « 9125 »).
    /// Il change à chaque partie : Unity l'envoie à TouchDesigner (voir l'étape « 3 - Code du numpad »).
    /// </summary>
    public string CodeNumpad { get; private set; } = "";

    /// <summary>Le dernier code reçu de l'Arduino (ex. « 9147 »), ou "" si aucun. « static » : gardé quand la scène est rechargée.</summary>
    public static string CodeArduino { get; private set; } = "";

    /// <summary>Les têtes ont changé pendant la partie (nouveau code de l'Arduino) : TetesQuiTombent les refait.</summary>
    public static event System.Action TetesChangees;


    void Awake()
    {
        Instance = this;
        AppliquerCouleursHex();
        if (couleursAuHasard) ChoisirCouleurs();
        VerifierNumeros();
        ChoisirTetes();
    }

    /// <summary>
    /// Tire au hasard la combinaison de couleurs (autant que dans « ordreCouleurs », toutes différentes).
    /// Appelé à chaque chargement de la scène, comme les têtes : recommencer = nouvelle combinaison.
    /// La combinaison peut utiliser TOUTES les couleurs (3 couleurs, 3 lumières : un ordre au hasard des 3).
    /// </summary>
    public void ChoisirCouleurs()
    {
        int nombre = Mathf.Min(ordreCouleurs.Length, couleursLampe.Length);
        if (nombre < ordreCouleurs.Length)
        {
            Debug.LogError($"[Couleurs] Il faut au moins {ordreCouleurs.Length} couleurs dans ReglagesJeu → Couleurs Lampe " +
                           $"(une par lumière du code; il y en a {couleursLampe.Length}).");
        }

        int[] melange = Melanger(couleursLampe.Length);
        ordreCouleurs = new int[nombre];
        for (int i = 0; i < nombre; i++) ordreCouleurs[i] = melange[i];

        Debug.Log($"[Couleurs] Cette partie : {TexteOrdreCouleurs()}");
    }

    /// <summary>
    /// « Couleurs Hex » (les couleurs de la LED de l'Arduino) remplacent « Couleurs Lampe ».
    /// Une seule couleur invalide (ex. « #12345 ») : on garde « Couleurs Lampe » au complet, avec une erreur dans la Console.
    /// </summary>
    void AppliquerCouleursHex()
    {
        if (couleursHex == null || couleursHex.Length == 0) return;

        var couleurs = new CouleurNommee[couleursHex.Length];
        for (int i = 0; i < couleursHex.Length; i++)
        {
            string hex = (couleursHex[i] ?? "").Trim();
            if (!hex.StartsWith("#")) hex = "#" + hex;

            if (!ColorUtility.TryParseHtmlString(hex, out Color couleur))
            {
                Debug.LogError($"[Couleurs] ReglagesJeu → Couleurs Hex, élément {i} : « {couleursHex[i]} » n'est pas une couleur (ex. #CC9C26). " +
                               "On garde « Couleurs Lampe ».");
                return;
            }

            string nom = nomsCouleursHex != null && i < nomsCouleursHex.Length && !string.IsNullOrWhiteSpace(nomsCouleursHex[i])
                ? nomsCouleursHex[i].Trim()
                : $"Couleur {i}";
            couleurs[i] = new CouleurNommee(nom, couleur);
        }

        couleursLampe = couleurs;

        string liste = "";
        for (int i = 0; i < couleurs.Length; i++) liste += (i > 0 ? ", " : "") + $"{i} {couleurs[i].nom} {couleursHex[i]}";
        Debug.Log($"[Couleurs] Couleurs de la LED de l'Arduino : {liste}");
    }

    /// <summary>Les nombres 0, 1, 2... (n-1) dans un ordre au hasard (mélange de Fisher-Yates).</summary>
    static int[] Melanger(int n)
    {
        int[] melange = new int[n];
        for (int i = 0; i < n; i++) melange[i] = i;
        for (int i = n - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (melange[i], melange[j]) = (melange[j], melange[i]);
        }
        return melange;
    }

    /// <summary>Chaque numéro doit avoir 2 chiffres, sans 0 au début, et être différent des autres.</summary>
    void VerifierNumeros()
    {
        for (int i = 0; i < tetes.Length; i++)
        {
            string numero = tetes[i].numero ?? "";
            bool bonFormat = numero.Length == ChiffresParTete && numero[0] != '0';
            foreach (char c in numero) bonFormat &= char.IsDigit(c);

            if (!bonFormat)
            {
                Debug.LogError($"[Têtes] « {tetes[i].description} » a le numéro « {numero} » : il faut {ChiffresParTete} chiffres, sans 0 au début (ex. 47).");
            }

            for (int j = 0; j < i; j++)
            {
                if (tetes[j].numero == numero)
                {
                    Debug.LogError($"[Têtes] « {tetes[i].description} » et « {tetes[j].description} » ont le même numéro ({numero}).");
                }
            }
        }
    }

    /// <summary>
    /// Tire les têtes qui tombent, dans un ordre au hasard, et calcule le code qui va avec.
    /// Appelé à chaque chargement de la scène. Ordre : le code de l'Arduino, sinon les têtes fixes, sinon au hasard.
    /// Au hasard : recommencer (Ctrl+R) = nouvelles têtes, nouveau code; rejouer une étape (Ctrl+E, Ctrl+P) = le même code.
    /// </summary>
    public void ChoisirTetes()
    {
        // Le code tiré par l'Arduino (reçu par /code_tetes) : ses têtes, dans cet ordre.
        if (codeDeLArduino && CodeArduino.Length > 0 && TetesDuCode(CodeArduino, out int[] duCode))
        {
            TetesTombees = duCode;
            CodeNumpad = CodeArduino;
            Debug.Log($"[Têtes] Code de l'ARDUINO : {TexteTetesTombees()} → code {CodeNumpad}");
            return;
        }

        // Têtes fixes : celles choisies, dans cet ordre. Si un numéro n'existe pas : au hasard, comme d'habitude.
        if (tetesFixes && TetesChoisies(out int[] fixes))
        {
            TetesTombees = fixes;
            CodeNumpad = "";
            foreach (int place in fixes) CodeNumpad += tetes[place].numero;
            Debug.Log($"[Têtes] Têtes FIXES (ReglagesJeu → Tetes Fixes) : {TexteTetesTombees()} → code {CodeNumpad}");
            return;
        }

        // Le tirage de cette partie, s'il y en a déjà un : rejouer une étape (Ctrl+E, Ctrl+P, la liste) recharge la scène,
        // mais c'est la même partie, donc le même code. Il est oublié seulement à une nouvelle partie (NouvellePartie).
        if (TirageEncoreValide())
        {
            TetesTombees = (int[])tirageDeLaPartie.Clone();
            CodeNumpad = "";
            foreach (int place in TetesTombees) CodeNumpad += tetes[place].numero;
            Debug.Log($"[Têtes] Même partie (étape rejouée) : {TexteTetesTombees()} → code {CodeNumpad} (gardé jusqu'à Ctrl+R)");
            return;
        }

        // Mélanger les places 0, 1, 2, 3, 4, puis garder les 2 premières.
        int[] melange = Melanger(tetes.Length);

        int nombre = Mathf.Min(NombreDeTetesQuiTombent, melange.Length);
        if (nombre < NombreDeTetesQuiTombent)
        {
            Debug.LogError($"[Têtes] Il faut au moins {NombreDeTetesQuiTombent} têtes dans ReglagesJeu → Tetes (il y en a {tetes.Length}).");
        }

        TetesTombees = new int[nombre];
        CodeNumpad = "";
        for (int i = 0; i < nombre; i++)
        {
            TetesTombees[i] = melange[i];
            CodeNumpad += tetes[melange[i]].numero;
        }

        tirageDeLaPartie = (int[])TetesTombees.Clone();
        Debug.Log($"[Têtes] Cette partie : {TexteTetesTombees()} → code {CodeNumpad}");
    }

    /// <summary>
    /// Les têtes tirées au hasard pour la partie en cours (sans code de l'Arduino ni têtes fixes).
    /// « static » : gardées quand la scène est rechargée pour rejouer une étape. null = pas encore tirées.
    /// </summary>
    static int[] tirageDeLaPartie;

    /// <summary>
    /// Une nouvelle partie commence (retour à l'écran titre : Ctrl+R, la fin, le jumpscare, l'inactivité) :
    /// le prochain chargement de la scène tire de nouvelles têtes au hasard, donc un nouveau code.
    /// Appelé par GestionnaireEtapes.AllerA(0). Le code de l'Arduino, lui, reste celui de l'Arduino.
    /// </summary>
    public static void NouvellePartie()
    {
        tirageDeLaPartie = null;
    }

    bool TirageEncoreValide()
    {
        if (tirageDeLaPartie == null || tirageDeLaPartie.Length != Mathf.Min(NombreDeTetesQuiTombent, tetes.Length)) return false;
        foreach (int place in tirageDeLaPartie)
        {
            if (place < 0 || place >= tetes.Length) return false;
        }
        return true;
    }

    /// <summary>
    /// La place dans « tetes » de « 1re Tete » et « 2e Tete ».
    /// false (avec une erreur dans la Console) si un numéro n'existe pas ou si c'est deux fois la même tête.
    /// </summary>
    bool TetesChoisies(out int[] places)
    {
        string[] numeros = { (premiereTete ?? "").Trim(), (deuxiemeTete ?? "").Trim() };
        return TetesDesNumeros(numeros, "Têtes fixes", out places);
    }

    /// <summary>« 9147 » → la place de la tête 91, puis celle de la tête 47. false (erreur dans la Console) si ce n'est pas un code valide.</summary>
    bool TetesDuCode(string code, out int[] places)
    {
        places = null;
        int longueur = NombreDeTetesQuiTombent * ChiffresParTete;
        if (code.Length != longueur)
        {
            Debug.LogError($"[Têtes] Code de l'Arduino « {code} » : il faut {longueur} chiffres. Têtes au hasard à la place.");
            return false;
        }

        string[] numeros = new string[NombreDeTetesQuiTombent];
        for (int i = 0; i < numeros.Length; i++) numeros[i] = code.Substring(i * ChiffresParTete, ChiffresParTete);
        return TetesDesNumeros(numeros, $"Code de l'Arduino « {code} »", out places);
    }

    /// <summary>La place dans « tetes » de chaque numéro. false (erreur dans la Console) si un numéro n'existe pas ou revient deux fois.</summary>
    bool TetesDesNumeros(string[] numeros, string source, out int[] places)
    {
        places = new int[numeros.Length];

        for (int i = 0; i < numeros.Length; i++)
        {
            string numero = numeros[i];
            places[i] = System.Array.FindIndex(tetes, t => t != null && t.numero == numero);

            if (places[i] < 0)
            {
                Debug.LogError($"[Têtes] {source} : aucune tête n'a le numéro « {numero} » (ReglagesJeu → Tetes). Têtes au hasard à la place.");
                return false;
            }
        }

        for (int i = 0; i < places.Length; i++)
        {
            if (System.Array.IndexOf(places, places[i], 0, i) >= 0)
            {
                Debug.LogError($"[Têtes] {source} : la même tête ({numeros[i]}) deux fois. Têtes au hasard à la place.");
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Capteurs : l'Arduino envoie son code (ex. 9147) EN CONTINU par TouchDesigner. Seul un NOUVEAU code fait quelque chose :
    /// on retient le code; si les têtes ne sont pas encore tombées, on les refait avec ce code (et les journaux suivront).
    /// </summary>
    public static void RecevoirCodeArduino(float valeur)
    {
        int nombre = Mathf.RoundToInt(valeur);
        if (nombre <= 0) return;   // 0 = pas encore de code
        string code = nombre.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (code == CodeArduino) return;

        CodeArduino = code;
        Debug.Log($"[Têtes] Nouveau code reçu de l'Arduino : {code}");

        ReglagesJeu reglages = Instance;
        if (reglages == null || !reglages.codeDeLArduino || code == reglages.CodeNumpad) return;

        TetesQuiTombent tetesQuiTombent = FindFirstObjectByType<TetesQuiTombent>();
        if (tetesQuiTombent != null && tetesQuiTombent.DejaLachees)
        {
            Debug.LogWarning($"[Têtes] Le code de l'Arduino a changé ({code}), mais les têtes sont déjà tombées : " +
                             "il servira à la prochaine partie. Pour cette partie, le bon code reste " + reglages.CodeNumpad + " dans Unity.");
            return;
        }

        reglages.ChoisirTetes();
        TetesChangees?.Invoke();
    }

    /// <summary>Ex. : « Lunettes (91) → Afro (25) ».</summary>
    public string TexteTetesTombees()
    {
        string texte = "";
        for (int i = 0; i < TetesTombees.Length; i++)
        {
            if (i > 0) texte += " → ";
            Tete tete = tetes[TetesTombees[i]];
            texte += $"{tete.description} ({tete.numero})";
        }
        return texte;
    }

    public Color Couleur(int index)
    {
        return couleursLampe[Mathf.Clamp(index, 0, couleursLampe.Length - 1)].couleur;
    }

    public string NomCouleur(int index)
    {
        if (index < 0 || index >= couleursLampe.Length) return $"(couleur {index} inexistante!)";
        return couleursLampe[index].nom;
    }

    /// <summary>Ex. : « Bleu → Vert → Rouge ».</summary>
    public string TexteOrdreCouleurs()
    {
        string texte = "";
        for (int i = 0; i < ordreCouleurs.Length; i++)
        {
            if (i > 0) texte += " → ";
            texte += NomCouleur(ordreCouleurs[i]);
        }
        return texte;
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;
using extOSC;

/// <summary>
/// LE point d'entrée de tout ce qui vient du monde physique.
///
///   Arduino → TouchDesigner → OSC → Capteurs → événements que le reste du jeu écoute.
///
/// Le clavier de debug et le panneau opérateur appellent les MÊMES méthodes
/// (DeclencherSonnette, ChangerInterrupteur...). Le jeu ne fait donc jamais la différence
/// entre la vraie sonnette et la touche S du clavier.
///
/// Pour écouter un capteur dans un autre script :
///     void OnEnable()  { Capteurs.Sonnette += QuandSonnette; }
///     void OnDisable() { Capteurs.Sonnette -= QuandSonnette; }   // toujours se désabonner!
/// </summary>
public class Capteurs : MonoBehaviour
{
    [Header("Réception OSC (TouchDesigner → Unity)")]
    public OSCReceiver recepteur;

    [Header("Envoi OSC (Unity → TouchDesigner)")]
    [Tooltip("Pour envoyer à TouchDesigner le code du numpad (il change à chaque partie) et, plus tard, la serrure.\n" +
             "Vide = créé tout seul quand le jeu roule (avec « Port Touch Designer » ci-dessous).\n" +
             "Rempli = on garde ses réglages (seule son IP suit « Trouver Ip Touch Designer », si cochée).")]
    public OSCTransmitter transmetteur;

    [Tooltip("Coché : Unity répond à l'ordi qui lui envoie l'OSC. L'IP de TouchDesigner est trouvée toute seule, " +
             "dès son premier message : rien à écrire, même si l'IP change (autre réseau, autre ordi).\n" +
             "Décoché : Unity envoie à « Ip Touch Designer ».")]
    public bool trouverIpTouchDesigner = true;

    [Tooltip("L'IP de l'ordi de TouchDesigner (ex. 192.168.1.30). Utilisée si la case du dessus est décochée, " +
             "ou en attendant le premier message de TouchDesigner. Vide = attendre son premier message.")]
    public string ipTouchDesigner = "";

    [Tooltip("Le port où TouchDesigner écoute (le « Network Port » de son OSC In DAT). 7001 par défaut.")]
    public int portTouchDesigner = 7001;

    [Header("Adresses OSC — à valider avec l'équipe TouchDesigner")]
    [Tooltip("Angle de la poignée, de -1 à 1.")]
    public string adressePoignee = "/rotation";
    [Tooltip("1 = appuyée, 0 = relâchée.")]
    public string adresseSonnette = "/sonette";
    [Tooltip("1 = un coup a été détecté.")]
    public string adresseHeurtoir = "/vibration";
    [Tooltip("La position de l'interrupteur : 1 ou 0 (voir « Mode Selon Position » plus bas).")]
    public string adresseInterrupteur = "/switch";
    [Tooltip("TouchDesigner vérifie le code et envoie EN CONTINU : 0 = rien, 1 = bon code, -1 = mauvais code.\n" +
             "Un essai compte quand la valeur CHANGE (0 → 1 ou 0 → -1). Revenir à 0 entre deux essais.")]
    public string adresseNumpad = "/resultat";
    [Tooltip("La couleur que la LED de l'Arduino affiche (son « currentIndex », 0 à 2 = la place dans ReglagesJeu → Couleurs Hex).\n" +
             "Dès qu'elle arrive, la lampe de Unity affiche TOUJOURS cette couleur (c'est l'Arduino qui décide).\n" +
             "Sans ce message : la lampe change de couleur toute seule à chaque coup de heurtoir, comme avant.")]
    public string adresseCouleurLampe = "/couleur";
    [Tooltip("Le code que l'Arduino a tiré au hasard (ex. 9147 = tête 91 puis tête 47), en continu.\n" +
             "Unity fait tomber ces têtes (ReglagesJeu → Code De L'Arduino). Vide = ignoré.")]
    public string adresseCodeTetes = "/code";

    [Header("Interrupteur")]
    [Tooltip("COCHÉ (synchronisé) : la POSITION de l'interrupteur décide du mode, en tout temps :\n" +
             "   /switch = 1 → mode LUMIÈRES (normal) · /switch = 0 → mode COULEURS.\n" +
             "   Seules exceptions : l'écran titre et l'intro du monstre (rien ne change); le mode suit l'interrupteur juste après.\n" +
             "   Les étapes qui « passent en mode lumières » ne le forcent plus : l'interrupteur a toujours raison.\n" +
             "DÉCOCHÉ (ancien comportement) : chaque BASCULE change le mode, peu importe la position.")]
    public bool modeSelonPosition = true;

    [Header("Anti-rebond (secondes)")]
    [Tooltip("Temps minimum entre deux coups de heurtoir. Augmenter si un seul coup compte plusieurs fois.")]
    public float delaiHeurtoir = 0.25f;
    [Tooltip("Temps minimum entre deux coups de sonnette.")]
    public float delaiSonnette = 0.3f;

    [Header("Poignée")]
    [Tooltip("Plus petit mouvement de la poignée qui compte comme un contact (pour le retour automatique au début).\n" +
             "Augmenter si le capteur « tremble » : sinon le jeu croit que quelqu'un touche toujours la poignée.")]
    public float seuilBruitPoignee = 0.02f;


    // ---------- Les événements que le jeu écoute ----------

    public static event Action Sonnette;
    public static event Action Heurtoir;
    public static event Action<bool> Interrupteur;   // true = allumé
    public static event Action<bool> CodeNumpad;     // true = bon code, false = mauvais code


    // ---------- La pause (écran titre) ----------

    /// <summary>
    /// true pendant l'écran titre, jusqu'à la fin du fondu (c'est EcranTitre qui le met).
    /// Les objets ne réagissent plus : aucun événement normal (lumières, lampe, étincelles, sons, étapes),
    /// la poignée reste droite et l'interrupteur ne change pas de mode (le jeu reste en mode lumières).
    /// Seuls SonnetteEnPause et InterrupteurEnPause sont envoyés, pour l'écran titre.
    /// </summary>
    public static bool EnPause { get; private set; }

    public static event Action SonnetteEnPause;
    public static event Action InterrupteurEnPause;

    public static void MettreEnPause(bool pause)
    {
        EnPause = pause;
    }

    /// <summary>
    /// true pendant l'INTRO DU MONSTRE (MonstreDirecteur) : les joueurs ne peuvent rien faire.
    /// Sonnette, heurtoir, poignée et numpad sont ignorés; l'interrupteur ne change pas de mode
    /// (sa position actuelle est retenue : la prochaine bascule après l'intro change le mode).
    /// Les touches de simulation du clavier (S, H, L...) passent par les mêmes méthodes : bloquées aussi.
    /// </summary>
    public static bool InteractionsBloquees => MonstreDirecteur.IntroEnCours;

    /// <summary>
    /// Ce que les LUMIÈRES affichent : le mode couleurs (InterrupteurAllume), SAUF pendant l'intro du monstre,
    /// qui se joue toujours en mode lumières (plafond de la chambre allumé, corridor en blanc) : on doit voir le monstre,
    /// même si l'interrupteur physique est levé au début de l'expérience. Après l'intro, les lumières suivent l'interrupteur.
    /// </summary>
    public static bool ModeCouleursAffiche => InterrupteurAllume && !MonstreDirecteur.IntroEnCours;

    /// <summary>
    /// La couleur de la LED de l'Arduino (« currentIndex » : sa place dans ReglagesJeu → Couleurs Hex),
    /// ou -1 tant que TouchDesigner ne l'a jamais envoyée. « static » : l'Arduino garde sa couleur quand la scène recommence.
    /// </summary>
    public static int CouleurArduino { get; private set; } = -1;

    /// <summary>
    /// La position de l'interrupteur PHYSIQUE : true = vers le haut (/switch = 1), false = vers le bas (0),
    /// null = TouchDesigner ne l'a jamais envoyée (ex. tests au clavier). Mise à jour même pendant l'écran titre.
    /// </summary>
    public static bool? InterrupteurEnHaut => positionPhysique;


    // ---------- L'état actuel du matériel ----------
    // « static » : ces valeurs survivent au rechargement de la scène quand on saute à une étape
    // ou qu'on rejoue une étape. Quand l'expérience RECOMMENCE AU DÉBUT, RemettreAZero() les remet au repos.

    public static float AnglePoignee { get; private set; }        // de -1 à 1

    /// <summary>
    /// Le MODE que le jeu utilise (pas forcément la position physique, voir ForcerModeLumieres) :
    ///   false = mode lumières : plafond de la pièce allumé, lampe éteinte, corridor tout allumé en blanc;
    ///   true  = mode couleurs : lampe allumée, plafond éteint, corridor sombre avec les couleurs du code.
    /// </summary>
    public static bool InterrupteurAllume { get; private set; }

    // La dernière position physique reçue (null = rien reçu encore), et si le mode est inversé par rapport à elle.
    // Après un forçage, l'interrupteur physique n'est plus dans la « bonne » position : chaque bascule change quand même le mode.
    static bool? positionPhysique;
    static bool modeInverse;
    public static float HeureDernierContact { get; private set; } // Time.time de la dernière interaction


    // ---------- Pour le moniteur OSC du panneau opérateur ----------

    public class MessageRecu
    {
        public string valeur;
        public float heure;
        public string ip;   // l'ordi qui l'a envoyé (vide si inconnu)
    }

    /// <summary>Le dernier message reçu sur chaque adresse OSC (même les adresses inconnues).</summary>
    public static readonly Dictionary<string, MessageRecu> DerniersMessages = new Dictionary<string, MessageRecu>();

    /// <summary>
    /// Texte du genre « réception : port 7000 · IP de cet ordi : 192.168.1.20 (en0) · envoi : 192.168.1.30:7001 ».
    /// Toutes les IP de l'ordi sont affichées (Wi-Fi, câble...) : TouchDesigner doit envoyer à celle du même réseau que lui.
    /// </summary>
    public static string TexteConnexion => $"{texteReception}\n{TexteEnvoi}";

    static string texteReception = "Aucun récepteur OSC";

    // L'IP de TouchDesigner trouvée dans ses messages. « static » : gardée quand la scène se recharge.
    static string ipTrouvee;


    static Capteurs instance;
    bool transmetteurCree;      // true = l'OSCTransmitter a été créé par ce script (pas assigné dans la scène)
    DetecteurAppui detecteurSonnette;
    DetecteurAppui detecteurHeurtoir;
    bool codeDejaRecu;          // false tant qu'aucune valeur /code n'est arrivée depuis le chargement
    int etatCodePrecedent;      // 0 = rien, 1 = bon, -1 = mauvais


    void Awake()
    {
        instance = this;
        detecteurSonnette = new DetecteurAppui(delaiSonnette);
        detecteurHeurtoir = new DetecteurAppui(delaiHeurtoir);
    }

    void Start()
    {
        PreparerEnvoi();

        if (recepteur == null)
        {
            texteReception = "<color=#ff7070>Aucun OSCReceiver sur Jeu → Capteurs</color>";
            Debug.LogError("[Capteurs] Aucun OSCReceiver assigné : seul le clavier de debug va fonctionner.");
            return;
        }

        texteReception = $"Réception : port {recepteur.LocalPort} · IP de cet ordi : {AdressesIP()}";
        Debug.Log($"[Capteurs] OSC — {texteReception}. TouchDesigner doit envoyer à une de ces IP, sur le port {recepteur.LocalPort}.");

        recepteur.Bind("*", NoterPourLeMoniteur);   // "*" = toutes les adresses
        recepteur.Bind(adressePoignee, message => ChangerPoignee(LireNombre(message)));
        recepteur.Bind(adresseInterrupteur, message => ChangerInterrupteur(LireNombre(message) >= 0.5f));
        recepteur.Bind(adresseNumpad, message => RecevoirCodeNumpad(LireNombre(message)));
        if (!string.IsNullOrEmpty(adresseCodeTetes))
            recepteur.Bind(adresseCodeTetes, message => ReglagesJeu.RecevoirCodeArduino(LireNombre(message)));
        if (!string.IsNullOrEmpty(adresseCouleurLampe))
            recepteur.Bind(adresseCouleurLampe, message => RecevoirCouleurArduino(Mathf.RoundToInt(LireNombre(message))));

        recepteur.Bind(adresseSonnette, message =>
        {
            if (detecteurSonnette.EstNouvelAppui(LireNombre(message))) DeclencherSonnette();
        });

        recepteur.Bind(adresseHeurtoir, message =>
        {
            if (detecteurHeurtoir.EstNouvelAppui(LireNombre(message))) DeclencherHeurtoir();
        });
    }


    // ---------- Les méthodes qui déclenchent les événements ----------
    // Appelées par l'OSC ci-dessus ET par le clavier / panneau opérateur.

    public static void DeclencherSonnette()
    {
        if (InteractionsBloquees && !EnPause) return;   // intro du monstre
        NoterContact();
        if (EnPause) { SonnetteEnPause?.Invoke(); return; }
        Sonnette?.Invoke();
    }

    public static void DeclencherHeurtoir()
    {
        if (EnPause || InteractionsBloquees) return;
        NoterContact();
        Heurtoir?.Invoke();
    }

    /// <summary>
    /// La POSITION de l'interrupteur physique (OSC). Seul un changement de position compte
    /// (TouchDesigner peut envoyer la même valeur en continu) : chaque bascule change le mode.
    /// </summary>
    public static void ChangerInterrupteur(bool positionLevee)
    {
        if (ModeSelonPosition)
        {
            SuivrePosition(positionLevee);
            return;
        }

        if (positionPhysique == positionLevee) return;   // l'interrupteur n'a pas bougé
        positionPhysique = positionLevee;

        if (EnPause || InteractionsBloquees)
        {
            // Le mode ne change pas : la position actuelle devient celle du mode actuel,
            // et la prochaine bascule après la pause (ou après l'intro du monstre) changera le mode.
            modeInverse = positionLevee != InterrupteurAllume;
            if (!EnPause) return;   // intro du monstre : rien d'autre
            NoterContact();
            InterrupteurEnPause?.Invoke();
            return;
        }

        bool mode = positionLevee != modeInverse;
        if (mode == InterrupteurAllume) return;   // déjà dans ce mode
        InterrupteurAllume = mode;
        NoterContact();
        Interrupteur?.Invoke(mode);
    }

    /// <summary>true = « Mode Selon Position » coché sur Capteurs : la position de l'interrupteur décide du mode.</summary>
    static bool ModeSelonPosition => instance == null || instance.modeSelonPosition;

    /// <summary>Synchronisé : 1 (levé) = mode lumières, 0 = mode couleurs. Appelé à CHAQUE message (TouchDesigner envoie en continu).</summary>
    static void SuivrePosition(bool positionLevee)
    {
        bool aBouge = positionPhysique != positionLevee;
        positionPhysique = positionLevee;

        if (EnPause || InteractionsBloquees)
        {
            // Écran titre ou intro du monstre : le mode ne change pas. Il suivra l'interrupteur au premier message après.
            if (aBouge && EnPause)
            {
                NoterContact();
                InterrupteurEnPause?.Invoke();
            }
            return;
        }

        bool mode = !positionLevee;   // true = mode couleurs
        if (mode == InterrupteurAllume) return;
        InterrupteurAllume = mode;
        if (aBouge) NoterContact();
        Interrupteur?.Invoke(mode);
    }

    /// <summary>Simule une bascule de l'interrupteur physique (touche L, panneau F1) : le mode change.</summary>
    public static void BasculerInterrupteur()
    {
        bool position = positionPhysique ?? (ModeSelonPosition ? !InterrupteurAllume : InterrupteurAllume != modeInverse);
        ChangerInterrupteur(!position);
    }

    /// <summary>
    /// Passe en MODE LUMIÈRES (plafond allumé, lampe éteinte, corridor en blanc) sans toucher à l'interrupteur,
    /// et y reste jusqu'à la prochaine bascule de l'interrupteur (dans un sens ou dans l'autre).
    /// Ex. : au début de l'étape des têtes. Ne compte pas comme un contact des joueurs.
    /// </summary>
    public static void ForcerModeLumieres()
    {
        if (!InterrupteurAllume) return;   // déjà en mode lumières
        if (ModeSelonPosition && positionPhysique.HasValue) return;   // synchronisé : c'est l'interrupteur qui décide

        modeInverse = positionPhysique ?? true;   // la position actuelle donne maintenant le mode lumières
        InterrupteurAllume = false;
        Interrupteur?.Invoke(false);
    }

    /// <summary>Un code a été entré sur le numpad. TouchDesigner a déjà vérifié s'il est bon.</summary>
    public static void EntrerCodeNumpad(bool bonCode)
    {
        if (EnPause || InteractionsBloquees) return;
        NoterContact();
        CodeNumpad?.Invoke(bonCode);
    }

    public static void ChangerPoignee(float angle)
    {
        if (EnPause || InteractionsBloquees) return;   // la poignée reste droite (écran titre, intro du monstre)
        angle = Mathf.Clamp(angle, -1f, 1f);

        float seuil = instance != null ? instance.seuilBruitPoignee : 0.02f;
        if (Mathf.Abs(angle - AnglePoignee) > seuil) NoterContact();   // ignore le petit bruit du capteur
        AnglePoignee = angle;
    }

    /// <summary>
    /// Remet le matériel « au repos » : interrupteur fermé (lampe éteinte), poignée droite.
    /// Appelé juste avant de recharger la scène pour recommencer l'expérience au début :
    /// pas besoin d'événement, tous les objets relisent cet état en se rechargeant.
    /// (Avec le vrai matériel, TouchDesigner renverra l'état réel au prochain message.)
    /// </summary>
    public static void RemettreAZero()
    {
        // Le jeu repart en mode lumières, même si l'interrupteur physique est resté levé :
        // la prochaine bascule (dans un sens ou dans l'autre) passera en mode couleurs.
        modeInverse = positionPhysique ?? false;
        InterrupteurAllume = false;
        AnglePoignee = 0f;
    }

    /// <summary>true si un OSCTransmitter est assigné (sinon EnvoyerOSC écrit seulement dans la Console).</summary>
    /// <summary>true si Unity sait où envoyer à TouchDesigner (un transmetteur ET une IP).</summary>
    public static bool PeutEnvoyerOSC => instance != null && instance.transmetteur != null && !string.IsNullOrEmpty(instance.IpEnvoi);

    /// <summary>Envoie une valeur à TouchDesigner (ex. : ouvrir la serrure). Ne fait rien si l'adresse est vide.</summary>
    public static void EnvoyerOSC(string adresse, float valeur)
    {
        if (string.IsNullOrEmpty(adresse)) return;

        if (!PeutEnvoyerOSC)
        {
            Debug.Log($"[Capteurs] (IP de TouchDesigner pas encore connue) {adresse} {valeur}");
            return;
        }

        instance.transmetteur.Send(new OSCMessage(adresse, OSCValue.Float(valeur)));
    }

    /// <summary>Pour le panneau : où Unity envoie, ou pourquoi il n'envoie pas encore.</summary>
    public static string TexteEnvoi
    {
        get
        {
            if (instance == null || instance.transmetteur == null) return "Envoi vers TouchDesigner : aucun transmetteur";

            int port = instance.transmetteur.RemotePort;
            string ip = instance.IpEnvoi;
            if (string.IsNullOrEmpty(ip))
            {
                return $"<color=#ffcc66>Envoi vers TouchDesigner (port {port}) : en attente de son premier message " +
                       "(ou remplir « Ip Touch Designer » sur Jeu → Capteurs)</color>";
            }

            string comment = ip == ipTrouvee ? "trouvée toute seule" : "écrite dans Jeu → Capteurs";
            return $"Envoi vers TouchDesigner : {ip}:{port}  ({comment})";
        }
    }


    // ---------- Envoi : l'IP de TouchDesigner ----------

    /// <summary>
    /// Prépare l'envoi vers TouchDesigner. Sans OSCTransmitter dans la scène, on en crée un (rien à brancher).
    /// IP : celle trouvée dans un message de TouchDesigner, sinon « Ip Touch Designer », sinon on attend son premier message.
    /// </summary>
    void PreparerEnvoi()
    {
        if (transmetteur == null)
        {
            transmetteur = gameObject.AddComponent<OSCTransmitter>();
            transmetteur.RemotePort = portTouchDesigner;
            transmetteurCree = true;
        }

        string ip = trouverIpTouchDesigner && !string.IsNullOrEmpty(ipTrouvee) ? ipTrouvee : ipTouchDesigner.Trim();
        if (string.IsNullOrEmpty(ip)) return;

        if (IPAddress.TryParse(ip, out _)) transmetteur.RemoteHost = ip;
        else Debug.LogError($"[Capteurs] « Ip Touch Designer » n'est pas une IP valide : « {ip} » (exemple : 192.168.1.30).");
    }

    /// <summary>L'IP où Unity envoie, ou null si on ne la connaît pas encore.</summary>
    string IpEnvoi
    {
        get
        {
            if (transmetteur == null) return null;

            // Un transmetteur créé par ce script garde « 127.0.0.1 » tant qu'on n'a pas d'IP : ce n'est pas une vraie IP.
            bool ipConnue = !transmetteurCree || !string.IsNullOrEmpty(ipTrouvee) || IPAddress.TryParse(ipTouchDesigner.Trim(), out _);
            return ipConnue ? transmetteur.RemoteHost : null;
        }
    }

    /// <summary>Un message vient d'arriver : si c'est d'une nouvelle IP, Unity répond désormais à cette IP.</summary>
    void SuivreIpTouchDesigner(IPAddress ip)
    {
        if (!trouverIpTouchDesigner || ip == null || transmetteur == null) return;

        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        string texte = ip.ToString();
        if (texte == ipTrouvee && transmetteur.RemoteHost == texte) return;

        ipTrouvee = texte;
        transmetteur.RemoteHost = texte;
        Debug.Log($"[Capteurs] TouchDesigner trouvé : {texte}. Unity lui envoie sur le port {transmetteur.RemotePort}.");
    }

    /// <summary>
    /// Toutes les IP (IPv4) de cet ordi, avec le nom de la carte réseau :
    /// « 127.0.0.1 (TouchDesigner sur ce même ordi), 192.168.1.20 (en0), 10.0.0.5 (en7) ».
    /// </summary>
    static string AdressesIP()
    {
        var liste = new List<string>();
        try
        {
            foreach (NetworkInterface carte in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (carte.OperationalStatus == OperationalStatus.Down) continue;
                if (carte.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                foreach (UnicastIPAddressInformation adresse in carte.GetIPProperties().UnicastAddresses)
                {
                    if (adresse.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string texte = adresse.Address.ToString();
                    if (texte.StartsWith("127.") || texte.StartsWith("169.254.")) continue;   // pas un vrai réseau
                    liste.Add($"{texte} ({carte.Name})");
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Capteurs] Impossible de lister les cartes réseau : {e.Message}");
        }

        if (liste.Count == 0) liste.Add(OSCUtilities.GetLocalHost());
        liste.Insert(0, "127.0.0.1 (TouchDesigner sur ce même ordi)");
        return string.Join(", ", liste);
    }


    // ---------- Outils internes ----------

    /// <summary>
    /// /code arrive EN CONTINU depuis TouchDesigner (0 0 0 ... 1 1 1 ... 0 0).
    ///   0 = personne n'a entré de code · 1 = bon code · -1 = mauvais code.
    /// Un essai compte seulement quand la valeur CHANGE (0 → 1 ou 0 → -1).
    ///
    /// La toute première valeur reçue (au chargement de la scène) ne compte pas :
    /// c'est l'état actuel de TouchDesigner, pas un nouvel essai.
    /// (Avant, le « 0 » reçu au chargement passait pour un mauvais code et sautait l'étape d'attente.)
    /// </summary>
    void RecevoirCodeNumpad(float valeur)
    {
        int etat = valeur >= 0.5f ? 1 : valeur <= -0.5f ? -1 : 0;

        bool premiereValeur = !codeDejaRecu;
        bool aChange = etat != etatCodePrecedent;

        codeDejaRecu = true;
        etatCodePrecedent = etat;

        if (premiereValeur || !aChange) return;

        if (etat == 1) EntrerCodeNumpad(true);
        else if (etat == -1) EntrerCodeNumpad(false);
        // retour à 0 : rien à faire, le numpad est prêt pour le prochain essai
    }

    static int couleurHorsListeSignalee = -1;   // pour n'écrire l'erreur qu'une fois par couleur

    /// <summary>
    /// /couleur (la LED de l'Arduino). Si l'Arduino a plus de couleurs que Unity (ex. l'Arduino encore à 5 couleurs,
    /// Unity à 3), la lampe ne peut plus le suivre : on le dit clairement dans la Console.
    /// </summary>
    static void RecevoirCouleurArduino(int index)
    {
        CouleurArduino = index;

        ReglagesJeu reglages = ReglagesJeu.Instance;
        if (reglages == null || index < reglages.couleursLampe.Length || index == couleurHorsListeSignalee) return;

        couleurHorsListeSignalee = index;
        Debug.LogError($"[Capteurs] L'Arduino envoie la couleur {index} (/couleur), mais Unity n'a que {reglages.couleursLampe.Length} couleurs " +
                       "(ReglagesJeu → Couleurs Hex) : la lampe ne suit plus la LED. Le code de l'Arduino doit avoir les mêmes couleurs, " +
                       "dans le même ordre (colors[] dans arduino_colors.ino).");
    }

    static void NoterContact()
    {
        HeureDernierContact = Time.time;
    }

    static void NoterPourLeMoniteur(OSCMessage message)
    {
        if (!DerniersMessages.TryGetValue(message.Address, out MessageRecu recu))
        {
            recu = new MessageRecu();
            DerniersMessages[message.Address] = recu;
        }

        recu.valeur = message.Values.Count > 0 ? LireNombre(message).ToString("0.##") : "(vide)";
        recu.heure = Time.time;

        IPAddress ip = message.Ip;
        if (ip != null && ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        recu.ip = ip != null ? ip.ToString() : "";

        if (instance != null) instance.SuivreIpTouchDesigner(ip);
    }

    /// <summary>Lit la première valeur du message, peu importe son type (float, int, texte...).</summary>
    static float LireNombre(OSCMessage message)
    {
        if (message.Values.Count == 0) return 0f;

        OSCValue valeur = message.Values[0];
        switch (valeur.Type)
        {
            case OSCValueType.Float:   return valeur.FloatValue;
            case OSCValueType.Int:     return valeur.IntValue;
            case OSCValueType.Double:  return (float)valeur.DoubleValue;
            case OSCValueType.True:    return 1f;
            case OSCValueType.False:   return 0f;
            case OSCValueType.Impulse: return 1f;
            case OSCValueType.String:
                float.TryParse(valeur.StringValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float nombre);
                return nombre;
            default:
                return 0f;
        }
    }
}

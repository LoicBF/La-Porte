using UnityEngine;

/// <summary>
/// La durée de l'expérience : 2 ou 4 minutes, choisie par l'opérateur dans le panneau debug,
/// PENDANT L'ATTENTE DES JOUEURS seulement (étape 0, écran titre). Pendant une partie, elle est verrouillée.
///
/// Elle change :
///   • le temps du monstre (MonstreDirecteur) : ses 4 avancées se partagent la durée (2 min = 30 s chacune, 4 min = 60 s);
///     l'horloge de la chambre montre donc 2:00 ou 4:00;
///   • la trame sonore de Gabriel (AmbianceContinue) : la version 2 min (ambiance-appart / ambiance-corridor)
///     ou la version 4 min (ambiance-appart-tres-long / ambiance-corridor-tres-long). Elle part au coup de sonnette.
///
/// Le choix est retenu (PlayerPrefs) : il reste le même pour les groupes suivants, et au prochain lancement du jeu.
/// </summary>
public static class DureeExperience
{
    public const int Courte = 2;   // minutes
    public const int Longue = 4;

    const string Cle = "LaPorte.DureeExperienceMinutes";
    static int minutes = -1;   // -1 = pas encore lu dans les PlayerPrefs

    /// <summary>2 ou 4.</summary>
    public static int Minutes
    {
        get
        {
            if (minutes < 0) minutes = PlayerPrefs.GetInt(Cle, Courte) == Longue ? Longue : Courte;
            return minutes;
        }
    }

    public static bool EstLongue => Minutes == Longue;

    public static float Secondes => Minutes * 60f;

    /// <summary>On peut changer la durée seulement pendant l'attente des joueurs (étape 0) : la partie n'a pas commencé.</summary>
    public static bool Modifiable => GestionnaireEtapes.Instance != null && GestionnaireEtapes.Instance.IndexActuel == 0;

    /// <summary>Le panneau debug : 2 ou 4 minutes. Ignoré (avec un message) pendant une partie.</summary>
    public static void Choisir(int nouvelles)
    {
        nouvelles = nouvelles == Longue ? Longue : Courte;
        if (nouvelles == Minutes) return;
        if (!Modifiable)
        {
            Debug.LogWarning("[Durée] On change la durée seulement pendant l'attente des joueurs (écran titre).");
            return;
        }

        minutes = nouvelles;
        PlayerPrefs.SetInt(Cle, minutes);
        PlayerPrefs.Save();
        Debug.Log($"[Durée] L'expérience durera {minutes} minutes (trame sonore de {minutes} min).");
    }
}

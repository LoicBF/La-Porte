using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un « événement sonore » : une liste de variantes, et à chaque fois un son tiré au hasard,
/// avec un pitch (hauteur + vitesse) et un volume au hasard dans une plage.
/// Repris de House Breach (Assets/Scripts/Audio/AudioEvent.cs) : même tirage au hasard, mêmes réglages.
///
/// Différences : des infobulles en plus, et la méthode Play(canal) de House Breach est retirée, parce qu'elle passait par son
/// AudioManager (qui n'existe pas dans La Porte). Ici, on donne toujours l'AudioSource : PlayRandom(source).
/// L'AudioSource garde son SortieSon : le son sort donc dans la bonne pièce (chambre à gauche, corridor à droite).
///
/// Créer : clic droit dans le Project → Create → Audio → Audio Event.
/// Le menu « La Porte → Brancher les sons » crée ceux des pas (Concierge_Pas, Monstre_Pas).
/// </summary>
[CreateAssetMenu(menuName = "Audio/Audio Event", fileName = "NewAudioEvent")]
public class AudioEvent : ScriptableObject
{
    [System.Serializable]
    public struct SoundEntry
    {
        public AudioClip clip;
        [Tooltip("Plus le poids est grand, plus ce son sort souvent (1 = normal).")]
        [Min(1f)] public float weight;
    }

    [SerializeField] private List<SoundEntry> sounds = new List<SoundEntry>();
    [Tooltip("Pitch au hasard entre ces deux valeurs (1 = normal). Change la hauteur ET la vitesse du son.")]
    [SerializeField] private Vector2 pitchRange = new Vector2(1f, 1f);
    [Tooltip("Volume au hasard entre ces deux valeurs (1 = tel quel).")]
    [SerializeField] private Vector2 volumeRange = new Vector2(1f, 1f);

    public static AudioSource GlobalAudioSource { get; set; }

    public void PlayRandom(AudioSource audioSource = null)
    {
        if (audioSource == null) audioSource = GlobalAudioSource; // "==" pas "??" : respecte le fake-null d'Unity
        if (audioSource == null)
        {
            Debug.LogWarning($"{name}: No AudioSource provided to PlayRandom()");
            return;
        }

        AudioClip clip = GetRandomClip();
        if (clip == null) return;

        audioSource.pitch = Random.Range(pitchRange.x, pitchRange.y);
        audioSource.PlayOneShot(clip, Random.Range(volumeRange.x, volumeRange.y));
    }

    public AudioClip PickClip() => GetRandomClip();

    private AudioClip GetRandomClip()
    {
        float total = 0f;
        foreach (var s in sounds) total += s.weight;
        if (total <= 0f) return null;

        float r = Random.Range(0f, total);
        foreach (var s in sounds)
        {
            if (r <= s.weight) return s.clip;
            r -= s.weight;
        }
        return sounds[sounds.Count - 1].clip;
    }
}

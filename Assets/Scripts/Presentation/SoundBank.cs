using UnityEngine;

[CreateAssetMenu(menuName = "Carol/Sound Bank", fileName = "SoundBank")]
public class SoundBank : ScriptableObject
{
    [Header("Drop clips here. Empty slots stay silent.")]
    public AudioClip uiSelect;
    public AudioClip uiPlay;
    public AudioClip interact;
    public AudioClip windup;
    public AudioClip pathOpen;
    public AudioClip pathClose;
    public AudioClip ping;
    public AudioClip hazard;
    public AudioClip taskDone;
    public AudioClip collapse;
    public AudioClip ending;
    public AudioClip footstep;
    public AudioClip story;
}

public static class SoundPlayer
{
    static AudioSource source;

    public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null)
        {
            return;
        }

        if (source == null)
        {
            var go = new GameObject("Sounds");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        source.pitch = pitch;
        source.PlayOneShot(clip, volume);
    }

    public static SoundBank Bank =>
        Resources.Load<SoundBank>("Carol/SoundBank");
}

using UnityEngine;
using UnityEngine.SceneManagement;

[CreateAssetMenu(menuName = "Carol/Sound Bank", fileName = "SoundBank")]
public class SoundBank : ScriptableObject
{
    [Header("Drop clips here. Empty slots stay silent.")]
    public AudioClip uiSelect;
    public AudioClip uiClickAlt;
    public AudioClip uiPlay;
    public AudioClip menuMusic;
    public AudioClip interact;
    public AudioClip materialize;
    public AudioClip windup;
    public AudioClip[] windups;
    public AudioClip pathOpen;
    public AudioClip clingAlt;
    public AudioClip pathClose;
    public AudioClip clockTick;
    public AudioClip ping;
    public AudioClip hazard;
    public AudioClip taskDone;
    public AudioClip collapse;
    public AudioClip ending;
    public AudioClip footstep;
    public AudioClip story;

    public AudioClip PickWindup()
    {
        return Pick(windups, windup);
    }

    public AudioClip PickCling()
    {
        if (pathOpen != null && clingAlt != null)
        {
            return Random.value < 0.5f ? pathOpen : clingAlt;
        }

        return pathOpen != null ? pathOpen : clingAlt;
    }

    public AudioClip PickUi()
    {
        if (uiSelect != null && uiClickAlt != null)
        {
            return Random.value < 0.55f ? uiSelect : uiClickAlt;
        }

        return uiSelect != null ? uiSelect : uiClickAlt;
    }

    static AudioClip Pick(AudioClip[] clips, AudioClip fallback)
    {
        int count = 0;
        if (clips != null)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null)
                {
                    count++;
                }
            }
        }

        if (count == 0)
        {
            return fallback;
        }

        int choice = Random.Range(0, count);
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null)
            {
                continue;
            }

            if (choice == 0)
            {
                return clips[i];
            }

            choice--;
        }

        return fallback;
    }
}

public static class SoundPlayer
{
    static AudioSource source;
    static AudioListener listener;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        EnsureListener();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureListener();
    }

    public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null)
        {
            return;
        }

        EnsureListener();

        var bank = Bank;
        if (bank != null && (clip == bank.uiSelect || clip == bank.uiClickAlt))
        {
            var picked = bank.PickUi();
            if (picked != null)
            {
                clip = picked;
            }
        }

        Ready(clip);

        if (source == null)
        {
            var go = new GameObject("Sounds");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        // Soft variance when callers use the default pitch — keeps repeats from sounding identical.
        if (Mathf.Approximately(pitch, 1f))
        {
            pitch = CarolChaos.Jitter(1f, 0.045f);
            volume *= CarolChaos.Jitter(1f, 0.08f);
        }

        volume *= SfxScale();
        source.pitch = Mathf.Max(0.05f, pitch);
        source.PlayOneShot(clip, volume);
    }

    public static void PlayInteract(float volume = 0.8f)
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        Play(bank.interact, volume * CarolChaos.Range(0.9f, 1.05f), CarolChaos.Range(0.94f, 1.08f));
    }

    public static void PlayMaterialize()
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.materialize != null ? bank.materialize : bank.interact;
        Play(clip, CarolChaos.Range(0.78f, 0.95f), CarolChaos.Range(0.97f, 1.04f));
    }

    public static void PlayWindup()
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        clockMutedUntil = 0f;
        Play(bank.PickWindup(), CarolChaos.Range(0.62f, 0.82f), CarolChaos.Range(0.94f, 1.06f));
    }

    public static void PlayCling(bool reverse)
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.PickCling();
        if (clip == null)
        {
            clip = reverse ? bank.pathClose : bank.pathOpen;
        }

        if (clip == null)
        {
            return;
        }

        if (!reverse)
        {
            Play(clip, CarolChaos.Range(0.72f, 0.9f), CarolChaos.Range(0.96f, 1.05f));
            return;
        }

        if (Time.unscaledTime - reversePlayedAt < 0.35f)
        {
            return;
        }

        reversePlayedAt = Time.unscaledTime;
        PlayReversed(clip, CarolChaos.Range(1.05f, 1.25f));
    }

    /// <summary>Local release. The flag clear arrives later, so the sting has to start here.</summary>
    public static void PlayRewindDrop()
    {
        clockMutedUntil = Time.unscaledTime + 1.1f;
        StopPastClock();
        PlayCling(reverse: true);
    }

    public static void PlayUi(float volume = 1f)
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        Play(bank.PickUi(), volume * CarolChaos.Range(0.85f, 1f), CarolChaos.Range(0.94f, 1.08f));
    }

    /// <summary>
    /// Looped clock while Past's window is open. Urgency 0 is fresh, 1 is almost out:
    /// louder, lower, and more muffled.
    /// </summary>
    public static void SetPastClock(float urgency)
    {
        var bank = Bank;
        if (bank == null || bank.clockTick == null)
        {
            StopPastClock();
            return;
        }

        EnsureClock();
        Ready(bank.clockTick);
        if (clockSource.clip != bank.clockTick)
        {
            clockSource.clip = bank.clockTick;
        }

        if (!clockSource.isPlaying)
        {
            clockSource.Play();
        }

        urgency = Mathf.Clamp01(urgency);
        float wobble = 1f + Mathf.Sin(Time.unscaledTime * 17f) * 0.015f;
        clockSource.volume = Mathf.Lerp(0.22f, 0.92f, urgency) * SfxScale();
        clockSource.pitch = Mathf.Lerp(1.06f, 0.78f, urgency) * wobble;
        if (clockLowPass != null)
        {
            clockLowPass.cutoffFrequency = Mathf.Lerp(14000f, 700f, urgency * urgency);
        }

        if (clockDistortion != null)
        {
            clockDistortion.distortionLevel = Mathf.Lerp(0.04f, 0.42f, urgency);
        }
    }

    public static void StopPastClock()
    {
        if (clockSource != null && clockSource.isPlaying)
        {
            clockSource.Stop();
        }
    }

    public static void UpdatePastClock(GameFlow flow, LevelDefinition level)
    {
        if (Time.unscaledTime < clockMutedUntil || flow == null || !flow.IsSpawned || level == null || flow.Pieces == null)
        {
            StopPastClock();
            return;
        }

        float now = (float)flow.ServerNow;
        float windup = Mathf.Max(0.05f, level.windup);
        float window = Mathf.Max(0.05f, level.openWindow);
        float urgency = -1f;
        for (int i = 0; i < flow.Pieces.Count; i++)
        {
            var state = flow.Pieces[i];
            float left = state.until - now;
            if ((state.flags & PieceFlags.Open) != 0)
            {
                float u = Mathf.Lerp(0.38f, 1f, 1f - Mathf.Clamp01(left / window));
                if (u > urgency)
                {
                    urgency = u;
                }
            }
            else if ((state.flags & PieceFlags.Winding) != 0)
            {
                float u = Mathf.Lerp(0.08f, 0.32f, 1f - Mathf.Clamp01(left / windup));
                if (u > urgency)
                {
                    urgency = u;
                }
            }
        }

        if (urgency < 0f)
        {
            StopPastClock();
            return;
        }

        SetPastClock(urgency);
    }

    public static void PlayMenuMusic()
    {
        var bank = Bank;
        if (bank == null || bank.menuMusic == null)
        {
            return;
        }

        EnsureMusic();
        if (musicSource.clip == bank.menuMusic && musicSource.isPlaying)
        {
            musicSource.volume = 0.42f * MusicScale();
            return;
        }

        Ready(bank.menuMusic);
        musicSource.clip = bank.menuMusic;
        musicSource.volume = 0.42f * MusicScale();
        musicSource.loop = true;
        musicSource.Play();
    }

    public static void StopMenuMusic()
    {
        if (musicSource != null && musicSource.isPlaying)
        {
            musicSource.Stop();
        }
    }

    static void PlayReversed(AudioClip clip, float volume)
    {
        var slice = ReversedAttack(clip);
        if (slice == null)
        {
            return;
        }

        Play(slice, volume, CarolChaos.Range(0.9f, 0.97f));
    }

    static AudioClip ReversedAttack(AudioClip clip)
    {
        if (clip == null)
        {
            return null;
        }

        if (sliceSourceA == clip)
        {
            return sliceA;
        }

        if (sliceSourceB == clip)
        {
            return sliceB;
        }

        if (clip.loadState != AudioDataLoadState.Loaded && !clip.LoadAudioData())
        {
            return null;
        }

        int channels = Mathf.Max(1, clip.channels);
        int frames = clip.samples;
        var data = new float[frames * channels];
        if (!clip.GetData(data, 0))
        {
            return null;
        }

        var flipped = new float[data.Length];
        for (int i = 0; i < frames; i++)
        {
            int from = (frames - 1 - i) * channels;
            int to = i * channels;
            for (int c = 0; c < channels; c++)
            {
                flipped[to + c] = data[from + c];
            }
        }

        float peak = 0.0001f;
        for (int i = 0; i < flipped.Length; i++)
        {
            float a = Mathf.Abs(flipped[i]);
            if (a > peak)
            {
                peak = a;
            }
        }

        float gate = peak * 0.06f;
        int start = 0;
        int end = frames - 1;
        for (int i = 0; i < frames; i++)
        {
            if (FramePeak(flipped, i, channels) >= gate)
            {
                start = i;
                break;
            }
        }

        for (int i = frames - 1; i >= start; i--)
        {
            if (FramePeak(flipped, i, channels) >= gate)
            {
                end = i;
                break;
            }
        }

        // Keep the louder part, including the hit at the end, and drop a long quiet approach.
        int maxFrames = Mathf.RoundToInt(0.7f * clip.frequency);
        if (end - start > maxFrames)
        {
            start = end - maxFrames;
        }

        int count = Mathf.Max(1, end - start + 1);
        var trimmed = new float[count * channels];
        System.Array.Copy(flipped, start * channels, trimmed, 0, trimmed.Length);
        int fade = Mathf.Min(Mathf.RoundToInt(0.012f * clip.frequency), count / 4);
        for (int i = 0; i < fade; i++)
        {
            float up = (i + 1f) / fade;
            float down = (fade - i) / (float)fade;
            for (int c = 0; c < channels; c++)
            {
                trimmed[i * channels + c] *= up;
                trimmed[(count - 1 - i) * channels + c] *= down;
            }
        }

        var made = AudioClip.Create(clip.name + " rev", count, channels, clip.frequency, false);
        made.SetData(trimmed, 0);
        if (sliceSourceA == null)
        {
            sliceSourceA = clip;
            sliceA = made;
        }
        else
        {
            sliceSourceB = clip;
            sliceB = made;
        }

        return made;
    }

    static float FramePeak(float[] samples, int frame, int channels)
    {
        float peak = 0f;
        int at = frame * channels;
        for (int c = 0; c < channels; c++)
        {
            float a = Mathf.Abs(samples[at + c]);
            if (a > peak)
            {
                peak = a;
            }
        }

        return peak;
    }

    static float MusicScale()
    {
        return PlayerPrefs.GetFloat("MusicVolume", 1f);
    }

    static float SfxScale()
    {
        return PlayerPrefs.GetFloat("SFXVolume", 1f);
    }

    static void EnsureListener()
    {
        if (listener == null)
        {
            var go = new GameObject("GameAudio");
            Object.DontDestroyOnLoad(go);
            listener = go.AddComponent<AudioListener>();
        }

        listener.enabled = true;
        var others = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < others.Length; i++)
        {
            if (others[i] != listener)
            {
                others[i].enabled = false;
            }
        }
    }

    static void Ready(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    static void EnsureClock()
    {
        EnsureListener();
        if (clockSource != null)
        {
            return;
        }

        var go = new GameObject("PastClock");
        Object.DontDestroyOnLoad(go);
        clockSource = go.AddComponent<AudioSource>();
        clockSource.playOnAwake = false;
        clockSource.loop = true;
        clockSource.spatialBlend = 0f;
        clockLowPass = go.AddComponent<AudioLowPassFilter>();
        clockLowPass.cutoffFrequency = 14000f;
        clockDistortion = go.AddComponent<AudioDistortionFilter>();
        clockDistortion.distortionLevel = 0.05f;
    }

    static void EnsureReverse()
    {
        EnsureListener();
        if (reverseSource != null)
        {
            return;
        }

        var go = new GameObject("ClingReverse");
        Object.DontDestroyOnLoad(go);
        reverseSource = go.AddComponent<AudioSource>();
        reverseSource.playOnAwake = false;
        reverseSource.loop = false;
        reverseSource.spatialBlend = 0f;
    }

    static void EnsureMusic()
    {
        EnsureListener();
        if (musicSource != null)
        {
            return;
        }

        var go = new GameObject("MenuMusic");
        Object.DontDestroyOnLoad(go);
        musicSource = go.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
    }

    static AudioSource clockSource;
    static AudioLowPassFilter clockLowPass;
    static AudioDistortionFilter clockDistortion;
    static AudioSource reverseSource;
    static AudioSource musicSource;
    static float reversePlayedAt = -999f;
    static float clockMutedUntil;
    static AudioClip sliceSourceA;
    static AudioClip sliceA;
    static AudioClip sliceSourceB;
    static AudioClip sliceB;

    public static SoundBank Bank =>
        Resources.Load<SoundBank>("Carol/SoundBank");
}

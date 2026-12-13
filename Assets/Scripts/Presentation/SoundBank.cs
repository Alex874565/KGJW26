using DG.Tweening;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

[CreateAssetMenu(menuName = "Carol/Sound Bank", fileName = "SoundBank")]
public class SoundBank : ScriptableObject
{
    [Header("Drop clips here. Empty slots stay silent.")]
    public AudioClip uiSelect;
    public AudioClip uiClickAlt;
    [Tooltip("Host presses Play — short chord.")]
    public AudioClip uiPlay;
    public AudioClip menuMusic;
    [Tooltip("Level music loop. Every act uses this for now.")]
    public AudioClip joyMusic;
    [Tooltip("All tasks that day are done — same chord family as Play.")]
    public AudioClip dayClear;
    public AudioClip interact;
    public AudioClip drop;
    [Tooltip("Pressure plate presses down.")]
    public AudioClip plate;
    public AudioClip correct;
    public AudioClip wrong;
    public AudioClip materialize;
    public AudioClip ping;
    public AudioClip windup;
    public AudioClip[] windups;
    public AudioClip pathOpen;
    public AudioClip clingAlt;
    public AudioClip pathClose;
    public AudioClip clockTick;
    public AudioClip hazard;
    public AudioClip taskDone;
    public AudioClip collapse;
    public AudioClip ending;
    public AudioClip footstep;
    public AudioClip[] footsteps;
    public AudioClip story;
    public AudioClip[] papers;
    public AudioMixerGroup musicGroup;
    public AudioMixerGroup sfxGroup;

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

    public AudioClip PickPaper(int avoid)
    {
        int count = 0;
        if (papers != null)
        {
            for (int i = 0; i < papers.Length; i++)
            {
                if (papers[i] != null)
                {
                    count++;
                }
            }
        }

        if (count == 0)
        {
            return story;
        }

        int choice = Random.Range(0, count);
        if (count > 1 && avoid >= 0 && avoid < papers.Length && papers[avoid] != null && choice == avoid)
        {
            choice = (choice + 1) % count;
        }

        for (int i = 0; i < papers.Length; i++)
        {
            if (papers[i] == null)
            {
                continue;
            }

            if (choice == 0)
            {
                return papers[i];
            }

            choice--;
        }

        return story;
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

    static AudioSource hazardSource;
    static int hazardPlayToken;

    /// <summary>
    /// The fall clip whooshes, then thumps at about 0.42s.
    /// A clear drop stops before the thump. A hit lets the thump play.
    /// </summary>
    public static void PlayHazardWhoosh()
    {
        var bank = Bank;
        var clip = bank != null ? bank.hazard : null;
        if (clip == null)
        {
            return;
        }

        EnsureListener();
        Ready(clip);
        if (hazardSource == null)
        {
            var go = new GameObject("HazardWhoosh");
            Object.DontDestroyOnLoad(go);
            hazardSource = go.AddComponent<AudioSource>();
            hazardSource.playOnAwake = false;
            hazardSource.spatialBlend = 0f;
        }

        Route(hazardSource, false);
        hazardSource.Stop();
        hazardSource.clip = clip;
        hazardSource.loop = false;
        hazardSource.pitch = Mathf.Max(0.05f, CarolChaos.Jitter(1f, 0.04f));
        hazardSource.volume = 0.7f * CarolChaos.Jitter(1f, 0.07f);
        hazardSource.Play();

        int token = ++hazardPlayToken;
        DOVirtual.DelayedCall(0.38f, () =>
        {
            if (token != hazardPlayToken || hazardSource == null || !hazardSource.isPlaying)
            {
                return;
            }

            var flow = GameFlow.Instance;
            bool caught = flow != null && flow.IsSpawned && flow.HitFallStart.Value >= 0d
                && flow.ServerNow < flow.HitFallStart.Value + GameFlow.HitFallSeconds + 0.2d;
            if (!caught)
            {
                hazardSource.Stop();
            }
        }).SetUpdate(true);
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
        EnsureOneShot();

        // Shared one-shots stay 2D. Map pings use PlayPingAt with their own sources.
        source.spatialBlend = 0f;

        // Every one-shot shifts a little. Loops and the clock bed do not come through here.
        if (Mathf.Approximately(pitch, 1f))
        {
            pitch = CarolChaos.Jitter(1f, 0.06f);
            volume *= CarolChaos.Jitter(1f, 0.07f);
        }
        else
        {
            pitch *= CarolChaos.Jitter(1f, 0.035f);
        }

        volume *= 0.7f;
        source.pitch = Mathf.Max(0.05f, pitch);
        source.PlayOneShot(clip, volume);
    }

    public static void PlayFootstep(float volume)
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.footstep;
        if (bank.footsteps != null && bank.footsteps.Length > 0)
        {
            int count = 0;
            for (int i = 0; i < bank.footsteps.Length; i++)
            {
                if (bank.footsteps[i] != null)
                {
                    count++;
                }
            }

            if (count > 0)
            {
                int choice = Random.Range(0, count);
                if (count > 1 && choice == lastStep)
                {
                    choice = (choice + 1) % count;
                }

                lastStep = choice;
                for (int i = 0; i < bank.footsteps.Length; i++)
                {
                    if (bank.footsteps[i] == null)
                    {
                        continue;
                    }

                    if (choice == 0)
                    {
                        clip = bank.footsteps[i];
                        break;
                    }

                    choice--;
                }
            }
        }

        Play(clip, volume, CarolChaos.Range(0.94f, 1.08f));
    }

    /// <summary>Decode wing flaps before the first step. The clips are not preloaded.</summary>
    public static void WarmFootsteps()
    {
        EnsureListener();
        EnsureOneShot();
        var bank = Bank;
        if (bank == null)
            return;

        Ready(bank.footstep);
        if (bank.footsteps == null)
        {
            if (bank.footstep != null)
                source.PlayOneShot(bank.footstep, 0f);
            return;
        }

        for (int i = 0; i < bank.footsteps.Length; i++)
        {
            var clip = bank.footsteps[i];
            Ready(clip);
            if (clip != null)
                source.PlayOneShot(clip, 0f);
        }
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

    public static void PlayDrop()
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.drop != null ? bank.drop : bank.interact;
        Play(clip, CarolChaos.Range(0.72f, 0.9f), CarolChaos.Range(0.94f, 1.06f));
    }

    public static void PlayPlate()
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.plate != null ? bank.plate : bank.interact;
        Play(clip, CarolChaos.Range(0.78f, 0.95f), CarolChaos.Range(0.96f, 1.05f));
    }

    public static void PlayCorrect()
    {
        if (Time.unscaledTime - correctAt < 0.3f)
        {
            return;
        }

        var bank = Bank;
        if (bank == null || bank.correct == null)
        {
            return;
        }

        correctAt = Time.unscaledTime;
        Play(bank.correct, CarolChaos.Range(0.72f, 0.88f), CarolChaos.Range(0.97f, 1.04f));
    }

    public static void PlayStory()
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.PickPaper(lastPaper);
        if (bank.papers != null)
        {
            for (int i = 0; i < bank.papers.Length; i++)
            {
                if (bank.papers[i] == clip)
                {
                    lastPaper = i;
                    break;
                }
            }
        }

        Play(clip, CarolChaos.Range(0.58f, 0.78f), CarolChaos.Range(0.96f, 1.05f));
    }

    public static void PlayWrong()
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.wrong != null ? bank.wrong : bank.hazard;
        Play(clip, CarolChaos.Range(0.75f, 0.9f), CarolChaos.Range(0.96f, 1.05f));
    }

    /// <summary>Clock ticks backward for the time Past had already wound.</summary>
    public static void PlayClockUnwind(float seconds)
    {
        var bank = Bank;
        if (bank == null || bank.clockTick == null || seconds < 0.06f)
        {
            return;
        }

        var clip = bank.clockTick;
        if (clip.loadState != AudioDataLoadState.Loaded && !clip.LoadAudioData())
        {
            return;
        }

        int channels = Mathf.Max(1, clip.channels);
        int frames = Mathf.Clamp(Mathf.RoundToInt(seconds * clip.frequency), 1, clip.samples);
        var data = new float[frames * channels];
        if (!clip.GetData(data, 0))
        {
            return;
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

        int fade = Mathf.Min(Mathf.RoundToInt(0.02f * clip.frequency), frames / 3);
        for (int i = 0; i < fade; i++)
        {
            float down = (fade - i) / (float)fade;
            for (int c = 0; c < channels; c++)
            {
                flipped[(frames - 1 - i) * channels + c] *= down;
            }
        }

        if (unwindClip != null)
        {
            Object.Destroy(unwindClip);
        }

        unwindClip = AudioClip.Create("clock-unwind", frames, channels, clip.frequency, false);
        unwindClip.SetData(flipped, 0);
        clockMutedUntil = Time.unscaledTime + seconds + 0.12f;
        StopPastClock();
        Play(unwindClip, CarolChaos.Range(0.9f, 1.05f), CarolChaos.Range(0.94f, 1.02f));
    }

    public static void PlayMaterialize()
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.materialize != null ? bank.materialize : bank.interact;
        Play(clip, CarolChaos.Range(0.38f, 0.5f), CarolChaos.Range(0.97f, 1.04f));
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

        if (reverse && Time.unscaledTime - reversePlayedAt < 0.35f)
        {
            return;
        }

        if (reverse)
        {
            reversePlayedAt = Time.unscaledTime;
        }

        // The reversed slice didn't read as a different cling, so the window ends on the same one.
        Play(clip, CarolChaos.Range(1.05f, 1.28f), CarolChaos.Range(0.96f, 1.05f));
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

    /// <summary>Host pressed Play — curtain chord.</summary>
    public static void PlayUiPlay(float volume = 0.9f)
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.uiPlay != null ? bank.uiPlay : bank.dayClear;
        Play(clip, volume * CarolChaos.Range(0.92f, 1f), CarolChaos.Range(0.98f, 1.03f));
    }

    /// <summary>Every task that day is done.</summary>
    public static void PlayDayClear(float volume = 0.95f)
    {
        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.dayClear != null ? bank.dayClear : bank.uiPlay;
        Play(clip, volume * CarolChaos.Range(0.92f, 1f), CarolChaos.Range(0.97f, 1.04f));
    }

    const int PingVoices = 4;
    static AudioSource[] pingSources;
    static int pingVoice;
    static int localPingSoundFrame = -1;

    /// <summary>2D fallback when no world point is known.</summary>
    public static void PlayPing(float volume = 0.85f)
    {
        PlayPingAt(Vector3.zero, volume, spatial: false, fromLocalPress: false);
    }

    /// <summary>
    /// Spatial ping at the marker. Uses a small source pool so rapid re-pings
    /// (and pitch jitter) never steal the shared one-shot voice — that was dropping every few chirps.
    /// </summary>
    public static void PlayPingAt(Vector3 world, float volume = 0.85f, bool spatial = true,
        bool fromLocalPress = false)
    {
        // Host hears the press immediately; the same-frame server echo must not double it.
        if (fromLocalPress)
        {
            localPingSoundFrame = Time.frameCount;
        }
        else if (Time.frameCount == localPingSoundFrame)
        {
            return;
        }

        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.ping != null ? bank.ping : bank.PickUi();
        if (clip == null)
        {
            return;
        }

        EnsureListener();
        EnsurePingPool();
        Ready(clip);

        var src = pingSources[pingVoice];
        pingVoice = (pingVoice + 1) % pingSources.Length;

        if (spatial)
        {
            // Hear it relative to the view, not world origin.
            SnapListenerToView();
            src.transform.position = world;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = 32f;
            src.spread = 0f;
            src.dopplerLevel = 0f;
        }
        else
        {
            src.spatialBlend = 0f;
        }

        src.Stop();
        src.clip = clip;
        src.pitch = Mathf.Max(0.05f, CarolChaos.Range(0.96f, 1.06f));
        src.volume = volume * CarolChaos.Range(0.9f, 1f) * 0.7f;
        src.Play();
    }

    static void EnsurePingPool()
    {
        if (pingSources != null && pingSources.Length == PingVoices && pingSources[0] != null)
        {
            for (int i = 0; i < pingSources.Length; i++)
            {
                Route(pingSources[i], false);
            }

            return;
        }

        pingSources = new AudioSource[PingVoices];
        var root = new GameObject("PingSounds");
        Object.DontDestroyOnLoad(root);
        for (int i = 0; i < PingVoices; i++)
        {
            var go = new GameObject("PingVoice_" + i);
            go.transform.SetParent(root.transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = 32f;
            src.dopplerLevel = 0f;
            Route(src, false);
            pingSources[i] = src;
        }
    }

    static void SnapListenerToView()
    {
        if (listener == null)
        {
            return;
        }

        Camera view = null;
        var stage = Stage.Current;
        if (stage != null)
        {
            view = stage.PingCamera;
        }

        if (view == null)
        {
            view = Camera.main;
        }

        if (view != null)
        {
            var p = view.transform.position;
            listener.transform.position = new Vector3(p.x, p.y, p.z);
        }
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
        clockSource.volume = Mathf.Lerp(0.16f, 0.62f, urgency);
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
            musicSource.volume = 0.42f;
            return;
        }

        Ready(bank.menuMusic);
        musicSource.clip = bank.menuMusic;
        musicSource.volume = 0.42f;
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

    /// <summary>Loops the Joy bed on every level until each act has its own track.</summary>
    public static void PlayJoyMusic(LevelDefinition level)
    {
        var bank = Bank;
        if (bank == null || bank.joyMusic == null)
        {
            return;
        }

        EnsureMusic();
        Ready(bank.joyMusic);
        if (musicSource.clip == bank.joyMusic && musicSource.isPlaying)
        {
            musicSource.volume = 0.45f;
            return;
        }

        musicSource.clip = bank.joyMusic;
        musicSource.volume = 0.45f;
        musicSource.loop = true;
        musicSource.Play();
    }

    static void PlayReversed(AudioClip clip, float volume)
    {
        var slice = ReversedAttack(clip);
        if (slice == null)
        {
            return;
        }

        // A little slower, so the short ring reads as a latch settling instead of a backwards click.
        Play(slice, volume, CarolChaos.Range(0.78f, 0.86f));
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

        // The files are a short strike plus a long near-silent tail. Reversing the tail is just hiss.
        int peakFrame = 0;
        float peak = 0.0001f;
        for (int i = 0; i < frames; i++)
        {
            float level = FramePeak(data, i, channels);
            if (level > peak)
            {
                peak = level;
                peakFrame = i;
            }
        }

        float gate = peak * 0.02f;
        int from = Mathf.Max(0, peakFrame - Mathf.RoundToInt(0.03f * clip.frequency));
        int to = Mathf.Min(frames - 1, peakFrame + Mathf.RoundToInt(0.22f * clip.frequency));
        for (int i = peakFrame; i <= to; i++)
        {
            if (FramePeak(data, i, channels) >= gate)
            {
                continue;
            }

            if (i > peakFrame + Mathf.RoundToInt(0.05f * clip.frequency))
            {
                to = i;
                break;
            }
        }

        int count = Mathf.Max(1, to - from + 1);
        var trimmed = new float[count * channels];
        for (int i = 0; i < count; i++)
        {
            int src = (to - i) * channels;
            int dst = i * channels;
            for (int c = 0; c < channels; c++)
            {
                trimmed[dst + c] = data[src + c];
            }
        }

        int fadeIn = Mathf.Min(Mathf.RoundToInt(0.012f * clip.frequency), count / 5);
        int fadeOut = Mathf.Min(Mathf.RoundToInt(0.035f * clip.frequency), count / 3);
        for (int i = 0; i < fadeIn; i++)
        {
            float up = (i + 1f) / fadeIn;
            for (int c = 0; c < channels; c++)
            {
                trimmed[i * channels + c] *= up;
            }
        }

        for (int i = 0; i < fadeOut; i++)
        {
            float down = (fadeOut - i) / (float)fadeOut;
            for (int c = 0; c < channels; c++)
            {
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

    static void Route(AudioSource src, bool music)
    {
        if (src == null)
        {
            return;
        }

        var bank = Bank;
        var group = bank == null ? null : (music ? bank.musicGroup : bank.sfxGroup);
        if (group != null && src.outputAudioMixerGroup != group)
        {
            src.outputAudioMixerGroup = group;
        }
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

    static void EnsureOneShot()
    {
        if (source == null)
        {
            var go = new GameObject("Sounds");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        Route(source, false);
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
        if (clockSource == null)
        {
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

        Route(clockSource, false);
    }

    static void EnsureReverse()
    {
        EnsureListener();
        if (reverseSource == null)
        {
            var go = new GameObject("ClingReverse");
            Object.DontDestroyOnLoad(go);
            reverseSource = go.AddComponent<AudioSource>();
            reverseSource.playOnAwake = false;
            reverseSource.loop = false;
            reverseSource.spatialBlend = 0f;
        }

        Route(reverseSource, false);
    }

    static void EnsureMusic()
    {
        EnsureListener();
        if (musicSource == null)
        {
            var go = new GameObject("MenuMusic");
            Object.DontDestroyOnLoad(go);
            musicSource = go.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
        }

        Route(musicSource, true);
    }

    static AudioSource clockSource;
    static AudioLowPassFilter clockLowPass;
    static AudioDistortionFilter clockDistortion;
    static AudioSource reverseSource;
    static AudioSource musicSource;
    static int lastPaper = -1;
    static int lastStep = -1;
    static float correctAt = -999f;
    static float reversePlayedAt = -999f;
    static float clockMutedUntil;
    static AudioClip sliceSourceA;
    static AudioClip sliceA;
    static AudioClip sliceSourceB;
    static AudioClip sliceB;
    static AudioClip unwindClip;

    public static SoundBank Bank =>
        Resources.Load<SoundBank>("Carol/SoundBank");
}

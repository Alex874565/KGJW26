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
    [Tooltip("Day 1 / Prologue bed (joy_cozy).")]
    public AudioClip joyMusic;
    [Tooltip("Day 2 bed (generosity).")]
    public AudioClip joyMusicDay2;
    [Tooltip("Day 3 bed (love).")]
    public AudioClip joyMusicDay3;
    [Tooltip("Story cards and pause menu. Crossfades in from the level bed.")]
    public AudioClip endMusic;
    [Tooltip("Loops after the flee sting until the party escapes or fails.")]
    public AudioClip fleeLoop;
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
        RouteLooseSources();
        SettingsMenu.ApplySavedVolumes();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureListener();
        RouteLooseSources();
        SettingsMenu.ApplySavedVolumes();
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

    static float uiPlayedAt = -999f;

    public static void PlayUi(float volume = 1f)
    {
        if (Time.unscaledTime - uiPlayedAt < 0.05f)
        {
            return;
        }

        uiPlayedAt = Time.unscaledTime;

        // Main menu ships a dedicated UIAudio source — use it when present so menu
        // taps keep the authored loudness and mixer routing.
        if (UIAudio.Instance != null && volume >= 0.5f)
        {
            UIAudio.Instance.PlayClick();
            return;
        }

        var bank = Bank;
        if (bank == null)
        {
            return;
        }

        var clip = bank.PickUi();
        if (clip == null)
        {
            return;
        }

        // UI clicks skip the global one-shot duck so menu taps stay audible.
        EnsureListener();
        Ready(clip);
        EnsureOneShot();
        source.spatialBlend = 0f;
        source.pitch = Mathf.Max(0.05f, CarolChaos.Range(0.96f, 1.06f));
        source.PlayOneShot(clip, Mathf.Clamp01(volume * CarolChaos.Range(0.9f, 1f)));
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

    enum MusicKind
    {
        None,
        Menu,
        Joy,
        End,
        Flee
    }

    const float MusicCrossfade = 1.15f;
    const float FleeDuck = 0.35f;

    public static void PlayMenuMusic()
    {
        CancelFleeSchedule();
        quietDepth = 0;
        musicBed = MusicKind.Menu;
        CrossfadeTo(MusicKind.Menu, MusicCrossfade);
    }

    public static void StopMenuMusic()
    {
        CancelFleeSchedule();
        quietDepth = 0;
        musicBed = MusicKind.None;
        KillMusicTweens();
        if (musicSource != null)
        {
            musicSource.Stop();
            musicSource.clip = null;
        }

        if (musicAlt != null)
        {
            musicAlt.Stop();
            musicAlt.clip = null;
        }

        musicPlaying = MusicKind.None;
    }

    /// <summary>Loops the act bed: Day 1 joy_cozy, Day 2 generosity, Day 3 love.</summary>
    public static void PlayJoyMusic(LevelDefinition level)
    {
        CancelFleeSchedule();
        musicBed = MusicKind.Joy;
        levelBedClip = PickLevelMusic(level);
        if (quietDepth > 0)
        {
            return;
        }

        CrossfadeTo(MusicKind.Joy, MusicCrossfade);
    }

    static AudioClip PickLevelMusic(LevelDefinition level)
    {
        var bank = Bank;
        if (bank == null)
        {
            return null;
        }

        int day = LevelMusicDay(level);
        if (day >= 3)
        {
            return bank.joyMusicDay3 != null ? bank.joyMusicDay3
                : (bank.joyMusicDay2 != null ? bank.joyMusicDay2 : bank.joyMusic);
        }

        if (day == 2)
        {
            return bank.joyMusicDay2 != null ? bank.joyMusicDay2 : bank.joyMusic;
        }

        return bank.joyMusic;
    }

    /// <summary>1 = Prologue/Day1, 2 = Day2, 3 = Day3.</summary>
    static int LevelMusicDay(LevelDefinition level)
    {
        if (level == null)
        {
            return 1;
        }

        string name = level.displayName ?? "";
        string next = level.nextScene ?? "";
        if (name.IndexOf("Act 3", System.StringComparison.OrdinalIgnoreCase) >= 0
            || string.IsNullOrEmpty(next))
        {
            // Prologue also has nextScene Day1 — not empty. Empty next is Act 3 / Day3.
            if (name.IndexOf("Prologue", System.StringComparison.OrdinalIgnoreCase) >= 0
                || next == "Day1")
            {
                return 1;
            }

            return 3;
        }

        if (name.IndexOf("Act 2", System.StringComparison.OrdinalIgnoreCase) >= 0
            || next == "Day3")
        {
            return 2;
        }

        return 1;
    }

    /// <summary>Story cards and pause — soft bed that fades in over the current track.</summary>
    public static void EnterStoryMusic()
    {
        quietDepth++;
        CrossfadeTo(MusicKind.End, MusicCrossfade);
    }

    /// <summary>Leave story or pause — restore joy or the flee loop.</summary>
    public static void LeaveStoryMusic()
    {
        if (quietDepth > 0)
        {
            quietDepth--;
        }

        if (quietDepth > 0)
        {
            return;
        }

        if (musicBed == MusicKind.Flee)
        {
            CrossfadeTo(MusicKind.Flee, MusicCrossfade);
            return;
        }

        CrossfadeTo(musicBed == MusicKind.None ? MusicKind.Joy : musicBed, MusicCrossfade);
    }

    /// <summary>Flee sting, then loop until escape or fail. Call instead of a bare collapse Play.</summary>
    public static void BeginFleeMusic()
    {
        var bank = Bank;
        CancelFleeSchedule();
        musicBed = MusicKind.Flee;

        if (bank != null && bank.collapse != null)
        {
            Play(bank.collapse, 1f, CarolChaos.Range(0.96f, 1.02f));
        }
        else if (bank != null && bank.hazard != null)
        {
            Play(bank.hazard, 1f, CarolChaos.Range(0.62f, 0.74f));
        }

        // Story/pause keeps end.flac; the loop starts when that overlay closes.
        if (quietDepth > 0)
        {
            return;
        }

        // Duck the joy bed while the sting lands, then bring the loop up.
        EnsureMusic();
        KillMusicTweens();
        float from = musicSource != null && musicSource.isPlaying ? musicSource.volume : 0f;
        if (musicSource != null && musicSource.isPlaying && from > 0.02f)
        {
            musicFade = DOTween.To(() => musicSource.volume, v => musicSource.volume = v, 0f, FleeDuck)
                .SetEase(Ease.InQuad)
                .SetUpdate(true)
                .OnComplete(() =>
                {
                    if (musicSource != null)
                    {
                        musicSource.Stop();
                    }

                    musicPlaying = MusicKind.None;
                });
        }
        else if (musicSource != null)
        {
            musicSource.Stop();
            musicPlaying = MusicKind.None;
        }

        if (musicAlt != null && musicAlt.isPlaying)
        {
            musicAlt.Stop();
        }

        float sting = bank != null && bank.collapse != null ? bank.collapse.length : 1.2f;
        float wait = Mathf.Max(0.2f, sting - 0.55f);
        fleeSchedule = DOVirtual.DelayedCall(wait, () =>
            {
                fleeSchedule = null;
                if (musicBed != MusicKind.Flee || quietDepth > 0)
                {
                    return;
                }

                CrossfadeTo(MusicKind.Flee, 0.85f);
            })
            .SetUpdate(true);
    }

    /// <summary>Stop the flee bed when the party is caught or leaves the level.</summary>
    public static void StopFleeMusic(bool fade = true)
    {
        CancelFleeSchedule();
        if (musicBed != MusicKind.Flee)
        {
            return;
        }

        musicBed = MusicKind.Joy;
        if (quietDepth > 0)
        {
            return;
        }

        if (fade)
        {
            CrossfadeTo(MusicKind.None, 0.7f);
        }
        else
        {
            KillMusicTweens();
            if (musicSource != null)
            {
                musicSource.Stop();
            }

            if (musicAlt != null)
            {
                musicAlt.Stop();
            }

            musicPlaying = MusicKind.None;
        }
    }

    static void CrossfadeTo(MusicKind kind, float duration)
    {
        var bank = Bank;
        EnsureMusic();
        EnsureMusicAlt();
        KillMusicTweens();
        PreferPrimaryMusicSource();

        AudioClip clip = ClipFor(kind, bank);
        float target = VolumeFor(kind);
        if (kind == MusicKind.None || clip == null)
        {
            FadeOutBoth(duration);
            musicPlaying = MusicKind.None;
            return;
        }

        if (musicPlaying == kind
            && musicSource != null
            && musicSource.isPlaying
            && musicSource.clip == clip)
        {
            musicSource.volume = target;
            musicSource.loop = true;
            return;
        }

        Ready(clip);
        var outgoing = musicSource;
        var incoming = musicAlt;
        float outStart = outgoing != null && outgoing.isPlaying ? outgoing.volume : 0f;

        incoming.Stop();
        incoming.clip = clip;
        incoming.loop = true;
        incoming.volume = 0f;
        incoming.Play();
        musicPlaying = kind;

        // Swap names so musicSource is always the track coming in.
        musicSource = incoming;
        musicAlt = outgoing;

        musicFade = DOTween.To(
                () => 0f,
                t =>
                {
                    if (musicSource != null)
                    {
                        musicSource.volume = Mathf.Lerp(0f, target, t);
                    }

                    if (musicAlt != null && musicAlt.isPlaying)
                    {
                        musicAlt.volume = Mathf.Lerp(outStart, 0f, t);
                    }
                },
                1f,
                Mathf.Max(0.05f, duration))
            .SetEase(Ease.InOutQuad)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (musicAlt != null)
                {
                    musicAlt.Stop();
                    musicAlt.volume = 0f;
                }

                if (musicSource != null)
                {
                    musicSource.volume = target;
                }
            });
    }

    static void PreferPrimaryMusicSource()
    {
        if (musicAlt != null && musicAlt.isPlaying
            && (musicSource == null || !musicSource.isPlaying))
        {
            var swap = musicSource;
            musicSource = musicAlt;
            musicAlt = swap;
            return;
        }

        if (musicAlt != null && musicAlt.isPlaying
            && musicSource != null && musicSource.isPlaying)
        {
            musicAlt.Stop();
            musicAlt.volume = 0f;
        }
    }

    static void FadeOutBoth(float duration)
    {
        float a = musicSource != null && musicSource.isPlaying ? musicSource.volume : 0f;
        float b = musicAlt != null && musicAlt.isPlaying ? musicAlt.volume : 0f;
        if (a <= 0.001f && b <= 0.001f)
        {
            if (musicSource != null)
            {
                musicSource.Stop();
            }

            if (musicAlt != null)
            {
                musicAlt.Stop();
            }

            return;
        }

        musicFade = DOTween.To(
                () => 0f,
                t =>
                {
                    if (musicSource != null)
                    {
                        musicSource.volume = Mathf.Lerp(a, 0f, t);
                    }

                    if (musicAlt != null)
                    {
                        musicAlt.volume = Mathf.Lerp(b, 0f, t);
                    }
                },
                1f,
                Mathf.Max(0.05f, duration))
            .SetEase(Ease.InQuad)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (musicSource != null)
                {
                    musicSource.Stop();
                }

                if (musicAlt != null)
                {
                    musicAlt.Stop();
                }
            });
    }

    static AudioClip ClipFor(MusicKind kind, SoundBank bank)
    {
        if (bank == null)
        {
            return null;
        }

        switch (kind)
        {
            case MusicKind.Menu: return bank.menuMusic;
            case MusicKind.Joy: return levelBedClip != null ? levelBedClip : bank.joyMusic;
            case MusicKind.End: return bank.endMusic != null ? bank.endMusic : bank.joyMusic;
            case MusicKind.Flee: return bank.fleeLoop != null ? bank.fleeLoop : bank.joyMusic;
            default: return null;
        }
    }

    static float VolumeFor(MusicKind kind)
    {
        switch (kind)
        {
            case MusicKind.Menu: return 0.42f;
            case MusicKind.Joy: return 0.45f;
            case MusicKind.End: return 0.4f;
            case MusicKind.Flee: return 0.52f;
            default: return 0f;
        }
    }

    static void CancelFleeSchedule()
    {
        if (fleeSchedule != null && fleeSchedule.IsActive())
        {
            fleeSchedule.Kill();
        }

        fleeSchedule = null;
    }

    static void KillMusicTweens()
    {
        if (musicFade != null && musicFade.IsActive())
        {
            musicFade.Kill();
        }

        musicFade = null;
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

    /// <summary>Send any AudioSource through the Settings Music or SFX mixer group.</summary>
    public static void RouteToMixer(AudioSource src, bool music = false)
    {
        Route(src, music);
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

    /// <summary>Any scene source with no mixer group would bypass Settings — pin those to SFX (or Music if already looping music).</summary>
    public static void RouteLooseSources()
    {
        var bank = Bank;
        if (bank == null || (bank.sfxGroup == null && bank.musicGroup == null))
            return;

        var sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sources.Length; i++)
        {
            var src = sources[i];
            if (src == null || src.outputAudioMixerGroup != null)
                continue;

            bool music = src.loop && src.clip != null && bank.musicGroup != null;
            Route(src, music);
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

    static void EnsureMusicAlt()
    {
        EnsureListener();
        if (musicAlt == null)
        {
            var go = new GameObject("MenuMusicAlt");
            Object.DontDestroyOnLoad(go);
            musicAlt = go.AddComponent<AudioSource>();
            musicAlt.playOnAwake = false;
            musicAlt.loop = true;
            musicAlt.spatialBlend = 0f;
        }

        Route(musicAlt, true);
    }

    static AudioSource clockSource;
    static AudioLowPassFilter clockLowPass;
    static AudioDistortionFilter clockDistortion;
    static AudioSource reverseSource;
    static AudioSource musicSource;
    static AudioSource musicAlt;
    static Tween musicFade;
    static Tween fleeSchedule;
    static MusicKind musicBed = MusicKind.None;
    static MusicKind musicPlaying = MusicKind.None;
    static AudioClip levelBedClip;
    static int quietDepth;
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

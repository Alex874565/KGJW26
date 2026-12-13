using System;
using System.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Persistent full-screen curtain for scene changes.
/// Fades a random story cutscene in, holds while loading, then fades it out.
/// </summary>
public static class SceneFade
{
    const float FadeInSeconds = 0.35f;
    const float FadeOutSeconds = 0.45f;

    static CanvasGroup group;
    static Image art;
    static Image backing;
    static Tween tween;
    static bool booted;
    static float lastInAt = -999f;
    static int lastCutscene = -1;
    static bool covered;

    public static bool IsCovering => covered || (group != null && group.alpha > 0.05f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (booted)
        {
            return;
        }

        booted = true;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Hold a beat so the new scene can spawn, then fade the cutscene out.
        CoverImmediate();
        DOVirtual.DelayedCall(0.08f, () => In()).SetUpdate(true);
    }

    public static void CoverImmediate()
    {
        Ensure();
        Kill();
        if (art != null && art.sprite == null)
        {
            PickCutscene();
        }

        SetArtVisible(true);
        group.alpha = 1f;
        group.blocksRaycasts = true;
        covered = true;
    }

    /// <summary>Fade the cutscene in, then run <paramref name="then"/> (usually a scene load).</summary>
    public static void OutThen(Action then, float seconds = -1f)
    {
        Ensure();
        Kill();
        PickCutscene();
        SetArtVisible(true);
        float t = seconds > 0f ? seconds : FadeInSeconds;
        group.blocksRaycasts = true;
        covered = true;
        if (group.alpha > 0.98f)
        {
            group.alpha = 1f;
            then?.Invoke();
            return;
        }

        tween = group.DOFade(1f, t)
            .SetEase(Ease.InCubic)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                group.alpha = 1f;
                then?.Invoke();
            });
    }

    /// <summary>Awaitable fade-in for same-scene UI transitions (create/join room, etc.).</summary>
    public static Task OutAsync(float seconds = -1f)
    {
        var done = new TaskCompletionSource<bool>();
        OutThen(() => done.TrySetResult(true), seconds);
        return done.Task;
    }

    /// <summary>Fade the cutscene out after the next screen is ready.</summary>
    public static void In(float seconds = -1f, Action onComplete = null)
    {
        Ensure();
        if (Time.unscaledTime - lastInAt < 0.15f && group.alpha < 0.05f)
        {
            onComplete?.Invoke();
            return;
        }

        lastInAt = Time.unscaledTime;
        Kill();
        if (group.alpha < 0.02f)
        {
            group.blocksRaycasts = false;
            covered = false;
            ClearArt();
            onComplete?.Invoke();
            return;
        }

        float t = seconds > 0f ? seconds : FadeOutSeconds;
        group.blocksRaycasts = true;
        group.alpha = Mathf.Max(group.alpha, 1f);
        covered = true;
        tween = group.DOFade(0f, t)
            .SetEase(Ease.OutCubic)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                group.blocksRaycasts = false;
                group.alpha = 0f;
                covered = false;
                ClearArt();
                onComplete?.Invoke();
            });
    }

    static void Kill()
    {
        if (tween != null && tween.IsActive())
        {
            tween.Kill();
        }

        tween = null;
    }

    static void PickCutscene()
    {
        Ensure();
        var pack = TransitionArt.Current;
        var pool = pack != null ? pack.cutscenes : null;
        if (pool == null || pool.Length == 0)
        {
            ClearArt();
            return;
        }

        int valid = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i] != null)
            {
                valid++;
            }
        }

        if (valid == 0)
        {
            ClearArt();
            return;
        }

        int chosenIndex = -1;
        if (valid == 1)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null)
                {
                    chosenIndex = i;
                    break;
                }
            }
        }
        else
        {
            int guard = 0;
            do
            {
                chosenIndex = UnityEngine.Random.Range(0, pool.Length);
                guard++;
            }
            while ((pool[chosenIndex] == null || chosenIndex == lastCutscene) && guard < 24);

            if (pool[chosenIndex] == null)
            {
                for (int i = 0; i < pool.Length; i++)
                {
                    if (pool[i] != null && i != lastCutscene)
                    {
                        chosenIndex = i;
                        break;
                    }
                }
            }
        }

        lastCutscene = chosenIndex;
        art.sprite = pool[chosenIndex];
        art.preserveAspect = true;
        art.color = Color.white;
        SetArtVisible(true);
    }

    static void SetArtVisible(bool visible)
    {
        if (art == null)
        {
            return;
        }

        art.gameObject.SetActive(visible && art.sprite != null);
    }

    static void ClearArt()
    {
        if (art == null)
        {
            return;
        }

        art.sprite = null;
        art.color = new Color(1f, 1f, 1f, 0f);
        art.gameObject.SetActive(false);
    }

    static void Ensure()
    {
        if (group != null)
        {
            return;
        }

        var go = new GameObject("SceneFade");
        UnityEngine.Object.DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        var rect = go.GetComponent<RectTransform>();
        if (rect == null)
        {
            rect = go.AddComponent<RectTransform>();
        }

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var plate = new GameObject("Plate", typeof(RectTransform));
        plate.transform.SetParent(go.transform, false);
        Stretch(plate.GetComponent<RectTransform>());
        group = plate.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        var backGo = new GameObject("Backing", typeof(RectTransform));
        backGo.transform.SetParent(plate.transform, false);
        Stretch(backGo.GetComponent<RectTransform>());
        backing = backGo.AddComponent<Image>();
        backing.color = new Color(0.04f, 0.04f, 0.06f, 1f);
        backing.raycastTarget = true;

        var artGo = new GameObject("Cutscene", typeof(RectTransform));
        artGo.transform.SetParent(plate.transform, false);
        Stretch(artGo.GetComponent<RectTransform>());
        art = artGo.AddComponent<Image>();
        art.color = new Color(1f, 1f, 1f, 0f);
        art.preserveAspect = true;
        art.raycastTarget = false;
        art.gameObject.SetActive(false);
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

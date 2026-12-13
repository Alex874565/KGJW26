using System;
using System.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Persistent full-screen curtain for scene changes. Fade out, load while black, fade in.
/// </summary>
public static class SceneFade
{
    static CanvasGroup group;
    static Tween tween;
    static bool booted;
    static float lastInAt = -999f;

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
        // Stay black for a beat so the new board can spawn, then lift.
        CoverImmediate();
        DOVirtual.DelayedCall(0.05f, () => In()).SetUpdate(true);
    }

    static float Duration
    {
        get
        {
            var feel = FeelSettings.Current;
            return feel != null ? Mathf.Max(0.25f, feel.curtainSeconds) : 0.7f;
        }
    }

    public static void CoverImmediate()
    {
        Ensure();
        Kill();
        group.alpha = 1f;
        group.blocksRaycasts = true;
    }

    /// <summary>Fade to black, then run <paramref name="then"/> (usually a scene load).</summary>
    public static void OutThen(Action then, float seconds = -1f)
    {
        Ensure();
        Kill();
        float t = seconds > 0f ? seconds : Duration;
        group.blocksRaycasts = true;
        if (group.alpha > 0.98f)
        {
            then?.Invoke();
            return;
        }

        tween = group.DOFade(1f, t)
            .SetEase(Ease.InOutSine)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                group.alpha = 1f;
                then?.Invoke();
            });
    }

    /// <summary>Awaitable fade to black for same-scene UI transitions (create/join room, etc.).</summary>
    public static Task OutAsync(float seconds = -1f)
    {
        var done = new TaskCompletionSource<bool>();
        OutThen(() => done.TrySetResult(true), seconds);
        return done.Task;
    }

    /// <summary>Fade from black after a scene is ready. Debounced so Stage and sceneLoaded can both ask.</summary>
    public static void In(float seconds = -1f)
    {
        Ensure();
        if (Time.unscaledTime - lastInAt < 0.2f && group.alpha < 0.05f)
        {
            return;
        }

        lastInAt = Time.unscaledTime;
        Kill();
        if (group.alpha < 0.02f)
        {
            group.blocksRaycasts = false;
            return;
        }

        float t = seconds > 0f ? seconds : Duration;
        group.blocksRaycasts = true;
        group.alpha = Mathf.Max(group.alpha, 1f);
        tween = group.DOFade(0f, t)
            .SetEase(Ease.InOutSine)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                group.blocksRaycasts = false;
                group.alpha = 0f;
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
        go.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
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
        var plateRect = plate.GetComponent<RectTransform>();
        plateRect.anchorMin = Vector2.zero;
        plateRect.anchorMax = Vector2.one;
        plateRect.offsetMin = Vector2.zero;
        plateRect.offsetMax = Vector2.zero;
        var image = plate.AddComponent<Image>();
        image.color = new Color(0.04f, 0.04f, 0.06f, 1f);
        image.raycastTarget = true;
        group = plate.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }
}

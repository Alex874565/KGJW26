using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Theatrical text helpers: typewriter dialogue, fade-rise titles, curtain opens.
/// </summary>
public static class PlayText
{
    public static float TypeCharsPerSecond => FeelSettings.Current.typeCharsPerSecond;
    public static float TitleRise => FeelSettings.Current.titleRiseSeconds;
    public static float CurtainSeconds => FeelSettings.Current.curtainSeconds;

    public static Tween Typewriter(Text target, string fullText, Action onComplete = null, float charsPerSecond = -1f)
    {
        if (target == null)
        {
            onComplete?.Invoke();
            return null;
        }

        target.DOKill();
        fullText ??= string.Empty;
        if (charsPerSecond <= 0f)
        {
            charsPerSecond = TypeCharsPerSecond;
        }

        target.text = string.Empty;
        if (fullText.Length == 0)
        {
            onComplete?.Invoke();
            return null;
        }

        float duration = Mathf.Max(0.2f, fullText.Length / Mathf.Max(8f, charsPerSecond));
        int shown = 0;
        return DOTween.To(() => shown, v =>
            {
                shown = v;
                target.text = fullText.Substring(0, Mathf.Clamp(shown, 0, fullText.Length));
            }, fullText.Length, duration)
            .SetEase(Ease.Linear)
            .SetTarget(target)
            .SetLink(target.gameObject)
            .OnComplete(() =>
            {
                target.text = fullText;
                onComplete?.Invoke();
            });
    }

    public static void FinishTypewriter(Text target, string fullText)
    {
        if (target == null)
        {
            return;
        }

        target.DOKill();
        target.text = fullText ?? string.Empty;
    }

    public static bool IsTyping(Text target)
    {
        return target != null && DOTween.IsTweening(target);
    }

    public static Sequence FadeRise(Graphic graphic, float fromY = -28f, float duration = -1f, float delay = 0f)
    {
        if (graphic == null)
        {
            return null;
        }

        if (duration <= 0f)
        {
            duration = TitleRise;
        }

        var rect = graphic.rectTransform;
        graphic.DOKill();
        rect.DOKill();

        var color = graphic.color;
        color.a = 0f;
        graphic.color = color;
        var start = rect.anchoredPosition;
        rect.anchoredPosition = start + new Vector2(0f, fromY);

        var seq = DOTween.Sequence().SetLink(graphic.gameObject);
        if (delay > 0f)
        {
            seq.AppendInterval(delay);
        }

        seq.Append(graphic.DOFade(1f, duration).SetEase(Ease.OutQuad));
        seq.Join(rect.DOAnchorPos(start, duration).SetEase(Ease.OutCubic));
        return seq;
    }

    public static Sequence RevealPanel(CanvasGroup group, RectTransform panel, float duration = -1f)
    {
        if (group == null)
        {
            return null;
        }

        if (duration <= 0f)
        {
            duration = CurtainSeconds;
        }

        group.DOKill();
        if (panel != null)
        {
            panel.DOKill();
        }

        group.alpha = 0f;
        group.blocksRaycasts = true;
        group.interactable = true;
        if (panel != null)
        {
            panel.localScale = new Vector3(1f, 0.02f, 1f);
        }

        var seq = DOTween.Sequence().SetLink(group.gameObject);
        seq.Append(group.DOFade(1f, duration * 0.55f).SetEase(Ease.OutQuad));
        if (panel != null)
        {
            seq.Join(panel.DOScaleY(1f, duration).SetEase(Ease.OutBack));
        }

        return seq;
    }

    public static void HidePanel(CanvasGroup group, Action onHidden = null)
    {
        if (group == null)
        {
            onHidden?.Invoke();
            return;
        }

        group.DOKill();
        group.DOFade(0f, 0.28f).SetEase(Ease.InQuad).SetLink(group.gameObject).OnComplete(() =>
        {
            group.blocksRaycasts = false;
            group.interactable = false;
            onHidden?.Invoke();
        });
    }
}

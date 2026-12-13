using System;
using UnityEngine;
using DG.Tweening;

public class MenuStaggerAnimation : MonoBehaviour
{
    [Header("Elements To Animate")]
    [SerializeField] private RectTransform[] elements;

    [Header("Animation Settings")]
    [SerializeField] private float duration = 0.4f;
    [SerializeField] private float staggerDelay = 0.08f;
    [SerializeField] private float closeDurationMultiplier = 0.6f;

    [SerializeField] private Ease openEase = Ease.OutBack;
    [SerializeField] private Ease closeEase = Ease.InBack;

    [Header("Audio")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip popSound;

    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.5f;

    Sequence currentSequence;
    Vector3[] originalScales;

    void Awake()
    {
        CacheScales();
        EnsureSfxRouted();
    }

    void EnsureSfxRouted()
    {
        if (sfxSource == null)
            sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
        }

        SoundPlayer.RouteToMixer(sfxSource, music: false);
    }

    public void Bind(RectTransform[] next)
    {
        elements = next ?? Array.Empty<RectTransform>();
        CacheScales();
    }

    void CacheScales()
    {
        if (elements == null)
        {
            elements = Array.Empty<RectTransform>();
        }

        originalScales = new Vector3[elements.Length];
        for (int i = 0; i < elements.Length; i++)
        {
            originalScales[i] = elements[i] != null ? elements[i].localScale : Vector3.one;
        }
    }

    public void OpenMenu(Action onComplete = null)
    {
        currentSequence?.Kill();
        if (elements == null || elements.Length == 0)
        {
            onComplete?.Invoke();
            return;
        }

        if (originalScales == null || originalScales.Length != elements.Length)
        {
            CacheScales();
        }

        currentSequence = DOTween.Sequence().SetUpdate(true);
        for (int i = 0; i < elements.Length; i++)
        {
            RectTransform element = elements[i];
            if (element == null)
            {
                continue;
            }

            element.localScale = Vector3.zero;
            float delay = i * staggerDelay;
            currentSequence.Insert(delay, element.DOScale(originalScales[i], duration).SetEase(openEase));
            if (popSound != null)
            {
                currentSequence.InsertCallback(delay, () =>
                {
                    EnsureSfxRouted();
                    if (sfxSource != null)
                        sfxSource.PlayOneShot(popSound, volume);
                });
            }
        }

        currentSequence.OnComplete(() => onComplete?.Invoke());
    }

    public void CloseMenu(Action onComplete = null)
    {
        currentSequence?.Kill();
        if (elements == null || elements.Length == 0)
        {
            onComplete?.Invoke();
            return;
        }

        currentSequence = DOTween.Sequence().SetUpdate(true);
        for (int i = elements.Length - 1; i >= 0; i--)
        {
            if (elements[i] == null)
            {
                continue;
            }

            float delay = (elements.Length - 1 - i) * staggerDelay;
            currentSequence.Insert(
                delay,
                elements[i].DOScale(Vector3.zero, duration * closeDurationMultiplier).SetEase(closeEase));
        }

        currentSequence.OnComplete(() => onComplete?.Invoke());
    }

    void OnDestroy()
    {
        currentSequence?.Kill();
    }
}

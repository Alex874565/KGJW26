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

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip popSound;

    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.5f;

    private Sequence currentSequence;
    private Vector3[] originalScales;

    private void Awake()
    {
        originalScales = new Vector3[elements.Length];

        for (int i = 0; i < elements.Length; i++)
        {
            originalScales[i] = elements[i].localScale;
        }
    }

    public void OpenMenu(Action onComplete = null)
    {
        currentSequence?.Kill();

        currentSequence = DOTween.Sequence()
            .SetUpdate(true);

        for (int i = 0; i < elements.Length; i++)
        {
            RectTransform element = elements[i];

            element.localScale = Vector3.zero;

            float delay = i * staggerDelay;

            currentSequence.Insert(
                delay,
                element.DOScale(originalScales[i], duration)
                    .SetEase(openEase)
            );

            if (popSound != null && sfxSource != null)
            {
                currentSequence.InsertCallback(delay, () =>
                {
                    sfxSource.PlayOneShot(popSound, volume);
                });
            }
        }

        currentSequence.OnComplete(() =>
        {
            onComplete?.Invoke();
        });
    }

    public void CloseMenu(Action onComplete = null)
    {
        currentSequence?.Kill();

        currentSequence = DOTween.Sequence()
            .SetUpdate(true);

        for (int i = elements.Length - 1; i >= 0; i--)
        {
            float delay =
                (elements.Length - 1 - i) * staggerDelay;

            currentSequence.Insert(
                delay,
                elements[i].DOScale(
                    Vector3.zero,
                    duration * closeDurationMultiplier
                ).SetEase(closeEase)
            );
        }

        currentSequence.OnComplete(() =>
        {
            onComplete?.Invoke();
        });
    }

    private void OnDestroy()
    {
        currentSequence?.Kill();
    }
}
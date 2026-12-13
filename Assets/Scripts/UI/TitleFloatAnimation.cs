using UnityEngine;
using DG.Tweening;

public class TitleFloatAnimation : MonoBehaviour
{
    [SerializeField] private float distance = 15f;
    [SerializeField] private float duration = 1.5f;

    private RectTransform rectTransform;
    private Tween floatTween;

    private void Start()
    {
        rectTransform = GetComponent<RectTransform>();

        floatTween = rectTransform
            .DOAnchorPosY(rectTransform.anchoredPosition.y + distance, duration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo);
    }

    private void OnDestroy()
    {
        floatTween?.Kill();
    }
}
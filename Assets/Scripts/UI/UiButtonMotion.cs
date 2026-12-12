using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class UiButtonMotion : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler
{
    Button button;
    Vector3 rest = Vector3.one;
    bool hovered;
    bool pressed;

    void Awake()
    {
        button = GetComponent<Button>();
        rest = transform.localScale;
    }

    public void SetRest(float scale)
    {
        var next = Vector3.one * scale;
        if ((next - rest).sqrMagnitude < 0.0001f)
        {
            return;
        }

        rest = next;
        if (!hovered && !pressed)
        {
            Play(rest, 0.16f, Ease.OutQuad);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!button.IsInteractable())
        {
            return;
        }

        hovered = true;
        Play(rest * 1.06f, 0.18f, Ease.OutBack);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pressed = false;
        Play(rest, 0.14f, Ease.OutQuad);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!button.IsInteractable() || eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        pressed = true;
        Play(rest * 0.94f, 0.08f, Ease.OutQuad);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        pressed = false;
        Play(hovered && button.IsInteractable() ? rest * 1.06f : rest, 0.12f, Ease.OutBack);
    }

    void OnDisable()
    {
        hovered = false;
        pressed = false;
        transform.DOKill();
        transform.localScale = rest;
    }

    void Play(Vector3 scale, float seconds, Ease ease)
    {
        transform.DOKill();
        transform.DOScale(scale, seconds)
            .SetEase(ease)
            .SetUpdate(true)
            .SetLink(gameObject);
    }
}

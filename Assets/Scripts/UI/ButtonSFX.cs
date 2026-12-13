using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Click sound for any Button. Prefers the scene UIAudio when present (main menu),
/// otherwise SoundBank. Hooks both onClick and pointer click so Wire's RemoveAllListeners
/// cannot strip the sound on Room/Stage buttons.
/// </summary>
[RequireComponent(typeof(Button))]
[DisallowMultipleComponent]
public class ButtonSFX : MonoBehaviour, IPointerClickHandler
{
    Button button;
    float playedAt = -999f;

    public static void Ensure(Button button)
    {
        if (button == null)
        {
            return;
        }

        var existing = button.GetComponents<ButtonSFX>();
        if (existing.Length == 0)
        {
            button.gameObject.AddComponent<ButtonSFX>();
            return;
        }

        // Scene assets sometimes duplicated this component — keep one.
        for (int i = 1; i < existing.Length; i++)
        {
            Object.Destroy(existing[i]);
        }
    }

    void Awake()
    {
        button = GetComponent<Button>();
        if (button != null)
        {
            button.onClick.AddListener(PlayClick);
        }
    }

    void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(PlayClick);
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        if (button != null && !button.IsInteractable())
        {
            return;
        }

        PlayClick();
    }

    void PlayClick()
    {
        if (Time.unscaledTime - playedAt < 0.05f)
        {
            return;
        }

        playedAt = Time.unscaledTime;
        SoundPlayer.PlayUi();
    }
}

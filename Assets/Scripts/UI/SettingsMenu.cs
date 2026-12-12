using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using DG.Tweening;

[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(MenuStaggerAnimation))]
[RequireComponent(typeof(CanvasGroup))]
public class SettingsMenu : MonoBehaviour
{
    public static SettingsMenu Instance { get; private set; }

    [Header("Audio")]
    [SerializeField] private AudioMixer audioMixer;

    [Header("Sliders")]
    [SerializeField] private Slider masterSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;

    [Header("Buttons")]
    [SerializeField] private Button closeButton;

    [Header("Animation")]
    [SerializeField] private float fadeDuration = 0.2f;

    private MenuStaggerAnimation animationController;
    private CanvasGroup canvasGroup;

    private bool isOpen;
    private bool isClosing;

    private void Awake()
    {
        Instance = this;

        animationController = GetComponent<MenuStaggerAnimation>();
        canvasGroup = GetComponent<CanvasGroup>();
    }

    private void Start()
    {
        LoadSettings();

        masterSlider.onValueChanged.AddListener(SetMasterVolume);
        musicSlider.onValueChanged.AddListener(SetMusicVolume);
        sfxSlider.onValueChanged.AddListener(SetSFXVolume);

        closeButton.onClick.AddListener(Hide);
        var closeImage = closeButton != null
            ? closeButton.GetComponent<Image>() ?? closeButton.targetGraphic as Image
            : null;
        UiArt.DressClose(closeImage);
        if (closeButton != null && closeButton.GetComponent<UiButtonMotion>() == null)
        {
            closeButton.gameObject.AddComponent<UiButtonMotion>();
        }

        UiArt.DressKnob(masterSlider);
        UiArt.DressKnob(musicSlider);
        UiArt.DressKnob(sfxSlider);
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Hide();
        }
    }

    public void Show()
    {
        if (isOpen || isClosing)
            return;

        isOpen = true;

        gameObject.SetActive(true);

        MainMenu.Instance.SetInteractable(false);

        canvasGroup.DOKill();
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = true;

        canvasGroup.DOFade(1f, fadeDuration)
            .SetUpdate(true);

        animationController.OpenMenu(() =>
        {
            canvasGroup.interactable = true;
        });
    }

    public void Hide()
    {
        if (!isOpen || isClosing)
            return;

        isClosing = true;
        canvasGroup.interactable = false;

        PlayerPrefs.Save();

        animationController.CloseMenu(() =>
        {
            canvasGroup.DOKill();

            canvasGroup.DOFade(0f, fadeDuration)
                .SetUpdate(true)
                .OnComplete(() =>
                {
                    isOpen = false;
                    isClosing = false;

                    canvasGroup.blocksRaycasts = false;

                    gameObject.SetActive(false);

                    MainMenu.Instance.SetInteractable(true);
                });
        });
    }

    public void HideImmediate()
    {
        canvasGroup.DOKill();

        isOpen = false;
        isClosing = false;

        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        gameObject.SetActive(false);
    }

    public void Back()
    {
        Hide();
    }

    public void SetMasterVolume(float volume)
    {
        SetVolume("MasterVolume", volume);
    }

    public void SetMusicVolume(float volume)
    {
        SetVolume("MusicVolume", volume);
    }

    public void SetSFXVolume(float volume)
    {
        SetVolume("SFXVolume", volume);
    }

    private void SetVolume(string parameter, float volume)
    {
        float decibels = Mathf.Log10(
            Mathf.Max(volume, 0.0001f)
        ) * 20f;

        audioMixer.SetFloat(parameter, decibels);
        PlayerPrefs.SetFloat(parameter, volume);
    }

    private void LoadSettings()
    {
        masterSlider.SetValueWithoutNotify(
            PlayerPrefs.GetFloat("MasterVolume", 1f));

        musicSlider.SetValueWithoutNotify(
            PlayerPrefs.GetFloat("MusicVolume", 1f));

        sfxSlider.SetValueWithoutNotify(
            PlayerPrefs.GetFloat("SFXVolume", 1f));

        SetMasterVolume(masterSlider.value);
        SetMusicVolume(musicSlider.value);
        SetSFXVolume(sfxSlider.value);
    }
}
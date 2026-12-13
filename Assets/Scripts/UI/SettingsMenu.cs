using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using DG.Tweening;

[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(MenuStaggerAnimation))]
[RequireComponent(typeof(CanvasGroup))]
public class SettingsMenu : MonoBehaviour
{
    public const string MasterPref = "MasterVolume";
    public const string MusicPref = "MusicVolume";
    public const string SfxPref = "SFXVolume";

    public static SettingsMenu Instance { get; private set; }

    public static bool IsOpen => Instance != null && Instance.isOpen;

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

    MenuStaggerAnimation animationController;
    CanvasGroup canvasGroup;
    Action onClosed;
    bool isOpen;
    bool isClosing;
    bool runtimeBuilt;
    bool wired;

    void Awake()
    {
        // Keep one Settings menu for Main Menu and pause — prefer the first (usually authored).
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        animationController = GetComponent<MenuStaggerAnimation>();
        canvasGroup = GetComponent<CanvasGroup>();
        MakePersistent();
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    void Start()
    {
        WireControls();
        ApplySavedVolumes();
    }

    void Update()
    {
        if (!isOpen || isClosing)
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Hide();
        }
    }

    /// <summary>Open settings over gameplay (pause) or the main menu.</summary>
    public static void Open(Action onClosed = null)
    {
        Ensure().Show(onClosed);
    }

    public static SettingsMenu Ensure()
    {
        if (Instance != null)
        {
            return Instance;
        }

        return BuildRuntime();
    }

    /// <summary>Push PlayerPrefs into the shared AudioMixer (Main Menu + pause use the same keys).</summary>
    public static void ApplySavedVolumes()
    {
        var mixer = ResolveSharedMixer(Instance != null ? Instance.audioMixer : null);
        if (mixer == null)
        {
            return;
        }

        if (Instance != null)
        {
            Instance.audioMixer = mixer;
        }

        WriteMixer(mixer, MasterPref, PlayerPrefs.GetFloat(MasterPref, 1f));
        WriteMixer(mixer, MusicPref, PlayerPrefs.GetFloat(MusicPref, 1f));
        WriteMixer(mixer, SfxPref, PlayerPrefs.GetFloat(SfxPref, 1f));
        SoundPlayer.RouteLooseSources();
    }

    public void Show(Action closed = null)
    {
        if (isOpen || isClosing)
        {
            return;
        }

        WireControls();
        ResolveMixer();
        LoadSettings();

        onClosed = closed;
        isOpen = true;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();

        if (MainMenu.Instance != null)
        {
            MainMenu.Instance.SetInteractable(false);
        }

        canvasGroup.DOKill();
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = true;

        canvasGroup.DOFade(1f, fadeDuration).SetUpdate(true);
        animationController.OpenMenu(() =>
        {
            canvasGroup.interactable = true;
        });
    }

    public void Show()
    {
        Show(null);
    }

    public void Hide()
    {
        if (!isOpen || isClosing)
        {
            return;
        }

        SoundPlayer.PlayUi();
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
                    if (MainMenu.Instance != null)
                    {
                        MainMenu.Instance.SetInteractable(true);
                    }

                    var done = onClosed;
                    onClosed = null;
                    done?.Invoke();
                });
        });
    }

    public void HideImmediate()
    {
        if (canvasGroup != null)
        {
            canvasGroup.DOKill();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        isOpen = false;
        isClosing = false;
        onClosed = null;
        gameObject.SetActive(false);
    }

    public void Back()
    {
        Hide();
    }

    public void SetMasterVolume(float volume)
    {
        SetVolume(MasterPref, volume);
    }

    public void SetMusicVolume(float volume)
    {
        SetVolume(MusicPref, volume);
    }

    public void SetSFXVolume(float volume)
    {
        SetVolume(SfxPref, volume);
    }

    void WireControls()
    {
        if (wired)
        {
            return;
        }

        wired = true;

        if (masterSlider != null)
        {
            masterSlider.onValueChanged.RemoveListener(SetMasterVolume);
            masterSlider.onValueChanged.AddListener(SetMasterVolume);
            UiArt.DressKnob(masterSlider);
        }

        if (musicSlider != null)
        {
            musicSlider.onValueChanged.RemoveListener(SetMusicVolume);
            musicSlider.onValueChanged.AddListener(SetMusicVolume);
            UiArt.DressKnob(musicSlider);
        }

        if (sfxSlider != null)
        {
            sfxSlider.onValueChanged.RemoveListener(SetSFXVolume);
            sfxSlider.onValueChanged.AddListener(SetSFXVolume);
            UiArt.DressKnob(sfxSlider);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Hide);
            closeButton.onClick.AddListener(Hide);
            var closeImage = closeButton.GetComponent<Image>() ?? closeButton.targetGraphic as Image;
            UiArt.DressClose(closeImage);
            if (closeButton.GetComponent<UiButtonMotion>() == null)
            {
                closeButton.gameObject.AddComponent<UiButtonMotion>();
            }

            ButtonSFX.Ensure(closeButton);
        }
    }

    void SetVolume(string parameter, float volume)
    {
        ResolveMixer();
        if (audioMixer == null)
        {
            return;
        }

        WriteMixer(audioMixer, parameter, volume);
        PlayerPrefs.SetFloat(parameter, volume);
    }

    void LoadSettings()
    {
        SoundPlayer.RouteLooseSources();

        if (masterSlider != null)
        {
            masterSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(MasterPref, 1f));
            SetMasterVolume(masterSlider.value);
        }
        else
        {
            WriteMixer(audioMixer, MasterPref, PlayerPrefs.GetFloat(MasterPref, 1f));
        }

        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(MusicPref, 1f));
            SetMusicVolume(musicSlider.value);
        }
        else
        {
            WriteMixer(audioMixer, MusicPref, PlayerPrefs.GetFloat(MusicPref, 1f));
        }

        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(SfxPref, 1f));
            SetSFXVolume(sfxSlider.value);
        }
        else
        {
            WriteMixer(audioMixer, SfxPref, PlayerPrefs.GetFloat(SfxPref, 1f));
        }
    }

    void ResolveMixer()
    {
        audioMixer = ResolveSharedMixer(audioMixer);
    }

    static AudioMixer ResolveSharedMixer(AudioMixer current)
    {
        if (current != null)
        {
            return current;
        }

        var bank = Resources.Load<SoundBank>("Carol/SoundBank");
        if (bank != null && bank.musicGroup != null)
        {
            return bank.musicGroup.audioMixer;
        }

        if (bank != null && bank.sfxGroup != null)
        {
            return bank.sfxGroup.audioMixer;
        }

        return null;
    }

    static void WriteMixer(AudioMixer mixer, string parameter, float volume)
    {
        if (mixer == null)
        {
            return;
        }

        float decibels = Mathf.Log10(Mathf.Max(volume, 0.0001f)) * 20f;
        mixer.SetFloat(parameter, decibels);
    }

    /// <summary>
    /// Main Menu Settings lives under the menu Canvas — lift it onto its own
    /// DontDestroyOnLoad host so pause opens the exact same panel + mixer wiring.
    /// </summary>
    void MakePersistent()
    {
        if (runtimeBuilt)
        {
            return;
        }

        var root = transform.root.gameObject;
        if (root.scene.name == "DontDestroyOnLoad")
        {
            return;
        }

        var host = new GameObject("SettingsHost");
        DontDestroyOnLoad(host);
        var canvas = host.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25000;
        var scaler = host.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        host.AddComponent<GraphicRaycaster>();

        transform.SetParent(host.transform, false);
        var rt = transform as RectTransform;
        if (rt != null)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
        }
    }

    static SettingsMenu BuildRuntime()
    {
        var root = new GameObject("Settings");
        DontDestroyOnLoad(root);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25000;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        root.AddComponent<GraphicRaycaster>();

        var panel = new GameObject("Panel", typeof(RectTransform));
        panel.transform.SetParent(root.transform, false);
        var panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;
        // Dim only — title parallax lives on Main Menu / Room behind Settings.
        panel.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.07f, 0.72f);

        var card = UiFactory.Rect(panel.transform, "Card");
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(820f, 640f);
        var cardImage = card.gameObject.AddComponent<Image>();
        cardImage.color = Color.white;
        UiArt.DressContainer(cardImage);

        var title = UiFactory.Label(card, "Settings", 48, TextAnchor.MiddleCenter, new Color(0.52f, 0.34f, 0.1f));
        title.rectTransform.anchorMin = new Vector2(0.1f, 0.78f);
        title.rectTransform.anchorMax = new Vector2(0.9f, 0.94f);
        title.rectTransform.offsetMin = Vector2.zero;
        title.rectTransform.offsetMax = Vector2.zero;

        var menu = panel.AddComponent<SettingsMenu>();
        menu.runtimeBuilt = true;
        menu.ResolveMixer();

        menu.closeButton = UiFactory.CloseButton(card, menu.Hide, new Vector2(-24f, -24f), 76f);
        menu.masterSlider = MakeSlider(card, "Master", new Vector2(0f, 80f));
        menu.musicSlider = MakeSlider(card, "Music", new Vector2(0f, -20f));
        menu.sfxSlider = MakeSlider(card, "SFX", new Vector2(0f, -120f));

        menu.animationController = panel.GetComponent<MenuStaggerAnimation>();
        menu.canvasGroup = panel.GetComponent<CanvasGroup>();
        menu.animationController.Bind(new[]
        {
            title.rectTransform,
            menu.masterSlider.transform.parent as RectTransform,
            menu.musicSlider.transform.parent as RectTransform,
            menu.sfxSlider.transform.parent as RectTransform,
            menu.closeButton.GetComponent<RectTransform>()
        });
        menu.WireControls();
        menu.LoadSettings();
        UiArt.ApplyRegularFonts(root.transform);
        menu.HideImmediate();
        return menu;
    }

    static Slider MakeSlider(Transform parent, string label, Vector2 anchored)
    {
        var row = UiFactory.Rect(parent, label + "Row");
        row.anchorMin = row.anchorMax = new Vector2(0.5f, 0.5f);
        row.pivot = new Vector2(0.5f, 0.5f);
        row.anchoredPosition = anchored;
        row.sizeDelta = new Vector2(700f, 100f);

        var caption = UiFactory.Label(row, label, 32, TextAnchor.MiddleLeft, new Color(0.38f, 0.24f, 0.12f));
        caption.rectTransform.anchorMin = new Vector2(0f, 0.55f);
        caption.rectTransform.anchorMax = new Vector2(1f, 1f);
        caption.rectTransform.offsetMin = new Vector2(24f, 0f);
        caption.rectTransform.offsetMax = new Vector2(-24f, 0f);

        var sliderRoot = UiFactory.Rect(row, "Slider");
        sliderRoot.anchorMin = new Vector2(0.05f, 0.05f);
        sliderRoot.anchorMax = new Vector2(0.95f, 0.55f);
        sliderRoot.offsetMin = Vector2.zero;
        sliderRoot.offsetMax = Vector2.zero;

        var bg = sliderRoot.gameObject.AddComponent<Image>();
        bg.color = new Color(0.2f, 0.18f, 0.22f, 0.95f);

        var fillArea = UiFactory.Rect(sliderRoot, "Fill Area");
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        fillArea.offsetMin = new Vector2(10f, 8f);
        fillArea.offsetMax = new Vector2(-10f, -8f);
        var fill = UiFactory.Rect(fillArea, "Fill");
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        var fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = new Color(0.92f, 0.78f, 0.42f, 1f);

        var handleArea = UiFactory.Rect(sliderRoot, "Handle Slide Area");
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(10f, 0f);
        handleArea.offsetMax = new Vector2(-10f, 0f);
        var handle = UiFactory.Rect(handleArea, "Handle");
        handle.sizeDelta = new Vector2(46f, 46f);
        var handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = Color.white;

        var slider = sliderRoot.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = 1f;
        UiArt.DressKnob(slider);
        return slider;
    }
}

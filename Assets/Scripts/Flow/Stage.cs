using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class Stage : MonoBehaviour
{
    public static Stage Current { get; private set; }

    public bool IsStoryOpen =>
        storyPlaying || storyClosing || (story != null && story.activeSelf);

    Camera cam;
    Camera camPast;
    Camera camFuture;
    readonly Vector3[] followVelocities = new Vector3[3];
    Vector2 previousRunner;
    Vector2 travelLead;
    bool splitBuilt;
    enum SplitKind
    {
        None,
        Solo3,
        Duo2
    }

    SplitKind splitKind;
    CanvasGroup curtain;
    CanvasGroup hitWash;
    public float HitStunCover { get; private set; }
    ulong drawnTasks = ulong.MaxValue;
    byte drawnRole = 255;
    bool drawnIntro;
    bool drawnSolo;
    EscapeView escapeView;
    RectTransform presentBadge;
    const float FullCameraSize = 5.6f;
    const string EpilogueCopy =
        "Joy, Kindness, and Love. One Christmas.\n\n"
        + "The market lights again. The orphanage sleeps warm. The mansion door stands open to love.\n\n"
        + "The spirits step back into the dark — and the living world keeps the fire.";
    const float PaneCameraSize = 5.2f;
    // Wide enough that a danger mark (~reveal radius) sits inside the frame, not on the edge.
    const float FutureCameraSize = 8.4f;
    GameObject ending;
    CanvasGroup endingGroup;
    TMP_Text endingText;
    GameObject gameOver;
    CanvasGroup gameOverGroup;
    TMP_Text gameOverTitle;
    Button gameOverRetry;
    Button gameOverLeave;
    byte shownFailKind;
    GameObject pause;
    CanvasGroup pauseGroup;
    Button pauseResume;
    Button pauseHelp;
    Button pauseLeave;
    Button pauseStuck;
    bool pauseOpen;
    GameObject help;
    bool helpOpen;
    TMP_Text pauseTitle;
    TMP_Text pauseTip;
    GameObject story;
    CanvasGroup storyGroup;
    RectTransform storyCard;
    TMP_Text storyTitle;
    TMP_Text storyText;
    Image storyIllustration;
    RectTransform storyRoles;
    Button storyButton;
    CanvasGroup storyButtonGroup;
    Vector3 storyButtonRest = Vector3.one;
    bool storyButtonRestCaptured;
    Button storySkipButton;
    CanvasGroup storySkipGroup;
    TMP_Text storyWait;
    string storyFullText = string.Empty;
    bool storyPlaying;
    bool storyTyped;
    bool storyClosing;
    enum StoryBeat
    {
        None,
        ActStory,
        PrologueRoles,
        EscapeBriefing,
        EpilogueStory,
        EpilogueClose
    }

    StoryBeat storyBeat;
    TMP_Text skipHint;
    Button pauseClose;
    Button helpClose;
    Button helpBack;
    bool authoredMenus;
    string prologueTitle = "Three Spirits";
    string prologueBody = "Work together. Then continue.";
    string storyContinueIdle = "Continue";
    string pauseTitleSolo = "Paused";
    string pauseTipSolo = "Esc · resume";
    string pauseLeaveSolo = "Back to room";
    string gameOverRetryIdle = "Try again";
    string gameOverLeaveIdle = "Menu";
    RectTransform taskRoot;
    bool drewCarryClue;
    int drawnCarried = -2;
    TMP_Text hint;
    TMP_Text soloHint;
    GameObject ping;
    readonly Dictionary<byte, GameObject> playerPings = new Dictionary<byte, GameObject>();
    GameObject splitLabels;
    GameObject roleBadgeRoot;
    Image roleBadgeIcon;
    TMP_Text roleBadgeLabel;
    Image roleBadgePlate;
    byte roleBadgeShown = 255;
    TMP_Text pastPanePrompt;
    TMP_Text presentPanePrompt;
    TMP_Text futurePanePrompt;
    RectTransform pastBarsRoot;
    Image pastWindFill;
    Image pastHoldFill;
    TMP_Text pastWindLabel;
    TMP_Text pastHoldLabel;
    Canvas hudCanvas;

    /// <summary>Local pause overlay — freezes this client's input only (co-op keeps running).</summary>
    public static bool IsPaused => Current != null && Current.pauseOpen;

    public Camera PingCamera => SoloPlay.SplitActive && camFuture != null ? camFuture : cam;

    public Camera PastCamera
    {
        get
        {
            if (SoloPlay.SplitActive && camPast != null)
            {
                return camPast;
            }

            return SoloPlay.LocalControls(RoleId.Past) ? cam : null;
        }
    }

    public static Stage Ensure()
    {
        if (Current != null)
        {
            return Current;
        }

        var go = new GameObject("Stage");
        DontDestroyOnLoad(go);
        Current = go.AddComponent<Stage>();
        Current.Build();
        return Current;
    }

    void Build()
    {
        var cameraObject = new GameObject("Camera");
        cameraObject.transform.SetParent(transform, false);
        cam = cameraObject.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = FullCameraSize;
        cam.transform.position = new Vector3(6f, 5f, -10f);
        cam.backgroundColor = new Color(0.07f, 0.08f, 0.12f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        if (cameraObject.GetComponent<UniversalAdditionalCameraData>() == null)
        {
            cameraObject.AddComponent<UniversalAdditionalCameraData>();
        }

        ConfigureBaseCamera(cam);

        var canvasObject = new GameObject("Hud");
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        hudCanvas = canvas;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObject.AddComponent<GraphicRaycaster>();
        BuildPastAbilityBars(canvasObject.transform);

        curtain = UiFactory.Panel(canvasObject.transform, Vector2.zero, Vector2.one, new Color(0.04f, 0.04f, 0.06f, 1f));
        curtain.alpha = 0f;
        curtain.blocksRaycasts = false;
        curtain.interactable = false;

        escapeView = new EscapeView(canvasObject.transform);

        taskRoot = UiFactory.Rect(canvasObject.transform, "Tasks");
        taskRoot.anchorMin = new Vector2(1f, 1f);
        taskRoot.anchorMax = new Vector2(1f, 1f);
        taskRoot.pivot = new Vector2(1f, 1f);
        taskRoot.anchoredPosition = new Vector2(-24f, -24f);
        taskRoot.sizeDelta = new Vector2(360f, 720f);

        hint = UiFactory.Label(canvasObject.transform, "", 28, TextAnchor.LowerCenter, new Color(1f, 0.95f, 0.85f));
        StylePrompt(hint);
        var hintRect = hint.rectTransform;
        hintRect.anchorMin = new Vector2(0.2f, 0f);
        hintRect.anchorMax = new Vector2(0.8f, 0f);
        hintRect.pivot = new Vector2(0.5f, 0f);
        hintRect.anchoredPosition = new Vector2(0f, 36f);
        hintRect.sizeDelta = new Vector2(0f, 80f);

        soloHint = UiFactory.Label(canvasObject.transform, "", 22, TextAnchor.LowerCenter, new Color(0.9f, 0.88f, 0.82f));
        var soloHintRect = soloHint.rectTransform;
        soloHintRect.anchorMin = new Vector2(0.05f, 0f);
        soloHintRect.anchorMax = new Vector2(0.95f, 0f);
        soloHintRect.pivot = new Vector2(0.5f, 0f);
        soloHintRect.anchoredPosition = new Vector2(0f, 18f);
        soloHintRect.sizeDelta = new Vector2(0f, 70f);
        soloHint.gameObject.SetActive(false);

        if (!TryUseAuthoredMenus(canvasObject.transform))
        {
            BuildOverlayMenus(canvasObject.transform);
        }

        var pingObject = new GameObject("Ping");
        ping = pingObject;
        pingObject.transform.SetParent(transform, false);
        var pingSprite = pingObject.AddComponent<SpriteRenderer>();
        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        pingSprite.sprite = catalog != null ? catalog.ping : null;
        pingSprite.color = new Color(0.95f, 0.95f, 1f, 0.95f);
        pingSprite.sortingOrder = WorldDepth.AboveBoard(16);

        ping.SetActive(false);
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            DontDestroyOnLoad(events);
            events.AddComponent<EventSystem>();
            var module = events.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        WireOverlayButtons();
        CacheEditableCopy();
        HideOverlays();
    }

    /// <summary>Build the act card, pause, help, and game over so they can be saved and edited.</summary>
    public void BuildOverlayMenus(Transform parent)
    {
        BuildStory(parent);
        BuildEnding(parent);
        BuildGameOver(parent);
        BuildPause(parent);
        if (storyRoles != null && !AuthoredRoleCards())
        {
            BuildStoryRoleCards();
        }

        LayoutStoryBody(false);
    }

    bool TryUseAuthoredMenus(Transform canvas)
    {
        var prefab = Resources.Load<GameObject>("Carol/StageMenus");
        if (prefab == null)
        {
            return false;
        }

        var menus = Instantiate(prefab, canvas);
        menus.name = "StageMenus";
        var rect = menus.transform as RectTransform;
        if (rect != null)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        BindOverlayMenus(menus.transform);
        if (story == null || pause == null || help == null || gameOver == null)
        {
            DestroyImmediate(menus);
            return false;
        }

        var nestedCanvas = menus.GetComponent<Canvas>();
        if (nestedCanvas != null && canvas.GetComponent<Canvas>() != null)
        {
            var raycaster = menus.GetComponent<GraphicRaycaster>();
            if (raycaster != null)
            {
                DestroyImmediate(raycaster);
            }

            var scaler = menus.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                DestroyImmediate(scaler);
            }

            DestroyImmediate(nestedCanvas);
        }

        authoredMenus = true;
        return true;
    }

    void BindOverlayMenus(Transform root)
    {
        var tags = root.GetComponentsInChildren<StageMenuTag>(true);
        for (int i = 0; i < tags.Length; i++)
        {
            var tagged = tags[i];
            switch (tagged.kind)
            {
                case StageMenuTag.Kind.Story:
                    story = tagged.gameObject;
                    storyGroup = tagged.GetComponent<CanvasGroup>();
                    break;
                case StageMenuTag.Kind.StoryTitle:
                    storyTitle = tagged.GetComponent<TMP_Text>();
                    break;
                case StageMenuTag.Kind.StoryBody:
                    storyText = tagged.GetComponent<TMP_Text>();
                    break;
                case StageMenuTag.Kind.StoryRoles:
                    storyRoles = tagged.transform as RectTransform;
                    break;
                case StageMenuTag.Kind.StoryContinue:
                    storyButton = tagged.GetComponent<Button>();
                    storyButtonGroup = tagged.GetComponent<CanvasGroup>();
                    RememberStoryButtonScale();
                    break;
                case StageMenuTag.Kind.StorySkip:
                    storySkipButton = tagged.GetComponent<Button>();
                    storySkipGroup = tagged.GetComponent<CanvasGroup>();
                    break;
                case StageMenuTag.Kind.StoryWait:
                    storyWait = tagged.GetComponent<TMP_Text>();
                    break;
                case StageMenuTag.Kind.StorySkipHint:
                    skipHint = tagged.GetComponent<TMP_Text>();
                    break;
                case StageMenuTag.Kind.Ending:
                    ending = tagged.gameObject;
                    endingGroup = tagged.GetComponent<CanvasGroup>();
                    break;
                case StageMenuTag.Kind.EndingText:
                    endingText = tagged.GetComponent<TMP_Text>();
                    break;
                case StageMenuTag.Kind.Pause:
                    pause = tagged.gameObject;
                    pauseGroup = tagged.GetComponent<CanvasGroup>();
                    break;
                case StageMenuTag.Kind.PauseTitle:
                    pauseTitle = tagged.GetComponent<TMP_Text>();
                    break;
                case StageMenuTag.Kind.PauseTip:
                    pauseTip = tagged.GetComponent<TMP_Text>();
                    break;
                case StageMenuTag.Kind.PauseResume:
                    pauseResume = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.PauseHelp:
                    pauseHelp = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.PauseLeave:
                    pauseLeave = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.PauseClose:
                    pauseClose = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.Help:
                    help = tagged.gameObject;
                    break;
                case StageMenuTag.Kind.HelpBack:
                    helpBack = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.HelpClose:
                    helpClose = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.GameOver:
                    gameOver = tagged.gameObject;
                    gameOverGroup = tagged.GetComponent<CanvasGroup>();
                    break;
                case StageMenuTag.Kind.GameOverTitle:
                    gameOverTitle = tagged.GetComponent<TMP_Text>();
                    break;
                case StageMenuTag.Kind.GameOverRetry:
                    gameOverRetry = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.GameOverLeave:
                    gameOverLeave = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.HitWash:
                    hitWash = tagged.GetComponent<CanvasGroup>();
                    break;
            }
        }

        if (story != null && storyCard == null)
        {
            var playbill = story.transform.Find("Playbill");
            storyCard = playbill as RectTransform;
        }
    }

    void WireOverlayButtons()
    {
        Wire(storyButton, OnStoryContinuePressed);
        Wire(storySkipButton, OnStorySkipPressed);
        Wire(gameOverRetry, OnGameOverRetry);
        Wire(gameOverLeave, OnGameOverLeave);
        Wire(pauseResume, ClosePause);
        Wire(pauseHelp, OpenHelp);
        Wire(pauseLeave, OnPauseLeave);
        Wire(pauseClose, ClosePause);
        EnsureStuckButton();
        Wire(helpBack, CloseHelp);
        Wire(helpClose, CloseHelp);
    }

    static void Wire(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null)
        {
            return;
        }

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);
    }

    void CacheEditableCopy()
    {
        if (storyTitle != null && !string.IsNullOrEmpty(storyTitle.text))
        {
            prologueTitle = storyTitle.text;
        }

        if (storyText != null && !string.IsNullOrEmpty(storyText.text))
        {
            prologueBody = storyText.text;
        }

        if (storyButton != null)
        {
            var label = storyButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null && !string.IsNullOrEmpty(label.text))
            {
                storyContinueIdle = label.text;
            }
        }

        if (pauseTitle != null && !string.IsNullOrEmpty(pauseTitle.text))
        {
            pauseTitleSolo = pauseTitle.text;
        }

        if (pauseTip != null && !string.IsNullOrEmpty(pauseTip.text))
        {
            pauseTipSolo = pauseTip.text;
        }

        if (pauseLeave != null)
        {
            var label = pauseLeave.GetComponentInChildren<TMP_Text>(true);
            if (label != null && !string.IsNullOrEmpty(label.text))
            {
                pauseLeaveSolo = label.text;
            }
        }

        if (gameOverRetry != null)
        {
            var label = gameOverRetry.GetComponentInChildren<TMP_Text>(true);
            if (label != null && !string.IsNullOrEmpty(label.text))
            {
                gameOverRetryIdle = label.text;
            }
        }

        if (gameOverLeave != null)
        {
            var label = gameOverLeave.GetComponentInChildren<TMP_Text>(true);
            if (label != null && !string.IsNullOrEmpty(label.text))
            {
                gameOverLeaveIdle = label.text;
            }
        }
    }

    void HideOverlays()
    {
        if (story != null)
        {
            story.SetActive(false);
            if (storyGroup != null)
            {
                storyGroup.alpha = 0f;
            }
        }

        if (ending != null)
        {
            ending.SetActive(false);
            if (endingGroup != null)
            {
                endingGroup.alpha = 0f;
            }
        }

        if (pause != null)
        {
            pause.SetActive(false);
            if (pauseGroup != null)
            {
                pauseGroup.alpha = 0f;
            }
        }

        if (help != null)
        {
            help.SetActive(false);
        }

        if (gameOver != null)
        {
            gameOver.SetActive(false);
            if (gameOverGroup != null)
            {
                gameOverGroup.alpha = 0f;
            }
        }

        if (hitWash != null)
        {
            hitWash.gameObject.SetActive(false);
            hitWash.alpha = 0f;
        }

        helpOpen = false;
        pauseOpen = false;
    }

    static void Tag(GameObject go, StageMenuTag.Kind kind)
    {
        if (go == null)
        {
            return;
        }

        var tag = go.GetComponent<StageMenuTag>();
        if (tag == null)
        {
            tag = go.AddComponent<StageMenuTag>();
        }

        tag.kind = kind;
    }

    void BuildStory(Transform parent)
    {
        story = new GameObject("Story");
        story.transform.SetParent(parent, false);
        storyGroup = story.AddComponent<CanvasGroup>();
        var storyRect = story.AddComponent<RectTransform>();
        storyRect.anchorMin = Vector2.zero;
        storyRect.anchorMax = Vector2.one;
        storyRect.offsetMin = Vector2.zero;
        storyRect.offsetMax = Vector2.zero;
        var dim = story.AddComponent<Image>();
        dim.color = new Color(0.03f, 0.04f, 0.07f, 0.82f);
        Tag(story, StageMenuTag.Kind.Story);

        storyCard = UiFactory.Rect(story.transform, "Playbill");
        storyCard.anchorMin = new Vector2(0.5f, 0.5f);
        storyCard.anchorMax = new Vector2(0.5f, 0.5f);
        storyCard.pivot = new Vector2(0.5f, 0.5f);
        storyCard.sizeDelta = new Vector2(1180f, 680f);
        var cardImage = storyCard.gameObject.AddComponent<Image>();
        cardImage.color = new Color(0.12f, 0.1f, 0.14f, 0.96f);
        UiArt.Sprinkle(storyCard, 40f, 12f);

        storyTitle = UiFactory.Label(storyCard, prologueTitle, 40, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.55f));
        storyTitle.gameObject.name = "Title";
        storyTitle.rectTransform.anchorMin = new Vector2(0.06f, 0.86f);
        storyTitle.rectTransform.anchorMax = new Vector2(0.94f, 0.96f);
        storyTitle.rectTransform.offsetMin = Vector2.zero;
        storyTitle.rectTransform.offsetMax = Vector2.zero;
        Tag(storyTitle.gameObject, StageMenuTag.Kind.StoryTitle);

        storyRoles = UiFactory.Rect(storyCard, "Roles");
        storyRoles.anchorMin = new Vector2(0.04f, 0.28f);
        storyRoles.anchorMax = new Vector2(0.96f, 0.84f);
        storyRoles.offsetMin = Vector2.zero;
        storyRoles.offsetMax = Vector2.zero;
        Tag(storyRoles.gameObject, StageMenuTag.Kind.StoryRoles);

        var frame = UiFactory.Rect(storyCard, "Illustration");
        // Slot between title and body. The fitter keeps a 1920×1080 (16:9) frame inside it.
        frame.anchorMin = new Vector2(0.08f, 0.4f);
        frame.anchorMax = new Vector2(0.92f, 0.84f);
        frame.offsetMin = Vector2.zero;
        frame.offsetMax = Vector2.zero;
        var frameImage = frame.gameObject.AddComponent<Image>();
        frameImage.color = new Color(0.06f, 0.05f, 0.08f, 1f);
        frameImage.raycastTarget = false;
        var ratio = frame.gameObject.AddComponent<AspectRatioFitter>();
        ratio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        ratio.aspectRatio = 16f / 9f;
        var picture = UiFactory.Rect(frame, "Picture");
        picture.anchorMin = Vector2.zero;
        picture.anchorMax = Vector2.one;
        picture.offsetMin = Vector2.zero;
        picture.offsetMax = Vector2.zero;
        storyIllustration = picture.gameObject.AddComponent<Image>();
        storyIllustration.preserveAspect = false;
        storyIllustration.raycastTarget = false;
        storyIllustration.color = Color.white;
        frame.gameObject.SetActive(false);

        storyText = UiFactory.Label(storyCard, prologueBody, 24, TextAnchor.MiddleCenter, new Color(0.92f, 0.88f, 0.8f));
        storyText.gameObject.name = "Body";
        storyText.rectTransform.anchorMin = new Vector2(0.1f, 0.16f);
        storyText.rectTransform.anchorMax = new Vector2(0.9f, 0.26f);
        storyText.rectTransform.offsetMin = Vector2.zero;
        storyText.rectTransform.offsetMax = Vector2.zero;
        Tag(storyText.gameObject, StageMenuTag.Kind.StoryBody);

        storyButton = UiFactory.Button(storyCard, "Continue", Vector2.zero, new Vector2(260f, 64f));
        PlaceStoryFooterButton(storyButton.GetComponent<RectTransform>(), -140f);
        RememberStoryButtonScale();
        storyButtonGroup = storyButton.gameObject.AddComponent<CanvasGroup>();
        storyButtonGroup.alpha = 0f;
        Tag(storyButton.gameObject, StageMenuTag.Kind.StoryContinue);
        storySkipButton = UiFactory.Button(storyCard, "Skip", Vector2.zero, new Vector2(160f, 64f));
        PlaceStoryFooterButton(storySkipButton.GetComponent<RectTransform>(), 140f);
        storySkipGroup = storySkipButton.gameObject.AddComponent<CanvasGroup>();
        storySkipGroup.alpha = 0f;
        storySkipButton.gameObject.SetActive(false);
        Tag(storySkipButton.gameObject, StageMenuTag.Kind.StorySkip);
        storyWait = UiFactory.Label(storyCard, "Waiting for the host", 26, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.85f));
        storyWait.gameObject.name = "Waiting";
        PlaceStoryFooterLabel(storyWait.rectTransform);
        Tag(storyWait.gameObject, StageMenuTag.Kind.StoryWait);
        skipHint = UiFactory.Label(storyCard, "Esc · skip", 18, TextAnchor.LowerRight, new Color(0.75f, 0.72f, 0.68f));
        skipHint.gameObject.name = "SkipHint";
        skipHint.rectTransform.anchorMin = new Vector2(1f, 0f);
        skipHint.rectTransform.anchorMax = new Vector2(1f, 0f);
        skipHint.rectTransform.pivot = new Vector2(1f, 0f);
        skipHint.rectTransform.anchoredPosition = new Vector2(-24f, 16f);
        skipHint.rectTransform.sizeDelta = new Vector2(160f, 28f);
        Tag(skipHint.gameObject, StageMenuTag.Kind.StorySkipHint);
        story.SetActive(false);
        storyGroup.alpha = 0f;
    }

    void BuildEnding(Transform parent)
    {
        ending = new GameObject("Ending");
        ending.transform.SetParent(parent, false);
        endingGroup = ending.AddComponent<CanvasGroup>();
        var endingRect = ending.AddComponent<RectTransform>();
        endingRect.anchorMin = Vector2.zero;
        endingRect.anchorMax = Vector2.one;
        endingRect.offsetMin = Vector2.zero;
        endingRect.offsetMax = Vector2.zero;
        var endingDim = ending.AddComponent<Image>();
        endingDim.color = new Color(0.02f, 0.02f, 0.04f, 0.88f);
        Tag(ending, StageMenuTag.Kind.Ending);
        endingText = UiFactory.Label(ending.transform, EpilogueCopy, 48, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.7f));
        endingText.gameObject.name = "Epilogue";
        endingText.rectTransform.anchorMin = new Vector2(0.1f, 0.2f);
        endingText.rectTransform.anchorMax = new Vector2(0.9f, 0.8f);
        endingText.rectTransform.offsetMin = Vector2.zero;
        endingText.rectTransform.offsetMax = Vector2.zero;
        Tag(endingText.gameObject, StageMenuTag.Kind.EndingText);
        ending.SetActive(false);
        endingGroup.alpha = 0f;
    }

    void BuildPause(Transform canvas)
    {
        pause = new GameObject("Pause");
        pause.transform.SetParent(canvas, false);
        pauseGroup = pause.AddComponent<CanvasGroup>();
        var rect = pause.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        pause.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.07f, 0.88f);
        UiArt.Sprinkle(rect, 48f, 18f);
        Tag(pause, StageMenuTag.Kind.Pause);
        pauseClose = UiFactory.CloseButton(pause.transform, ClosePause, new Vector2(-28f, -28f), 76f);
        pauseClose.gameObject.name = "Close";
        Tag(pauseClose.gameObject, StageMenuTag.Kind.PauseClose);

        var title = UiFactory.Label(pause.transform, "Paused", 56, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.62f));
        title.gameObject.name = "Title";
        pauseTitle = title;
        title.rectTransform.anchorMin = new Vector2(0.1f, 0.58f);
        title.rectTransform.anchorMax = new Vector2(0.9f, 0.78f);
        title.rectTransform.offsetMin = Vector2.zero;
        title.rectTransform.offsetMax = Vector2.zero;
        Tag(title.gameObject, StageMenuTag.Kind.PauseTitle);

        var tip = UiFactory.Label(pause.transform, "Esc · resume", 20, TextAnchor.MiddleCenter, new Color(0.78f, 0.74f, 0.68f));
        tip.gameObject.name = "Tip";
        pauseTip = tip;
        tip.rectTransform.anchorMin = new Vector2(0.2f, 0.5f);
        tip.rectTransform.anchorMax = new Vector2(0.8f, 0.58f);
        tip.rectTransform.offsetMin = Vector2.zero;
        tip.rectTransform.offsetMax = Vector2.zero;
        Tag(tip.gameObject, StageMenuTag.Kind.PauseTip);

        pauseResume = UiFactory.Button(pause.transform, "Resume", new Vector2(0f, 20f), new Vector2(320f, 72f));
        Tag(pauseResume.gameObject, StageMenuTag.Kind.PauseResume);
        pauseHelp = UiFactory.Button(pause.transform, "Help", new Vector2(0f, -70f), new Vector2(320f, 72f));
        Tag(pauseHelp.gameObject, StageMenuTag.Kind.PauseHelp);
        pauseLeave = UiFactory.Button(pause.transform, "Back to room", new Vector2(0f, -160f), new Vector2(320f, 72f));
        Tag(pauseLeave.gameObject, StageMenuTag.Kind.PauseLeave);

        pause.SetActive(false);
        pauseGroup.alpha = 0f;
        pauseOpen = false;
        BuildHelp(canvas);
    }

    void BuildHelp(Transform canvas)
    {
        help = new GameObject("Help");
        help.transform.SetParent(canvas, false);
        var rect = help.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        help.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.07f, 0.94f);
        UiArt.Sprinkle(rect, 48f, 18f);
        Tag(help, StageMenuTag.Kind.Help);
        helpClose = UiFactory.CloseButton(help.transform, CloseHelp, new Vector2(-28f, -28f), 76f);
        helpClose.gameObject.name = "Close";
        Tag(helpClose.gameObject, StageMenuTag.Kind.HelpClose);

        var title = UiFactory.Label(help.transform, "How you play", 48, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.62f));
        title.gameObject.name = "Title";
        title.rectTransform.anchorMin = new Vector2(0.08f, 0.88f);
        title.rectTransform.anchorMax = new Vector2(0.92f, 0.97f);
        title.rectTransform.offsetMin = Vector2.zero;
        title.rectTransform.offsetMax = Vector2.zero;
        Tag(title.gameObject, StageMenuTag.Kind.HelpTitle);

        var scrollRoot = UiFactory.Rect(help.transform, "HelpScroll");
        scrollRoot.anchorMin = new Vector2(0.08f, 0.16f);
        scrollRoot.anchorMax = new Vector2(0.92f, 0.86f);
        scrollRoot.offsetMin = Vector2.zero;
        scrollRoot.offsetMax = Vector2.zero;
        var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        var viewport = UiFactory.Rect(scrollRoot, "Viewport");
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = Vector2.zero;
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = UiFactory.Rect(viewport, "Content");
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, 0f);
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.spacing = 18f;
        layout.padding = new RectOffset(12, 12, 8, 24);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;
        Tag(content.gameObject, StageMenuTag.Kind.HelpContent);

        AddHelpBlock(content, RoleId.Name(RoleId.Present), RoleId.Present,
            "Only " + Role(RoleId.Present) + " walks. " + Key("WASD") + " or the arrows move the party.\n"
            + Key("E") + " picks up, uses, and places whatever is in reach.\n"
            + Role(RoleId.Present) + " sees the world in color and does the living-world work. They cannot see which danger will fall, and they cannot hold a wreck open.");
        AddHelpBlock(content, RoleId.Name(RoleId.Past), RoleId.Past,
            Role(RoleId.Past) + " does not walk. Aim on " + Role(RoleId.Past) + "'s view.\n"
            + "Hold " + Key("left mouse") + " or " + Key("F") + " on a snow pile, a gap, a ghost, or a danger " + Role(RoleId.Future) + " has dropped. That winds it up, then holds it aside. The window is short. Let go and it closes.\n"
            + "The wind-up and hold bars sit on " + Role(RoleId.Past) + "'s screen.");
        AddHelpBlock(content, RoleId.Name(RoleId.Future), RoleId.Future,
            Role(RoleId.Future) + " sees the world in gray. Dangers glow. The task list is only on " + Role(RoleId.Future) + "'s screen.\n"
            + Key("Q") + " or " + Key("left click") + " makes a remembered object real, so " + Role(RoleId.Present) + " can pick it up.\n"
            + Key("right-click") + " on a danger sets it off. If " + Role(RoleId.Present) + " is standing on it, the party is sent back. If not, it falls and stays, and " + Role(RoleId.Past) + " can hold it aside.\n"
            + Role(RoleId.Future) + " cannot walk, and cannot use the living world.");
        AddHelpBlock(content, "Together", RoleId.None,
            Key("right-click") + " places that spirit's one ping, in their color. A new ping replaces their last one. " + Role(RoleId.Future) + "'s ping on a danger sets that hazard off.\n"
            + Role(RoleId.Future) + " names the task and the danger. " + Role(RoleId.Present) + " carries and uses. " + Role(RoleId.Past) + " opens the way just long enough for " + Role(RoleId.Present) + " to cross.\n"
            + "A fall returns the party to the entrance. Completed deliveries stay in place.\n"
            + "When the day is done, the street collapses from above. Run " + Role(RoleId.Present) + " back to the entrance before the front catches the party. " + Role(RoleId.Past) + " can still hold wrecks during the escape.");

        var back = UiFactory.Button(help.transform, "Back", new Vector2(0f, -460f), new Vector2(280f, 64f));
        helpBack = back;
        Tag(back.gameObject, StageMenuTag.Kind.HelpBack);
        var backRect = back.GetComponent<RectTransform>();
        backRect.anchorMin = new Vector2(0.5f, 0f);
        backRect.anchorMax = new Vector2(0.5f, 0f);
        backRect.pivot = new Vector2(0.5f, 0f);
        backRect.anchoredPosition = new Vector2(0f, 28f);
        help.SetActive(false);
        helpOpen = false;
    }

    static void AddHelpBlock(RectTransform content, string heading, byte role, string body)
    {
        var block = UiFactory.Rect(content, heading);
        var layout = block.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var titleColor = role == RoleId.None ? new Color(1f, 0.88f, 0.62f) : RoleId.Accent(role);
        var title = UiFactory.Label(block, heading, 32, TextAnchor.UpperLeft, titleColor);
        title.fontStyle = FontStyles.Bold;
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

        var text = UiFactory.Label(block, body, 24, TextAnchor.UpperLeft, new Color(0.9f, 0.88f, 0.84f));
        text.richText = true;
        text.lineSpacing = 4f;
    }

    static string Role(byte role)
    {
        var color = RoleId.Accent(role);
        return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + RoleId.Name(role) + "</color>";
    }

    static string Key(string label)
    {
        return "<b>" + label + "</b>";
    }

    void OpenHelp()
    {
        if (help == null || !pauseOpen)
        {
            return;
        }

        helpOpen = true;
        help.SetActive(true);
        help.transform.SetAsLastSibling();
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiSelect : null, 0.55f);
    }

    void CloseHelp()
    {
        if (help == null || !helpOpen)
        {
            return;
        }

        helpOpen = false;
        help.SetActive(false);
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiSelect : null, 0.4f);
    }

    public void OpenPause()
    {
        if (pause == null || pauseOpen || !CanOpenPause())
        {
            return;
        }

        pauseOpen = true;
        GameFlow.Instance.SetSoloPaused(true);
        if (pauseTitle != null)
        {
            pauseTitle.text = SoloPlay.Active ? pauseTitleSolo : "Menu";
        }

        if (pauseTip != null)
        {
            pauseTip.text = SoloPlay.Active ? pauseTipSolo : "Play continues while this menu is open.";
        }

        if (pauseLeave != null)
        {
            var leaveLabel = pauseLeave.GetComponentInChildren<TMP_Text>(true);
            if (leaveLabel != null)
            {
                leaveLabel.text = SoloPlay.Active ? pauseLeaveSolo : "Return all to room";
            }
        }
        pause.SetActive(true);
        pauseGroup.DOKill();
        pauseGroup.alpha = 0f;
        pauseGroup.blocksRaycasts = true;
        pauseGroup.interactable = true;
        pauseGroup.DOFade(1f, 0.2f).SetEase(Ease.OutQuad).SetLink(pause).SetUpdate(true);
        pause.transform.localScale = Vector3.one * 0.97f;
        pause.transform.DOScale(1f, 0.22f).SetEase(Ease.OutBack).SetLink(pause).SetUpdate(true);
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiSelect : null, 0.55f);
    }

    public void ClosePause()
    {
        if (pause == null || !pauseOpen)
        {
            return;
        }

        pauseOpen = false;
        if (helpOpen)
        {
            helpOpen = false;
            if (help != null)
            {
                help.SetActive(false);
            }
        }

        GameFlow.Instance?.SetSoloPaused(false);
        pauseGroup.DOKill();
        pauseGroup.blocksRaycasts = false;
        pauseGroup.interactable = false;
        pauseGroup.DOFade(0f, 0.15f).SetEase(Ease.InQuad).SetLink(pause).SetUpdate(true)
            .OnComplete(() =>
            {
                if (pause != null && !pauseOpen)
                {
                    pause.SetActive(false);
                }
            });
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiSelect : null, 0.4f);
    }

    bool CanOpenPause()
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned || !flow.IntroClear.Value)
        {
            return false;
        }

        if (flow.HasFailed || flow.Ended.Value || flow.InHitRecover)
        {
            return false;
        }

        if (storyPlaying || (story != null && story.activeSelf) || storyClosing)
        {
            return false;
        }

        if (gameOver != null && gameOver.activeSelf)
        {
            return false;
        }

        return LevelDirector.AllowsControl;
    }

    void OnPauseLeave()
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned)
        {
            return;
        }

        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiSelect : null);
        flow.RequestLeaveMenuRpc();
    }

    void EnsureStuckButton()
    {
        if (pause == null)
            return;

        if (pauseStuck == null)
        {
            pauseStuck = UiFactory.Button(pause.transform, "Respawn", Vector2.zero, new Vector2(320f, 72f));
            pauseStuck.gameObject.name = "Respawn";
        }

        float lowest = -160f;
        bool found = false;
        var buttons = pause.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == pauseStuck || buttons[i] == pauseClose)
                continue;
            var rt = buttons[i].GetComponent<RectTransform>();
            if (rt == null || rt.parent != pause.transform)
                continue;
            if (!found || rt.anchoredPosition.y < lowest)
            {
                lowest = rt.anchoredPosition.y;
                found = true;
            }
        }

        var mine = pauseStuck.GetComponent<RectTransform>();
        mine.anchorMin = new Vector2(0.5f, 0.5f);
        mine.anchorMax = new Vector2(0.5f, 0.5f);
        mine.pivot = new Vector2(0.5f, 0.5f);
        mine.sizeDelta = new Vector2(320f, 72f);
        mine.anchoredPosition = new Vector2(0f, lowest - 90f);
        Wire(pauseStuck, OnStuckRespawn);
    }

    void OnStuckRespawn()
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned)
            return;

        ClosePause();
        flow.RequestStuckRespawnRpc();
    }

    void BuildGameOver(Transform canvas)
    {
        gameOver = new GameObject("GameOver");
        gameOver.transform.SetParent(canvas, false);
        gameOverGroup = gameOver.AddComponent<CanvasGroup>();
        var rect = gameOver.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        gameOver.AddComponent<Image>().color = new Color(0.04f, 0.02f, 0.03f, 0.9f);
        UiArt.Sprinkle(rect, 48f, 18f);
        Tag(gameOver, StageMenuTag.Kind.GameOver);

        gameOverTitle = UiFactory.Label(gameOver.transform, "Game over", 52, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.7f));
        gameOverTitle.gameObject.name = "Title";
        gameOverTitle.rectTransform.anchorMin = new Vector2(0.1f, 0.55f);
        gameOverTitle.rectTransform.anchorMax = new Vector2(0.9f, 0.78f);
        gameOverTitle.rectTransform.offsetMin = Vector2.zero;
        gameOverTitle.rectTransform.offsetMax = Vector2.zero;
        Tag(gameOverTitle.gameObject, StageMenuTag.Kind.GameOverTitle);

        gameOverRetry = UiFactory.Button(gameOver.transform, "Try again", new Vector2(0f, -40f), new Vector2(320f, 72f));
        Tag(gameOverRetry.gameObject, StageMenuTag.Kind.GameOverRetry);
        gameOverLeave = UiFactory.Button(gameOver.transform, "Menu", new Vector2(0f, -140f), new Vector2(320f, 72f));
        Tag(gameOverLeave.gameObject, StageMenuTag.Kind.GameOverLeave);

        gameOver.SetActive(false);
        gameOverGroup.alpha = 0f;
        shownFailKind = FailKind.None;

        hitWash = UiFactory.Panel(canvas, Vector2.zero, Vector2.one, new Color(0.02f, 0.02f, 0.025f, 1f));
        hitWash.alpha = 0f;
        hitWash.blocksRaycasts = false;
        hitWash.interactable = false;
        hitWash.gameObject.SetActive(false);
        hitWash.gameObject.name = "Hit";
        Tag(hitWash.gameObject, StageMenuTag.Kind.HitWash);
        var hitLine = UiFactory.Label(hitWash.transform, "You were hit\nBack to the entrance", 42,
            TextAnchor.MiddleCenter, new Color(0.96f, 0.93f, 0.88f));
        hitLine.gameObject.name = "Line";
        hitLine.rectTransform.anchorMin = new Vector2(0.12f, 0.35f);
        hitLine.rectTransform.anchorMax = new Vector2(0.88f, 0.65f);
        hitLine.rectTransform.offsetMin = Vector2.zero;
        hitLine.rectTransform.offsetMax = Vector2.zero;
        Tag(hitLine.gameObject, StageMenuTag.Kind.HitLine);
    }

    void OnGameOverRetry()
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned || !flow.HasFailed)
        {
            return;
        }

        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiSelect : null);
        flow.RequestRetryRpc();
    }

    void OnGameOverLeave()
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned || !flow.HasFailed)
        {
            return;
        }

        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiSelect : null);
        flow.RequestLeaveFailRpc();
    }

    void RefreshGameOver(GameFlow flow)
    {
        if (gameOver == null)
        {
            return;
        }

        byte kind = flow != null && flow.IsSpawned ? flow.Failed.Value : FailKind.None;
        if (kind == FailKind.None)
        {
            if (gameOver.activeSelf)
            {
                gameOver.SetActive(false);
                gameOverGroup.alpha = 0f;
            }

            shownFailKind = FailKind.None;
            return;
        }

        if (gameOverLeave != null)
        {
            var label = gameOverLeave.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.text = string.IsNullOrEmpty(gameOverLeaveIdle) ? "Menu" : gameOverLeaveIdle;
            }
        }

        if (kind == shownFailKind && gameOver.activeSelf)
        {
            return;
        }

        shownFailKind = kind;
        bool escape = kind == FailKind.Collapse;
        gameOverTitle.text = escape ? "Flee failed\nYour tasks are safe" : FailKind.Title(kind);
        gameOverRetry.GetComponentInChildren<TMP_Text>().text = escape ? "Retry flee" : gameOverRetryIdle;
        gameOver.SetActive(true);
        gameOverGroup.DOKill();
        gameOverGroup.alpha = 0f;
        gameOverGroup.DOFade(1f, 0.35f).SetEase(Ease.OutQuad).SetLink(gameOver);
        gameOver.transform.localScale = Vector3.one * 0.96f;
        gameOver.transform.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetLink(gameOver);
        Shake();
    }

    void OnStoryContinuePressed()
    {
        if (storyClosing)
        {
            return;
        }

        if (!storyTyped || PlayText.IsTyping(storyText))
        {
            storyTyped = true;
            PlayText.FinishTypewriter(storyText, storyFullText);
            RevealStoryContinue();
            return;
        }

        if (storyBeat == StoryBeat.ActStory)
        {
            FinishIntroAndClose();
            return;
        }

        if (storyBeat == StoryBeat.PrologueRoles)
        {
            // After story, show how the three spirits work — once.
            OpenPrologueRoles();
            return;
        }

        if (storyBeat == StoryBeat.EscapeBriefing)
        {
            ReleaseTaughtEscape();
            return;
        }

        if (storyBeat == StoryBeat.EpilogueStory)
        {
            OpenEpilogueClose();
            return;
        }

        if (storyBeat == StoryBeat.EpilogueClose)
        {
            storyButton.interactable = false;
            GameFlow.Instance?.ServerLeaveEnding();
            return;
        }

        FinishIntroAndClose();
    }

    void OnStorySkipPressed()
    {
        SkipStory();
    }

    /// <summary>Host: jump past the whole intro (and prologue role cards). Esc does the same.</summary>
    void SkipStory()
    {
        if (storyClosing || (!storyPlaying && (story == null || !story.activeSelf)))
        {
            return;
        }

        var flow = GameFlow.Instance;
        bool host = flow != null && flow.IsServer;
        if (!host && storyBeat != StoryBeat.EpilogueStory && storyBeat != StoryBeat.EpilogueClose)
        {
            return;
        }

        if (PlayText.IsTyping(storyText))
        {
            PlayText.FinishTypewriter(storyText, storyFullText);
            storyTyped = true;
        }

        if (storyBeat == StoryBeat.EpilogueStory)
        {
            OpenEpilogueClose();
            return;
        }
        if (storyBeat == StoryBeat.EpilogueClose)
            return;

        if (storyBeat == StoryBeat.EscapeBriefing)
        {
            ReleaseTaughtEscape();
            return;
        }

        FinishIntroAndClose();
    }

    /// <summary>Shown when the prologue tasks are done, before the collapse clock starts.</summary>
    public void ShowEscapeBriefing()
    {
        if (storyBeat == StoryBeat.EscapeBriefing || storyPlaying || storyClosing || (story != null && story.activeSelf))
        {
            return;
        }

        storyBeat = StoryBeat.EscapeBriefing;
        BeginStoryCard(
            "Run back",
            "The collapse starts above you and moves down.\n\nWhen you continue, run Present back to the entrance before it catches the party. Past can still hold a wreck open on the way. The number on screen is the time you have.",
            showRoles: false);
    }

    void ReleaseTaughtEscape()
    {
        var flow = GameFlow.Instance;
        if (flow != null)
        {
            if (flow.IsServer)
            {
                flow.ServerBeginTaughtEscape();
            }
            else
            {
                flow.BeginTaughtEscapeRpc();
            }
        }

        if (flow != null && flow.IsServer)
        {
            CloseStory();
            storyBeat = StoryBeat.None;
        }
    }

    void FinishIntroAndClose()
    {
        var flow = GameFlow.Instance;
        if (flow != null)
        {
            if (flow.IsServer)
            {
                flow.ServerClearIntro();
            }
            else
            {
                flow.ContinueIntroRpc();
            }
        }

        CloseStory();
        storyBeat = StoryBeat.None;
        // A click used to be the first UI raycast. Do it here so the first step does not pay for it.
        WarmPointer();
        LevelDirector.Active?.WarmForPlay();
    }

    void OpenStory(LevelDefinition level)
    {
        if (storyPlaying || storyClosing)
        {
            return;
        }

        bool prologue = IsPrologueLevel(level);
        // Acts: story only. Prologue: story first, then role how-to on Continue.
        storyBeat = prologue ? StoryBeat.PrologueRoles : StoryBeat.ActStory;
        BeginStoryCard(
            string.IsNullOrEmpty(level.displayName) ? "The Play" : level.displayName,
            string.IsNullOrWhiteSpace(level.story) ? "Three spirits. One Christmas." : level.story,
            showRoles: false,
            illustration: level.storyImage);
    }

    static bool IsPrologueLevel(LevelDefinition level)
    {
        if (level == null)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(level.displayName)
            && level.displayName.IndexOf("Prologue", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        return level.nextScene == "Day1" && !level.collapseOnComplete;
    }

    void OpenPrologueRoles()
    {
        SoundPlayer.PlayStory();
        storyBeat = StoryBeat.ActStory; // next Continue finishes intro
        storyTyped = true;
        storyFullText = string.IsNullOrEmpty(prologueBody) ? "Work together. Then continue." : prologueBody;
        storyTitle.text = string.IsNullOrEmpty(prologueTitle) ? "Three Spirits" : prologueTitle;
        storyText.DOKill();
        storyText.text = storyFullText;
        storyText.maxVisibleCharacters = int.MaxValue;
        SetStoryIllustration(null);
        LayoutStoryBody(showRoles: true);

        if (storyRoles != null)
        {
            storyRoles.gameObject.SetActive(true);
            ShowRoleGuides();
        }

        BuildStoryRoleCards();
        storyButtonGroup.alpha = 0f;
        RevealStoryContinue();
        PlayText.FadeRise(storyTitle, -12f, 0.35f);
        PlayText.FadeRise(storyText, -10f, 0.35f, 0.08f);
    }

    static void PlaceStoryFooterButton(RectTransform rect, float x)
    {
        if (rect == null)
        {
            return;
        }

        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(x, 18f);
    }

    static void PlaceStoryFooterLabel(RectTransform rect)
    {
        if (rect == null)
        {
            return;
        }

        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 18f);
        rect.sizeDelta = new Vector2(600f, 64f);
    }

    void LayoutStoryBody(bool showRoles)
    {
        LayoutStoryBody(showRoles, showImage: false);
    }

    void SetStoryIllustration(Sprite sprite)
    {
        if (storyIllustration == null)
        {
            return;
        }

        storyIllustration.sprite = sprite;
        var frame = storyIllustration.transform.parent;
        if (frame != null)
        {
            frame.gameObject.SetActive(sprite != null);
        }
    }

    void LayoutStoryBody(bool showRoles, bool showImage)
    {
        if (storyText == null)
        {
            return;
        }

        bool picture = showImage && storyIllustration != null && storyIllustration.sprite != null;
        if (storyIllustration != null)
        {
            var frame = storyIllustration.transform.parent;
            if (frame != null)
            {
                frame.gameObject.SetActive(picture);
            }
        }

        if (showRoles)
        {
            // Footer strip above Continue — kept clear of the role cards.
            storyText.rectTransform.anchorMin = new Vector2(0.1f, 0.16f);
            storyText.rectTransform.anchorMax = new Vector2(0.9f, 0.26f);
            storyText.alignment = TextAlignmentOptions.Center;
            if (storyRoles != null)
            {
                storyRoles.anchorMin = new Vector2(0.04f, 0.28f);
                storyRoles.anchorMax = new Vector2(0.96f, 0.84f);
            }
        }
        else if (picture)
        {
            storyText.rectTransform.anchorMin = new Vector2(0.1f, 0.15f);
            storyText.rectTransform.anchorMax = new Vector2(0.9f, 0.38f);
            storyText.alignment = TextAlignmentOptions.Top;
        }
        else
        {
            storyText.rectTransform.anchorMin = new Vector2(0.1f, 0.22f);
            storyText.rectTransform.anchorMax = new Vector2(0.9f, 0.82f);
            storyText.alignment = TextAlignmentOptions.Top;
        }
    }

    void BeginStoryCard(string title, string body, bool showRoles, Sprite illustration = null)
    {
        SoundPlayer.PlayStory();
        storyPlaying = true;
        storyTyped = false;
        storyClosing = false;
        storyFullText = body ?? string.Empty;
        story.SetActive(true);
        if (storyTitle != null)
        {
            storyTitle.text = title;
        }

        if (storyText != null)
        {
            storyText.text = string.Empty;
        }

        if (storyButtonGroup != null)
        {
            storyButtonGroup.alpha = 0f;
        }

        if (storyButton != null)
        {
            storyButton.interactable = false;
        }

        if (storyWait != null)
        {
            storyWait.gameObject.SetActive(false);
        }
        var flow = GameFlow.Instance;
        ShowStorySkip(flow != null && flow.IsServer);
        if (storyRoles != null)
        {
            storyRoles.gameObject.SetActive(showRoles);
            if (showRoles)
            {
                ShowRoleGuides();
                BuildStoryRoleCards();
            }
            else if (!AuthoredRoleCards())
            {
                for (int i = storyRoles.childCount - 1; i >= 0; i--)
                {
                    Destroy(storyRoles.GetChild(i).gameObject);
                }
            }
        }

        if (showRoles)
        {
            SetStoryIllustration(null);
        }
        else
        {
            SetStoryIllustration(illustration);
        }

        LayoutStoryBody(showRoles, showImage: !showRoles && illustration != null);

        var titleColor = storyTitle.color;
        titleColor.a = 0f;
        storyTitle.color = titleColor;

        PlayText.RevealPanel(storyGroup, storyCard).OnComplete(() =>
        {
            PlayText.FadeRise(storyTitle, -18f, 0.45f);
            PlayText.Typewriter(storyText, storyFullText, () =>
            {
                storyTyped = true;
                RevealStoryContinue();
            });
        });
    }

    void ShowRoleGuides()
    {
        if (storyRoles == null)
        {
            return;
        }

        // The authored cards were saved mid-fade, so the how-to copy stayed at alpha 0.
        var graphics = storyRoles.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            var color = graphics[i].color;
            if (color.a >= 0.99f)
            {
                continue;
            }

            color.a = 1f;
            graphics[i].color = color;
        }
    }

    void BuildStoryRoleCards()
    {
        if (storyRoles == null || AuthoredRoleCards())
        {
            return;
        }

        for (int i = storyRoles.childCount - 1; i >= 0; i--)
        {
            Destroy(storyRoles.GetChild(i).gameObject);
        }

        BuildOneStoryRole(
            0,
            "PAST",
            RoleId.Accent(RoleId.Past),
            "You remember what used to be here.",
            "Aim at the gold mark on a snow pile, a ghost, or a fallen danger. Hold to move it, then keep holding.",
            "Hold F or left click · Right-click ping");
        BuildOneStoryRole(
            1,
            "PRESENT",
            RoleId.Accent(RoleId.Present),
            "You walk the living world.",
            "Move the team. Stop one step past an item for Future. Stay off a red X until Future sets it off.",
            "WASD · E · Right-click ping");
        BuildOneStoryRole(
            2,
            "FUTURE",
            RoleId.Accent(RoleId.Future),
            "You see what will fall.",
            "Share the clue. Right-click a danger to set it off. Past can move what falls. Keep Present off it.",
            "Q / left click · Right-click a danger");
    }

    bool AuthoredRoleCards()
    {
        if (storyRoles == null)
        {
            return false;
        }

        var tags = storyRoles.GetComponentsInChildren<StageMenuTag>(true);
        for (int i = 0; i < tags.Length; i++)
        {
            var kind = tags[i].kind;
            if (kind == StageMenuTag.Kind.RolePast
                || kind == StageMenuTag.Kind.RolePresent
                || kind == StageMenuTag.Kind.RoleFuture)
            {
                return true;
            }
        }

        return false;
    }

    void BuildOneStoryRole(int slot, string name, Color accent, string line, string highlight, string controls)
    {
        float x = -360f + slot * 360f;
        var card = UiFactory.Rect(storyRoles, name);
        card.anchorMin = new Vector2(0.5f, 0.5f);
        card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = new Vector2(x, 0f);
        card.sizeDelta = new Vector2(320f, 360f);
        card.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.13f, 0.18f, 1f);
        byte role = name == "PAST" ? RoleId.Past : name == "FUTURE" ? RoleId.Future : RoleId.Present;
        Tag(card.gameObject, role == RoleId.Past
            ? StageMenuTag.Kind.RolePast
            : role == RoleId.Future
                ? StageMenuTag.Kind.RoleFuture
                : StageMenuTag.Kind.RolePresent);

        var rim = UiFactory.Rect(card, "Rim");
        rim.anchorMin = Vector2.zero;
        rim.anchorMax = Vector2.one;
        rim.offsetMin = new Vector2(4f, 4f);
        rim.offsetMax = new Vector2(-4f, -4f);
        rim.gameObject.AddComponent<Image>().color = new Color(accent.r, accent.g, accent.b, 0.2f);

        var portrait = UiFactory.Rect(card, "Sprite");
        portrait.anchorMin = new Vector2(0.5f, 1f);
        portrait.anchorMax = new Vector2(0.5f, 1f);
        portrait.pivot = new Vector2(0.5f, 1f);
        portrait.anchoredPosition = new Vector2(0f, -10f);
        portrait.sizeDelta = new Vector2(64f, 64f);
        var portraitImage = portrait.gameObject.AddComponent<Image>();
        portraitImage.preserveAspect = true;
        portraitImage.raycastTarget = false;
        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        portraitImage.sprite = catalog != null ? catalog.ForRole(role) : null;
        portraitImage.color = Color.white;

        var title = UiFactory.Label(card, name, 30, TextAnchor.UpperCenter, accent);
        title.rectTransform.anchorMin = new Vector2(0.06f, 1f);
        title.rectTransform.anchorMax = new Vector2(0.94f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -78f);
        title.rectTransform.sizeDelta = new Vector2(0f, 36f);

        // Flavor line under the title.
        var body = UiFactory.Label(card, line, 18, TextAnchor.UpperCenter, new Color(0.92f, 0.9f, 0.86f));
        body.rectTransform.anchorMin = new Vector2(0.08f, 0.58f);
        body.rectTransform.anchorMax = new Vector2(0.92f, 0.70f);
        body.rectTransform.offsetMin = Vector2.zero;
        body.rectTransform.offsetMax = Vector2.zero;
        body.textWrappingMode = TextWrappingModes.Normal;
        body.overflowMode = TextOverflowModes.Truncate;

        // How-to copy — stops above the reserved control band.
        var key = UiFactory.Label(card, highlight, 18, TextAnchor.UpperCenter, Color.white);
        key.fontStyle = FontStyles.Bold;
        key.rectTransform.anchorMin = new Vector2(0.08f, 0.18f);
        key.rectTransform.anchorMax = new Vector2(0.92f, 0.56f);
        key.rectTransform.offsetMin = Vector2.zero;
        key.rectTransform.offsetMax = Vector2.zero;
        key.textWrappingMode = TextWrappingModes.Normal;
        key.overflowMode = TextOverflowModes.Truncate;

        // Fixed bottom band so controls never sit under the how-to text.
        var ctrl = UiFactory.Label(card, controls, 18, TextAnchor.MiddleCenter, accent);
        ctrl.rectTransform.anchorMin = new Vector2(0.06f, 0.02f);
        ctrl.rectTransform.anchorMax = new Vector2(0.94f, 0.16f);
        ctrl.rectTransform.offsetMin = Vector2.zero;
        ctrl.rectTransform.offsetMax = Vector2.zero;
        ctrl.textWrappingMode = TextWrappingModes.Normal;
        ctrl.overflowMode = TextOverflowModes.Truncate;

        PlayText.FadeRise(title, -12f, 0.35f, 0.08f * slot);
        PlayText.FadeRise(body, -10f, 0.35f, 0.1f + 0.08f * slot);
        PlayText.FadeRise(key, -10f, 0.35f, 0.16f + 0.08f * slot);
    }

    void CloseStory()
    {
        if (storyClosing)
        {
            return;
        }

        if (!storyPlaying && !story.activeSelf)
        {
            return;
        }

        storyClosing = true;
        storyPlaying = false;
        storyTyped = false;
        storyGroup.DOKill();
        storyGroup.blocksRaycasts = false;
        storyGroup.interactable = false;
        PlayText.HidePanel(storyGroup, () =>
        {
            if (story != null)
            {
                story.SetActive(false);
            }

            storyClosing = false;
            storyGroup.alpha = 0f;
        });
    }

    void RememberStoryButtonScale()
    {
        if (storyButtonRestCaptured || storyButton == null)
        {
            return;
        }

        var scale = storyButton.transform.localScale;
        storyButtonRest = scale.sqrMagnitude > 0.0001f ? scale : Vector3.one;
        storyButtonRestCaptured = true;
    }

    void RevealStoryContinue()
    {
        var flow = GameFlow.Instance;
        bool host = flow != null && flow.IsServer;
        bool canContinue = host || storyBeat == StoryBeat.EpilogueStory || storyBeat == StoryBeat.PrologueRoles;
        string button = string.IsNullOrEmpty(storyContinueIdle) ? "Continue" : storyContinueIdle;
        if (storyBeat == StoryBeat.EpilogueClose)
        {
            button = "Back to room";
        }
        else if (storyBeat == StoryBeat.EscapeBriefing)
        {
            button = "Run";
        }

        storyButton.GetComponentInChildren<TMP_Text>(true).text = button;
        storyButton.gameObject.SetActive(canContinue);
        storyWait.gameObject.SetActive(!canContinue);
        ShowStorySkip(host);
        if (canContinue)
        {
            storyButton.interactable = true;
            storyButtonGroup.DOKill();
            storyButtonGroup.DOFade(1f, 0.35f).SetEase(Ease.OutQuad).SetLink(storyButton.gameObject);
            RememberStoryButtonScale();
            storyButton.transform.DOKill();
            storyButton.transform.localScale = storyButtonRest * 0.92f;
            storyButton.transform.DOScale(storyButtonRest, 0.35f).SetEase(Ease.OutBack).SetLink(storyButton.gameObject);
        }
        else
        {
            var waitColor = storyWait.color;
            waitColor.a = 0f;
            storyWait.color = waitColor;
            PlayText.FadeRise(storyWait, -12f, 0.4f);
        }

        Canvas.ForceUpdateCanvases();
        WarmPointer();
    }

    static readonly List<RaycastResult> pointerWarmHits = new List<RaycastResult>(16);

    /// <summary>First pointer query walks every button. A click was doing that before the first step.</summary>
    public void WarmPointer()
    {
        var mouse = Mouse.current;
        var pos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        if (mouse != null)
        {
            pos = mouse.position.ReadValue();
            _ = mouse.leftButton.isPressed;
            _ = mouse.rightButton.isPressed;
        }

        var events = EventSystem.current;
        if (events == null)
        {
            return;
        }

        events.IsPointerOverGameObject();
        var pointer = new PointerEventData(events) { position = pos };
        pointerWarmHits.Clear();
        events.RaycastAll(pointer, pointerWarmHits);
    }

    void ShowStorySkip(bool host)
    {
        if (storySkipButton == null)
        {
            return;
        }

        bool allow = storyBeat != StoryBeat.EpilogueClose && (host || storyBeat == StoryBeat.EpilogueStory);
        if (skipHint != null)
        {
            skipHint.gameObject.SetActive(allow);
        }

        storySkipButton.gameObject.SetActive(allow);
        if (!allow || storySkipGroup == null)
        {
            return;
        }

        storySkipButton.interactable = true;
        storySkipGroup.DOKill();
        storySkipGroup.alpha = 1f;
    }

    void Update()
    {
        var flow = GameFlow.Instance;
        var level = LevelDirector.Active;
        bool showStory = flow != null && flow.IsSpawned && level != null && level.level != null && !string.IsNullOrEmpty(level.level.story) && !flow.IntroClear.Value;
        if (showStory && !storyPlaying && !story.activeSelf && !storyClosing)
        {
            OpenStory(level.level);
        }
        else if (!showStory && (storyPlaying || story.activeSelf) && !storyClosing
            && storyBeat != StoryBeat.EscapeBriefing
            && !(flow != null && flow.IsSpawned && flow.RolesLocked.Value && flow.Ended.Value
                && (storyBeat == StoryBeat.EpilogueStory || storyBeat == StoryBeat.EpilogueClose)))
        {
            CloseStory();
            storyBeat = StoryBeat.None;
        }

        if (storyBeat == StoryBeat.EscapeBriefing && flow != null && flow.IsSpawned && flow.CollapseStart.Value >= 0f)
        {
            CloseStory();
            storyBeat = StoryBeat.None;
        }

        var keyboard = Keyboard.current;
        if ((storyPlaying || (story != null && story.activeSelf)) && !storyClosing)
        {
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                SkipStory();
            }
        }
        else if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (pauseOpen)
            {
                if (helpOpen)
                {
                    CloseHelp();
                }
                else
                {
                    ClosePause();
                }
            }
            else
            {
                OpenPause();
            }
        }

        if (pauseOpen && (flow == null || !flow.IsSpawned || flow.HasFailed || flow.Ended.Value
            || (gameOver != null && gameOver.activeSelf)))
        {
            ClosePause();
        }

        EnsureSplitScreen();
        RefreshGameOver(flow);
        var clockLevel = level != null ? level.level : null;
        SoundPlayer.UpdatePastClock(flow, clockLevel);

        var flowNow = GameFlow.Instance;
        var levelNow = LevelDirector.Active;
        byte role = PartyMember.LocalRole;
        ulong mask = flowNow != null && flowNow.IsSpawned ? flowNow.TasksDone.Value : 0;
        bool intro = flowNow != null && flowNow.IsSpawned && flowNow.IntroClear.Value;
        bool split = SoloPlay.SplitActive;
        bool solo = SoloPlay.Active;
        bool escape = intro && flowNow.CollapseStart.Value >= 0f;
        bool carrying = false;
        int carriedTask = -1;
        if (intro && levelNow != null && levelNow.level != null && SoloPlay.LocalControls(RoleId.Future))
        {
            var tasksNow = levelNow.level.tasks;
            int current = levelNow.level.CurrentTaskIndex(mask);
            int itemTask = levelNow.CarriedTaskIndex(flowNow);
            // Only swap to a carry clue while that task is still the live one. Otherwise the
            // dig/use task's Level Studio prompt stays on screen after the tool is picked up.
            if (current >= 0 && current < tasksNow.Count && !string.IsNullOrWhiteSpace(tasksNow[current].carryText)
                && levelNow.Carrying(flowNow))
                carriedTask = current;
            else if (itemTask >= 0 && itemTask == current && itemTask < tasksNow.Count
                && !string.IsNullOrWhiteSpace(tasksNow[itemTask].carryText))
                carriedTask = itemTask;
            carrying = carriedTask >= 0;
        }
        taskRoot.gameObject.SetActive(intro && !escape && !flowNow.HasFailed && !flowNow.Ended.Value);
        bool running = escape && levelNow != null && !flowNow.HasFailed && !flowNow.Ended.Value;
        if (!running)
            ClearEscape();
        if (presentBadge != null && presentBadge.gameObject.activeSelf == running)
            presentBadge.gameObject.SetActive(!running);

        if (mask != drawnTasks || role != drawnRole || intro != drawnIntro || levelNow != lastLevel || solo != drawnSolo || carrying != drewCarryClue || carriedTask != drawnCarried)
        {
            drewCarryClue = carrying;
            drawnCarried = carriedTask;
            drawnTasks = mask;
            drawnRole = role;
            drawnIntro = intro;
            drawnSolo = solo;
            lastLevel = levelNow;
            RebuildTasks();
        }

        RefreshRoleVolumes(split, role);

        if (split)
        {
            hint.gameObject.SetActive(false);
            soloHint.gameObject.SetActive(false);
            SetRoleBadgeVisible(false);
            RefreshPanePrompts(levelNow, intro);
        }
        else
        {
            soloHint.gameObject.SetActive(false);
            string tip = ControlHint();
            bool on = !string.IsNullOrEmpty(tip);
            hint.gameObject.SetActive(on);
            if (on)
            {
                hint.text = tip;
            }

            RefreshLocalRoleBadge(role, intro && !running);
        }

        if (!split)
        {
            bool futureRole = SoloPlay.LocalControls(RoleId.Future);
            // Light sprite hush only — URP volumes own the cozy grade.
            Shader.SetGlobalFloat("_CarolCamGray", futureRole ? 1f : 0f);
            Shader.SetGlobalFloat("_CarolCamFuture", futureRole ? 1f : 0f);
            Shader.SetGlobalFloat("_CarolPastView", SoloPlay.LocalControls(RoleId.Past) ? 1f : 0f);
        }

        RefreshHitStun();
    }

    void RefreshHitStun()
    {
        HitStunCover = 0f;
        var flow = GameFlow.Instance;
        if (hitWash != null && flow != null && flow.IsSpawned && flow.HitStunStart.Value >= 0d)
        {
            double elapsed = flow.ServerNow - flow.HitStunStart.Value;
            if (elapsed >= 0d && elapsed < GameFlow.HitStunSeconds)
            {
                float t = (float)(elapsed / GameFlow.HitStunSeconds);
                HitStunCover = t < 0.32f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.32f) / 0.68f);
            }
        }

        if (hitWash == null)
            return;

        bool on = HitStunCover > 0.001f;
        if (hitWash.gameObject.activeSelf != on)
            hitWash.gameObject.SetActive(on);
        if (!on)
            return;

        hitWash.transform.SetAsLastSibling();
        hitWash.alpha = HitStunCover;
        hitWash.blocksRaycasts = HitStunCover > 0.05f;
        if (!SoloPlay.SplitActive)
        {
            float gray = Shader.GetGlobalFloat("_CarolCamGray");
            Shader.SetGlobalFloat("_CarolCamGray", Mathf.Max(gray, HitStunCover));
        }
    }

    byte volumesRole = 255;
    bool volumesSolo;
    bool volumesSplit;

    void RefreshRoleVolumes(bool splitHud, byte role)
    {
        // Drop the old HUD overlays if a previous play session left them around.
        DestroyNamedOverlay("PastVignette");
        DestroyNamedOverlay("PastGrain");
        DestroyNamedOverlay("FutureVignette");

        bool split = splitHud && splitBuilt && camPast != null && camFuture != null;
        if (volumesSolo == splitHud && volumesRole == role && volumesSplit == split)
        {
            return;
        }

        volumesSolo = splitHud;
        volumesRole = role;
        volumesSplit = split;

        if (splitHud)
        {
            if (!split)
            {
                return;
            }

            CarolVision.AttachPast(camPast);
            CarolVision.AttachFuture(camFuture);
            if (cam != null && cam.enabled)
            {
                CarolVision.Clear(cam);
            }

            return;
        }

        CarolVision.AttachForRole(cam, role);
    }

    void DestroyNamedOverlay(string name)
    {
        var parent = taskRoot != null ? taskRoot.parent : transform;
        if (parent == null)
        {
            return;
        }

        var child = parent.Find(name);
        if (child != null)
        {
            Destroy(child.gameObject);
        }
    }

    void RefreshPanePrompts(LevelDirector director, bool intro)
    {
        bool show = director != null && intro;
        SetPanePrompt(pastPanePrompt, show ? director.ControlPromptFor(RoleId.Past) : "");
        if (presentPanePrompt != null)
        {
            SetPanePrompt(presentPanePrompt, show && SoloPlay.Active ? director.ControlPromptFor(RoleId.Present) : "");
        }

        SetPanePrompt(futurePanePrompt, show ? director.ControlPromptFor(RoleId.Future) : "");
    }

    static void SetPanePrompt(TMP_Text label, string tip)
    {
        if (label == null)
        {
            return;
        }

        bool on = !string.IsNullOrEmpty(tip);
        label.gameObject.SetActive(on);
        if (on)
        {
            label.text = tip;
        }
    }

    void EnsureSplitScreen()
    {
        SplitKind want = SplitKind.None;
        if (LevelDirector.Active != null)
        {
            if (SoloPlay.Active)
            {
                want = SplitKind.Solo3;
            }
            else if (SoloPlay.SplitActive)
            {
                want = SplitKind.Duo2;
            }
        }

        if (want != splitKind)
        {
            if (splitBuilt)
            {
                TearDownSplitCameras();
            }

            splitKind = want;
            if (want == SplitKind.Solo3)
            {
                BuildSplitCameras();
            }
            else if (want == SplitKind.Duo2)
            {
                BuildDuoSplitCameras();
            }
        }

        if (splitLabels != null)
        {
            bool hideForStory = storyPlaying || (story != null && story.activeSelf) || storyClosing;
            splitLabels.SetActive(want != SplitKind.None && !hideForStory);
        }
    }

    void BuildSplitCameras()
    {
        if (cam == null)
        {
            return;
        }

        // Past | Present | Future — Present centered.
        camPast = MakePaneCamera("CameraPast", new Rect(0f, 0f, 0.325f, 1f), 1);
        AttachBias(camPast.gameObject, futureView: false, pastView: true);
        CarolVision.AttachPast(camPast);

        cam.rect = new Rect(0.3375f, 0f, 0.325f, 1f);
        cam.orthographicSize = PaneCameraSize;
        ConfigureBaseCamera(cam);
        AttachBias(cam.gameObject, futureView: false, pastView: false);
        CarolVision.Clear(cam);

        camFuture = MakePaneCamera("CameraFuture", new Rect(0.675f, 0f, 0.325f, 1f), 2);
        AttachBias(camFuture.gameObject, futureView: true, pastView: false);
        CarolVision.AttachFuture(camFuture);

        volumesSolo = false;
        volumesRole = 255;
        volumesSplit = false;

        if (splitLabels == null)
        {
            var hud = hint != null ? hint.canvas.transform : transform;
            splitLabels = new GameObject("SplitLabels");
            splitLabels.transform.SetParent(hud, false);
            // Under the story overlay so dividers never cut prologue text.
            splitLabels.transform.SetAsFirstSibling();
            var root = splitLabels.AddComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            MakeSplitBar(root, 0.325f);
            MakeSplitBar(root, 0.6625f);
            MakeRoleBadge(root, RoleId.Past, new Vector2(0.02f, 0.9f), new Vector2(0.31f, 0.985f));
            presentBadge = MakeRoleBadge(root, RoleId.Present, new Vector2(0.35f, 0.9f), new Vector2(0.64f, 0.985f));
            MakeRoleBadge(root, RoleId.Future, new Vector2(0.69f, 0.9f), new Vector2(0.98f, 0.985f));
            pastPanePrompt = MakePaneLabel(root, "Click a blocked path or a see-through object · Hold mouse or F", new Vector2(0.02f, 0.02f), new Vector2(0.31f, 0.1f), new Color(0.7f, 0.85f, 1f), 18);
            presentPanePrompt = MakePaneLabel(root, "", new Vector2(0.35f, 0.02f), new Vector2(0.64f, 0.1f), new Color(1f, 0.9f, 0.7f), 18);
            futurePanePrompt = MakePaneLabel(root, "Q or left click on a glowing item · Right-click a danger to set it off", new Vector2(0.69f, 0.02f), new Vector2(0.98f, 0.1f), new Color(0.85f, 0.7f, 1f), 18);
            PlacePastBarsInPane(root);
        }

        splitBuilt = true;
        taskRoot.anchorMin = new Vector2(1f, 1f);
        taskRoot.anchorMax = new Vector2(1f, 1f);
        taskRoot.pivot = new Vector2(1f, 1f);
        taskRoot.anchoredPosition = new Vector2(-16f, -96f);
        taskRoot.sizeDelta = new Vector2(300f, 720f);
    }

    void BuildDuoSplitCameras()
    {
        if (cam == null)
        {
            return;
        }

        // Timekeeper: Past | Future (Present is the other player).
        cam.enabled = false;

        camPast = MakePaneCamera("CameraPast", new Rect(0f, 0f, 0.495f, 1f), 1);
        AttachBias(camPast.gameObject, futureView: false, pastView: true);
        CarolVision.AttachPast(camPast);

        camFuture = MakePaneCamera("CameraFuture", new Rect(0.505f, 0f, 0.495f, 1f), 2);
        AttachBias(camFuture.gameObject, futureView: true, pastView: false);
        CarolVision.AttachFuture(camFuture);

        volumesSolo = false;
        volumesRole = 255;
        volumesSplit = false;

        if (splitLabels == null)
        {
            var hud = hint != null ? hint.canvas.transform : transform;
            splitLabels = new GameObject("SplitLabels");
            splitLabels.transform.SetParent(hud, false);
            splitLabels.transform.SetAsFirstSibling();
            var root = splitLabels.AddComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            MakeSplitBar(root, 0.5f);
            MakeRoleBadge(root, RoleId.Past, new Vector2(0.02f, 0.9f), new Vector2(0.48f, 0.985f));
            MakeRoleBadge(root, RoleId.Future, new Vector2(0.52f, 0.9f), new Vector2(0.98f, 0.985f));
            pastPanePrompt = MakePaneLabel(root, "Click a blocked path or a see-through object · Hold mouse or F", new Vector2(0.02f, 0.02f), new Vector2(0.48f, 0.1f), new Color(0.7f, 0.85f, 1f), 18);
            presentPanePrompt = null;
            futurePanePrompt = MakePaneLabel(root, "Q or left click on a glowing item · Right-click a danger to set it off", new Vector2(0.52f, 0.02f), new Vector2(0.98f, 0.1f), new Color(0.85f, 0.7f, 1f), 18);
            PlacePastBarsInPane(root);
        }

        splitBuilt = true;
        taskRoot.anchorMin = new Vector2(1f, 1f);
        taskRoot.anchorMax = new Vector2(1f, 1f);
        taskRoot.pivot = new Vector2(1f, 1f);
        taskRoot.anchoredPosition = new Vector2(-16f, -96f);
        taskRoot.sizeDelta = new Vector2(300f, 720f);
    }

    static void MakeSplitBar(RectTransform parent, float xAnchor)
    {
        var bar = UiFactory.Rect(parent, "SplitBar");
        bar.anchorMin = new Vector2(xAnchor, 0f);
        bar.anchorMax = new Vector2(xAnchor, 1f);
        bar.pivot = new Vector2(0.5f, 0.5f);
        bar.sizeDelta = new Vector2(10f, 0f);
        bar.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.04f, 0.06f, 1f);
    }

    static void ConfigureBaseCamera(Camera camera)
    {
        var data = camera.GetComponent<UniversalAdditionalCameraData>();
        if (data == null)
        {
            data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
        }

        data.renderType = CameraRenderType.Base;
        // Keep pixel art sharp — MSAA softens Point-filtered sprites.
        data.antialiasing = AntialiasingMode.None;
        camera.allowMSAA = false;
    }

    void TearDownSplitCameras()
    {
        if (cam != null)
        {
            cam.enabled = true;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.orthographicSize = FullCameraSize;
            var bias = cam.GetComponent<SoloCamBias>();
            if (bias != null)
            {
                Destroy(bias);
            }
        }

        if (camPast != null)
        {
            CarolVision.Clear(camPast);
            Destroy(camPast.gameObject);
            camPast = null;
        }

        if (camFuture != null)
        {
            CarolVision.Clear(camFuture);
            Destroy(camFuture.gameObject);
            camFuture = null;
        }

        CarolVision.Clear(cam);
        volumesSolo = false;
        volumesRole = 255;
        volumesSplit = false;

        if (splitLabels != null)
        {
            splitLabels.SetActive(false);
        }

        taskRoot.anchorMin = new Vector2(1f, 1f);
        taskRoot.anchorMax = new Vector2(1f, 1f);
        taskRoot.pivot = new Vector2(1f, 1f);
        taskRoot.anchoredPosition = new Vector2(-24f, -24f);
        taskRoot.sizeDelta = new Vector2(360f, 720f);
        splitBuilt = false;
        splitKind = SplitKind.None;
        if (splitLabels != null)
        {
            Destroy(splitLabels);
            splitLabels = null;
            pastPanePrompt = null;
            presentPanePrompt = null;
            futurePanePrompt = null;
        }

        Shader.SetGlobalFloat("_CarolCamGray", 0f);
        Shader.SetGlobalFloat("_CarolCamFuture", 0f);
        Shader.SetGlobalFloat("_CarolPastView", 0f);
        if (pastBarsRoot != null)
        {
            pastBarsRoot.SetParent(hudCanvas != null ? hudCanvas.transform : transform, false);
            LayoutPastBarsFullscreen();
        }
    }

    Camera MakePaneCamera(string name, Rect rect, int depth)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = cam.transform.position;
        var pane = go.AddComponent<Camera>();
        pane.CopyFrom(cam);
        pane.rect = rect;
        pane.depth = cam.depth + depth;
        pane.orthographicSize = PaneCameraSize;
        pane.clearFlags = CameraClearFlags.SolidColor;
        pane.backgroundColor = new Color(0.07f, 0.08f, 0.12f);
        ConfigureBaseCamera(pane);
        return pane;
    }

    static void AttachBias(GameObject go, bool futureView, bool pastView)
    {
        var bias = go.GetComponent<SoloCamBias>();
        if (bias == null)
        {
            bias = go.AddComponent<SoloCamBias>();
        }

        bias.futureView = futureView;
        bias.pastView = pastView;
    }

    static TMP_Text MakePaneLabel(RectTransform parent, string text, Vector2 min, Vector2 max, Color color, int size = 26)
    {
        var label = UiFactory.Label(parent, text, size, TextAnchor.MiddleCenter, color);
        StylePrompt(label);
        label.rectTransform.anchorMin = min;
        label.rectTransform.anchorMax = max;
        label.rectTransform.offsetMin = Vector2.zero;
        label.rectTransform.offsetMax = Vector2.zero;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.overflowMode = TextOverflowModes.Truncate;
        return label;
    }

    static void StylePrompt(TMP_Text label)
    {
        label.raycastTarget = false;
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.05f, 0.035f, 0.09f, 1f);
        outline.effectDistance = new Vector2(1.7f, -1.7f);
    }

    static RectTransform MakeRoleBadge(RectTransform parent, byte role, Vector2 min, Vector2 max)
    {
        var color = PartyMember.RoleColor(role);
        var root = UiFactory.Rect(parent, RoleId.Name(role) + "Badge");
        root.anchorMin = min;
        root.anchorMax = max;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        var plate = UiFactory.Rect(root, "Plate");
        plate.anchorMin = new Vector2(0.5f, 0.5f);
        plate.anchorMax = new Vector2(0.5f, 0.5f);
        plate.pivot = new Vector2(0.5f, 0.5f);
        plate.sizeDelta = new Vector2(260f, 64f);
        var plateImage = plate.gameObject.AddComponent<Image>();
        plateImage.color = new Color(0.05f, 0.05f, 0.08f, 0.82f);
        var rim = plate.gameObject.AddComponent<Outline>();
        rim.effectColor = new Color(color.r, color.g, color.b, 0.9f);
        rim.effectDistance = new Vector2(2f, -2f);

        var icon = UiFactory.Rect(plate, "Icon");
        icon.anchorMin = new Vector2(0f, 0.5f);
        icon.anchorMax = new Vector2(0f, 0.5f);
        icon.pivot = new Vector2(0f, 0.5f);
        icon.anchoredPosition = new Vector2(10f, 0f);
        icon.sizeDelta = new Vector2(48f, 48f);
        var iconImage = icon.gameObject.AddComponent<Image>();
        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        iconImage.sprite = catalog != null ? catalog.ForRole(role) : null;
        iconImage.color = Color.white;
        iconImage.preserveAspect = true;
        if (catalog != null && catalog.spriteMaterial != null)
        {
            iconImage.material = catalog.spriteMaterial;
        }

        var name = UiFactory.Label(plate, RoleId.Name(role).ToUpperInvariant(), 30, TextAnchor.MiddleLeft, color);
        name.fontStyle = FontStyles.Bold;
        name.rectTransform.anchorMin = new Vector2(0f, 0f);
        name.rectTransform.anchorMax = new Vector2(1f, 1f);
        name.rectTransform.offsetMin = new Vector2(68f, 4f);
        name.rectTransform.offsetMax = new Vector2(-12f, -4f);
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.overflowMode = TextOverflowModes.Truncate;

        return root;
    }

    void EnsureLocalRoleBadge()
    {
        if (roleBadgeRoot != null)
        {
            return;
        }

        var hud = hint != null ? hint.canvas.transform : transform;
        roleBadgeRoot = new GameObject("LocalRoleBadge");
        roleBadgeRoot.transform.SetParent(hud, false);
        roleBadgeRoot.transform.SetAsFirstSibling();
        var root = roleBadgeRoot.AddComponent<RectTransform>();
        root.anchorMin = new Vector2(0.5f, 1f);
        root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(0f, -18f);
        root.sizeDelta = new Vector2(300f, 72f);

        var plate = UiFactory.Rect(root, "Plate");
        plate.anchorMin = Vector2.zero;
        plate.anchorMax = Vector2.one;
        plate.offsetMin = Vector2.zero;
        plate.offsetMax = Vector2.zero;
        roleBadgePlate = plate.gameObject.AddComponent<Image>();
        roleBadgePlate.color = new Color(0.05f, 0.05f, 0.08f, 0.85f);
        plate.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);

        var icon = UiFactory.Rect(plate, "Icon");
        icon.anchorMin = new Vector2(0f, 0.5f);
        icon.anchorMax = new Vector2(0f, 0.5f);
        icon.pivot = new Vector2(0f, 0.5f);
        icon.anchoredPosition = new Vector2(12f, 0f);
        icon.sizeDelta = new Vector2(52f, 52f);
        roleBadgeIcon = icon.gameObject.AddComponent<Image>();
        roleBadgeIcon.preserveAspect = true;
        roleBadgeIcon.color = Color.white;

        roleBadgeLabel = UiFactory.Label(plate, "", 34, TextAnchor.MiddleLeft, Color.white);
        roleBadgeLabel.fontStyle = FontStyles.Bold;
        roleBadgeLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
        roleBadgeLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        roleBadgeLabel.rectTransform.offsetMin = new Vector2(76f, 4f);
        roleBadgeLabel.rectTransform.offsetMax = new Vector2(-14f, -4f);
        roleBadgeRoot.SetActive(false);
    }

    void RefreshLocalRoleBadge(byte role, bool introClear)
    {
        EnsureLocalRoleBadge();
        bool show = introClear
            && role >= RoleId.Present
            && role <= RoleId.Future
            && LevelDirector.Active != null
            && !storyPlaying
            && (story == null || !story.activeSelf);
        SetRoleBadgeVisible(show);
        if (!show || role == roleBadgeShown)
        {
            return;
        }

        roleBadgeShown = role;
        var color = PartyMember.RoleColor(role);
        roleBadgeLabel.text = RoleId.Name(role).ToUpperInvariant();
        roleBadgeLabel.color = color;
        roleBadgePlate.color = new Color(0.05f, 0.05f, 0.08f, 0.85f);
        var outline = roleBadgePlate.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = new Color(color.r, color.g, color.b, 0.95f);
        }

        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        roleBadgeIcon.sprite = catalog != null ? catalog.ForRole(role) : null;
        if (catalog != null && catalog.spriteMaterial != null)
        {
            roleBadgeIcon.material = catalog.spriteMaterial;
        }
    }

    void SetRoleBadgeVisible(bool show)
    {
        if (roleBadgeRoot == null)
        {
            return;
        }

        if (roleBadgeRoot.activeSelf != show)
        {
            roleBadgeRoot.SetActive(show);
        }

        if (!show)
        {
            roleBadgeShown = 255;
        }
    }

    LevelDirector lastLevel;

    void RebuildTasks()
    {
        for (int i = taskRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(taskRoot.GetChild(i).gameObject);
        }

        var level = LevelDirector.Active;
        var flow = GameFlow.Instance;
        bool showTasks = SoloPlay.LocalControls(RoleId.Future);
        if (level == null || level.level == null || flow == null || !flow.IsSpawned || !showTasks || !flow.IntroClear.Value)
        {
            return;
        }

        int index = level.level.CurrentTaskIndex(flow.TasksDone.Value);
        if (index < 0)
            return;

        int shown = drewCarryClue && drawnCarried >= 0 && drawnCarried < level.level.tasks.Count
            ? drawnCarried : index;
        var task = level.level.tasks[shown];
        bool carryClue = drewCarryClue && shown == drawnCarried && !string.IsNullOrWhiteSpace(task.carryText);
        bool hasPicture = !carryClue && task.picture && task.pictureSprite != null;
        string line = carryClue ? task.carryText : TaskLine(task);
        const float width = 548f;
        float left = hasPicture ? 88f : 20f;
        float height = WrappedHeight(line, 24, width - left - 20f);
        var card = UiFactory.Rect(taskRoot, "CurrentTask");
        card.anchorMin = card.anchorMax = card.pivot = Vector2.one;
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(width, 62f + Mathf.Max(hasPicture ? 62f : 34f, height));
        var background = card.gameObject.AddComponent<Image>();
        background.color = new Color(0.1f, 0.08f, 0.15f, 0.95f);
        background.raycastTarget = false;

        var heading = UiFactory.Label(card, carryClue ? "In hand" : "Current task", 18,
            TextAnchor.UpperLeft, new Color(0.82f, 0.71f, 1f));
        PlaceWrapped(heading, left, -12f, width - left - 20f, 25f);
        heading.raycastTarget = false;
        if (hasPicture)
        {
            var frame = UiFactory.Rect(card, "Clue");
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.up;
            frame.anchoredPosition = new Vector2(16f, -20f);
            frame.sizeDelta = new Vector2(60f, 60f);
            var image = frame.gameObject.AddComponent<Image>();
            image.sprite = task.pictureSprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
        var body = UiFactory.Label(card, line, 24, TextAnchor.UpperLeft, Color.white);
        body.raycastTarget = false;
        PlaceWrapped(body, left, -40f, width - left - 20f, height);
        PlayText.FadeRise(body, -6f, 0.18f, 0f);
    }

    static void PlaceWrapped(TMP_Text label, float x, float y, float width, float height)
    {
        label.rectTransform.anchorMin = new Vector2(0f, 1f);
        label.rectTransform.anchorMax = new Vector2(0f, 1f);
        label.rectTransform.pivot = new Vector2(0f, 1f);
        label.rectTransform.anchoredPosition = new Vector2(x, y);
        label.rectTransform.sizeDelta = new Vector2(width, height);
        label.textWrappingMode = TextWrappingModes.Normal;
        label.overflowMode = TextOverflowModes.Overflow;
    }

    /// <summary>Height of wrapped UI text. Measured up front so the card is not stuck clipping one line.</summary>
    static float WrappedHeight(string text, int fontSize, float width)
    {
        if (string.IsNullOrEmpty(text) || width < 8f)
        {
            return fontSize + 4f;
        }

        var font = UiArt.Current != null && UiArt.Current.fontFile != null ? UiArt.Current.fontFile : UiFactory.Font;
        if (font == null)
        {
            return fontSize * 2f;
        }

        font.RequestCharactersInTexture(text, fontSize, FontStyle.Normal);
        float space = GlyphAdvance(font, fontSize, ' ');
        int lines = 1;
        float x = 0f;
        int i = 0;
        while (i < text.Length)
        {
            if (text[i] == '\n')
            {
                lines++;
                x = 0f;
                i++;
                continue;
            }

            int start = i;
            while (i < text.Length && text[i] != ' ' && text[i] != '\n')
            {
                i++;
            }

            float word = 0f;
            for (int c = start; c < i; c++)
            {
                word += GlyphAdvance(font, fontSize, text[c]);
            }

            if (x > 0.5f && x + space + word > width)
            {
                lines++;
                x = word;
            }
            else
            {
                if (x > 0.5f)
                {
                    x += space;
                }

                x += word;
            }

            if (i < text.Length && text[i] == ' ')
            {
                i++;
            }
        }

        return lines * (fontSize * 1.4f) + 8f;
    }

    static float GlyphAdvance(Font font, int size, char c)
    {
        if (font.GetCharacterInfo(c, out CharacterInfo info, size, FontStyle.Normal))
        {
            return Mathf.Max(1f, info.advance);
        }

        return size * 0.5f;
    }

    static string TaskLine(LevelTask task)
    {
        if (task == null)
        {
            return string.Empty;
        }

        if (task.picture)
        {
            return string.IsNullOrWhiteSpace(task.pictureCaption) ? "Match the picture" : task.pictureCaption;
        }

        return string.IsNullOrWhiteSpace(task.futureText) ? "Complete the task" : task.futureText;
    }

    static string ControlHint()
    {
        var director = LevelDirector.Active;
        if (director != null)
        {
            return director.ControlPrompt();
        }

        switch (PartyMember.LocalRole)
        {
            case RoleId.Present: return "";
            case RoleId.Past: return "Aim at a blocked path or a see-through object · Hold left click or F";
            case RoleId.Future: return "Stand on the see-through object Past is holding · Left click or Q";
            default: return "";
        }
    }

    public bool PointerOverPastPane()
    {
        var camera = PastCamera;
        if (camera == null || Mouse.current == null)
        {
            return false;
        }

        return camera.pixelRect.Contains(Mouse.current.position.ReadValue());
    }

    public bool TryPastPointerWorld(out Vector3 world)
    {
        world = default;
        var camera = PastCamera;
        if (camera == null || Mouse.current == null)
        {
            return false;
        }

        Vector2 screen = Mouse.current.position.ReadValue();
        if (!camera.pixelRect.Contains(screen))
        {
            return false;
        }

        var point = camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -camera.transform.position.z));
        world = new Vector3(point.x, point.y, 0f);
        return true;
    }

    public bool TryFuturePointerWorld(out Vector3 world)
    {
        return TryCameraPointerWorld(PingCamera, out world);
    }

    public bool TryPresentPointerWorld(out Vector3 world)
    {
        return TryCameraPointerWorld(cam, out world);
    }

    /// <summary>World point under the cursor for the local player's active aiming camera.</summary>
    public bool TryLocalPingWorld(out Vector3 world)
    {
        world = default;
        if (Mouse.current == null)
        {
            return false;
        }

        Vector2 screen = Mouse.current.position.ReadValue();
        if (SoloPlay.SplitActive)
        {
            if (TryPastPointerWorld(out world))
            {
                return true;
            }

            if (TryFuturePointerWorld(out world))
            {
                return true;
            }

            if (cam != null && cam.pixelRect.Contains(screen) && TryPresentPointerWorld(out world))
            {
                return true;
            }

            return false;
        }

        if (SoloPlay.LocalControls(RoleId.Past) && !SoloPlay.LocalControls(RoleId.Present)
            && !SoloPlay.LocalControls(RoleId.Future))
        {
            return TryPastPointerWorld(out world);
        }

        if (SoloPlay.LocalControls(RoleId.Future) && !SoloPlay.LocalControls(RoleId.Present))
        {
            return TryFuturePointerWorld(out world);
        }

        return TryPresentPointerWorld(out world);
    }

    static bool TryCameraPointerWorld(Camera camera, out Vector3 world)
    {
        world = default;
        if (camera == null || Mouse.current == null)
        {
            return false;
        }

        Vector2 screen = Mouse.current.position.ReadValue();
        if (!camera.pixelRect.Contains(screen))
        {
            return false;
        }

        var point = camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -camera.transform.position.z));
        world = new Vector3(point.x, point.y, 0f);
        return true;
    }

    void BuildPastAbilityBars(Transform hud)
    {
        pastBarsRoot = UiFactory.Rect(hud, "PastAbilityBars");
        LayoutPastBarsFullscreen();
        pastBarsRoot.gameObject.SetActive(false);

        pastWindLabel = UiFactory.Label(pastBarsRoot, "Getting ready", 18, TextAnchor.MiddleLeft, RoleId.Accent(RoleId.Past));
        pastWindLabel.rectTransform.anchorMin = new Vector2(0f, 0.55f);
        pastWindLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        pastWindLabel.rectTransform.offsetMin = Vector2.zero;
        pastWindLabel.rectTransform.offsetMax = Vector2.zero;

        pastWindFill = MakeBar(pastBarsRoot, "WindFill", new Vector2(0f, 0.32f), new Vector2(1f, 0.52f), RoleId.Accent(RoleId.Past));
        pastHoldLabel = UiFactory.Label(pastBarsRoot, "Keep holding", 18, TextAnchor.MiddleLeft, RoleId.Accent(RoleId.Future));
        pastHoldLabel.rectTransform.anchorMin = new Vector2(0f, 0.12f);
        pastHoldLabel.rectTransform.anchorMax = new Vector2(1f, 0.32f);
        pastHoldLabel.rectTransform.offsetMin = Vector2.zero;
        pastHoldLabel.rectTransform.offsetMax = Vector2.zero;
        pastHoldFill = MakeBar(pastBarsRoot, "HoldFill", new Vector2(0f, 0f), new Vector2(1f, 0.12f), RoleId.Accent(RoleId.Future));
    }

    void PlacePastBarsInPane(RectTransform splitRoot)
    {
        if (pastBarsRoot == null)
        {
            return;
        }

        pastBarsRoot.SetParent(splitRoot, false);
        pastBarsRoot.anchorMin = new Vector2(0.04f, 0.1f);
        pastBarsRoot.anchorMax = new Vector2(0.29f, 0.2f);
        pastBarsRoot.pivot = new Vector2(0.5f, 0.5f);
        pastBarsRoot.offsetMin = Vector2.zero;
        pastBarsRoot.offsetMax = Vector2.zero;
        pastBarsRoot.anchoredPosition = Vector2.zero;
        pastBarsRoot.sizeDelta = Vector2.zero;
    }

    void LayoutPastBarsFullscreen()
    {
        if (pastBarsRoot == null)
        {
            return;
        }

        pastBarsRoot.anchorMin = new Vector2(0.5f, 0f);
        pastBarsRoot.anchorMax = new Vector2(0.5f, 0f);
        pastBarsRoot.pivot = new Vector2(0.5f, 0f);
        pastBarsRoot.anchoredPosition = new Vector2(0f, 96f);
        pastBarsRoot.sizeDelta = new Vector2(320f, 72f);
    }

    static Sprite uiWhite;

    static Sprite UiWhite()
    {
        if (uiWhite != null)
        {
            return uiWhite;
        }

        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply(false, true);
        uiWhite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        uiWhite.name = "UiWhite";
        return uiWhite;
    }

    static Image MakeBar(RectTransform parent, string name, Vector2 min, Vector2 max, Color fill)
    {
        var bg = UiFactory.Rect(parent, name + "Bg");
        bg.anchorMin = min;
        bg.anchorMax = max;
        bg.offsetMin = Vector2.zero;
        bg.offsetMax = Vector2.zero;
        var bgImage = bg.gameObject.AddComponent<Image>();
        bgImage.sprite = UiWhite();
        bgImage.color = new Color(0.08f, 0.08f, 0.1f, 0.85f);
        bgImage.raycastTarget = false;

        var fillRect = UiFactory.Rect(bg, name);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.offsetMin = new Vector2(2f, 2f);
        fillRect.offsetMax = new Vector2(-2f, -2f);
        var image = fillRect.gameObject.AddComponent<Image>();
        image.sprite = UiWhite();
        image.color = fill;
        image.type = Image.Type.Simple;
        image.raycastTarget = false;
        return image;
    }

    static void SetBarFill(Image fill, float amount)
    {
        if (fill == null)
        {
            return;
        }

        amount = Mathf.Clamp01(amount);
        var rect = fill.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(amount, 1f);
        rect.offsetMin = new Vector2(2f, 2f);
        rect.offsetMax = new Vector2(amount > 0.001f ? -2f : 2f, -2f);
    }

    public void UpdatePastAbilityBars(LevelDirector director, GameFlow flow)
    {
        if (pastBarsRoot == null)
        {
            return;
        }

        bool pastView = SoloPlay.LocalControls(RoleId.Past);
        bool hideForStory = storyPlaying || (story != null && story.activeSelf) || storyClosing;
        if (!pastView || hideForStory || director == null || flow == null || !flow.IsSpawned || director.level == null
            || !flow.IntroClear.Value || flow.Ended.Value)
        {
            pastBarsRoot.gameObject.SetActive(false);
            return;
        }

        if (SoloPlay.SplitActive && splitLabels != null && pastBarsRoot.parent != splitLabels.transform)
        {
            PlacePastBarsInPane(splitLabels.GetComponent<RectTransform>());
        }
        else if (!SoloPlay.SplitActive && hudCanvas != null && pastBarsRoot.parent != hudCanvas.transform)
        {
            pastBarsRoot.SetParent(hudCanvas.transform, false);
            LayoutPastBarsFullscreen();
        }

        float wind01 = 0f;
        float hold01 = 0f;
        float now = (float)flow.ServerNow;
        float windup = Mathf.Max(0.05f, director.level.windup);
        float hold = Mathf.Max(0.05f, director.level.openWindow);
        bool winding = false;
        bool holding = false;
        int pingedDanger = director.ResolvePastPingedDangerIndex();
        bool aimed = director.HoveredPastIndex >= 0 || pingedDanger >= 0;
        int focus = -1;

        for (int i = 0; i < flow.Pieces.Count; i++)
        {
            var state = flow.Pieces[i];
            if ((state.flags & PieceFlags.Winding) != 0)
            {
                winding = true;
                focus = i;
                float left = Mathf.Max(0f, state.until - now);
                wind01 = 1f - Mathf.Clamp01(left / windup);
                break;
            }

            if ((state.flags & PieceFlags.Open) != 0)
            {
                holding = true;
                focus = i;
                wind01 = 1f;
                float left = Mathf.Max(0f, state.until - now);
                hold01 = Mathf.Clamp01(left / hold);
                break;
            }
        }

        if (focus < 0)
        {
            focus = director.HoveredPastIndex >= 0 ? director.HoveredPastIndex : pingedDanger;
        }

        // Idle: hide the bars so they don't read as walls blocking the Past pane.
        if (!winding && !holding && !aimed)
        {
            pastBarsRoot.gameObject.SetActive(false);
            return;
        }

        pastBarsRoot.gameObject.SetActive(true);

        director.TryGetPieceAbility(focus, flow, out var aimedView, out byte flags, out _);
        var kind = aimedView != null ? aimedView.kind : PieceKind.Floor;
        bool freeze = PieceRules.IsDanger(kind) && (flags & PieceFlags.Triggered) == 0;
        bool echo = PieceRules.IsEcho(kind);
        bool speaker = kind == PieceKind.Speaker;
        SetBarFill(pastWindFill, winding ? wind01 : (holding ? 1f : 0f));
        SetBarFill(pastHoldFill, holding ? hold01 : 0f);
        if (holding)
            pastWindLabel.text = echo ? "Revealed" : speaker ? "Wound up" : freeze ? "Safe to cross" : "Path clear";
        else if (winding)
            pastWindLabel.text = echo ? "Revealing…" : speaker ? "Winding…" : freeze ? "Freezing…" : "Clearing…";
        else
            pastWindLabel.text = echo ? "Reveal" : speaker ? "Wind music box" : freeze ? "Freeze danger" : "Clear path";
        pastHoldLabel.text = "Keep holding";
        pastHoldLabel.gameObject.SetActive(holding || winding);
        pastHoldFill.transform.parent.gameObject.SetActive(holding || winding);
    }

    public void Focus(Vector3 world, bool instant)
    {
        world.z = -10f;
        if (!instant)
        {
            return;
        }

        ClearEscape();
        System.Array.Clear(followVelocities, 0, followVelocities.Length);
        RoleCamTargets(world, out Vector3 presentAim, out Vector3 pastAim, out Vector3 futureAim);
        previousRunner = presentAim;
        travelLead = Vector2.zero;
        SetCameraSizes(1f);
        if (cam != null)
        {
            cam.transform.position = ClampCamToLevel(cam, presentAim);
        }

        if (camPast != null)
        {
            camPast.transform.position = ClampCamToLevel(camPast, pastAim);
        }

        if (camFuture != null)
        {
            camFuture.transform.position = ClampCamToLevel(camFuture, futureAim);
        }
    }

    /// <summary>Present cam on Present; Past/Future cams (or local role cam) on their own body.</summary>
    public void Follow(Vector3 presentFallback, LevelDirector director, GameFlow flow)
    {
        var feel = FeelSettings.Current;
        RoleCamTargets(presentFallback, out Vector3 presentAim, out Vector3 pastAim, out Vector3 futureAim);
        if (SoloPlay.Active && IsPaused)
            return;
        Vector2 step = (Vector2)presentAim - previousRunner;
        previousRunner = presentAim;
        bool running = flow.IntroClear.Value && flow.CollapseStart.Value >= 0f && !flow.HasFailed && !flow.Ended.Value;
        if (running)
        {
            travelLead = Vector2.zero;
            escapeView.Step(flow, director.level, presentAim, director.CollapseFront(flow));
            presentAim += escapeView.Offset;
        }
        else
        {
            ClearEscape();
            if (step.sqrMagnitude > 4f || !flow.IntroClear.Value || flow.HasFailed || flow.Ended.Value)
                travelLead = Vector2.zero;
            else
            {
                var heading = Vector2.ClampMagnitude(step / Mathf.Max(0.001f, Time.deltaTime * feel.moveSpeed), 1f);
                travelLead = Vector2.Lerp(travelLead, heading, 1f - Mathf.Exp(-8f * Time.deltaTime));
                presentAim += (Vector3)(travelLead * feel.cameraLookAhead);
            }
        }
        SetCameraSizes(escapeView.Zoom);

        // A narrow pane can otherwise put the runner almost at the edge of Future's view.
        // Share the framing with Present while keeping Past's cursor camera independent.
        var lookout = SoloPlay.SplitActive ? camFuture : cam;
        if (lookout != null)
        {
            float width = 2f * lookout.orthographicSize * lookout.aspect;
            float share = 0.58f * Mathf.InverseLerp(12f, 6f, width);
            futureAim = Vector3.Lerp(futureAim, presentAim, share);
        }

        Vector3 Shake(Vector3 world)
        {
            world.z = -10f;
            if (Time.unscaledTime < shakeUntil)
            {
                float span = Mathf.Max(0.01f, feel.cameraShakeSeconds);
                float left = (shakeUntil - Time.unscaledTime) / span;
                float motion = running ? feel.escapeCameraMotion : 1f;
                world += (Vector3)(Random.insideUnitCircle * shakeStrength * left * motion);
            }

            return world;
        }

        if (SoloPlay.SplitActive)
        {
            if (cam != null && cam.enabled)
            {
                FollowCam(cam, 0, Shake(presentAim), feel.cameraFollowTime);
            }

            FollowCam(camPast, 1, pastAim, feel.cameraFollowTime);
            FollowCam(camFuture, 2, futureAim, feel.cameraFollowTime);
            escapeView.Project(cam, camPast, camFuture);
            return;
        }

        Vector3 localAim = presentAim;
        byte role = PartyMember.LocalRole;
        if (role == RoleId.Past)
        {
            localAim = pastAim;
        }
        else if (role == RoleId.Future)
        {
            localAim = futureAim;
        }

        if (cam != null && cam.enabled)
        {
            bool steady = running && (role == RoleId.Past || role == RoleId.Future);
            FollowCam(cam, 0, steady ? localAim : Shake(localAim), feel.cameraFollowTime);
        }
        escapeView.Project(cam, null, null);
    }

    static void RoleCamTargets(Vector3 presentFallback, out Vector3 presentAim, out Vector3 pastAim, out Vector3 futureAim)
    {
        presentFallback.z = -10f;
        var present = PartyMember.WithRole(RoleId.Present);
        var past = PartyMember.WithRole(RoleId.Past);
        var future = PartyMember.WithRole(RoleId.Future);

        presentAim = present != null ? present.transform.position : presentFallback;
        presentAim.z = -10f;
        pastAim = past != null ? past.transform.position : presentAim;
        pastAim.z = -10f;
        futureAim = future != null ? future.transform.position : presentAim;
        futureAim.z = -10f;
    }

    void FollowCam(Camera target, int index, Vector3 world, float damp)
    {
        if (target == null)
        {
            return;
        }

        world = ClampCamToLevel(target, world);
        Vector3 current = target.transform.position;
        float miss = Vector2.Distance(current, world);
        Vector3 next;
        // SmoothDamp from a dead stop waits to build speed, so the first step looks frozen.
        // Stay glued while already framing the runner. Use the spring only to catch a big jump.
        if (!escapeView.Active && miss < 3f)
        {
            float follow = 1f - Mathf.Exp(-28f * Time.deltaTime);
            next = Vector3.Lerp(current, world, follow);
            next.z = world.z;
            followVelocities[index] = Vector3.zero;
        }
        else
        {
            next = Vector3.SmoothDamp(current, world, ref followVelocities[index], damp);
            if (escapeView.Active)
                next = ClampCamToLevel(target, next);
        }

        target.transform.position = next;
    }

    static Vector3 ClampCamToLevel(Camera target, Vector3 world)
    {
        var director = LevelDirector.Active;
        var level = director != null ? director.level : null;
        if (level == null || level.width <= 0 || level.height <= 0)
        {
            return world;
        }

        float halfH = target.orthographicSize;
        float halfW = halfH * target.aspect;
        float minX = halfW;
        float maxX = level.width - halfW;
        float minY = halfH;
        float maxY = level.height - halfH;
        world.x = minX > maxX ? level.width * 0.5f : Mathf.Clamp(world.x, minX, maxX);
        world.y = minY > maxY ? level.height * 0.5f : Mathf.Clamp(world.y, minY, maxY);
        return world;
    }

    public void FadeIn()
    {
        curtain.DOKill();
        curtain.blocksRaycasts = true;
        curtain.interactable = false;
        curtain.alpha = 1f;
        float seconds = FeelSettings.Current.curtainSeconds;
        curtain.DOFade(0f, seconds).SetEase(Ease.InOutSine).SetLink(gameObject).OnComplete(() =>
        {
            curtain.blocksRaycasts = false;
        });
    }

    float shakeUntil;
    float shakeStrength;

    public void Shake()
    {
        var feel = FeelSettings.Current;
        shakeUntil = Time.unscaledTime + CarolChaos.Jitter(feel.cameraShakeSeconds, 0.08f);
        shakeStrength = CarolChaos.Jitter(feel.cameraShakeStrength, 0.04f);
    }

    /// <summary>One persistent map ping per spirit. A new ping from that spirit replaces their last one.</summary>
    public void SetPlayerPing(byte role, Vector2 world, Color color, bool danger)
    {
        if (!playerPings.TryGetValue(role, out var marker) || marker == null)
        {
            marker = MakePlayerPingMarker(role);
            playerPings[role] = marker;
        }

        var gate = marker.GetComponent<SoloRoleOnly>();
        if (gate != null)
        {
            // The arrow is for everyone. Only the obstacle mark is hidden from Present.
            gate.pastOnly = false;
            gate.futureOnly = false;
            gate.hideFromPresent = false;
            gate.active = true;
        }

        marker.SetActive(true);
        marker.transform.DOKill();
        marker.transform.position = new Vector3(world.x, world.y, 0f);
        color = RoleId.PingColor(role);
        var tint = new Color(color.r, color.g, color.b, 1f);
        for (int i = 0; i < marker.transform.childCount; i++)
        {
            var child = marker.transform.GetChild(i);
            var sprite = child.GetComponent<SpriteRenderer>();
            if (sprite == null)
            {
                continue;
            }

            if (child.name == "Arrow")
            {
                var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
                if (catalog != null && catalog.ping != null)
                {
                    sprite.sprite = catalog.ping;
                }

                sprite.color = tint;
            }
            else if (child.name.StartsWith("Ring"))
            {
                float fade = child.name == "Ring" ? 0.95f : child.name == "Ring2" ? 0.55f : 0.32f;
                sprite.color = new Color(tint.r, tint.g, tint.b, fade);
            }
        }

        float pop = 0.72f;
        marker.transform.localRotation = Quaternion.identity;
        marker.transform.localScale = Vector3.one * 0.28f;
        marker.transform.DOScale(pop, 0.22f).SetEase(Ease.OutBack).SetLink(marker)
            .OnComplete(() =>
            {
                if (marker != null)
                {
                    marker.transform.DOScale(pop * 0.92f, 0.65f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(marker);
                }
            });
    }

    GameObject MakePlayerPingMarker(byte role)
    {
        var go = new GameObject("Ping_" + RoleId.Name(role));
        go.transform.SetParent(transform, false);
        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");

        var ring = PingRingSprite();
        AddPingRing(go.transform, "Ring", ring, 0.55f, WorldDepth.AboveBoard(14));
        AddPingRing(go.transform, "Ring2", ring, 0.9f, WorldDepth.AboveBoard(13));
        AddPingRing(go.transform, "Ring3", ring, 1.25f, WorldDepth.AboveBoard(12));

        var arrowGo = new GameObject("Arrow");
        arrowGo.transform.SetParent(go.transform, false);
        var arrow = arrowGo.AddComponent<SpriteRenderer>();
        arrow.sprite = catalog != null ? catalog.ping : null;
        arrow.color = Color.white;
        arrow.sortingOrder = WorldDepth.AboveBoard(16);
        // Pivot is the sprite center. Lift by half the height so the mark stands on the rings' middle.
        float tip = arrow.sprite != null ? arrow.sprite.bounds.extents.y : 0.2f;
        arrowGo.transform.localPosition = new Vector3(0f, tip * 0.35f, 0f);

        var gate = go.AddComponent<SoloRoleOnly>();
        gate.active = true;
        go.SetActive(false);
        return go;
    }

    static void AddPingRing(Transform parent, string name, Sprite sprite, float scale, int order)
    {
        var ringGo = new GameObject(name);
        ringGo.transform.SetParent(parent, false);
        ringGo.transform.localScale = Vector3.one * scale;
        var renderer = ringGo.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        renderer.color = Color.white;
    }

    static Sprite pingRingSprite;

    static Sprite PingRingSprite()
    {
        if (pingRingSprite != null)
        {
            return pingRingSprite;
        }

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "PingRing",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        float center = (size - 1) * 0.5f;
        float outer = center - 1f;
        float inner = outer - 5f;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                float alpha = 0f;
                if (dist >= inner && dist <= outer)
                {
                    alpha = 1f;
                }
                else if (dist > outer && dist < outer + 1.5f)
                {
                    alpha = 1f - (dist - outer) / 1.5f;
                }
                else if (dist < inner && dist > inner - 1.5f)
                {
                    alpha = (dist - (inner - 1.5f)) / 1.5f;
                }

                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        pingRingSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        pingRingSprite.name = "PingRing";
        pingRingSprite.hideFlags = HideFlags.HideAndDontSave;
        return pingRingSprite;
    }

    public void Ping(Vector2 world)
    {
        SetPlayerPing(RoleId.Present, world, RoleId.Accent(RoleId.Present), false);
    }

    public bool PointerOverFuturePane()
    {
        if (Mouse.current == null)
        {
            return false;
        }

        var camera = PingCamera;
        if (camera == null || !SoloPlay.SplitActive)
        {
            return false;
        }

        return camera.pixelRect.Contains(Mouse.current.position.ReadValue());
    }

    public bool PointerOverPresentPane()
    {
        if (Mouse.current == null || cam == null || !SoloPlay.SplitActive || !SoloPlay.Active)
        {
            return false;
        }

        return cam.pixelRect.Contains(Mouse.current.position.ReadValue());
    }

    public byte ResolvePingRole(byte fallback)
    {
        if (!SoloPlay.SplitActive)
        {
            return fallback != RoleId.None ? fallback : PartyMember.LocalRole;
        }

        if (PointerOverPastPane())
        {
            return RoleId.Past;
        }

        if (PointerOverPresentPane())
        {
            return RoleId.Present;
        }

        if (PointerOverFuturePane())
        {
            return RoleId.Future;
        }

        return fallback != RoleId.None ? fallback : PartyMember.LocalRole;
    }

    void SetCameraSizes(float zoom)
    {
        // Keep the aiming panes stable during the initial punch.
        float steady = 1f + Mathf.Max(0f, zoom - 1f) * 0.48f;
        bool runner = SoloPlay.Active || PartyMember.LocalRole == RoleId.Present;
        bool futureScreen = !splitBuilt && PartyMember.LocalRole == RoleId.Future;
        var level = LevelDirector.Active != null ? LevelDirector.Active.level : null;
        float main = futureScreen
            ? FutureCameraSize * steady
            : (splitBuilt ? PaneCameraSize : FullCameraSize) * (runner ? zoom : steady);
        FitCamera(cam, main, level);
        FitCamera(camPast, PaneCameraSize * steady, level);
        FitCamera(camFuture, FutureCameraSize * steady, level);
    }

    static void FitCamera(Camera target, float size, LevelDefinition level)
    {
        if (target == null)
            return;
        // Keep the smaller prologue and wide displays inside the board.
        if (level != null && level.width > 0 && level.height > 0)
        {
            float fit = 0.5f * Mathf.Min(level.height, level.width / Mathf.Max(0.1f, target.aspect));
            size = Mathf.Min(size, fit);
        }
        if (!Mathf.Approximately(target.orthographicSize, size))
            target.orthographicSize = size;
    }

    void ClearEscape()
    {
        if (!escapeView.Active)
            return;
        escapeView.Clear();
        SetCameraSizes(1f);
    }

    public void ShowEnding(string dayName)
    {
        if (storyPlaying || storyBeat == StoryBeat.EpilogueStory || storyBeat == StoryBeat.EpilogueClose)
        {
            return;
        }

        // Story first, then a short closing beat (not the role tooltips).
        storyBeat = StoryBeat.EpilogueStory;
        string title = string.IsNullOrEmpty(dayName) ? "Epilogue" : dayName;
        string epilogue = endingText != null && !string.IsNullOrWhiteSpace(endingText.text)
            ? endingText.text
            : EpilogueCopy;
        BeginStoryCard(title, epilogue, showRoles: false);
    }

    void OpenEpilogueClose()
    {
        SoundPlayer.PlayStory();
        storyBeat = StoryBeat.EpilogueClose;
        storyTyped = false;
        storyFullText = "The play is over.\n\nYou made it back.\nChristmas is saved.";
        storyTitle.text = "Curtain";
        storyText.text = string.Empty;
        if (storyRoles != null)
        {
            storyRoles.gameObject.SetActive(false);
        }

        storyButtonGroup.alpha = 0f;
        storyButton.interactable = false;
        var flow = GameFlow.Instance;
        ShowStorySkip(flow != null && flow.IsServer);
        PlayText.Typewriter(storyText, storyFullText, () =>
        {
            storyTyped = true;
            RevealStoryContinue();
        });
    }
}

/// <summary>Per-camera Past/Future look for solo split-screen (URP-safe).</summary>
public class SoloCamBias : MonoBehaviour
{
    public bool futureView;
    public bool pastView;
    Camera owned;

    void OnEnable()
    {
        owned = GetComponent<Camera>();
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        if (futureView || pastView)
        {
            Shader.SetGlobalFloat("_CarolCamGray", 0f);
            Shader.SetGlobalFloat("_CarolCamFuture", 0f);
            Shader.SetGlobalFloat("_CarolPastView", 0f);
        }
    }

    void OnBeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!SoloPlay.SplitActive || camera != owned)
        {
            return;
        }

        float hit = Stage.Current != null ? Stage.Current.HitStunCover : 0f;
        Shader.SetGlobalFloat("_CarolCamGray", Mathf.Max(futureView ? 1f : 0f, hit));
        Shader.SetGlobalFloat("_CarolCamFuture", futureView ? 1f : 0f);
        Shader.SetGlobalFloat("_CarolPastView", pastView ? 1f : 0f);
    }
}

/// <summary>Hides a renderer on solo panes that are not that role's camera.</summary>
public class SoloRoleOnly : MonoBehaviour
{
    public bool futureOnly;
    public bool pastOnly;
    public bool presentOnly;
    public bool pastAndFuture;
    public bool hideFromPresent;
    /// <summary>PieceView sets this when the mark should exist for that role.</summary>
    public bool active = true;
    Renderer rend;

    void OnEnable()
    {
        rend = GetComponent<Renderer>();
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        if (rend != null)
        {
            rend.enabled = true;
        }
    }

    void OnBeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (rend == null)
        {
            return;
        }

        if (!SoloPlay.SplitActive)
        {
            // Non-split visibility is owned by PieceView / callers.
            return;
        }

        var bias = camera.GetComponent<SoloCamBias>();
        if (bias == null)
        {
            // Non-game cameras (Scene view, etc.)
            return;
        }

        bool show = active;
        if (pastAndFuture)
        {
            show = active && (bias.pastView || bias.futureView);
        }
        else if (futureOnly)
        {
            show = active && bias.futureView;
        }
        else if (pastOnly)
        {
            show = active && bias.pastView;
        }
        else if (presentOnly)
        {
            show = active && !bias.futureView && !bias.pastView;
        }
        else if (hideFromPresent)
        {
            show = active && (bias.pastView || bias.futureView);
        }

        rend.enabled = show;
    }
}


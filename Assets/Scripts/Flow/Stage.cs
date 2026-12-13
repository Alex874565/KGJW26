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
    TMP_Text gameOverDetail;
    RectTransform gameOverPanel;
    Button gameOverRetry;
    Button gameOverLeave;
    byte shownFailKind;
    GameObject pause;
    CanvasGroup pauseGroup;
    Button pauseResume;
    Button pauseHelp;
    Button pauseSettings;
    Button pauseLeave;
    Button pauseStuck;
    bool pauseOpen;
    GameObject help;
    RectTransform helpPanel;
    ScrollRect helpScroll;
    TMP_Text helpTitle;
    bool helpOpen;
    TMP_Text pauseTitle;
    TMP_Text pauseTip;
    GameObject story;
    CanvasGroup storyGroup;
    RectTransform storyCard;
    TMP_Text storyTitle;
    TMP_Text storyText;
    Image storyIllustration;
    Image storyHollyImage;
    Image storyCutsceneImage;
    /// <summary>Fades the next cutscene over the current one so bg/Holly never flash through.</summary>
    Image storyCutsceneNext;
    Image storyDialoguePlate;
    Sprite storyStageBackground;
    Sprite storyStageHolly;
    Sprite storyStageHollyTalk;
    Sprite storyStageCutscene;
    Sprite[] storyStageCutscenes;
    int storyCutsceneIndex;
    bool storyStageDark;
    bool storyCutsceneVisible;
    TMP_Text storySpeakerLabel;
    TMP_Text storyEnterHint;
    Image storyHoldFill;
    RectTransform storyRoles;
    Button storyButton;
    CanvasGroup storyButtonGroup;
    Vector3 storyButtonRest = Vector3.one;
    bool storyButtonRestCaptured;
    Button storySkipButton;
    CanvasGroup storySkipGroup;
    TMP_Text storyWait;
    string storyFullText = string.Empty;
    readonly List<StoryDialogue.Beat> storyBeats = new List<StoryDialogue.Beat>();
    int storyLineIndex;
    bool storyShowSpeakers;
    float storyEnterHeld;
    bool storyEnterTapPending;
    bool storyPlaying;
    bool storyTyped;
    bool storyClosing;
    const float StorySkipHoldSeconds = 1.5f;
    const float StoryStageFadeSeconds = 0.45f;
    const float StoryHoldCancelTap = 0.2f;
    enum StoryBeat
    {
        None,
        ActStory,
        PrologueRoles,
        EscapeBriefing,
        ActEnding,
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
    string prologueBody = "Work together.";
    string storyContinueIdle = "Continue";
    RectTransform pausePanel;
    string pauseTipSolo = "Esc · resume";
    string pauseLeaveSolo = "Back to room";
    string gameOverRetryIdle = "Try again";
    RectTransform taskRoot;
    RectTransform taskCard;
    CanvasGroup taskVisibility;
    float taskCardWidth;
    float taskFadeUntil;
    float taskFadeReadyAt;
    readonly Vector3[] taskCorners = new Vector3[4];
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
    Canvas storyOverlayCanvas;
    /// <summary>Story art is locked to 1920×1080 (16:9).</summary>
    const float StoryArtAspect = 16f / 9f;
    /// <summary>Bump when story card layout changes so DDOL Stage rebuilds the overlay.</summary>
    const int StoryLayoutVersion = 11;
    /// <summary>Holly fills most of the art height, planted on the bottom-right (grows upward only).</summary>
    const float StoryHollyHeightFill = 0.95f;
    const float StoryHollyRightPad = 8f;
    int builtStoryLayoutVersion;

    /// <summary>Local pause overlay — freezes this client's input only (co-op keeps running).</summary>
    public static bool IsPaused => Current != null && Current.pauseOpen;

    public Camera PingCamera => SoloPlay.SplitActive && camFuture != null ? camFuture : cam;

    /// <summary>Base cameras that should show screen snow (all live split panes, or the solo cam).</summary>
    public Camera[] SnowCameras()
    {
        if (SoloPlay.SplitActive && camPast != null && camFuture != null)
        {
            if (cam != null && cam.enabled)
                return new[] { camPast, cam, camFuture };
            return new[] { camPast, camFuture };
        }

        return cam != null ? new[] { cam } : System.Array.Empty<Camera>();
    }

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

    /// <summary>
    /// Room lobby: Stage is DDOL and often the only camera — never disable it (Room has none).
    /// Park it on a dark full-screen clear and stop HUD raycasts so the menu stays clickable.
    /// </summary>
    public void SetLobbyHud(bool lobby)
    {
        if (lobby)
            HideOverlays();

        if (hudCanvas != null)
        {
            hudCanvas.enabled = true;
            var raycaster = hudCanvas.GetComponent<GraphicRaycaster>();
            if (raycaster != null)
                raycaster.enabled = !lobby;
            hudCanvas.sortingOrder = lobby ? 50 : 200;
        }

        // Room scene has no camera. Disabling Stage.cam caused "Display 1 no cameras rendering".
        if (lobby)
            TearDownSplitCameras();
        if (cam != null)
        {
            cam.enabled = true;
            // Never wipe split pane rects — a full-screen Present steals Past/Future pings.
            if (!splitBuilt)
                cam.rect = new Rect(0f, 0f, 1f, 1f);
            else
                ApplySplitCameraRects();
            if (lobby)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.07f, 0.08f, 0.12f);
            }
        }

        if (curtain != null)
        {
            curtain.blocksRaycasts = false;
            curtain.alpha = 0f;
        }

        ScreenSnow.SetVisible(transform, !lobby);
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
        canvas.sortingOrder = 200;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObject.AddComponent<GraphicRaycaster>();
        ScreenSnow.ExcludeFrom(cam);
        ScreenSnow.Attach(transform, cam);
        BuildPastAbilityBars(canvasObject.transform);

        curtain = UiFactory.Panel(canvasObject.transform, Vector2.zero, Vector2.one, new Color(0.04f, 0.04f, 0.06f, 1f));
        curtain.alpha = 0f;
        curtain.blocksRaycasts = false;
        curtain.interactable = false;
        var curtainImage = curtain.GetComponent<Image>();
        if (curtainImage != null)
            curtainImage.raycastTarget = true;

        escapeView = new EscapeView(canvasObject.transform);

        taskRoot = UiFactory.Rect(canvasObject.transform, "Tasks");
        taskVisibility = taskRoot.gameObject.AddComponent<CanvasGroup>();
        taskVisibility.blocksRaycasts = false;
        taskVisibility.interactable = false;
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
        ApplyStageRegularFonts(parent);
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
                case StageMenuTag.Kind.StorySpeaker:
                    storySpeakerLabel = tagged.GetComponent<TMP_Text>();
                    break;
                case StageMenuTag.Kind.StoryDialoguePlate:
                    storyDialoguePlate = tagged.GetComponent<Image>();
                    break;
                case StageMenuTag.Kind.StoryEnterHint:
                    storyEnterHint = tagged.GetComponent<TMP_Text>();
                    break;
                case StageMenuTag.Kind.StoryHoldMeter:
                    storyHoldFill = tagged.GetComponent<Image>();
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
                    pauseGroup = tagged.GetComponent<CanvasGroup>()
                        ?? tagged.gameObject.AddComponent<CanvasGroup>();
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
                case StageMenuTag.Kind.PauseSettings:
                    pauseSettings = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.PauseLeave:
                    pauseLeave = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.PauseClose:
                    pauseClose = tagged.GetComponent<Button>();
                    break;
                case StageMenuTag.Kind.Help:
                    help = tagged.gameObject;
                    if (help.GetComponent<CanvasGroup>() == null)
                        help.AddComponent<CanvasGroup>();
                    break;
                case StageMenuTag.Kind.HelpTitle:
                    helpTitle = tagged.GetComponent<TMP_Text>();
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

        ApplyStageRegularFonts(root);
    }

    /// <summary>Pixelmax Regular on story / pause / help / game-over copy (never Outline).</summary>
    void ApplyStageRegularFonts(Transform root = null)
    {
        if (root != null)
            UiArt.ApplyRegularFonts(root);
        if (story != null)
            UiArt.ApplyRegularFonts(story.transform);
        if (pause != null)
            UiArt.ApplyRegularFonts(pause.transform);
        if (help != null)
            UiArt.ApplyRegularFonts(help.transform);
        if (gameOver != null)
            UiArt.ApplyRegularFonts(gameOver.transform);
        if (ending != null)
            UiArt.ApplyRegularFonts(ending.transform);
        if (storyOverlayCanvas != null)
            UiArt.ApplyRegularFonts(storyOverlayCanvas.transform);
    }

    void WireOverlayButtons()
    {
        Wire(storyButton, OnStoryContinuePressed);
        Wire(storySkipButton, OnStorySkipPressed);
        Wire(gameOverRetry, OnGameOverRetry);
        Wire(gameOverLeave, OnGameOverLeave);
        StyleGameOverButtons();
        Wire(pauseResume, ClosePause);
        Wire(pauseHelp, OpenHelp);
        Wire(pauseSettings, OpenPauseSettings);
        Wire(pauseLeave, OnPauseLeave);
        Wire(pauseClose, ClosePause);
        LayoutPauseButtons();
        Wire(helpBack, CloseHelp);
        Wire(helpClose, CloseHelp);
        LayoutHelp();
        ApplyStageRegularFonts();
    }

    void StyleGameOverButtons()
    {
        if (gameOver == null)
            return;

        // The saved menu has its controls directly on the full-screen dimmer.
        var root = (RectTransform)gameOver.transform;
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        var dimmer = gameOver.GetComponent<Image>();
        if (dimmer != null)
            dimmer.color = new Color(0.06f, 0.035f, 0.08f, 0.76f);

        gameOverPanel = root.Find("Card") as RectTransform ?? UiFactory.Rect(root, "Card");
        var card = gameOverPanel;
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(660f, 610f);
        UiArt.DressContainer(card.GetComponent<Image>() ?? card.gameObject.AddComponent<Image>());

        void Place(RectTransform rt, float x, float y, float width, float height)
        {
            rt.SetParent(card, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.localScale = Vector3.one;
        }

        void Spirit(Sprite art, float x, float y, float size)
        {
            if (art == null)
                return;
            var icon = UiFactory.Rect(card, art.name);
            Place(icon, x, y, size, size);
            var image = icon.gameObject.AddComponent<Image>();
            image.sprite = art;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        if (catalog != null)
        {
            Spirit(catalog.past, -100f, 94f, 76f);
            Spirit(catalog.present, 0f, 81f, 94f);
            Spirit(catalog.future, 100f, 94f, 76f);
        }

        Place(gameOverTitle.rectTransform, 0f, 172f, 580f, 76f);
        gameOverTitle.alignment = TextAlignmentOptions.Center;
        gameOverTitle.color = new Color(0.49f, 0.10f, 0.12f);
        gameOverTitle.enableAutoSizing = true;
        gameOverTitle.fontSizeMin = 32f;
        gameOverTitle.fontSizeMax = 56f;
        gameOverTitle.textWrappingMode = TextWrappingModes.NoWrap;
        gameOverTitle.raycastTarget = false;
        gameOverDetail = UiFactory.Label(card, "", 26, TextAnchor.MiddleCenter, new Color(0.35f, 0.18f, 0.09f));
        Place(gameOverDetail.rectTransform, 0f, 249f, 560f, 80f);
        gameOverDetail.enableAutoSizing = true;
        gameOverDetail.fontSizeMin = 19f;
        gameOverDetail.fontSizeMax = 26f;

        void ActionButton(Button button, float y, float scale)
        {
            Place((RectTransform)button.transform, 0f, y, UiFactory.MenuButtonNative.x, UiFactory.MenuButtonNative.y);
            UiFactory.DressAsMenuButton(button, scale);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 7f;
            label.fontSizeMax = 13f;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(16f, 5f);
            label.rectTransform.offsetMax = new Vector2(-20f, -5f);
        }

        ActionButton(gameOverRetry, 369f, 3.8f);
        ActionButton(gameOverLeave, 508f, 2.9f);
    }

    void LayoutHelp()
    {
        if (help == null)
            return;

        helpScroll = help.GetComponentInChildren<ScrollRect>(true);
        if (helpScroll == null || helpScroll.viewport == null || helpScroll.content == null)
            return;

        // The saved menu predates the paper card. Keep its editable sections and controls.
        helpPanel = help.transform.Find("Card") as RectTransform;
        if (helpPanel == null)
        {
            helpPanel = UiFactory.Rect(help.transform, "Card");
            UiArt.DressContainer(helpPanel.gameObject.AddComponent<Image>());
        }
        helpPanel.anchorMin = helpPanel.anchorMax = helpPanel.pivot = new Vector2(.5f, .5f);
        helpPanel.sizeDelta = new Vector2(1140f, 960f);
        helpPanel.anchoredPosition = Vector2.zero;
        var ink = new Color(.30f, .18f, .10f);
        var red = new Color(.53f, .12f, .10f);
        if (helpTitle != null)
        {
            var title = helpTitle.rectTransform;
            title.SetParent(helpPanel, false);
            title.anchorMin = title.anchorMax = new Vector2(.5f, 1f);
            title.sizeDelta = new Vector2(800f, 72f);
            title.anchoredPosition = new Vector2(0f, -72f);
            helpTitle.color = red;
        }

        var goal = UiFactory.Label(helpPanel, "Follow Future's clues, recover the shard and escape together.",
            26, TextAnchor.MiddleCenter, ink);
        goal.rectTransform.anchorMin = goal.rectTransform.anchorMax = new Vector2(.5f, 1f);
        goal.rectTransform.sizeDelta = new Vector2(1000f, 52f);
        goal.rectTransform.anchoredPosition = new Vector2(0f, -130f);

        var area = (RectTransform)helpScroll.transform;
        area.SetParent(helpPanel, false);
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(62f, 146f);
        area.offsetMax = new Vector2(-62f, -174f);
        helpScroll.scrollSensitivity = 64f;
        // Labels ignore raycasts. Give the entire viewport a wheel and drag target.
        var viewport = helpScroll.viewport;
        if (!viewport.TryGetComponent<Image>(out var surface))
            surface = viewport.gameObject.AddComponent<Image>();
        surface.color = Color.clear;
        surface.raycastTarget = true;
        foreach (Transform section in helpScroll.content)
        {
            var labels = section.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                var label = labels[i];
                label.color = i == 0 ? red : ink;
                label.fontSize = i == 0 ? 34f : 28f;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Overflow;
                label.richText = true;
            }
        }

        var hint = UiFactory.Label(helpPanel, "Scroll or drag to read", 25, TextAnchor.MiddleLeft, ink);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = Vector2.zero;
        hint.rectTransform.pivot = new Vector2(0f, .5f);
        hint.rectTransform.anchoredPosition = new Vector2(76f, 88f);
        hint.rectTransform.sizeDelta = new Vector2(660f, 56f);
        if (helpBack != null)
        {
            var back = (RectTransform)helpBack.transform;
            back.SetParent(helpPanel, false);
            back.anchorMin = back.anchorMax = new Vector2(1f, 0f);
            back.pivot = new Vector2(.5f, .5f);
            back.anchoredPosition = new Vector2(-194f, 88f);
            UiFactory.DressAsMenuButton(helpBack, 2.4f);
        }
        if (helpClose != null)
        {
            var close = (RectTransform)helpClose.transform;
            close.SetParent(helpPanel, false);
            close.anchorMin = close.anchorMax = close.pivot = Vector2.one;
            close.anchoredPosition = new Vector2(-42f, -40f);
            close.sizeDelta = new Vector2(66f, 66f);
        }
    }

    static void Wire(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null)
        {
            return;
        }

        ButtonSFX.Ensure(button);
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
        dim.sprite = UiWhite();
        dim.color = new Color(0.03f, 0.04f, 0.07f, 0.82f);
        Tag(story, StageMenuTag.Kind.Story);

        storyCard = UiFactory.Rect(story.transform, "Playbill");
        ApplyStoryCardSize();
        var cardImage = storyCard.gameObject.AddComponent<Image>();
        cardImage.color = Color.white;
        UiArt.DressContainer(cardImage);

        storyTitle = UiFactory.Label(storyCard, prologueTitle, 40, TextAnchor.MiddleCenter, new Color(0.52f, 0.34f, 0.1f));
        storyTitle.gameObject.name = "Title";
        storyTitle.rectTransform.anchorMin = new Vector2(0.05f, 0.925f);
        storyTitle.rectTransform.anchorMax = new Vector2(0.95f, 0.985f);
        storyTitle.rectTransform.offsetMin = Vector2.zero;
        storyTitle.rectTransform.offsetMax = Vector2.zero;
        Tag(storyTitle.gameObject, StageMenuTag.Kind.StoryTitle);

        storyRoles = UiFactory.Rect(storyCard, "Roles");
        storyRoles.anchorMin = new Vector2(0.04f, 0.28f);
        storyRoles.anchorMax = new Vector2(0.96f, 0.90f);
        storyRoles.offsetMin = Vector2.zero;
        storyRoles.offsetMax = Vector2.zero;
        Tag(storyRoles.gameObject, StageMenuTag.Kind.StoryRoles);

        // Slot reserves space; Illustration inside keeps exact 16:9 via AspectRatioFitter.
        var artSlot = UiFactory.Rect(storyCard, "ArtSlot");
        artSlot.anchorMin = new Vector2(0.04f, 0.34f);
        artSlot.anchorMax = new Vector2(0.96f, 0.91f);
        artSlot.offsetMin = Vector2.zero;
        artSlot.offsetMax = Vector2.zero;

        var frame = UiFactory.Rect(artSlot, "Illustration");
        frame.anchorMin = new Vector2(0.5f, 0.5f);
        frame.anchorMax = new Vector2(0.5f, 0.5f);
        frame.pivot = new Vector2(0.5f, 0.5f);
        frame.sizeDelta = new Vector2(320f, 180f);
        var frameImage = frame.gameObject.AddComponent<Image>();
        frameImage.sprite = UiWhite();
        frameImage.color = new Color(0.06f, 0.05f, 0.08f, 1f);
        frameImage.raycastTarget = false;
        frame.gameObject.AddComponent<RectMask2D>();
        var artFitter = frame.gameObject.AddComponent<AspectRatioFitter>();
        artFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        artFitter.aspectRatio = StoryArtAspect;

        var picture = UiFactory.Rect(frame, "Picture");
        picture.anchorMin = Vector2.zero;
        picture.anchorMax = Vector2.one;
        picture.offsetMin = Vector2.zero;
        picture.offsetMax = Vector2.zero;
        storyIllustration = picture.gameObject.AddComponent<Image>();
        storyIllustration.preserveAspect = true;
        storyIllustration.raycastTarget = false;
        storyIllustration.color = Color.white;

        var holly = UiFactory.Rect(frame, "Holly");
        holly.anchorMin = new Vector2(1f, 0f);
        holly.anchorMax = new Vector2(1f, StoryHollyHeightFill);
        holly.pivot = new Vector2(1f, 0f);
        holly.offsetMin = new Vector2(-(220f + StoryHollyRightPad), 0f);
        holly.offsetMax = new Vector2(-StoryHollyRightPad, 0f);
        storyHollyImage = holly.gameObject.AddComponent<Image>();
        storyHollyImage.preserveAspect = true;
        storyHollyImage.raycastTarget = false;
        storyHollyImage.color = Color.white;
        holly.gameObject.SetActive(false);

        var cutscene = UiFactory.Rect(frame, "Cutscene");
        cutscene.anchorMin = Vector2.zero;
        cutscene.anchorMax = Vector2.one;
        cutscene.offsetMin = Vector2.zero;
        cutscene.offsetMax = Vector2.zero;
        storyCutsceneImage = cutscene.gameObject.AddComponent<Image>();
        storyCutsceneImage.preserveAspect = true;
        storyCutsceneImage.raycastTarget = false;
        storyCutsceneImage.color = new Color(1f, 1f, 1f, 0f);
        cutscene.gameObject.SetActive(false);

        var cutsceneNext = UiFactory.Rect(frame, "CutsceneNext");
        cutsceneNext.anchorMin = Vector2.zero;
        cutsceneNext.anchorMax = Vector2.one;
        cutsceneNext.offsetMin = Vector2.zero;
        cutsceneNext.offsetMax = Vector2.zero;
        storyCutsceneNext = cutsceneNext.gameObject.AddComponent<Image>();
        storyCutsceneNext.preserveAspect = true;
        storyCutsceneNext.raycastTarget = false;
        storyCutsceneNext.color = new Color(1f, 1f, 1f, 0f);
        cutsceneNext.gameObject.SetActive(false);
        artSlot.gameObject.SetActive(false);

        var plate = UiFactory.Rect(storyCard, "DialoguePlate");
        // Strictly under the art slot.
        plate.anchorMin = new Vector2(0.05f, 0.07f);
        plate.anchorMax = new Vector2(0.95f, 0.32f);
        plate.offsetMin = Vector2.zero;
        plate.offsetMax = Vector2.zero;
        storyDialoguePlate = plate.gameObject.AddComponent<Image>();
        UiArt.DressContainer(storyDialoguePlate);
        storyDialoguePlate.color = StoryDialogue.PanelColor(StoryDialogue.Speaker.Narrator);
        storyDialoguePlate.raycastTarget = false;
        Tag(plate.gameObject, StageMenuTag.Kind.StoryDialoguePlate);

        storySpeakerLabel = UiFactory.Label(storyCard, "", 22, TextAnchor.LowerLeft, StoryDialogue.LabelColor(StoryDialogue.Speaker.You));
        storySpeakerLabel.gameObject.name = "Speaker";
        storySpeakerLabel.fontStyle = FontStyles.Bold;
        storySpeakerLabel.rectTransform.anchorMin = new Vector2(0.07f, 0.275f);
        storySpeakerLabel.rectTransform.anchorMax = new Vector2(0.93f, 0.315f);
        storySpeakerLabel.rectTransform.offsetMin = Vector2.zero;
        storySpeakerLabel.rectTransform.offsetMax = Vector2.zero;
        Tag(storySpeakerLabel.gameObject, StageMenuTag.Kind.StorySpeaker);

        storyText = UiFactory.Label(storyCard, prologueBody, 24, TextAnchor.UpperLeft, new Color(0.92f, 0.88f, 0.8f));
        storyText.gameObject.name = "Body";
        storyText.rectTransform.anchorMin = new Vector2(0.07f, 0.085f);
        storyText.rectTransform.anchorMax = new Vector2(0.93f, 0.27f);
        storyText.rectTransform.offsetMin = Vector2.zero;
        storyText.rectTransform.offsetMax = Vector2.zero;
        Tag(storyText.gameObject, StageMenuTag.Kind.StoryBody);

        // Legacy buttons kept for authored scenes / editor wiring, hidden in play.
        storyButton = UiFactory.Button(storyCard, "Continue", Vector2.zero, new Vector2(260f, 64f));
        PlaceStoryFooterButton(storyButton.GetComponent<RectTransform>(), -140f);
        RememberStoryButtonScale();
        storyButtonGroup = storyButton.gameObject.AddComponent<CanvasGroup>();
        storyButtonGroup.alpha = 0f;
        storyButton.gameObject.SetActive(false);
        Tag(storyButton.gameObject, StageMenuTag.Kind.StoryContinue);
        storySkipButton = UiFactory.Button(storyCard, "Skip", Vector2.zero, new Vector2(160f, 64f));
        PlaceStoryFooterButton(storySkipButton.GetComponent<RectTransform>(), 140f);
        storySkipGroup = storySkipButton.gameObject.AddComponent<CanvasGroup>();
        storySkipGroup.alpha = 0f;
        storySkipButton.gameObject.SetActive(false);
        Tag(storySkipButton.gameObject, StageMenuTag.Kind.StorySkip);
        storyWait = UiFactory.Label(storyCard, "Waiting for the host", 22, TextAnchor.LowerLeft, new Color(0.4f, 0.28f, 0.16f));
        storyWait.gameObject.name = "Waiting";
        storyWait.rectTransform.anchorMin = new Vector2(0f, 0f);
        storyWait.rectTransform.anchorMax = new Vector2(0f, 0f);
        storyWait.rectTransform.pivot = new Vector2(0f, 0f);
        storyWait.rectTransform.anchoredPosition = new Vector2(28f, 18f);
        storyWait.rectTransform.sizeDelta = new Vector2(360f, 28f);
        Tag(storyWait.gameObject, StageMenuTag.Kind.StoryWait);

        storyEnterHint = UiFactory.Label(storyCard, "Press Enter to continue", 20, TextAnchor.LowerRight,
            new Color(0.42f, 0.28f, 0.14f));
        storyEnterHint.gameObject.name = "EnterHint";
        storyEnterHint.rectTransform.anchorMin = new Vector2(1f, 0f);
        storyEnterHint.rectTransform.anchorMax = new Vector2(1f, 0f);
        storyEnterHint.rectTransform.pivot = new Vector2(1f, 0f);
        storyEnterHint.rectTransform.anchoredPosition = new Vector2(-28f, 18f);
        storyEnterHint.rectTransform.sizeDelta = new Vector2(320f, 28f);
        Tag(storyEnterHint.gameObject, StageMenuTag.Kind.StoryEnterHint);

        var holdBg = UiFactory.Rect(storyCard, "HoldMeter");
        holdBg.anchorMin = new Vector2(1f, 0f);
        holdBg.anchorMax = new Vector2(1f, 0f);
        holdBg.pivot = new Vector2(1f, 0f);
        holdBg.anchoredPosition = new Vector2(-28f, 48f);
        holdBg.sizeDelta = new Vector2(160f, 6f);
        var holdBgImage = holdBg.gameObject.AddComponent<Image>();
        holdBgImage.color = new Color(0.2f, 0.18f, 0.16f, 0.85f);
        holdBgImage.raycastTarget = false;
        var holdFill = UiFactory.Rect(holdBg, "Fill");
        holdFill.anchorMin = Vector2.zero;
        holdFill.anchorMax = new Vector2(0f, 1f);
        holdFill.pivot = new Vector2(0f, 0.5f);
        holdFill.offsetMin = Vector2.zero;
        holdFill.offsetMax = Vector2.zero;
        storyHoldFill = holdFill.gameObject.AddComponent<Image>();
        storyHoldFill.color = new Color(1f, 0.86f, 0.55f, 0.95f);
        storyHoldFill.raycastTarget = false;
        holdBg.gameObject.SetActive(false);
        Tag(holdFill.gameObject, StageMenuTag.Kind.StoryHoldMeter);

        skipHint = UiFactory.Label(storyCard, "", 20, TextAnchor.LowerRight, new Color(0.42f, 0.28f, 0.14f));
        skipHint.gameObject.name = "SkipHint";
        skipHint.gameObject.SetActive(false);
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
        pause.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.07f, 0.72f);
        var pauseCard = UiFactory.Rect(pause.transform, "Card");
        pauseCard.anchorMin = pauseCard.anchorMax = new Vector2(0.5f, 0.5f);
        pauseCard.pivot = new Vector2(0.5f, 0.5f);
        pauseCard.sizeDelta = new Vector2(760f, 920f);
        var pauseCardImage = pauseCard.gameObject.AddComponent<Image>();
        pauseCardImage.color = Color.white;
        UiArt.DressContainer(pauseCardImage);
        Tag(pause, StageMenuTag.Kind.Pause);
        pauseClose = UiFactory.CloseButton(pauseCard, ClosePause, new Vector2(-28f, -28f), 76f);
        pauseClose.gameObject.name = "Close";
        Tag(pauseClose.gameObject, StageMenuTag.Kind.PauseClose);

        var title = UiFactory.Label(pauseCard, "Pause", 56, TextAnchor.MiddleCenter, new Color(0.35f, 0.18f, 0.09f));
        title.gameObject.name = "Title";
        pauseTitle = title;
        Tag(title.gameObject, StageMenuTag.Kind.PauseTitle);

        var tip = UiFactory.Label(pauseCard, "Esc · resume", 20, TextAnchor.MiddleCenter, new Color(0.42f, 0.28f, 0.14f));
        tip.gameObject.name = "Tip";
        pauseTip = tip;
        Tag(tip.gameObject, StageMenuTag.Kind.PauseTip);

        pauseResume = UiFactory.MenuButton(pauseCard, "Resume", Vector2.zero);
        Tag(pauseResume.gameObject, StageMenuTag.Kind.PauseResume);
        pauseSettings = UiFactory.MenuButton(pauseCard, "Settings", Vector2.zero);
        Tag(pauseSettings.gameObject, StageMenuTag.Kind.PauseSettings);
        pauseHelp = UiFactory.MenuButton(pauseCard, "Help", Vector2.zero);
        Tag(pauseHelp.gameObject, StageMenuTag.Kind.PauseHelp);
        pauseLeave = UiFactory.MenuButton(pauseCard, "Back to room", Vector2.zero);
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
        help.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.07f, 0.72f);
        help.AddComponent<CanvasGroup>();
        var helpCard = UiFactory.Rect(help.transform, "Card");
        helpCard.anchorMin = new Vector2(0.06f, 0.05f);
        helpCard.anchorMax = new Vector2(0.94f, 0.95f);
        helpCard.offsetMin = Vector2.zero;
        helpCard.offsetMax = Vector2.zero;
        var helpCardImage = helpCard.gameObject.AddComponent<Image>();
        helpCardImage.color = Color.white;
        UiArt.DressContainer(helpCardImage);
        Tag(help, StageMenuTag.Kind.Help);
        helpClose = UiFactory.CloseButton(helpCard, CloseHelp, new Vector2(-28f, -28f), 76f);
        helpClose.gameObject.name = "Close";
        Tag(helpClose.gameObject, StageMenuTag.Kind.HelpClose);

        var title = UiFactory.Label(helpCard, "How to play", 48, TextAnchor.MiddleCenter, new Color(0.52f, 0.34f, 0.1f));
        helpTitle = title;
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

        AddHelpBlock(content, "Present",
            "<b>WASD or arrows</b> move everyone. Past and Future follow you."
            + "\n<b>E</b> picks up one item, uses a tool or places what you carry. Check the prompt before pressing E. Away from a target, E puts the item down in front of you."
            + "\nFor a remembered spot, face it and move closer until you see <b>Put ... here</b>. You can pick loose items back up. Faded deliveries stay in place.");
        AddHelpBlock(content, "Past",
            "Share the outlines you remember. They show where objects belong."
            + "\nAim at a gold clock in Past's view. <b>Hold F or the left mouse button</b> through the wind-up. Keep holding while Present crosses or Future restores a ghost."
            + "\nWatch the timer. You can hold one thing at a time. Release before starting another hold. For a music box, keep winding while Present presses E.");
        AddHelpBlock(content, "Future",
            "Share the current clue. <b>Hold Tab</b> to see behind it. Release Tab to bring it back."
            + "\nTo restore an item, have Present stop one step beyond it. Wait for Future to stand over it, then <b>press Q or left-click in Future's view</b>. Aim with Future's feet. Some items need Past to hold the clock first."
            + "\nWarn Present about red crosses. <b>Right-click a danger</b> to trigger it from safety. Keep Present clear until it falls. Past can then hold the wreck aside.");
        AddHelpBlock(content, "Together",
            "<b>Right-click</b> in your view to mark a spot for everyone. Your next ping replaces it. Future's ping can trigger a hazard."
            + "\n\n<b>Pressure plates</b>"
            + "\nTry standing on a plate, putting an item down with E or letting a hazard fall on it. Some plates need to stay pressed together. A delivered item still weighs down a plate. Lifting a wreck takes its weight off."
            + "\n\n<b>Hits and respawning</b>"
            + "\nA hit sends everyone back to the entrance. Completed tasks stay done, but you may need to redo part of the current task. Stuck? Choose Respawn in Pause for the same reset."
            + "\n\n<b>The escape</b>"
            + "\nWhen the shard appears, Past holds its clock, Future restores it and Present takes it with E. Run back to the entrance ahead of the collapse. Past can still clear the way. A hit or Respawn ends the escape. Choose Try again to retry just the escape."
            + "\n\n<b>Playing together</b>"
            + "\nSolo players control all three views. In pairs, one player moves Present and the Timekeeper controls Past and Future. With three players, each takes one spirit."
            + "\nDuring story scenes, the host can tap <b>Enter</b> to reveal or advance text, or hold it to skip.\n<b>Esc</b> goes back or opens Pause. Only solo play freezes the world. In co-op, Return all to room takes everyone out of the level.");

        var back = UiFactory.MenuButton(help.transform, "Back", new Vector2(0f, -460f));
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

    static void AddHelpBlock(RectTransform content, string heading, string body)
    {
        var block = UiFactory.Rect(content, heading);
        var layout = block.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var titleColor = new Color(.53f, .12f, .10f);
        var title = UiFactory.Label(block, heading, 32, TextAnchor.UpperLeft, titleColor);
        title.fontStyle = FontStyles.Bold;
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

        var text = UiFactory.Label(block, body, 24, TextAnchor.UpperLeft, new Color(0.32f, 0.22f, 0.12f));
        text.richText = true;
        text.lineSpacing = 4f;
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
        FitMenuPanel(helpPanel);
        if (helpScroll != null && helpScroll.content != null)
        {
            helpScroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(helpScroll.content);
            helpScroll.verticalNormalizedPosition = 1f;
        }
    }

    void CloseHelp()
    {
        if (help == null || !helpOpen)
        {
            return;
        }

        helpOpen = false;
        help.SetActive(false);
    }

    public void OpenPause()
    {
        if (pause == null || pauseOpen || !CanOpenPause())
        {
            return;
        }

        pauseOpen = true;
        ApplyStageRegularFonts();
        GameFlow.Instance.SetSoloPaused(true);
        if (pauseTitle != null)
        {
            pauseTitle.text = "Pause";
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
                leaveLabel.text = SoloPlay.Active ? pauseLeaveSolo : "Return all\nto room";
            }
        }
        pause.SetActive(true);
        FitMenuPanel(pausePanel);
        pauseGroup.DOKill();
        pauseGroup.alpha = 0f;
        pauseGroup.blocksRaycasts = true;
        pauseGroup.interactable = true;
        pauseGroup.DOFade(1f, 0.2f).SetEase(Ease.OutQuad).SetLink(pause).SetUpdate(true);
        pause.transform.localScale = Vector3.one * 0.97f;
        pause.transform.DOScale(1f, 0.22f).SetEase(Ease.OutBack).SetLink(pause).SetUpdate(true);
        SoundPlayer.EnterStoryMusic();
    }


    RectTransform EnsurePauseCard()
    {
        if (pause == null)
            return null;

        var card = pause.transform.Find("Card") as RectTransform;
        if (card == null)
        {
            card = UiFactory.Rect(pause.transform, "Card");
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            var image = card.gameObject.AddComponent<Image>();
            image.color = Color.white;
            UiArt.DressContainer(image);
            card.SetSiblingIndex(0);
        }
        else
        {
            var image = card.GetComponent<Image>() ?? card.gameObject.AddComponent<Image>();
            image.color = Color.white;
            UiArt.DressContainer(image);
        }

        return card;
    }

    void LayoutPauseButtons()
    {
        var card = EnsurePauseCard();
        if (card == null)
            return;

        // Older StageMenus prefabs omit Settings and Respawn.
        if (pauseSettings == null)
        {
            pauseSettings = UiFactory.MenuButton(card, "Settings", Vector2.zero);
            Tag(pauseSettings.gameObject, StageMenuTag.Kind.PauseSettings);
            Wire(pauseSettings, OpenPauseSettings);
        }
        if (pauseStuck == null)
            pauseStuck = UiFactory.MenuButton(card, "Respawn", Vector2.zero);
        Wire(pauseStuck, OnStuckRespawn);

        pausePanel = card;
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = Vector2.zero;
        const float width = 580f;
        const float header = 176f;
        const float gap = 14f;
        const float bottom = 54f;
        const float scale = 3.25f;
        float height = UiFactory.MenuButtonNative.y * scale;
        var buttons = new[] { pauseResume, pauseSettings, pauseHelp, pauseStuck, pauseLeave };
        int row = 0;
        foreach (var button in buttons)
        {
            if (button == null)
                continue;
            var rt = (RectTransform)button.transform;
            rt.SetParent(card, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -header - height * 0.5f - row * (height + gap));
            UiFactory.DressAsMenuButton(button, scale);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.alignment = TextAlignmentOptions.Center;
                label.enableAutoSizing = true;
                label.fontSizeMin = 7f;
                label.fontSizeMax = button == pauseLeave ? 11f : 14f;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                // Keep lettering inside the red oval, clear of the cap on its right.
                label.rectTransform.offsetMin = new Vector2(16f, 5f);
                label.rectTransform.offsetMax = new Vector2(-20f, -5f);
            }
            row++;
        }
        card.sizeDelta = new Vector2(width, header + row * height + Mathf.Max(0, row - 1) * gap + bottom);

        void PlaceHeader(TMP_Text label, float y, float w, float h, float size)
        {
            if (label == null)
                return;
            var rt = label.rectTransform;
            rt.SetParent(card, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.localScale = Vector3.one;
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(w, h);
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.35f, 0.18f, 0.09f);
            label.enableAutoSizing = true;
            label.fontSizeMin = size * 0.75f;
            label.fontSizeMax = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
        }
        PlaceHeader(pauseTitle, 36f, width - 210f, 76f, 60f);
        PlaceHeader(pauseTip, 113f, width - 76f, 36f, 24f);

        if (pauseClose != null)
        {
            var rt = (RectTransform)pauseClose.transform;
            rt.SetParent(card, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
            rt.anchoredPosition = new Vector2(-28f, -24f);
            rt.sizeDelta = new Vector2(64f, 64f);
            rt.localScale = Vector3.one;
        }
    }

    static void FitMenuPanel(RectTransform panel)
    {
        if (panel == null)
            return;
        var available = ((RectTransform)panel.parent).rect.size;
        if (available.x <= 0f || available.y <= 0f)
            return;
        float fit = Mathf.Min(available.x / panel.sizeDelta.x, available.y / panel.sizeDelta.y);
        panel.localScale = Vector3.one * Mathf.Min(1f, fit * 0.92f);
    }

    void OpenPauseSettings()
    {
        if (pauseGroup != null)
        {
            pauseGroup.interactable = false;
        }

        SettingsMenu.Open(() =>
        {
            if (pauseOpen && pauseGroup != null)
            {
                pauseGroup.interactable = true;
            }
        });
    }

    public void ClosePause()
    {
        if (pause == null || !pauseOpen)
        {
            return;
        }

        pauseOpen = false;
        if (SettingsMenu.IsOpen)
        {
            SettingsMenu.Instance.HideImmediate();
        }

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
        SoundPlayer.LeaveStoryMusic();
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

        flow.RequestLeaveMenuRpc();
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
        gameOver.AddComponent<Image>().color = new Color(0.04f, 0.02f, 0.03f, 0.72f);
        var gameOverCard = UiFactory.Rect(gameOver.transform, "Card");
        gameOverCard.anchorMin = gameOverCard.anchorMax = new Vector2(0.5f, 0.5f);
        gameOverCard.pivot = new Vector2(0.5f, 0.5f);
        float gameOverStep = UiFactory.MenuButtonSize.y + 24f;
        gameOverCard.sizeDelta = new Vector2(860f, Mathf.Max(520f, 220f + gameOverStep + UiFactory.MenuButtonSize.y + 56f));
        var gameOverCardImage = gameOverCard.gameObject.AddComponent<Image>();
        gameOverCardImage.color = Color.white;
        UiArt.DressContainer(gameOverCardImage);
        Tag(gameOver, StageMenuTag.Kind.GameOver);

        gameOverTitle = UiFactory.Label(gameOverCard, "Game over", 52, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.7f));
        gameOverTitle.gameObject.name = "Title";
        gameOverTitle.rectTransform.anchorMin = new Vector2(0.1f, 0.55f);
        gameOverTitle.rectTransform.anchorMax = new Vector2(0.9f, 0.78f);
        gameOverTitle.rectTransform.offsetMin = Vector2.zero;
        gameOverTitle.rectTransform.offsetMax = Vector2.zero;
        Tag(gameOverTitle.gameObject, StageMenuTag.Kind.GameOverTitle);

        const float gameOverTopY = -20f;
        gameOverRetry = UiFactory.MenuButton(gameOverCard, "Try again", new Vector2(0f, gameOverTopY));
        Tag(gameOverRetry.gameObject, StageMenuTag.Kind.GameOverRetry);
        gameOverLeave = UiFactory.MenuButton(gameOverCard, "Menu", new Vector2(0f, gameOverTopY - gameOverStep));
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
        var hitImage = hitWash.GetComponent<Image>();
        if (hitImage != null)
            hitImage.raycastTarget = true;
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

        flow.RequestRetryRpc();
    }

    void OnGameOverLeave()
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned || !flow.HasFailed)
        {
            return;
        }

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

        if (kind == shownFailKind && gameOver.activeSelf)
            return;

        shownFailKind = kind;
        bool escape = kind == FailKind.Collapse;
        var level = LevelDirector.Active != null ? LevelDirector.Active.level : null;
        gameOverTitle.text = escape ? "Escape failed" : FailKind.Title(kind);
        gameOverDetail.text = escape
            ? (level != null && level.nextScene == "Day1" ? "The teddy is safe.\nRun back to the entrance."
                : "Your tasks are safe.\nThe escape restarts at the shard.")
            : "Try again or return to the room.";
        gameOverRetry.GetComponentInChildren<TMP_Text>(true).text = escape ? "Try again" : gameOverRetryIdle;
        gameOverLeave.GetComponentInChildren<TMP_Text>(true).text = SoloPlay.Active ? "Back to room" : "Return all\nto room";
        gameOver.SetActive(true);
        FitMenuPanel(gameOverPanel);
        gameOverGroup.DOKill();
        gameOverGroup.alpha = 0f;
        gameOverGroup.DOFade(1f, 0.24f).SetEase(Ease.OutQuad).SetLink(gameOver).SetUpdate(true);
        gameOverPanel.DOKill();
        gameOverPanel.anchoredPosition = new Vector2(0f, -20f);
        gameOverPanel.DOAnchorPosY(0f, 0.28f).SetEase(Ease.OutCubic).SetLink(gameOver).SetUpdate(true);
        Shake();
    }

    void OnStoryContinuePressed()
    {
        HandleStoryEnterTap();
    }

    void OnStorySkipPressed()
    {
        SkipStory();
    }

    bool HostCanDriveStory()
    {
        var flow = GameFlow.Instance;
        bool host = flow != null && flow.IsServer;
        return host || storyBeat == StoryBeat.EpilogueStory || storyBeat == StoryBeat.EpilogueClose
            || storyBeat == StoryBeat.PrologueRoles;
    }

    void HandleStoryEnterTap()
    {
        if (storyClosing || !HostCanDriveStory())
            return;

        if (!storyTyped || PlayText.IsTyping(storyText))
        {
            storyTyped = true;
            PlayText.FinishTypewriter(storyText, storyFullText);
            RefreshStoryEnterHint();
            return;
        }

        if (storyShowSpeakers && storyLineIndex + 1 < storyBeats.Count)
        {
            int next = storyLineIndex + 1;
            while (next < storyBeats.Count - 1 && string.IsNullOrWhiteSpace(storyBeats[next].text))
            {
                ApplyStoryLine(storyBeats[next], resetText: false, animateCutscene: true);
                next++;
            }

            ShowStoryLine(next);
            return;
        }

        FinishCurrentStoryCard();
    }

    void FinishCurrentStoryCard()
    {
        if (storyBeat == StoryBeat.ActStory)
        {
            FinishIntroAndClose();
            return;
        }

        if (storyBeat == StoryBeat.PrologueRoles)
        {
            OpenPrologueRoles();
            return;
        }

        if (storyBeat == StoryBeat.EscapeBriefing)
        {
            ReleaseTaughtEscape();
            return;
        }

        if (storyBeat == StoryBeat.ActEnding)
        {
            FinishActEndingAndClose();
            return;
        }

        if (storyBeat == StoryBeat.EpilogueStory)
        {
            OpenEpilogueClose();
            return;
        }

        if (storyBeat == StoryBeat.EpilogueClose)
        {
            GameFlow.Instance?.ServerLeaveEnding();
            return;
        }

        FinishIntroAndClose();
    }

    void FinishActEndingAndClose()
    {
        var flow = GameFlow.Instance;
        if (flow != null)
        {
            if (flow.IsServer)
                flow.ServerFinishActCurtain();
            else
                flow.ContinueActCurtainRpc();
        }

        CloseStory();
        storyBeat = StoryBeat.None;
    }

    /// <summary>Host: skip dialogue. Prologue still opens the role guide; Esc does the same.</summary>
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

        if (storyBeat == StoryBeat.ActEnding)
        {
            FinishActEndingAndClose();
            return;
        }

        // Prologue: skip the scripted story, but keep the Past/Present/Future how-to.
        if (storyBeat == StoryBeat.PrologueRoles)
        {
            OpenPrologueRoles();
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
        var level = LevelDirector.Active != null ? LevelDirector.Active.level : null;
        Sprite fleeArt = level != null ? level.storyRolesImage : null;
        BeginStoryCard(
            "Run back",
            "The collapse starts above you and moves down.\n\nWhen you continue, run Present back to the entrance before it catches the party. Past can still hold a wreck open on the way. The number on screen is the time you have.",
            showRoles: false,
            background: fleeArt);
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

    /// <summary>LevelDirector calls this after open so the card is not missed if Update races IntroClear.</summary>
    public void RequestLevelStory(LevelDefinition level)
    {
        if (level == null || storyPlaying || storyClosing)
            return;
        if (string.IsNullOrWhiteSpace(StoryScripts.ForLevel(level)))
            return;

        var flow = GameFlow.Instance;
        if (flow != null && flow.IsSpawned && flow.IntroClear.Value)
            return;

        OpenStory(level);
    }

    void EnsureStoryGroup()
    {
        if (story == null)
            return;
        if (storyGroup == null)
            storyGroup = story.GetComponent<CanvasGroup>();
        if (storyGroup == null)
            storyGroup = story.AddComponent<CanvasGroup>();
    }

    void OpenStory(LevelDefinition level)
    {
        if (level == null || storyPlaying || storyClosing)
        {
            return;
        }

        bool prologue = IsPrologueLevel(level);
        // Acts: story only. Prologue: story first, then role how-to on Continue.
        storyBeat = prologue ? StoryBeat.PrologueRoles : StoryBeat.ActStory;
        SetLobbyHud(false);
        EnsurePlayableStoryTree();
        EnsureStoryGroup();

        BeginStoryCard(
            string.IsNullOrEmpty(level.displayName) ? StoryScripts.TitleShort : level.displayName,
            StoryScripts.ForLevel(level),
            showRoles: false,
            background: level != null ? level.storyImage : null,
            holly: level != null ? level.storyHolly : null,
            hollyTalk: level != null ? level.storyHollyTalk : null,
            dark: level != null && level.storyDark,
            cutscene: level != null ? level.storyCutscene : null,
            cutscenes: level != null ? level.storyCutscenes : null);
    }

    /// <summary>
    /// Authored StageMenus was ending up inactive under Hud, so Story never drew.
    /// Host the act card on its own overlay canvas instead.
    /// </summary>
    void EnsurePlayableStoryTree()
    {
        if (hudCanvas != null)
        {
            hudCanvas.enabled = true;
            if (!hudCanvas.gameObject.activeSelf)
                hudCanvas.gameObject.SetActive(true);
            var raycaster = hudCanvas.GetComponent<GraphicRaycaster>();
            if (raycaster != null)
                raycaster.enabled = true;

            var menus = hudCanvas.transform.Find("StageMenus");
            if (menus != null && !menus.gameObject.activeSelf)
                menus.gameObject.SetActive(true);
        }

        bool needsRebuild = story == null
            || storyOverlayCanvas == null
            || story.transform.parent != storyOverlayCanvas.transform
            || builtStoryLayoutVersion != StoryLayoutVersion;

        if (!needsRebuild)
        {
            if (!storyOverlayCanvas.gameObject.activeSelf)
                storyOverlayCanvas.gameObject.SetActive(true);
            storyOverlayCanvas.enabled = true;
            storyOverlayCanvas.sortingOrder = 32000;
            return;
        }

        // Hide the authored copy so it can't sit invisible under a disabled StageMenus.
        if (story != null)
        {
            if (story.transform.parent != null && story.transform.parent.name == "StageMenus")
                story.SetActive(false);
            else if (storyOverlayCanvas != null && story.transform.parent == storyOverlayCanvas.transform)
                Destroy(story);
        }

        ClearStoryWidgetRefs();
        var host = EnsureStoryOverlayCanvas();
        BuildStory(host.transform);
        Wire(storyButton, OnStoryContinuePressed);
        Wire(storySkipButton, OnStorySkipPressed);
        builtStoryLayoutVersion = StoryLayoutVersion;
        storyOverlayCanvas.enabled = true;
        storyOverlayCanvas.sortingOrder = 32000;
        storyOverlayCanvas.gameObject.SetActive(true);
    }

    Canvas EnsureStoryOverlayCanvas()
    {
        if (storyOverlayCanvas != null)
            return storyOverlayCanvas;

        var go = new GameObject("StoryOverlay");
        go.transform.SetParent(transform, false);
        storyOverlayCanvas = go.AddComponent<Canvas>();
        storyOverlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        storyOverlayCanvas.sortingOrder = 32000;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        go.AddComponent<GraphicRaycaster>();
        return storyOverlayCanvas;
    }

    void ClearStoryWidgetRefs()
    {
        story = null;
        storyGroup = null;
        storyCard = null;
        storyTitle = null;
        storyText = null;
        storyIllustration = null;
        storyHollyImage = null;
        storyCutsceneImage = null;
        storyCutsceneNext = null;
        storyDialoguePlate = null;
        storySpeakerLabel = null;
        storyEnterHint = null;
        storyHoldFill = null;
        storyRoles = null;
        storyButton = null;
        storyButtonGroup = null;
        storySkipButton = null;
        storySkipGroup = null;
        storyWait = null;
        skipHint = null;
    }

    public void ShowActEnding(LevelDefinition level)
    {
        if (level == null || storyPlaying || storyClosing)
            return;
        if (string.IsNullOrWhiteSpace(StoryScripts.EndingForLevel(level)))
            return;

        storyBeat = StoryBeat.ActEnding;
        SetLobbyHud(false);
        if (hudCanvas != null)
            hudCanvas.sortingOrder = 500;
        BeginStoryCard(
            string.IsNullOrEmpty(level.displayName) ? StoryScripts.TitleShort : level.displayName,
            StoryScripts.EndingForLevel(level),
            showRoles: false,
            background: level.storyImage,
            holly: level.storyHolly,
            hollyTalk: level.storyHollyTalk,
            dark: false,
            cutscene: level.storyCutscene,
            cutscenes: level.storyCutscenes);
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
        storyBeat = StoryBeat.ActStory; // next Enter finishes intro
        storyShowSpeakers = false;
        storyBeats.Clear();
        storyTyped = true;
        storyEnterHeld = 0f;
        storyFullText = string.IsNullOrEmpty(prologueBody) || prologueBody.Contains("Then continue")
            ? "Work together."
            : prologueBody;
        storyTitle.text = string.IsNullOrEmpty(prologueTitle) ? "Three Spirits" : prologueTitle;
        storyText.DOKill();
        storyText.text = storyFullText;
        storyText.maxVisibleCharacters = int.MaxValue;

        // Role how-to only — no flee tutorial banner on this card.
        SetStoryStage(null, null, null, dark: false);
        SetStoryCutsceneVisible(false, animate: false);
        LayoutStoryBody(showRoles: true, showImage: false);

        if (storyRoles != null)
        {
            storyRoles.gameObject.SetActive(true);
            ShowRoleGuides();
        }

        BuildStoryRoleCards(compact: false);
        if (storyButtonGroup != null)
            storyButtonGroup.alpha = 0f;
        ApplyStoryCardSize();
        RefreshStoryEnterHint();
        if (storyCard != null)
        {
            storyCard.DOKill();
            storyCard.localScale = new Vector3(1f, 0.04f, 1f);
            storyCard.DOScaleY(1f, 0.45f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(storyCard.gameObject);
        }

        PlayText.FadeRise(storyTitle, -12f, 0.35f);
        PlayText.FadeRise(storyText, -10f, 0.35f, 0.08f);
    }

    void TickStoryEnter(Keyboard keyboard)
    {
        if (keyboard == null)
            return;

        bool enterDown = keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed;
        bool enterPressed = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
        bool canDrive = HostCanDriveStory();

        if (enterPressed && canDrive)
        {
            // Reveal typed lines on press so dialogue isn't stuck invisible until key-up.
            if (!storyTyped || PlayText.IsTyping(storyText))
            {
                storyEnterTapPending = false;
                storyEnterHeld = 0f;
                HandleStoryEnterTap();
            }
            else
            {
                storyEnterTapPending = true;
            }
        }

        if (enterDown && canDrive)
        {
            storyEnterHeld += Time.unscaledDeltaTime;
            if (storyEnterHeld >= StoryHoldCancelTap)
                storyEnterTapPending = false;
            RefreshStoryEnterHint();
            if (storyBeat != StoryBeat.EpilogueClose && storyEnterHeld >= StorySkipHoldSeconds)
            {
                storyEnterHeld = 0f;
                storyEnterTapPending = false;
                SkipStory();
            }
            return;
        }

        if (storyEnterTapPending && canDrive)
        {
            storyEnterTapPending = false;
            HandleStoryEnterTap();
        }

        if (storyEnterHeld > 0f)
        {
            storyEnterHeld = 0f;
            RefreshStoryEnterHint();
        }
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

    void SetStoryIllustration(Sprite sprite, bool blackIfMissing = false)
    {
        SetStoryStage(sprite, storyStageHolly, storyStageCutscene, blackIfMissing || storyStageDark);
        SetStoryCutsceneVisible(false, animate: false);
    }

    /// <summary>
    /// Stage plate: background with Holly on top, unless dark (black, no Holly).
    /// Cutscene visibility is separate — faded over this stack via SetStoryCutsceneVisible.
    /// Background / Holly fade in when they appear and fade out when they leave.
    /// </summary>
    void SetStoryStage(Sprite background, Sprite holly, Sprite cutscene, bool dark, bool animate = true)
    {
        // Judge appear/disappear from what's actually on the images — BeginStory may
        // already have written the target fields before the first ApplyStoryLine.
        bool lookingDark = storyIllustration != null
            && storyIllustration.gameObject.activeSelf
            && storyIllustration.color.a > 0.9f
            && storyIllustration.color.r < 0.04f
            && storyIllustration.color.g < 0.04f
            && storyIllustration.color.b < 0.04f;
        bool hollyWasShown = storyHollyImage != null
            && storyHollyImage.gameObject.activeSelf
            && storyHollyImage.color.a > 0.05f;
        bool bgWasLit = storyIllustration != null
            && storyIllustration.gameObject.activeSelf
            && !lookingDark
            && storyIllustration.color.a > 0.05f;
        Sprite shownBg = bgWasLit ? storyIllustration.sprite : null;
        Sprite shownHolly = hollyWasShown ? storyHollyImage.sprite : null;

        storyStageBackground = background;
        // `holly` is the pose to show (idle or talk). Idle/talk assets stay in storyStageHolly / Talk.
        storyStageCutscene = cutscene;
        storyStageDark = dark;
        if (storyIllustration == null)
            return;

        var frame = storyIllustration.transform.parent as RectTransform;
        var artRoot = frame != null && frame.parent != null && frame.parent.name == "ArtSlot"
            ? frame.parent.gameObject
            : frame != null ? frame.gameObject : null;
        if (artRoot != null)
            artRoot.SetActive(true);

        bool sameBg = !dark && bgWasLit && (
            (background != null && shownBg == background) ||
            (background == null && shownBg == UiWhite() && !storyIllustration.preserveAspect));
        bool sameHolly = (holly == null && !hollyWasShown)
            || (holly != null && hollyWasShown && shownHolly == holly);
        // Same lit stage — don't restart fades every dialogue line.
        if (!dark && sameBg && sameHolly)
            return;

        if (dark)
        {
            FadeStoryLayerOut(storyHollyImage, animate && hollyWasShown);
            FadeStoryBackgroundToDark(animate && !lookingDark);
            return;
        }

        bool bgNeedsReveal = lookingDark || !bgWasLit || !sameBg;
        ApplyStoryBackground(background, animate && bgNeedsReveal);

        if (storyHollyImage == null)
            return;

        if (holly != null)
        {
            bool hollyNeedsReveal = !hollyWasShown || shownHolly != holly || lookingDark;
            FadeStoryLayerIn(storyHollyImage, holly, preserveAspect: true, animate && hollyNeedsReveal);
        }
        else if (hollyWasShown)
        {
            FadeStoryLayerOut(storyHollyImage, animate);
        }
    }

    void ApplyStoryBackground(Sprite background, bool animate)
    {
        if (storyIllustration == null)
            return;

        storyIllustration.DOKill();
        if (background != null)
        {
            storyIllustration.sprite = background;
            storyIllustration.preserveAspect = true;
            if (!animate)
            {
                storyIllustration.color = Color.white;
                return;
            }

            var start = Color.white;
            start.a = 0f;
            storyIllustration.color = start;
            storyIllustration.DOFade(1f, StoryStageFadeSeconds).SetEase(Ease.OutQuad)
                .SetUpdate(true).SetLink(storyIllustration.gameObject);
            return;
        }

        // Soft stage wash — not a “dark” cut unless author asked for one.
        storyIllustration.sprite = UiWhite();
        storyIllustration.preserveAspect = false;
        var wash = new Color(0.18f, 0.14f, 0.2f, animate ? 0f : 1f);
        storyIllustration.color = wash;
        if (animate)
        {
            storyIllustration.DOFade(1f, StoryStageFadeSeconds).SetEase(Ease.OutQuad)
                .SetUpdate(true).SetLink(storyIllustration.gameObject);
        }
    }

    void FadeStoryBackgroundToDark(bool animate)
    {
        if (storyIllustration == null)
            return;

        storyIllustration.DOKill();
        if (!animate)
        {
            storyIllustration.sprite = UiWhite();
            storyIllustration.preserveAspect = false;
            storyIllustration.color = Color.black;
            return;
        }

        // Multiply toward black, then swap to a solid black plate.
        storyIllustration.DOColor(Color.black, StoryStageFadeSeconds).SetEase(Ease.InQuad)
            .SetUpdate(true).SetLink(storyIllustration.gameObject)
            .OnComplete(() =>
            {
                if (storyIllustration == null || !storyStageDark)
                    return;
                storyIllustration.sprite = UiWhite();
                storyIllustration.preserveAspect = false;
                storyIllustration.color = Color.black;
            });
    }

    Sprite HollySpriteForSpeaker(StoryDialogue.Speaker speaker)
    {
        if (speaker == StoryDialogue.Speaker.Holly && storyStageHollyTalk != null)
            return storyStageHollyTalk;
        return storyStageHolly;
    }

    /// <summary>
    /// Holly on the right border: height stretches from the bottom up to the fill line.
    /// Right edge stays fixed — she never grows left when getting taller.
    /// </summary>
    void LayoutStoryHolly()
    {
        if (storyHollyImage == null)
            return;

        var rt = storyHollyImage.rectTransform;
        var parent = rt.parent as RectTransform;
        if (parent == null)
            return;

        Canvas.ForceUpdateCanvases();
        float parentH = parent.rect.height;
        if (parentH < 1f)
            parentH = 180f;

        float aspect = 0.55f;
        if (storyHollyImage.sprite != null)
        {
            var sr = storyHollyImage.sprite.rect;
            if (sr.height > 1f)
                aspect = sr.width / sr.height;
        }

        float h = parentH * StoryHollyHeightFill;
        float w = h * aspect;

        // Vertical stretch from bottom → fill: top moves up only. Right edge pinned.
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, StoryHollyHeightFill);
        rt.pivot = new Vector2(1f, 0f);
        rt.offsetMin = new Vector2(-(w + StoryHollyRightPad), 0f);
        rt.offsetMax = new Vector2(-StoryHollyRightPad, 0f);
        rt.localScale = Vector3.one;
        storyHollyImage.preserveAspect = true;
    }

    void FadeStoryLayerIn(Image image, Sprite sprite, bool preserveAspect, bool animate)
    {
        if (image == null || sprite == null)
            return;

        bool alreadyUp = image.gameObject.activeSelf && image.color.a > 0.05f;
        image.DOKill();
        image.sprite = sprite;
        image.preserveAspect = preserveAspect;
        image.gameObject.SetActive(true);
        if (image == storyHollyImage)
            LayoutStoryHolly();
        // Pose swaps (idle ↔ talk) snap; only fade when Holly first appears.
        if (!animate || alreadyUp)
        {
            image.color = Color.white;
            return;
        }

        var start = Color.white;
        start.a = 0f;
        image.color = start;
        image.DOFade(1f, StoryStageFadeSeconds).SetEase(Ease.OutQuad)
            .SetUpdate(true).SetLink(image.gameObject);
    }

    void FadeStoryLayerOut(Image image, bool animate)
    {
        if (image == null)
            return;

        image.DOKill();
        if (!image.gameObject.activeSelf || image.color.a < 0.05f)
        {
            var hidden = image.color;
            hidden.a = 0f;
            image.color = hidden;
            image.gameObject.SetActive(false);
            return;
        }

        if (!animate)
        {
            var hidden = image.color;
            hidden.a = 0f;
            image.color = hidden;
            image.gameObject.SetActive(false);
            return;
        }

        image.DOFade(0f, StoryStageFadeSeconds).SetEase(Ease.InQuad)
            .SetUpdate(true).SetLink(image.gameObject)
            .OnComplete(() =>
            {
                if (image == null)
                    return;
                image.gameObject.SetActive(false);
            });
    }

    Sprite TakeNextCutscene()
    {
        if (storyStageCutscenes == null || storyStageCutscenes.Length == 0)
            return storyStageCutscene;

        while (storyCutsceneIndex < storyStageCutscenes.Length && storyStageCutscenes[storyCutsceneIndex] == null)
            storyCutsceneIndex++;

        if (storyCutsceneIndex >= storyStageCutscenes.Length)
            return storyStageCutscenes[storyStageCutscenes.Length - 1];

        return storyStageCutscenes[storyCutsceneIndex++];
    }

    static void ClearCutsceneLayer(Image layer)
    {
        if (layer == null)
            return;
        layer.DOKill();
        var hidden = layer.color;
        hidden.a = 0f;
        layer.color = hidden;
        layer.gameObject.SetActive(false);
    }

    void SetStoryCutsceneVisible(bool visible, bool animate)
    {
        if (storyCutsceneImage == null)
            return;

        storyCutsceneImage.DOKill();
        if (storyCutsceneNext != null)
            storyCutsceneNext.DOKill();

        if (!visible || storyStageCutscene == null)
        {
            storyCutsceneVisible = false;
            ClearCutsceneLayer(storyCutsceneNext);
            if (!animate || !storyCutsceneImage.gameObject.activeSelf || storyCutsceneImage.color.a < 0.05f)
            {
                ClearCutsceneLayer(storyCutsceneImage);
                return;
            }

            storyCutsceneImage.DOFade(0f, 0.35f).SetEase(Ease.InQuad).SetLink(storyCutsceneImage.gameObject)
                .OnComplete(() => ClearCutsceneLayer(storyCutsceneImage));
            return;
        }

        bool baseCovering = storyCutsceneImage.gameObject.activeSelf
            && storyCutsceneImage.color.a > 0.95f
            && storyCutsceneImage.sprite != null;
        bool alreadyUp = baseCovering && storyCutsceneImage.sprite == storyStageCutscene;
        storyCutsceneVisible = true;

        if (alreadyUp)
        {
            ClearCutsceneLayer(storyCutsceneNext);
            storyCutsceneImage.color = Color.white;
            return;
        }

        if (!animate)
        {
            ClearCutsceneLayer(storyCutsceneNext);
            storyCutsceneImage.sprite = storyStageCutscene;
            storyCutsceneImage.preserveAspect = true;
            storyCutsceneImage.gameObject.SetActive(true);
            storyCutsceneImage.color = Color.white;
            return;
        }

        // Swap: keep the current cutscene opaque and fade the next one on top.
        if (baseCovering && storyCutsceneImage.sprite != storyStageCutscene && storyCutsceneNext != null)
        {
            var incoming = storyStageCutscene;
            storyCutsceneNext.sprite = incoming;
            storyCutsceneNext.preserveAspect = true;
            storyCutsceneNext.gameObject.SetActive(true);
            storyCutsceneNext.transform.SetAsLastSibling();
            var start = Color.white;
            start.a = 0f;
            storyCutsceneNext.color = start;
            storyCutsceneNext.DOFade(1f, 0.55f).SetEase(Ease.OutQuad).SetLink(storyCutsceneNext.gameObject)
                .OnComplete(() =>
                {
                    if (storyCutsceneImage == null)
                        return;
                    storyCutsceneImage.sprite = incoming;
                    storyCutsceneImage.preserveAspect = true;
                    storyCutsceneImage.gameObject.SetActive(true);
                    storyCutsceneImage.color = Color.white;
                    ClearCutsceneLayer(storyCutsceneNext);
                });
            return;
        }

        // First reveal — nothing covering yet, fade the base layer in.
        ClearCutsceneLayer(storyCutsceneNext);
        storyCutsceneImage.sprite = storyStageCutscene;
        storyCutsceneImage.preserveAspect = true;
        storyCutsceneImage.gameObject.SetActive(true);
        var fadeIn = Color.white;
        fadeIn.a = 0f;
        storyCutsceneImage.color = fadeIn;
        storyCutsceneImage.DOFade(1f, 0.55f).SetEase(Ease.OutQuad).SetLink(storyCutsceneImage.gameObject);
    }

    void LayoutStoryBody(bool showRoles, bool showImage)
    {
        if (storyText == null)
        {
            return;
        }

        if (storyIllustration != null)
        {
            var frame = storyIllustration.transform.parent;
            var artRoot = frame != null && frame.parent != null && frame.parent.name == "ArtSlot"
                ? frame.parent
                : frame;
            if (artRoot != null)
                artRoot.gameObject.SetActive(showImage);
        }

        if (storyDialoguePlate != null)
            storyDialoguePlate.gameObject.SetActive(!showRoles);
        if (storySpeakerLabel != null && showRoles)
            storySpeakerLabel.gameObject.SetActive(false);

        if (showRoles)
        {
            // Flee banner (optional) on top; three sprite cards centered below — not dialogue rules.
            storyText.alignment = TextAlignmentOptions.Center;
            if (storyDialoguePlate != null)
                storyDialoguePlate.gameObject.SetActive(false);
            if (storyHollyImage != null)
                storyHollyImage.gameObject.SetActive(false);

            if (showImage)
                LayoutFleeTutorialArt();

            storyText.rectTransform.anchorMin = new Vector2(0.1f, 0.03f);
            storyText.rectTransform.anchorMax = new Vector2(0.9f, 0.09f);
            storyText.rectTransform.offsetMin = Vector2.zero;
            storyText.rectTransform.offsetMax = Vector2.zero;
            if (storyRoles != null)
            {
                // Fill down to just above "Work together."
                storyRoles.anchorMin = new Vector2(0.02f, 0.11f);
                storyRoles.anchorMax = new Vector2(0.98f, showImage ? 0.68f : 0.92f);
                storyRoles.offsetMin = Vector2.zero;
                storyRoles.offsetMax = Vector2.zero;
            }
        }
        else
        {
            ApplyStoryArtAboveDialogueLayout();
            storyText.alignment = TextAlignmentOptions.TopLeft;
        }
    }

    /// <summary>Flee.png as a banner under the title — not the 16:9 story dialogue art slot.</summary>
    void LayoutFleeTutorialArt()
    {
        if (storyIllustration == null)
            return;

        var frame = storyIllustration.transform.parent as RectTransform;
        var artSlot = frame != null ? frame.parent as RectTransform : null;
        if (artSlot != null && artSlot.name == "ArtSlot")
        {
            artSlot.gameObject.SetActive(true);
            artSlot.anchorMin = new Vector2(0.18f, 0.70f);
            artSlot.anchorMax = new Vector2(0.82f, 0.90f);
            artSlot.offsetMin = Vector2.zero;
            artSlot.offsetMax = Vector2.zero;
        }

        if (frame != null)
        {
            if (frame.GetComponent<RectMask2D>() == null)
                frame.gameObject.AddComponent<RectMask2D>();
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.offsetMin = Vector2.zero;
            frame.offsetMax = Vector2.zero;
            frame.anchoredPosition = Vector2.zero;
            frame.localScale = Vector3.one;
            var fitter = frame.GetComponent<AspectRatioFitter>();
            if (fitter != null)
                fitter.enabled = false;
        }

        storyIllustration.preserveAspect = true;
        storyIllustration.color = Color.white;
        if (storyHollyImage != null)
            storyHollyImage.gameObject.SetActive(false);
        if (storyCutsceneImage != null)
            storyCutsceneImage.gameObject.SetActive(false);
        if (storyCutsceneNext != null)
            storyCutsceneNext.gameObject.SetActive(false);
    }

    /// <summary>16:9 art in the upper slot; dialogue plate strictly underneath (no overlap).</summary>
    void ApplyStoryArtAboveDialogueLayout()
    {
        if (storyIllustration != null)
        {
            var frame = storyIllustration.transform.parent as RectTransform;
            var artSlot = frame != null ? frame.parent as RectTransform : null;
            if (artSlot != null && artSlot.name == "ArtSlot")
            {
                artSlot.anchorMin = new Vector2(0.04f, 0.34f);
                artSlot.anchorMax = new Vector2(0.96f, 0.91f);
                artSlot.offsetMin = Vector2.zero;
                artSlot.offsetMax = Vector2.zero;
            }

            if (frame != null)
            {
                if (frame.GetComponent<RectMask2D>() == null)
                    frame.gameObject.AddComponent<RectMask2D>();
                frame.anchorMin = new Vector2(0.5f, 0.5f);
                frame.anchorMax = new Vector2(0.5f, 0.5f);
                frame.pivot = new Vector2(0.5f, 0.5f);
                frame.anchoredPosition = Vector2.zero;
                frame.localScale = Vector3.one;
                var fitter = frame.GetComponent<AspectRatioFitter>();
                if (fitter == null)
                    fitter = frame.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fitter.aspectRatio = StoryArtAspect;
            }

            if (storyIllustration != null)
                storyIllustration.preserveAspect = true;
            if (storyCutsceneImage != null)
                storyCutsceneImage.preserveAspect = true;
            LayoutStoryHolly();
        }

        if (storyTitle != null)
        {
            storyTitle.rectTransform.anchorMin = new Vector2(0.05f, 0.925f);
            storyTitle.rectTransform.anchorMax = new Vector2(0.95f, 0.985f);
            storyTitle.rectTransform.offsetMin = Vector2.zero;
            storyTitle.rectTransform.offsetMax = Vector2.zero;
        }

        if (storyDialoguePlate != null)
        {
            var plate = storyDialoguePlate.rectTransform;
            plate.anchorMin = new Vector2(0.05f, 0.07f);
            plate.anchorMax = new Vector2(0.95f, 0.32f);
            plate.offsetMin = Vector2.zero;
            plate.offsetMax = Vector2.zero;
            plate.SetAsLastSibling();
        }

        if (storySpeakerLabel != null)
        {
            storySpeakerLabel.rectTransform.anchorMin = new Vector2(0.07f, 0.275f);
            storySpeakerLabel.rectTransform.anchorMax = new Vector2(0.93f, 0.315f);
            storySpeakerLabel.rectTransform.offsetMin = Vector2.zero;
            storySpeakerLabel.rectTransform.offsetMax = Vector2.zero;
            storySpeakerLabel.rectTransform.SetAsLastSibling();
        }

        if (storyText != null)
        {
            storyText.rectTransform.anchorMin = new Vector2(0.07f, 0.085f);
            storyText.rectTransform.anchorMax = new Vector2(0.93f, 0.27f);
            storyText.rectTransform.offsetMin = Vector2.zero;
            storyText.rectTransform.offsetMax = Vector2.zero;
            storyText.rectTransform.SetAsLastSibling();
        }
    }

    void BeginStoryCard(
        string title,
        string body,
        bool showRoles,
        Sprite background = null,
        Sprite holly = null,
        Sprite hollyTalk = null,
        bool dark = false,
        Sprite cutscene = null,
        Sprite[] cutscenes = null)
    {
        EnsurePlayableStoryTree();
        if (story == null)
        {
            Debug.LogError("Stage.BeginStoryCard: story root is missing");
            return;
        }

        EnsureStoryGroup();
        EnsureStoryDialogueUi();
        EnsureStoryImageSprites();
        ApplyStageRegularFonts();
        SoundPlayer.PlayStory();
        SoundPlayer.EnterStoryMusic();
        storyPlaying = true;
        storyTyped = false;
        storyClosing = false;
        storyEnterHeld = 0f;
        storyShowSpeakers = !showRoles;
        storyBeats.Clear();
        storyStageBackground = background;
        storyStageHolly = holly;
        storyStageHollyTalk = hollyTalk != null ? hollyTalk : holly;
        storyStageCutscenes = cutscenes;
        storyCutsceneIndex = 0;
        if ((storyStageCutscenes == null || storyStageCutscenes.Length == 0) && cutscene != null)
            storyStageCutscenes = new[] { cutscene };
        storyStageCutscene = null;
        storyStageDark = dark;
        storyCutsceneVisible = false;

        // Acts open on their plate; prologue/epilogue wait for [Cutscene] cues.
        bool actPlate = !dark
            && (storyBeat == StoryBeat.ActStory || storyBeat == StoryBeat.ActEnding)
            && storyStageCutscenes != null
            && storyStageCutscenes.Length > 0;
        if (actPlate)
        {
            storyStageCutscene = TakeNextCutscene();
            storyCutsceneVisible = storyStageCutscene != null;
        }

        if (storyShowSpeakers)
        {
            storyBeats.AddRange(StoryDialogue.Parse(body));
            if (storyBeats.Count == 0)
                storyBeats.Add(new StoryDialogue.Beat { speaker = StoryDialogue.Speaker.Narrator, text = body ?? "" });
            // Apply lighting-only beats, then land on the first line that has words.
            storyLineIndex = 0;
            while (storyLineIndex < storyBeats.Count - 1
                   && string.IsNullOrWhiteSpace(storyBeats[storyLineIndex].text))
            {
                ApplyStoryLine(storyBeats[storyLineIndex], resetText: false, animateCutscene: false);
                storyLineIndex++;
            }

            ApplyStoryLine(storyBeats[storyLineIndex], resetText: true, animateCutscene: false);

            if (actPlate && storyStageCutscene != null && storyCutsceneImage != null)
            {
                ClearCutsceneLayer(storyCutsceneNext);
                storyCutsceneImage.DOKill();
                storyCutsceneImage.sprite = storyStageCutscene;
                storyCutsceneImage.preserveAspect = true;
                storyCutsceneImage.gameObject.SetActive(true);
                var clear = Color.white;
                clear.a = 0f;
                storyCutsceneImage.color = clear;
                storyCutsceneVisible = true;
            }
        }
        else
        {
            storyFullText = body ?? string.Empty;
            storyLineIndex = 0;
            if (showRoles)
            {
                SetStoryStage(null, null, null, dark: false);
                SetStoryCutsceneVisible(false, animate: false);
            }
            else
            {
                SetStoryStage(background, holly, cutscene, dark);
                if (cutscene != null && !dark)
                {
                    storyCutsceneVisible = true;
                    ClearCutsceneLayer(storyCutsceneNext);
                    if (storyCutsceneImage != null)
                    {
                        storyCutsceneImage.DOKill();
                        storyCutsceneImage.sprite = cutscene;
                        storyCutsceneImage.gameObject.SetActive(true);
                        var clear = Color.white;
                        clear.a = 0f;
                        storyCutsceneImage.color = clear;
                    }
                }
                else
                {
                    SetStoryCutsceneVisible(false, animate: false);
                }
            }
        }

        ForceStoryUiOnTop();
        story.SetActive(true);
        ApplyStoryCardSize();
        RestoreStoryGraphicAlphas();

        if (storyTitle != null)
            storyTitle.text = title;
        if (storyText != null && !storyShowSpeakers)
            storyText.text = string.Empty;

        if (storyButton != null)
        {
            storyButton.gameObject.SetActive(false);
            storyButton.interactable = false;
        }
        if (storyButtonGroup != null)
            storyButtonGroup.alpha = 0f;
        if (storySkipButton != null)
            storySkipButton.gameObject.SetActive(false);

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
                    Destroy(storyRoles.GetChild(i).gameObject);
            }
        }

        LayoutStoryBody(showRoles, showImage: !showRoles);
        EnsureStoryDialogueVisible();
        RefreshStoryEnterHint();
        ScreenSnow.SetVisible(transform, false);

        if (storyTitle != null)
        {
            var titleColor = storyTitle.color;
            titleColor.a = 0f;
            storyTitle.color = titleColor;
        }

        // Hold cutscene at alpha 0 until the card is up, then fade it over bg + Holly.
        bool fadeCutsceneIn = !showRoles && !dark && storyStageCutscene != null && storyCutsceneVisible;
        if (fadeCutsceneIn && storyCutsceneImage != null)
        {
            storyCutsceneImage.DOKill();
            var clear = storyCutsceneImage.color;
            clear.a = 0f;
            storyCutsceneImage.color = clear;
        }

        // Type while the curtain opens so lines aren't stuck blank if the reveal tween stalls.
        if (storyShowSpeakers)
            PlayStoryLineTypewriter();
        else if (storyText != null)
        {
            PlayText.Typewriter(storyText, storyFullText, () =>
            {
                storyTyped = true;
                RefreshStoryEnterHint();
            });
        }

        void AfterReveal()
        {
            LayoutStoryHolly();
            if (storyTitle != null)
                PlayText.FadeRise(storyTitle, -18f, 0.45f);
            if (fadeCutsceneIn)
                SetStoryCutsceneVisible(true, animate: true);
            if (storyShowSpeakers && storyLineIndex >= 0 && storyLineIndex < storyBeats.Count)
                PulseSpeakerFeel(storyBeats[storyLineIndex].speaker);
        }

        // Always start invisible, then fade the whole story UI in.
        if (storyGroup != null)
        {
            storyGroup.DOKill();
            storyGroup.alpha = 0f;
            storyGroup.blocksRaycasts = true;
            storyGroup.interactable = true;
        }

        if (storyCard != null)
        {
            storyCard.DOKill();
            storyCard.localScale = Vector3.one;
        }

        var reveal = PlayText.FadeInPanel(storyGroup, PlayText.CurtainSeconds);
        if (reveal != null)
            reveal.OnComplete(AfterReveal);
        else
        {
            if (storyGroup != null)
                storyGroup.alpha = 1f;
            AfterReveal();
        }
    }

    void ApplyStoryCardSize()
    {
        if (storyCard == null)
            return;
        // Stretch with margins so the whole playbill always fits the screen.
        storyCard.anchorMin = new Vector2(0.035f, 0.035f);
        storyCard.anchorMax = new Vector2(0.965f, 0.965f);
        storyCard.pivot = new Vector2(0.5f, 0.5f);
        storyCard.offsetMin = Vector2.zero;
        storyCard.offsetMax = Vector2.zero;
        storyCard.sizeDelta = Vector2.zero;
        storyCard.anchoredPosition = Vector2.zero;
    }

    /// <summary>Holly reacts lightly on her portrait; name and dialogue plate stay still.</summary>
    void PulseSpeakerFeel(StoryDialogue.Speaker speaker)
    {
        if (speaker != StoryDialogue.Speaker.Holly)
            return;

        if (storyHollyImage != null && storyHollyImage.gameObject.activeInHierarchy)
        {
            var holly = storyHollyImage.rectTransform;
            holly.DOKill(true);
            LayoutStoryHolly();
            holly.localScale = Vector3.one;
            // Punch height only — bottom pivot means she grows upward, not sideways.
            holly.DOPunchScale(new Vector3(0f, 0.04f, 0f), 0.28f, 4, 0.4f)
                .SetUpdate(true).SetLink(holly.gameObject);
        }
    }

    /// <summary>uGUI Image with a null sprite draws nothing — StageMenus saved them that way.</summary>
    void EnsureStoryImageSprites()
    {
        var white = UiWhite();
        if (story == null || white == null)
            return;

        var images = story.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            var image = images[i];
            if (image == null || image.sprite != null)
                continue;
            // Cutscene/holly stay sprite-driven; empty plate must still wash the screen.
            if (image == storyHollyImage || image == storyCutsceneImage || image == storyCutsceneNext)
                continue;
            image.sprite = white;
            image.type = Image.Type.Simple;
        }
    }

    void RestoreStoryGraphicAlphas()
    {
        if (story == null)
            return;

        var graphics = story.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            var g = graphics[i];
            // Stage art / cutscene alphas are driven by their own fades.
            if (g == null || g == storyCutsceneImage || g == storyCutsceneNext
                || g == storyIllustration || g == storyHollyImage)
                continue;
            var c = g.color;
            if (c.a >= 0.05f)
                continue;
            c.a = 1f;
            g.color = c;
        }
    }

    void ForceStoryUiOnTop()
    {
        if (storyOverlayCanvas != null)
        {
            storyOverlayCanvas.gameObject.SetActive(true);
            storyOverlayCanvas.enabled = true;
            storyOverlayCanvas.sortingOrder = 32000;
        }

        if (story != null)
        {
            // Walk parents — StageMenus was inactive in Play and hid the whole card.
            var t = story.transform;
            while (t != null)
            {
                if (!t.gameObject.activeSelf)
                    t.gameObject.SetActive(true);
                t = t.parent;
            }

            story.transform.SetAsLastSibling();
        }

        // Alpha is driven by RevealPanel — only ensure raycasts are armed.
        if (storyGroup != null)
        {
            storyGroup.blocksRaycasts = true;
            storyGroup.interactable = true;
        }

        if (curtain != null)
        {
            curtain.DOKill();
            curtain.alpha = 0f;
            curtain.blocksRaycasts = false;
        }
    }

    void EnsureStoryDialogueVisible()
    {
        if (storyText != null)
        {
            var c = storyText.color;
            c.a = 1f;
            storyText.color = c;
        }
        if (storySpeakerLabel != null)
        {
            var c = storySpeakerLabel.color;
            if (c.a < 0.05f)
                c.a = 1f;
            storySpeakerLabel.color = c;
        }
        if (storyDialoguePlate != null)
        {
            var c = storyDialoguePlate.color;
            if (c.a < 0.3f)
                c.a = 1f;
            storyDialoguePlate.color = c;
        }
    }

    void EnsureStoryDialogueUi()
    {
        if (storyCard == null)
            return;
        if (storyIllustration != null)
        {
            var frame = storyIllustration.transform.parent as RectTransform;
            if (frame != null)
            {
                if (storyCutsceneImage == null)
                {
                    var cutscene = UiFactory.Rect(frame, "Cutscene");
                    cutscene.anchorMin = Vector2.zero;
                    cutscene.anchorMax = Vector2.one;
                    cutscene.offsetMin = Vector2.zero;
                    cutscene.offsetMax = Vector2.zero;
                    storyCutsceneImage = cutscene.gameObject.AddComponent<Image>();
                    storyCutsceneImage.preserveAspect = true;
                    storyCutsceneImage.raycastTarget = false;
                    storyCutsceneImage.color = new Color(1f, 1f, 1f, 0f);
                    cutscene.gameObject.SetActive(false);
                }

                if (storyCutsceneNext == null)
                {
                    var cutsceneNext = UiFactory.Rect(frame, "CutsceneNext");
                    cutsceneNext.anchorMin = Vector2.zero;
                    cutsceneNext.anchorMax = Vector2.one;
                    cutsceneNext.offsetMin = Vector2.zero;
                    cutsceneNext.offsetMax = Vector2.zero;
                    storyCutsceneNext = cutsceneNext.gameObject.AddComponent<Image>();
                    storyCutsceneNext.preserveAspect = true;
                    storyCutsceneNext.raycastTarget = false;
                    storyCutsceneNext.color = new Color(1f, 1f, 1f, 0f);
                    cutsceneNext.gameObject.SetActive(false);
                }

                if (storyCutsceneImage != null)
                    storyCutsceneImage.transform.SetAsLastSibling();
                if (storyCutsceneNext != null)
                    storyCutsceneNext.transform.SetAsLastSibling();
            }
        }
        if (storyDialoguePlate == null)
        {
            var plate = UiFactory.Rect(storyCard, "DialoguePlate");
            plate.anchorMin = new Vector2(0.06f, 0.07f);
            plate.anchorMax = new Vector2(0.94f, 0.36f);
            plate.offsetMin = Vector2.zero;
            plate.offsetMax = Vector2.zero;
            storyDialoguePlate = plate.gameObject.AddComponent<Image>();
            storyDialoguePlate.raycastTarget = false;
            Tag(plate.gameObject, StageMenuTag.Kind.StoryDialoguePlate);
        }

        if (storyDialoguePlate != null)
            UiArt.DressContainer(storyDialoguePlate);
        if (storySpeakerLabel == null)
        {
            storySpeakerLabel = UiFactory.Label(storyCard, "", 22, TextAnchor.LowerLeft, Color.white);
            storySpeakerLabel.gameObject.name = "Speaker";
            storySpeakerLabel.fontStyle = FontStyles.Bold;
            storySpeakerLabel.rectTransform.anchorMin = new Vector2(0.08f, 0.31f);
            storySpeakerLabel.rectTransform.anchorMax = new Vector2(0.92f, 0.36f);
            storySpeakerLabel.rectTransform.offsetMin = Vector2.zero;
            storySpeakerLabel.rectTransform.offsetMax = Vector2.zero;
            Tag(storySpeakerLabel.gameObject, StageMenuTag.Kind.StorySpeaker);
        }
        if (storyEnterHint == null)
        {
            storyEnterHint = UiFactory.Label(storyCard, "Press Enter to continue", 20, TextAnchor.LowerRight,
                new Color(0.42f, 0.28f, 0.14f));
            storyEnterHint.rectTransform.anchorMin = new Vector2(1f, 0f);
            storyEnterHint.rectTransform.anchorMax = new Vector2(1f, 0f);
            storyEnterHint.rectTransform.pivot = new Vector2(1f, 0f);
            storyEnterHint.rectTransform.anchoredPosition = new Vector2(-28f, 18f);
            storyEnterHint.rectTransform.sizeDelta = new Vector2(320f, 28f);
            Tag(storyEnterHint.gameObject, StageMenuTag.Kind.StoryEnterHint);
        }
        else
        {
            storyEnterHint.color = new Color(0.42f, 0.28f, 0.14f);
            storyEnterHint.fontSize = 20;
        }
        if (storyHoldFill == null)
        {
            var holdBg = UiFactory.Rect(storyCard, "HoldMeter");
            holdBg.anchorMin = new Vector2(1f, 0f);
            holdBg.anchorMax = new Vector2(1f, 0f);
            holdBg.pivot = new Vector2(1f, 0f);
            holdBg.anchoredPosition = new Vector2(-28f, 48f);
            holdBg.sizeDelta = new Vector2(160f, 6f);
            var holdBgImage = holdBg.gameObject.AddComponent<Image>();
            holdBgImage.color = new Color(0.2f, 0.18f, 0.16f, 0.85f);
            holdBgImage.raycastTarget = false;
            var holdFill = UiFactory.Rect(holdBg, "Fill");
            holdFill.anchorMin = Vector2.zero;
            holdFill.anchorMax = new Vector2(0f, 1f);
            holdFill.pivot = new Vector2(0f, 0.5f);
            holdFill.offsetMin = Vector2.zero;
            holdFill.offsetMax = Vector2.zero;
            storyHoldFill = holdFill.gameObject.AddComponent<Image>();
            storyHoldFill.color = new Color(1f, 0.86f, 0.55f, 0.95f);
            storyHoldFill.raycastTarget = false;
            holdBg.gameObject.SetActive(false);
            Tag(holdFill.gameObject, StageMenuTag.Kind.StoryHoldMeter);
        }
    }

    void ApplyStoryLine(StoryDialogue.Beat beat, bool resetText, bool animateCutscene = true)
    {
        storyFullText = beat.text ?? string.Empty;
        if (storyDialoguePlate != null)
        {
            storyDialoguePlate.gameObject.SetActive(true);
            storyDialoguePlate.color = StoryDialogue.PanelColor(beat.speaker);
        }

        // Narrator: plate + text only — no speaker title.
        if (storySpeakerLabel != null)
        {
            bool named = beat.speaker != StoryDialogue.Speaker.Narrator;
            storySpeakerLabel.gameObject.SetActive(named);
            if (named)
            {
                storySpeakerLabel.text = StoryDialogue.DisplayName(beat.speaker);
                storySpeakerLabel.color = StoryDialogue.LabelColor(beat.speaker);
            }
        }

        if (storyText != null)
            storyText.color = StoryDialogue.BodyColor(beat.speaker);

        bool dark = beat.darkScreen ?? storyStageDark;
        bool showCut = storyCutsceneVisible && !dark;
        if (beat.showCutscene == true)
        {
            storyStageCutscene = TakeNextCutscene();
            showCut = storyStageCutscene != null && !dark;
        }
        else if (beat.showCutscene == false || beat.darkScreen == true)
        {
            showCut = false;
        }

        Sprite hollyPose = HollySpriteForSpeaker(beat.speaker);
        SetStoryStage(storyStageBackground, hollyPose, storyStageCutscene, dark, animate: animateCutscene);
        if (dark)
        {
            // Cutscene drops with the stage when lights go out.
            SetStoryCutsceneVisible(false, animate: animateCutscene && storyCutsceneVisible);
        }
        else if (showCut && storyStageCutscene != null)
        {
            if (animateCutscene)
                SetStoryCutsceneVisible(true, animate: true);
            else
            {
                // Prepare for a deferred fade after the card opens.
                storyCutsceneVisible = true;
                ClearCutsceneLayer(storyCutsceneNext);
                if (storyCutsceneImage != null)
                {
                    storyCutsceneImage.DOKill();
                    storyCutsceneImage.sprite = storyStageCutscene;
                    storyCutsceneImage.gameObject.SetActive(true);
                    var clear = Color.white;
                    clear.a = 0f;
                    storyCutsceneImage.color = clear;
                }
            }
        }
        else if (animateCutscene)
        {
            SetStoryCutsceneVisible(false, animate: storyCutsceneVisible);
        }
        else if (!showCut)
        {
            SetStoryCutsceneVisible(false, animate: false);
        }

        EnsureStoryDialogueVisible();
        if (resetText && storyText != null)
        {
            storyText.DOKill();
            storyText.text = string.Empty;
            storyText.maxVisibleCharacters = 0;
        }
    }

    void ShowStoryLine(int index)
    {
        if (index < 0 || index >= storyBeats.Count)
            return;
        storyLineIndex = index;
        storyTyped = false;
        storyEnterHeld = 0f;
        ApplyStoryLine(storyBeats[index], resetText: true);
        PulseSpeakerFeel(storyBeats[index].speaker);
        PlayStoryLineTypewriter();
        RefreshStoryEnterHint();
    }

    void PlayStoryLineTypewriter()
    {
        PlayText.Typewriter(storyText, storyFullText, () =>
        {
            storyTyped = true;
            RefreshStoryEnterHint();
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

    void BuildStoryRoleCards(bool compact = false)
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
            "Hold F or left click · Right-click ping",
            compact);
        BuildOneStoryRole(
            1,
            "PRESENT",
            RoleId.Accent(RoleId.Present),
            "You walk the living world.",
            "Move the team. Stop one step past an item for Future. Stay off a red X until Future sets it off.",
            "WASD · E · Right-click ping",
            compact);
        BuildOneStoryRole(
            2,
            "FUTURE",
            RoleId.Accent(RoleId.Future),
            "You see what will fall.",
            "Share the clue. Right-click a danger to set it off. Past can move what falls. Keep Present off it.",
            "Q / left click · Right-click a danger",
            compact);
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

    void BuildOneStoryRole(int slot, string name, Color accent, string line, string highlight, string controls, bool compact = false)
    {
        byte role = name == "PAST" ? RoleId.Past : name == "FUTURE" ? RoleId.Future : RoleId.Present;
        var card = UiFactory.Rect(storyRoles, name);
        // Three columns filling the roles strip.
        float minX = 0.015f + slot * 0.33f;
        card.anchorMin = new Vector2(minX, 0.02f);
        card.anchorMax = new Vector2(minX + 0.32f, 0.98f);
        card.offsetMin = Vector2.zero;
        card.offsetMax = Vector2.zero;

        var cardImage = card.gameObject.AddComponent<Image>();
        cardImage.sprite = UiWhite();
        cardImage.color = new Color(0.16f, 0.13f, 0.18f, compact ? 0.92f : 1f);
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

        // Stack top→bottom with no overlap: sprite → name → tagline → how-to → controls.
        if (!compact)
        {
            var portrait = UiFactory.Rect(card, "Sprite");
            portrait.anchorMin = new Vector2(0.18f, 0.78f);
            portrait.anchorMax = new Vector2(0.82f, 0.97f);
            portrait.offsetMin = Vector2.zero;
            portrait.offsetMax = Vector2.zero;
            var portraitImage = portrait.gameObject.AddComponent<Image>();
            portraitImage.preserveAspect = true;
            portraitImage.raycastTarget = false;
            var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
            portraitImage.sprite = catalog != null ? catalog.ForRole(role) : null;
            portraitImage.color = Color.white;
        }

        var title = UiFactory.Label(card, name, compact ? 22 : 28, TextAnchor.MiddleCenter, accent);
        title.rectTransform.anchorMin = new Vector2(0.06f, compact ? 0.72f : 0.68f);
        title.rectTransform.anchorMax = new Vector2(0.94f, compact ? 0.98f : 0.76f);
        title.rectTransform.offsetMin = Vector2.zero;
        title.rectTransform.offsetMax = Vector2.zero;

        var body = UiFactory.Label(card, compact ? highlight : line, compact ? 15 : 18, TextAnchor.MiddleCenter, new Color(0.92f, 0.9f, 0.86f));
        body.rectTransform.anchorMin = new Vector2(0.06f, compact ? 0.28f : 0.58f);
        body.rectTransform.anchorMax = new Vector2(0.94f, compact ? 0.70f : 0.66f);
        body.rectTransform.offsetMin = Vector2.zero;
        body.rectTransform.offsetMax = Vector2.zero;
        body.textWrappingMode = TextWrappingModes.Normal;
        body.overflowMode = TextOverflowModes.Ellipsis;

        TMP_Text key = null;
        if (!compact)
        {
            key = UiFactory.Label(card, highlight, 17, TextAnchor.UpperCenter, Color.white);
            key.fontStyle = FontStyles.Bold;
            key.rectTransform.anchorMin = new Vector2(0.07f, 0.18f);
            key.rectTransform.anchorMax = new Vector2(0.93f, 0.56f);
            key.rectTransform.offsetMin = Vector2.zero;
            key.rectTransform.offsetMax = Vector2.zero;
            key.textWrappingMode = TextWrappingModes.Normal;
            key.overflowMode = TextOverflowModes.Ellipsis;
        }

        var ctrl = UiFactory.Label(card, controls, compact ? 14 : 16, TextAnchor.MiddleCenter, accent);
        ctrl.rectTransform.anchorMin = new Vector2(0.06f, 0.03f);
        ctrl.rectTransform.anchorMax = new Vector2(0.94f, compact ? 0.26f : 0.15f);
        ctrl.rectTransform.offsetMin = Vector2.zero;
        ctrl.rectTransform.offsetMax = Vector2.zero;
        ctrl.textWrappingMode = TextWrappingModes.Normal;
        ctrl.overflowMode = TextOverflowModes.Ellipsis;

        PlayText.FadeRise(title, -12f, 0.35f, 0.08f * slot);
        PlayText.FadeRise(body, -10f, 0.35f, 0.1f + 0.08f * slot);
        if (key != null)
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
        storyEnterHeld = 0f;
        storyBeats.Clear();
        storyShowSpeakers = false;
        storyGroup.DOKill();
        storyGroup.blocksRaycasts = false;
        storyGroup.interactable = false;
        SoundPlayer.LeaveStoryMusic();
        ScreenSnow.SyncFromStage(this);
        ScreenSnow.SetVisible(transform, true);
        if (hudCanvas != null && LevelDirector.Active != null)
            hudCanvas.sortingOrder = 200;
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
        RefreshStoryEnterHint();
    }

    void RefreshStoryEnterHint()
    {
        bool canDrive = HostCanDriveStory();
        if (storyButton != null)
            storyButton.gameObject.SetActive(false);
        if (storySkipButton != null)
            storySkipButton.gameObject.SetActive(false);
        if (skipHint != null)
            skipHint.gameObject.SetActive(false);

        if (storyWait != null)
        {
            storyWait.gameObject.SetActive(!canDrive);
            if (!canDrive)
                storyWait.text = "Waiting for the host";
        }

        if (storyEnterHint != null)
        {
            storyEnterHint.gameObject.SetActive(canDrive);
            if (canDrive)
            {
                bool typing = !storyTyped || PlayText.IsTyping(storyText);
                if (storyEnterHeld > 0.12f)
                    storyEnterHint.text = "Hold Enter to skip";
                else if (typing)
                    storyEnterHint.text = "Enter · show all";
                else if (storyBeat == StoryBeat.EpilogueClose)
                    storyEnterHint.text = "Press Enter · back to room";
                else if (storyBeat == StoryBeat.EscapeBriefing)
                    storyEnterHint.text = "Press Enter · run";
                else
                    storyEnterHint.text = "Press Enter to continue";
            }
        }

        UpdateStoryHoldMeter(canDrive);
        Canvas.ForceUpdateCanvases();
        WarmPointer();
    }

    void UpdateStoryHoldMeter(bool canDrive)
    {
        if (storyHoldFill == null)
            return;
        var meter = storyHoldFill.transform.parent as RectTransform;
        float t = canDrive ? Mathf.Clamp01(storyEnterHeld / StorySkipHoldSeconds) : 0f;
        if (meter != null)
            meter.gameObject.SetActive(canDrive && storyEnterHeld > 0.12f);
        var fill = storyHoldFill.rectTransform;
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(t, 1f);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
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
        RefreshStoryEnterHint();
    }

    void Update()
    {
        var flow = GameFlow.Instance;
        var level = LevelDirector.Active;
        bool hasStory = level != null && level.level != null
            && !string.IsNullOrWhiteSpace(StoryScripts.ForLevel(level.level));
        bool showStory = flow != null && flow.IsSpawned && hasStory && !flow.IntroClear.Value;
        if (showStory && !storyPlaying && !storyClosing)
        {
            // Authored menus can leave Story active at alpha 0 and block OpenStory forever.
            if (story != null && story.activeSelf && (storyGroup == null || storyGroup.alpha < 0.05f)
                && !storyPlaying)
            {
                story.SetActive(false);
            }

            if (story == null || !story.activeSelf)
                OpenStory(level.level);
        }
        else if (storyPlaying || (story != null && story.activeSelf))
        {
            // Only dismiss when intro was cleared (Continue/Skip). Do NOT close just because
            // LevelDirector.Active is missing for a frame — that killed the reveal at alpha 0
            // right after PlayStory SFX, leaving the board with no card.
            bool introDone = flow != null && flow.IsSpawned && flow.IntroClear.Value;
            bool keepEnding = storyBeat == StoryBeat.EscapeBriefing
                || storyBeat == StoryBeat.ActEnding
                || (flow != null && flow.IsSpawned && flow.RolesLocked.Value && flow.Ended.Value
                    && (storyBeat == StoryBeat.EpilogueStory || storyBeat == StoryBeat.EpilogueClose));
            if (introDone && !storyClosing && !keepEnding)
            {
                CloseStory();
                storyBeat = StoryBeat.None;
            }
        }

        if (storyBeat == StoryBeat.EscapeBriefing && flow != null && flow.IsSpawned && flow.CollapseStart.Value >= 0f)
        {
            CloseStory();
            storyBeat = StoryBeat.None;
        }

        var keyboard = Keyboard.current;
        if ((storyPlaying || (story != null && story.activeSelf)) && !storyClosing)
        {
            TickStoryEnter(keyboard);
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                SkipStory();
        }
        else
        {
            storyEnterHeld = 0f;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (SettingsMenu.IsOpen)
                {
                    // SettingsMenu consumes Esc itself.
                }
                else if (pauseOpen)
                {
                    if (helpOpen)
                        CloseHelp();
                    else
                        ClosePause();
                    SoundPlayer.PlayUi();
                }
                else if (CanOpenPause())
                {
                    OpenPause();
                    if (pauseOpen)
                        SoundPlayer.PlayUi();
                }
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
        if (taskRoot != null && flowNow != null)
            taskRoot.gameObject.SetActive(intro && !escape && !flowNow.HasFailed && !flowNow.Ended.Value);
        bool running = flowNow != null && escape && levelNow != null && !flowNow.HasFailed && !flowNow.Ended.Value;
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
            if (hint != null)
                hint.gameObject.SetActive(false);
            if (soloHint != null)
                soloHint.gameObject.SetActive(false);
            SetRoleBadgeVisible(false);
            RefreshPanePrompts(levelNow, intro);
        }
        else
        {
            if (soloHint != null)
                soloHint.gameObject.SetActive(false);
            string tip = ControlHint();
            bool on = !string.IsNullOrEmpty(tip);
            if (hint != null)
            {
                hint.gameObject.SetActive(on);
                if (on)
                    hint.text = tip;
            }

            try
            {
                RefreshLocalRoleBadge(role, intro && !running);
            }
            catch (System.Exception)
            {
                // Badge is cosmetic — never block story / HUD refresh.
            }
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

        if (splitBuilt && want != SplitKind.None)
            ApplySplitCameraRects();

        if (splitLabels != null)
        {
            bool hideForStory = storyPlaying || (story != null && story.activeSelf) || storyClosing;
            splitLabels.SetActive(want != SplitKind.None && !hideForStory);
        }
    }

    void ApplySplitCameraRects()
    {
        if (!splitBuilt || cam == null)
            return;

        if (splitKind == SplitKind.Solo3)
        {
            if (camPast != null)
                camPast.rect = new Rect(0f, 0f, 0.325f, 1f);
            cam.rect = new Rect(0.3375f, 0f, 0.325f, 1f);
            if (camFuture != null)
                camFuture.rect = new Rect(0.675f, 0f, 0.325f, 1f);
            return;
        }

        if (splitKind == SplitKind.Duo2)
        {
            if (camPast != null)
                camPast.rect = new Rect(0f, 0f, 0.495f, 1f);
            if (camFuture != null)
                camFuture.rect = new Rect(0.505f, 0f, 0.495f, 1f);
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
        ScreenSnow.SyncFromStage(this);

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
        ScreenSnow.SyncFromStage(this);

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
        ScreenSnow.ExcludeFrom(camera);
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
        ScreenSnow.SyncFromStage(this);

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

        Transform hud = null;
        if (hudCanvas != null)
            hud = hudCanvas.transform;
        else if (hint != null && hint.canvas != null)
            hud = hint.canvas.transform;
        if (hud == null)
            hud = transform;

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
        if (hudCanvas != null && !hudCanvas.enabled)
        {
            SetRoleBadgeVisible(false);
            return;
        }

        EnsureLocalRoleBadge();
        if (roleBadgeRoot == null)
            return;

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

        if (roleBadgeLabel == null || roleBadgePlate == null || roleBadgeIcon == null)
            return;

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

    float TaskWidth()
    {
        var camera = PingCamera;
        float pixels = camera != null ? camera.pixelWidth : Screen.width;
        float pane = pixels / Mathf.Max(0.01f, hudCanvas.scaleFactor);
        return Mathf.Round(Mathf.Min(Mathf.Clamp(pane * 0.68f, 260f, 448f), Mathf.Max(1f, pane - 32f)));
    }

    void LateUpdate()
    {
        if (pauseOpen)
            FitMenuPanel(pausePanel);
        if (helpOpen)
            FitMenuPanel(helpPanel);
        if (gameOver != null && gameOver.activeSelf)
            FitMenuPanel(gameOverPanel);

        var camera = PingCamera;
        if (taskCard == null || !taskRoot.gameObject.activeInHierarchy || camera == null)
            return;

        if (TaskWidth() != taskCardWidth)
        {
            RebuildTasks();
            if (taskCard == null)
                return;
        }

        // Screen-space overlay corners include the wrapped clue and its optional picture.
        taskCard.GetWorldCorners(taskCorners);
        var rect = Rect.MinMaxRect(taskCorners[0].x, taskCorners[0].y, taskCorners[2].x, taskCorners[2].y);
        bool hide = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
        bool covered = Mouse.current != null && rect.Contains(Mouse.current.position.ReadValue());
        covered = covered || (lastLevel != null && lastLevel.FutureCardObscuresPiece(camera, rect));
        UpdateTaskVisibility(hide, covered, Time.unscaledTime, Time.unscaledDeltaTime);
    }

    void UpdateTaskVisibility(bool hide, bool covered, float now, float delta)
    {
        if (hide)
        {
            taskVisibility.alpha = 0f;
            taskFadeUntil = 0f;
            taskFadeReadyAt = now + 2f;
            return;
        }

        // Fade once per overlap. A parked pointer or stationary prop must not renew the fade.
        if (covered)
        {
            if (now >= taskFadeReadyAt)
                taskFadeUntil = now + 1.25f;
            taskFadeReadyAt = Mathf.Max(taskFadeReadyAt, now + 0.4f);
        }
        else
        {
            taskFadeUntil = Mathf.Min(taskFadeUntil, taskFadeReadyAt);
        }

        float target = now < taskFadeUntil ? 0.15f : 1f;
        taskVisibility.alpha = Mathf.MoveTowards(taskVisibility.alpha, target, delta / 0.15f);
    }

    void RebuildTasks()
    {
        taskCard = null;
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
        float width = taskCardWidth = TaskWidth();
        float left = hasPicture ? 88f : 20f;
        float height = WrappedHeight(line, 24, width - left - 20f);
        var card = UiFactory.Rect(taskRoot, "CurrentTask");
        taskCard = card;
        taskVisibility.alpha = 1f;
        taskFadeUntil = 0f;
        taskFadeReadyAt = Time.unscaledTime + 2f;
        card.anchorMin = card.anchorMax = card.pivot = Vector2.one;
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(width, 62f + Mathf.Max(hasPicture ? 62f : 34f, height));
        var background = card.gameObject.AddComponent<Image>();
        background.color = new Color(0.1f, 0.08f, 0.15f, 0.95f);
        background.raycastTarget = false;

        var heading = UiFactory.Label(card, carryClue ? "In hand" : "Current task", 18,
            TextAnchor.UpperLeft, new Color(0.82f, 0.71f, 1f));
        bool compact = width - left - 20f < 280f;
        PlaceWrapped(heading, left, -12f, width - left - (compact ? 20f : 165f), 25f);
        heading.raycastTarget = false;

        var hideHint = UiFactory.Label(card, "Hold Tab to hide", 16,
            TextAnchor.UpperRight, new Color(0.82f, 0.79f, 0.9f));
        if (compact)
            card.sizeDelta += Vector2.up * 22f;
        PlaceWrapped(hideHint, width - 165f, compact ? 28f - card.sizeDelta.y : -14f, 145f, 22f);
        hideHint.enableAutoSizing = true;
        hideHint.fontSizeMin = 12f;
        hideHint.fontSizeMax = 16f;
        hideHint.textWrappingMode = TextWrappingModes.NoWrap;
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
        return TryLocalPing(out world, out _);
    }

    /// <summary>Ping aim + which spirit owns the pane under the cursor (same camera hit).</summary>
    public bool TryLocalPing(out Vector3 world, out byte role)
    {
        world = default;
        role = RoleId.None;
        if (Mouse.current == null)
            return false;

        // Split: bind role to the pane camera that actually contains the cursor.
        // Check Future before Present so a clobbered full-screen Present rect cannot steal the right pane.
        if (splitBuilt)
        {
            if (TryCameraPointerWorld(camPast, out world))
            {
                role = RoleId.Past;
                return true;
            }

            if (TryCameraPointerWorld(camFuture, out world))
            {
                role = RoleId.Future;
                return true;
            }

            if (cam != null && cam.enabled && TryCameraPointerWorld(cam, out world))
            {
                role = RoleId.Present;
                return true;
            }

            return false;
        }

        if (SoloPlay.LocalControls(RoleId.Past) && !SoloPlay.LocalControls(RoleId.Present)
            && !SoloPlay.LocalControls(RoleId.Future))
        {
            if (!TryPastPointerWorld(out world))
                return false;
            role = RoleId.Past;
            return true;
        }

        if (SoloPlay.LocalControls(RoleId.Future) && !SoloPlay.LocalControls(RoleId.Present))
        {
            if (!TryFuturePointerWorld(out world))
                return false;
            role = RoleId.Future;
            return true;
        }

        if (!TryPresentPointerWorld(out world))
            return false;
        role = RoleId.Present;
        return true;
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

            if (state.until > 0f && (state.flags & PieceFlags.Open) != 0)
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
        // Inter-scene curtain lives on SceneFade so it survives the unload.
        SceneFade.In();
        if (curtain == null)
        {
            return;
        }

        curtain.DOKill();
        curtain.alpha = 0f;
        curtain.blocksRaycasts = false;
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
        if (Mouse.current == null || cam == null || !cam.enabled || !SoloPlay.SplitActive || !SoloPlay.Active)
        {
            return false;
        }

        // Past/Future panes win when the Present rect was accidentally widened.
        if (PointerOverPastPane() || PointerOverFuturePane())
            return false;

        return cam.pixelRect.Contains(Mouse.current.position.ReadValue());
    }

    public byte ResolvePingRole(byte fallback)
    {
        if (TryLocalPing(out _, out byte role) && role != RoleId.None)
            return role;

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

    public void ShowEnding(LevelDefinition level)
    {
        if (storyPlaying || storyBeat == StoryBeat.EpilogueStory || storyBeat == StoryBeat.EpilogueClose)
        {
            return;
        }

        storyBeat = StoryBeat.EpilogueStory;
        SetLobbyHud(false);
        if (hudCanvas != null)
            hudCanvas.sortingOrder = 500;
        string title = level != null && !string.IsNullOrEmpty(level.displayName)
            ? level.displayName
            : "Epilogue";
        string epilogue = level != null && !string.IsNullOrWhiteSpace(level.endingStory)
            ? level.endingStory
            : (endingText != null && !string.IsNullOrWhiteSpace(endingText.text) ? endingText.text : EpilogueCopy);
        Sprite epilogueCut = level != null && level.endingCutscene != null
            ? level.endingCutscene
            : (level != null ? level.storyCutscene : null);
        Sprite[] epilogueCuts = level != null && level.endingCutscene != null
            ? new[] { level.endingCutscene }
            : (level != null ? level.storyCutscenes : null);
        BeginStoryCard(
            title,
            epilogue,
            showRoles: false,
            background: level != null ? level.storyImage : null,
            holly: level != null ? level.storyHolly : null,
            hollyTalk: level != null ? level.storyHollyTalk : null,
            dark: false,
            cutscene: epilogueCut,
            cutscenes: epilogueCuts);
    }

    void OpenEpilogueClose()
    {
        SoundPlayer.PlayStory();
        storyBeat = StoryBeat.EpilogueClose;
        storyShowSpeakers = true;
        storyBeats.Clear();
        storyBeats.AddRange(StoryDialogue.Parse(
            "Narrator: The Christmas Flee is over.\n\nYou made it back.\nFeathers and souls — Christmas is saved."));
        storyLineIndex = 0;
        storyTyped = false;
        storyEnterHeld = 0f;
        storyTitle.text = "Curtain";
        ApplyStoryLine(storyBeats[0], resetText: true);
        if (storyRoles != null)
            storyRoles.gameObject.SetActive(false);
        if (storyButton != null)
        {
            storyButton.gameObject.SetActive(false);
            storyButton.interactable = false;
        }
        if (storyButtonGroup != null)
            storyButtonGroup.alpha = 0f;
        LayoutStoryBody(showRoles: false, showImage: true);
        SetStoryStage(storyStageBackground, storyStageHolly, null, dark: true);
        SetStoryCutsceneVisible(false, animate: false);
        RefreshStoryEnterHint();
        PlayStoryLineTypewriter();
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


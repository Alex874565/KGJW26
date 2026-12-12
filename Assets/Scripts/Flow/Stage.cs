using DG.Tweening;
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

    Camera cam;
    Camera camPast;
    Camera camFuture;
    readonly Vector3[] followVelocities = new Vector3[3];
    bool splitBuilt;
    enum SplitKind
    {
        None,
        Solo3,
        Duo2
    }

    SplitKind splitKind;
    CanvasGroup curtain;
    ulong drawnTasks = ulong.MaxValue;
    byte drawnRole = 255;
    bool drawnIntro;
    bool drawnSolo;
    RectTransform collapseBar;
    GameObject ending;
    CanvasGroup endingGroup;
    Text endingText;
    GameObject gameOver;
    CanvasGroup gameOverGroup;
    Text gameOverTitle;
    Button gameOverRetry;
    Button gameOverLeave;
    byte shownFailKind;
    GameObject story;
    CanvasGroup storyGroup;
    RectTransform storyCard;
    Text storyTitle;
    Text storyText;
    RectTransform storyRoles;
    Button storyButton;
    CanvasGroup storyButtonGroup;
    Button storySkipButton;
    CanvasGroup storySkipGroup;
    Text storyWait;
    string storyFullText = string.Empty;
    bool storyPlaying;
    bool storyTyped;
    bool storyClosing;
    enum StoryBeat
    {
        None,
        ActStory,
        PrologueRoles,
        EpilogueStory,
        EpilogueClose
    }

    StoryBeat storyBeat;
    RectTransform taskRoot;
    bool tasksExpanded;
    Text hint;
    Text soloHint;
    GameObject ping;
    GameObject splitLabels;
    Text pastPanePrompt;
    Text presentPanePrompt;
    Text futurePanePrompt;
    RectTransform pastBarsRoot;
    Image pastWindFill;
    Image pastHoldFill;
    Text pastWindLabel;
    Text pastHoldLabel;
    Canvas hudCanvas;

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
        cam.orthographicSize = 5.6f;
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

        collapseBar = UiFactory.Rect(canvasObject.transform, "Collapse");
        var collapseImage = collapseBar.gameObject.AddComponent<Image>();
        collapseImage.color = new Color(0.02f, 0.02f, 0.03f, 0.82f);
        collapseImage.raycastTarget = false;
        collapseBar.anchorMin = new Vector2(0f, 1f);
        collapseBar.anchorMax = new Vector2(1f, 1f);
        collapseBar.pivot = new Vector2(0.5f, 1f);
        collapseBar.sizeDelta = new Vector2(0f, 0f);
        collapseBar.gameObject.SetActive(false);

        taskRoot = UiFactory.Rect(canvasObject.transform, "Tasks");
        taskRoot.anchorMin = new Vector2(1f, 1f);
        taskRoot.anchorMax = new Vector2(1f, 1f);
        taskRoot.pivot = new Vector2(1f, 1f);
        taskRoot.anchoredPosition = new Vector2(-24f, -24f);
        taskRoot.sizeDelta = new Vector2(360f, 720f);

        hint = UiFactory.Label(canvasObject.transform, "", 28, TextAnchor.LowerCenter, new Color(1f, 0.95f, 0.85f));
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

        story = new GameObject("Story");
        story.transform.SetParent(canvasObject.transform, false);
        storyGroup = story.AddComponent<CanvasGroup>();
        var storyRect = story.AddComponent<RectTransform>();
        storyRect.anchorMin = Vector2.zero;
        storyRect.anchorMax = Vector2.one;
        storyRect.offsetMin = Vector2.zero;
        storyRect.offsetMax = Vector2.zero;
        var dim = story.AddComponent<Image>();
        dim.color = new Color(0.03f, 0.04f, 0.07f, 0.82f);

        storyCard = UiFactory.Rect(story.transform, "Playbill");
        storyCard.anchorMin = new Vector2(0.5f, 0.5f);
        storyCard.anchorMax = new Vector2(0.5f, 0.5f);
        storyCard.pivot = new Vector2(0.5f, 0.5f);
        storyCard.sizeDelta = new Vector2(1180f, 680f);
        var cardImage = storyCard.gameObject.AddComponent<Image>();
        cardImage.color = new Color(0.12f, 0.1f, 0.14f, 0.96f);

        storyTitle = UiFactory.Label(storyCard, "", 40, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.55f));
        storyTitle.rectTransform.anchorMin = new Vector2(0.06f, 0.86f);
        storyTitle.rectTransform.anchorMax = new Vector2(0.94f, 0.96f);
        storyTitle.rectTransform.offsetMin = Vector2.zero;
        storyTitle.rectTransform.offsetMax = Vector2.zero;

        storyRoles = UiFactory.Rect(storyCard, "Roles");
        storyRoles.anchorMin = new Vector2(0.04f, 0.22f);
        storyRoles.anchorMax = new Vector2(0.96f, 0.84f);
        storyRoles.offsetMin = Vector2.zero;
        storyRoles.offsetMax = Vector2.zero;

        storyText = UiFactory.Label(storyCard, "", 24, TextAnchor.MiddleCenter, new Color(0.92f, 0.88f, 0.8f));
        storyText.rectTransform.anchorMin = new Vector2(0.1f, 0.14f);
        storyText.rectTransform.anchorMax = new Vector2(0.9f, 0.22f);
        storyText.rectTransform.offsetMin = Vector2.zero;
        storyText.rectTransform.offsetMax = Vector2.zero;

        storyButton = UiFactory.Button(storyCard, "Continue", new Vector2(-150f, -280f), new Vector2(260f, 72f));
        storyButtonGroup = storyButton.gameObject.AddComponent<CanvasGroup>();
        storyButtonGroup.alpha = 0f;
        storySkipButton = UiFactory.Button(storyCard, "Skip", new Vector2(170f, -280f), new Vector2(160f, 72f));
        storySkipGroup = storySkipButton.gameObject.AddComponent<CanvasGroup>();
        storySkipGroup.alpha = 0f;
        storySkipButton.gameObject.SetActive(false);
        storyWait = UiFactory.Label(storyCard, "Waiting for the host", 26, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.85f));
        storyWait.rectTransform.anchoredPosition = new Vector2(0f, -280f);
        storyWait.rectTransform.sizeDelta = new Vector2(600f, 80f);
        var skipHint = UiFactory.Label(storyCard, "Esc · skip", 18, TextAnchor.LowerRight, new Color(0.75f, 0.72f, 0.68f));
        skipHint.rectTransform.anchorMin = new Vector2(1f, 0f);
        skipHint.rectTransform.anchorMax = new Vector2(1f, 0f);
        skipHint.rectTransform.pivot = new Vector2(1f, 0f);
        skipHint.rectTransform.anchoredPosition = new Vector2(-24f, 16f);
        skipHint.rectTransform.sizeDelta = new Vector2(160f, 28f);
        story.SetActive(false);
        storyGroup.alpha = 0f;

        ending = new GameObject("Ending");
        ending.transform.SetParent(canvasObject.transform, false);
        endingGroup = ending.AddComponent<CanvasGroup>();
        var endingRect = ending.AddComponent<RectTransform>();
        endingRect.anchorMin = Vector2.zero;
        endingRect.anchorMax = Vector2.one;
        endingRect.offsetMin = Vector2.zero;
        endingRect.offsetMax = Vector2.zero;
        var endingDim = ending.AddComponent<Image>();
        endingDim.color = new Color(0.02f, 0.02f, 0.04f, 0.88f);
        endingText = UiFactory.Label(ending.transform, "", 48, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.7f));
        endingText.rectTransform.anchorMin = new Vector2(0.1f, 0.2f);
        endingText.rectTransform.anchorMax = new Vector2(0.9f, 0.8f);
        endingText.rectTransform.offsetMin = Vector2.zero;
        endingText.rectTransform.offsetMax = Vector2.zero;
        ending.SetActive(false);
        endingGroup.alpha = 0f;

        BuildGameOver(canvasObject.transform);

        var pingObject = new GameObject("Ping");
        ping = pingObject;
        pingObject.transform.SetParent(transform, false);
        var pingSprite = pingObject.AddComponent<SpriteRenderer>();
        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        pingSprite.sprite = SpriteFactory.VisionRing();
        pingSprite.color = new Color(0.8f, 0.88f, 1f, 0.95f);
        pingSprite.sortingOrder = 30;
        if (catalog != null && catalog.spriteMaterial != null)
        {
            pingSprite.sharedMaterial = catalog.spriteMaterial;
        }

        ping.SetActive(false);
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            DontDestroyOnLoad(events);
            events.AddComponent<EventSystem>();
            var module = events.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        storyButton.onClick.AddListener(OnStoryContinuePressed);
        storySkipButton.onClick.AddListener(OnStorySkipPressed);
        gameOverRetry.onClick.AddListener(OnGameOverRetry);
        gameOverLeave.onClick.AddListener(OnGameOverLeave);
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

        gameOverTitle = UiFactory.Label(gameOver.transform, "Game over", 52, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.7f));
        gameOverTitle.rectTransform.anchorMin = new Vector2(0.1f, 0.55f);
        gameOverTitle.rectTransform.anchorMax = new Vector2(0.9f, 0.78f);
        gameOverTitle.rectTransform.offsetMin = Vector2.zero;
        gameOverTitle.rectTransform.offsetMax = Vector2.zero;

        gameOverRetry = UiFactory.Button(gameOver.transform, "Try again", new Vector2(0f, -40f), new Vector2(320f, 72f));
        gameOverLeave = UiFactory.Button(gameOver.transform, "Menu", new Vector2(0f, -140f), new Vector2(320f, 72f));

        gameOver.SetActive(false);
        gameOverGroup.alpha = 0f;
        shownFailKind = FailKind.None;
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

        bool soloLeave = SoloPlay.Active || (flow != null && flow.Solo.Value);
        if (gameOverLeave != null)
        {
            var label = gameOverLeave.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.text = soloLeave ? "Menu" : "Back to room";
            }
        }

        if (kind == shownFailKind && gameOver.activeSelf)
        {
            return;
        }

        shownFailKind = kind;
        gameOverTitle.text = FailKind.Title(kind);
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

        if (storyBeat == StoryBeat.EpilogueStory)
        {
            OpenEpilogueClose();
            return;
        }

        if (storyBeat == StoryBeat.EpilogueClose)
        {
            CloseStory();
            storyBeat = StoryBeat.None;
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

        if (storyBeat == StoryBeat.EpilogueStory || storyBeat == StoryBeat.EpilogueClose)
        {
            CloseStory();
            storyBeat = StoryBeat.None;
            return;
        }

        FinishIntroAndClose();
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
            showRoles: false);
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
        storyBeat = StoryBeat.ActStory; // next Continue finishes intro
        storyTyped = true;
        storyFullText = "Work together. Then continue.";
        storyTitle.text = "Three Spirits";
        storyText.text = storyFullText;
        if (storyText != null)
        {
            storyText.rectTransform.anchorMin = new Vector2(0.1f, 0.14f);
            storyText.rectTransform.anchorMax = new Vector2(0.9f, 0.22f);
            storyText.alignment = TextAnchor.MiddleCenter;
        }

        if (storyRoles != null)
        {
            storyRoles.gameObject.SetActive(true);
        }

        BuildStoryRoleCards();
        storyButtonGroup.alpha = 0f;
        RevealStoryContinue();
        PlayText.FadeRise(storyTitle, -12f, 0.35f);
        PlayText.FadeRise(storyText, -10f, 0.35f, 0.08f);
    }

    void BeginStoryCard(string title, string body, bool showRoles)
    {
        storyPlaying = true;
        storyTyped = false;
        storyClosing = false;
        storyFullText = body ?? string.Empty;
        story.SetActive(true);
        storyTitle.text = title;
        storyText.text = string.Empty;
        storyButtonGroup.alpha = 0f;
        storyButton.interactable = false;
        storyWait.gameObject.SetActive(false);
        var flow = GameFlow.Instance;
        ShowStorySkip(flow != null && flow.IsServer);
        if (storyRoles != null)
        {
            storyRoles.gameObject.SetActive(showRoles);
            if (showRoles)
            {
                BuildStoryRoleCards();
            }
            else
            {
                for (int i = storyRoles.childCount - 1; i >= 0; i--)
                {
                    Destroy(storyRoles.GetChild(i).gameObject);
                }
            }
        }

        // Story-only layout: body uses the middle of the card.
        if (!showRoles && storyText != null)
        {
            storyText.rectTransform.anchorMin = new Vector2(0.1f, 0.22f);
            storyText.rectTransform.anchorMax = new Vector2(0.9f, 0.82f);
            storyText.alignment = TextAnchor.UpperCenter;
        }
        else if (storyText != null)
        {
            storyText.rectTransform.anchorMin = new Vector2(0.1f, 0.14f);
            storyText.rectTransform.anchorMax = new Vector2(0.9f, 0.22f);
            storyText.alignment = TextAnchor.MiddleCenter;
        }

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

    void BuildStoryRoleCards()
    {
        if (storyRoles == null)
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
            new Color(0.55f, 0.75f, 1f),
            "You remember what used to be here.",
            "Hold a blocked path to clear it. Hold a see-through object to show what used to be there — keep holding so Future can restore it.",
            "Hold mouse or press F");
        BuildOneStoryRole(
            1,
            "PRESENT",
            new Color(1f, 0.82f, 0.35f),
            "You walk the living world.",
            "Use what is solid. Carry one object to where it belongs.",
            "WASD · walk · E to use");
        BuildOneStoryRole(
            2,
            "FUTURE",
            new Color(0.78f, 0.55f, 1f),
            "You see what will fall.",
            "Red means danger. Stand on a see-through object Past is holding, then click to make it solid.",
            "Right-click or Q");
    }

    void BuildOneStoryRole(int slot, string name, Color accent, string line, string highlight, string controls)
    {
        float x = -380f + slot * 380f;
        var card = UiFactory.Rect(storyRoles, name);
        card.anchorMin = new Vector2(0.5f, 0.5f);
        card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = new Vector2(x, 0f);
        card.sizeDelta = new Vector2(340f, 400f);
        card.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.13f, 0.18f, 1f);

        var rim = UiFactory.Rect(card, "Rim");
        rim.anchorMin = Vector2.zero;
        rim.anchorMax = Vector2.one;
        rim.offsetMin = new Vector2(4f, 4f);
        rim.offsetMax = new Vector2(-4f, -4f);
        rim.gameObject.AddComponent<Image>().color = new Color(accent.r, accent.g, accent.b, 0.2f);

        var title = UiFactory.Label(card, name, 34, TextAnchor.UpperCenter, accent);
        title.rectTransform.anchorMin = new Vector2(0.06f, 1f);
        title.rectTransform.anchorMax = new Vector2(0.94f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -18f);
        title.rectTransform.sizeDelta = new Vector2(0f, 44f);

        // Flavor line under the title.
        var body = UiFactory.Label(card, line, 20, TextAnchor.UpperLeft, new Color(0.92f, 0.9f, 0.86f));
        body.rectTransform.anchorMin = new Vector2(0.08f, 0.72f);
        body.rectTransform.anchorMax = new Vector2(0.92f, 0.86f);
        body.rectTransform.offsetMin = Vector2.zero;
        body.rectTransform.offsetMax = Vector2.zero;
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Truncate;

        // How-to copy — stops above the reserved control band.
        var key = UiFactory.Label(card, highlight, 20, TextAnchor.UpperLeft, Color.white);
        key.fontStyle = FontStyle.Bold;
        key.rectTransform.anchorMin = new Vector2(0.08f, 0.18f);
        key.rectTransform.anchorMax = new Vector2(0.92f, 0.70f);
        key.rectTransform.offsetMin = Vector2.zero;
        key.rectTransform.offsetMax = Vector2.zero;
        key.horizontalOverflow = HorizontalWrapMode.Wrap;
        key.verticalOverflow = VerticalWrapMode.Truncate;

        // Fixed bottom band so controls never sit under the how-to text.
        var ctrl = UiFactory.Label(card, controls, 20, TextAnchor.MiddleCenter, accent);
        ctrl.rectTransform.anchorMin = new Vector2(0.06f, 0.02f);
        ctrl.rectTransform.anchorMax = new Vector2(0.94f, 0.14f);
        ctrl.rectTransform.offsetMin = Vector2.zero;
        ctrl.rectTransform.offsetMax = Vector2.zero;
        ctrl.horizontalOverflow = HorizontalWrapMode.Wrap;
        ctrl.verticalOverflow = VerticalWrapMode.Truncate;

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

    void RevealStoryContinue()
    {
        var flow = GameFlow.Instance;
        bool host = flow != null && flow.IsServer;
        storyButton.gameObject.SetActive(host);
        storyWait.gameObject.SetActive(!host);
        ShowStorySkip(host);
        if (host)
        {
            storyButton.interactable = true;
            storyButtonGroup.DOKill();
            storyButtonGroup.DOFade(1f, 0.35f).SetEase(Ease.OutQuad).SetLink(storyButton.gameObject);
            storyButton.transform.localScale = Vector3.one * 0.92f;
            storyButton.transform.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetLink(storyButton.gameObject);
        }
        else
        {
            var waitColor = storyWait.color;
            waitColor.a = 0f;
            storyWait.color = waitColor;
            PlayText.FadeRise(storyWait, -12f, 0.4f);
        }
    }

    void ShowStorySkip(bool host)
    {
        if (storySkipButton == null)
        {
            return;
        }

        // Host can always skip intro; anyone can skip the epilogue curtain.
        bool allow = host
            || storyBeat == StoryBeat.EpilogueStory
            || storyBeat == StoryBeat.EpilogueClose;
        storySkipButton.gameObject.SetActive(allow);
        if (!allow)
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
        else if (!showStory && (storyPlaying || story.activeSelf) && !storyClosing)
        {
            CloseStory();
        }

        if ((storyPlaying || (story != null && story.activeSelf)) && !storyClosing)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                SkipStory();
            }
        }

        EnsureSplitScreen();
        RefreshGameOver(flow);

        var flowNow = GameFlow.Instance;
        var levelNow = LevelDirector.Active;
        byte role = PartyMember.LocalRole;
        ulong mask = flowNow != null && flowNow.IsSpawned ? flowNow.TasksDone.Value : 0;
        bool intro = flowNow != null && flowNow.IsSpawned && flowNow.IntroClear.Value;
        bool split = SoloPlay.SplitActive;
        bool solo = SoloPlay.Active;
        if (mask != drawnTasks || role != drawnRole || intro != drawnIntro || levelNow != lastLevel || solo != drawnSolo)
        {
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
        }

        if (!split)
        {
            bool futureRole = SoloPlay.LocalControls(RoleId.Future);
            // Light sprite hush only — URP volumes own the cozy grade.
            Shader.SetGlobalFloat("_CarolCamGray", futureRole ? 0.12f : 0f);
            Shader.SetGlobalFloat("_CarolCamFuture", futureRole ? 1f : 0f);
            Shader.SetGlobalFloat("_CarolPastView", SoloPlay.LocalControls(RoleId.Past) ? 1f : 0f);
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

    static void SetPanePrompt(Text label, string tip)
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
        cam.orthographicSize = 5.2f;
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
            MakePaneLabel(root, "PAST", new Vector2(0.02f, 0.92f), new Vector2(0.31f, 0.98f), new Color(0.55f, 0.75f, 1f));
            MakePaneLabel(root, "PRESENT", new Vector2(0.35f, 0.92f), new Vector2(0.64f, 0.98f), new Color(1f, 0.82f, 0.35f));
            MakePaneLabel(root, "FUTURE", new Vector2(0.69f, 0.92f), new Vector2(0.98f, 0.98f), new Color(0.78f, 0.55f, 1f));
            pastPanePrompt = MakePaneLabel(root, "Click a blocked path or a see-through object · Hold mouse or F", new Vector2(0.02f, 0.02f), new Vector2(0.31f, 0.1f), new Color(0.7f, 0.85f, 1f), 18);
            presentPanePrompt = MakePaneLabel(root, "", new Vector2(0.35f, 0.02f), new Vector2(0.64f, 0.1f), new Color(1f, 0.9f, 0.7f), 18);
            futurePanePrompt = MakePaneLabel(root, "Stand on the see-through object Past is holding · Right-click or Q", new Vector2(0.69f, 0.02f), new Vector2(0.98f, 0.1f), new Color(0.85f, 0.7f, 1f), 18);
            PlacePastBarsInPane(root);
        }

        splitBuilt = true;
        taskRoot.anchorMin = new Vector2(1f, 1f);
        taskRoot.anchorMax = new Vector2(1f, 1f);
        taskRoot.pivot = new Vector2(1f, 1f);
        taskRoot.anchoredPosition = new Vector2(-16f, -56f);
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
            MakePaneLabel(root, "PAST", new Vector2(0.02f, 0.92f), new Vector2(0.48f, 0.98f), new Color(0.55f, 0.75f, 1f));
            MakePaneLabel(root, "FUTURE", new Vector2(0.52f, 0.92f), new Vector2(0.98f, 0.98f), new Color(0.78f, 0.55f, 1f));
            pastPanePrompt = MakePaneLabel(root, "Click a blocked path or a see-through object · Hold mouse or F", new Vector2(0.02f, 0.02f), new Vector2(0.48f, 0.1f), new Color(0.7f, 0.85f, 1f), 18);
            presentPanePrompt = null;
            futurePanePrompt = MakePaneLabel(root, "Stand on the see-through object Past is holding · Right-click or Q", new Vector2(0.52f, 0.02f), new Vector2(0.98f, 0.1f), new Color(0.85f, 0.7f, 1f), 18);
            PlacePastBarsInPane(root);
        }

        splitBuilt = true;
        taskRoot.anchorMin = new Vector2(1f, 1f);
        taskRoot.anchorMax = new Vector2(1f, 1f);
        taskRoot.pivot = new Vector2(1f, 1f);
        taskRoot.anchoredPosition = new Vector2(-16f, -56f);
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
    }

    void TearDownSplitCameras()
    {
        if (cam != null)
        {
            cam.enabled = true;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.orthographicSize = 5.6f;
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
        pane.orthographicSize = 5.2f;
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

    static Text MakePaneLabel(RectTransform parent, string text, Vector2 min, Vector2 max, Color color, int size = 26)
    {
        var label = UiFactory.Label(parent, text, size, TextAnchor.MiddleCenter, color);
        label.rectTransform.anchorMin = min;
        label.rectTransform.anchorMax = max;
        label.rectTransform.offsetMin = Vector2.zero;
        label.rectTransform.offsetMax = Vector2.zero;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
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

        var tasks = level.level.tasks;
        if (tasks == null || tasks.Count == 0)
        {
            return;
        }

        ulong done = flow.TasksDone.Value;
        int completedCount = 0;
        int currentIndex = -1;
        for (int i = 0; i < tasks.Count; i++)
        {
            if ((done & (1UL << i)) != 0)
            {
                completedCount++;
            }
            else if (currentIndex < 0)
            {
                currentIndex = i;
            }
        }

        bool allDone = currentIndex < 0;
        string currentLine = allDone
            ? "All tasks done"
            : TaskLine(tasks[currentIndex]);
        string progress = completedCount + " / " + tasks.Count + " done";
        string tip = tasksExpanded ? "Tap to hide list" : "Tap for all tasks";

        // Wide enough for a full sentence inside the Future pane (right third of 1920).
        const float cardWidth = 560f;
        float currentTextLeft = !allDone && tasks[currentIndex].picture && tasks[currentIndex].pictureSprite != null ? 68f : 16f;
        float currentWidth = cardWidth - currentTextLeft - 16f;
        float currentHeight = WrappedHeight(currentLine, 22, currentWidth);
        // Leave the bottom of the 1080 canvas free for the pane prompt.
        const float maxCardHeight = 900f;

        float headerHeight = tasksExpanded ? 72f : 46f + currentHeight + 36f;
        var rowHeights = new float[tasks.Count];
        float listContent = 8f;
        if (tasksExpanded)
        {
            for (int i = 0; i < tasks.Count; i++)
            {
                bool hasPicture = tasks[i].picture && tasks[i].pictureSprite != null;
                float rowTextLeft = hasPicture ? 60f : 12f;
                float bodyWidth = cardWidth - 24f - rowTextLeft - 16f;
                float bodyHeight = WrappedHeight(TaskLine(tasks[i]), 20, bodyWidth);
                rowHeights[i] = Mathf.Max(36f + bodyHeight, hasPicture ? 72f : 36f + bodyHeight);
                listContent += rowHeights[i] + 8f;
            }
        }

        float listViewport = 0f;
        if (tasksExpanded)
        {
            listViewport = Mathf.Min(listContent, maxCardHeight - headerHeight - 12f);
        }

        float cardHeight = headerHeight + listViewport + (tasksExpanded ? 12f : 0f);
        var card = UiFactory.Rect(taskRoot, "TaskCard");
        card.anchorMin = new Vector2(1f, 1f);
        card.anchorMax = new Vector2(1f, 1f);
        card.pivot = new Vector2(1f, 1f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(cardWidth, cardHeight);
        var cardImage = card.gameObject.AddComponent<Image>();
        cardImage.color = new Color(0.1f, 0.09f, 0.14f, 0.92f);
        cardImage.raycastTarget = false;

        var header = UiFactory.Rect(card, "TaskHeader");
        header.anchorMin = new Vector2(0f, 1f);
        header.anchorMax = new Vector2(1f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.anchoredPosition = Vector2.zero;
        header.sizeDelta = new Vector2(0f, headerHeight);
        var headerImage = header.gameObject.AddComponent<Image>();
        headerImage.color = new Color(0f, 0f, 0f, 0.01f);
        var cardButton = header.gameObject.AddComponent<Button>();
        cardButton.targetGraphic = headerImage;
        cardButton.onClick.AddListener(() =>
        {
            tasksExpanded = !tasksExpanded;
            RebuildTasks();
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiSelect : null, 0.45f);
        });

        var headerLabel = UiFactory.Label(header, tasksExpanded || allDone ? "Tasks" : "Current task", 18, TextAnchor.UpperLeft, new Color(0.78f, 0.65f, 1f));
        headerLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
        headerLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        headerLabel.rectTransform.pivot = new Vector2(0f, 1f);
        headerLabel.rectTransform.anchoredPosition = new Vector2(16f, -10f);
        headerLabel.rectTransform.sizeDelta = new Vector2(-32f, 22f);

        var progressLabel = UiFactory.Label(header, progress, 18, TextAnchor.UpperRight, new Color(0.75f, 0.72f, 0.8f));
        progressLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
        progressLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        progressLabel.rectTransform.pivot = new Vector2(1f, 1f);
        progressLabel.rectTransform.anchoredPosition = new Vector2(-16f, -10f);
        progressLabel.rectTransform.sizeDelta = new Vector2(-32f, 22f);

        if (!tasksExpanded)
        {
            float textLeft = 16f;
            if (!allDone && tasks[currentIndex].picture && tasks[currentIndex].pictureSprite != null)
            {
                var frame = UiFactory.Rect(header, "CurrentPicture");
                frame.anchorMin = new Vector2(0f, 1f);
                frame.anchorMax = new Vector2(0f, 1f);
                frame.pivot = new Vector2(0f, 1f);
                frame.anchoredPosition = new Vector2(14f, -40f);
                frame.sizeDelta = new Vector2(44f, 44f);
                var image = frame.gameObject.AddComponent<Image>();
                image.sprite = tasks[currentIndex].pictureSprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                textLeft = 68f;
            }

            var current = UiFactory.Label(header, currentLine, 22, TextAnchor.UpperLeft, Color.white);
            PlaceWrapped(current, textLeft, -40f, cardWidth - textLeft - 16f, currentHeight);
            PlayText.FadeRise(current, -10f, 0.3f, 0f);
        }

        var tipLabel = UiFactory.Label(header, tip, 16, TextAnchor.LowerLeft, new Color(0.65f, 0.62f, 0.7f));
        tipLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
        tipLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
        tipLabel.rectTransform.pivot = new Vector2(0f, 0f);
        tipLabel.rectTransform.anchoredPosition = new Vector2(16f, 8f);
        tipLabel.rectTransform.sizeDelta = new Vector2(-32f, 22f);

        if (!tasksExpanded)
        {
            return;
        }

        var scrollRect = UiFactory.Rect(card, "TaskScroll");
        scrollRect.anchorMin = new Vector2(0f, 1f);
        scrollRect.anchorMax = new Vector2(1f, 1f);
        scrollRect.pivot = new Vector2(0.5f, 1f);
        scrollRect.anchoredPosition = new Vector2(0f, -headerHeight);
        scrollRect.sizeDelta = new Vector2(-12f, listViewport);
        var scrollImage = scrollRect.gameObject.AddComponent<Image>();
        scrollImage.color = new Color(0f, 0f, 0f, 0.01f);
        scrollRect.gameObject.AddComponent<RectMask2D>();
        var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = listContent > listViewport + 1f;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;
        scroll.viewport = scrollRect;

        var content = UiFactory.Rect(scrollRect, "TaskList");
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, listContent);
        scroll.content = content;

        float y = -6f;
        for (int i = 0; i < tasks.Count; i++)
        {
            var task = tasks[i];
            bool complete = (done & (1UL << i)) != 0;
            bool isCurrent = i == currentIndex;
            float rowHeight = rowHeights[i];
            var row = UiFactory.Rect(content, "TaskRow" + i);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, y);
            row.sizeDelta = new Vector2(-12f, rowHeight);
            var rowImage = row.gameObject.AddComponent<Image>();
            rowImage.color = isCurrent
                ? new Color(0.22f, 0.16f, 0.3f, 0.95f)
                : complete
                    ? new Color(0.12f, 0.14f, 0.14f, 0.7f)
                    : new Color(0.14f, 0.12f, 0.16f, 0.85f);
            rowImage.raycastTarget = false;

            string status = complete ? "Done" : isCurrent ? "Now" : "Next";
            var statusColor = complete
                ? new Color(0.55f, 0.75f, 0.55f)
                : isCurrent
                    ? new Color(1f, 0.85f, 0.45f)
                    : new Color(0.7f, 0.68f, 0.75f);
            var statusLabel = UiFactory.Label(row, status, 16, TextAnchor.UpperLeft, statusColor);
            statusLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            statusLabel.rectTransform.anchorMax = new Vector2(0f, 1f);
            statusLabel.rectTransform.pivot = new Vector2(0f, 1f);
            statusLabel.rectTransform.anchoredPosition = new Vector2(12f, -6f);
            statusLabel.rectTransform.sizeDelta = new Vector2(80f, 20f);

            float rowTextLeft = 12f;
            if (task.picture && task.pictureSprite != null)
            {
                var frame = UiFactory.Rect(row, "Picture");
                frame.anchorMin = new Vector2(0f, 1f);
                frame.anchorMax = new Vector2(0f, 1f);
                frame.pivot = new Vector2(0f, 1f);
                frame.anchoredPosition = new Vector2(12f, -28f);
                frame.sizeDelta = new Vector2(40f, 40f);
                var image = frame.gameObject.AddComponent<Image>();
                image.sprite = task.pictureSprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                rowTextLeft = 60f;
            }

            float bodyWidth = cardWidth - 24f - rowTextLeft - 16f;
            float bodyHeight = WrappedHeight(TaskLine(task), 20, bodyWidth);
            var body = UiFactory.Label(row, TaskLine(task), 20, TextAnchor.UpperLeft, complete ? new Color(0.62f, 0.62f, 0.66f) : Color.white);
            PlaceWrapped(body, rowTextLeft, -28f, bodyWidth, bodyHeight);
            PlayText.FadeRise(body, -8f, 0.28f, 0.04f * i);
            y -= rowHeight + 8f;
        }
    }

    static void PlaceWrapped(Text label, float x, float y, float width, float height)
    {
        label.rectTransform.anchorMin = new Vector2(0f, 1f);
        label.rectTransform.anchorMax = new Vector2(0f, 1f);
        label.rectTransform.pivot = new Vector2(0f, 1f);
        label.rectTransform.anchoredPosition = new Vector2(x, y);
        label.rectTransform.sizeDelta = new Vector2(width, height);
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
    }

    /// <summary>Height of wrapped UI text. Measured up front so the card is not stuck clipping one line.</summary>
    static float WrappedHeight(string text, int fontSize, float width)
    {
        if (string.IsNullOrEmpty(text) || width < 8f)
        {
            return fontSize + 4f;
        }

        var font = UiFactory.Font;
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
            case RoleId.Past: return "Click a blocked path or a see-through object · Hold mouse or F";
            case RoleId.Future: return "Stand on the see-through object Past is holding · Right-click or Q";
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
        world = default;
        var camera = PingCamera;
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

        pastWindLabel = UiFactory.Label(pastBarsRoot, "Getting ready", 18, TextAnchor.MiddleLeft, new Color(0.75f, 0.88f, 1f));
        pastWindLabel.rectTransform.anchorMin = new Vector2(0f, 0.55f);
        pastWindLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        pastWindLabel.rectTransform.offsetMin = Vector2.zero;
        pastWindLabel.rectTransform.offsetMax = Vector2.zero;

        pastWindFill = MakeBar(pastBarsRoot, "WindFill", new Vector2(0f, 0.32f), new Vector2(1f, 0.52f), new Color(0.35f, 0.7f, 1f));
        pastHoldLabel = UiFactory.Label(pastBarsRoot, "Keep holding", 18, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.65f));
        pastHoldLabel.rectTransform.anchorMin = new Vector2(0f, 0.12f);
        pastHoldLabel.rectTransform.anchorMax = new Vector2(1f, 0.32f);
        pastHoldLabel.rectTransform.offsetMin = Vector2.zero;
        pastHoldLabel.rectTransform.offsetMax = Vector2.zero;
        pastHoldFill = MakeBar(pastBarsRoot, "HoldFill", new Vector2(0f, 0f), new Vector2(1f, 0.12f), new Color(1f, 0.82f, 0.35f));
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
        bool aimed = director.HoveredPastIndex >= 0;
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

        if (focus < 0 && aimed)
        {
            focus = director.HoveredPastIndex;
        }

        // Idle: hide the bars so they don't read as walls blocking the Past pane.
        if (!winding && !holding && !aimed)
        {
            pastBarsRoot.gameObject.SetActive(false);
            return;
        }

        pastBarsRoot.gameObject.SetActive(true);

        bool showing = false;
        if (focus >= 0 && director.TryGetPieceAbility(focus, flow, out var aimedView, out _, out _) && aimedView.kind == PieceKind.LostItem)
        {
            showing = true;
        }

        SetBarFill(pastWindFill, winding ? wind01 : (holding ? 1f : 0f));
        SetBarFill(pastHoldFill, holding ? hold01 : 0f);
        if (showing)
        {
            pastWindLabel.text = winding ? "Showing…" : (holding ? "Still showing" : (aimed ? "Hold to show it" : "Click a see-through object"));
            pastHoldLabel.text = holding ? "Keep holding" : "Keep holding";
        }
        else
        {
            pastWindLabel.text = winding ? "Getting ready…" : (holding ? "Path is clear" : (aimed ? "Hold mouse or F" : "Click a blocked path"));
            pastHoldLabel.text = holding ? "Keep holding" : "Keep holding";
        }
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

        RoleCamTargets(world, out Vector3 presentAim, out Vector3 pastAim, out Vector3 futureAim);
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
    public void Follow(Vector3 presentFallback)
    {
        var feel = FeelSettings.Current;
        RoleCamTargets(presentFallback, out Vector3 presentAim, out Vector3 pastAim, out Vector3 futureAim);

        Vector3 Shake(Vector3 world)
        {
            world.z = -10f;
            if (Time.unscaledTime < shakeUntil)
            {
                float span = Mathf.Max(0.01f, feel.cameraShakeSeconds);
                float left = (shakeUntil - Time.unscaledTime) / span;
                world += (Vector3)(Random.insideUnitCircle * shakeStrength * left);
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
            FollowCam(cam, 0, Shake(localAim), feel.cameraFollowTime);
        }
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
        target.transform.position = Vector3.SmoothDamp(target.transform.position, world, ref followVelocities[index], damp);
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
        shakeUntil = Time.unscaledTime + feel.cameraShakeSeconds;
        shakeStrength = feel.cameraShakeStrength;
    }

    public void Ping(Vector2 world)
    {
        var feel = FeelSettings.Current;
        ping.SetActive(true);
        ping.transform.DOKill();
        ping.transform.position = new Vector3(world.x, world.y, 0f);
        ping.transform.localScale = Vector3.one * 0.4f;
        ping.transform.DOScale(feel.pingPopScale, feel.pingPopDuration).SetEase(Ease.OutBack).SetLink(ping);
        ping.transform.DOScale(0.2f, feel.pingShrinkDuration).SetDelay(feel.pingHold).SetLink(ping).OnComplete(() => ping.SetActive(false));
    }

    public void ShowCollapse(bool show)
    {
        collapseBar.gameObject.SetActive(show);
    }

    public void SetCollapse(float frontWorldY, int height)
    {
        if (!collapseBar.gameObject.activeSelf || cam == null)
        {
            return;
        }

        float top = height + 2f;
        float covered = Mathf.Clamp01((top - frontWorldY) / Mathf.Max(1f, top));
        collapseBar.sizeDelta = new Vector2(0f, covered * Screen.height);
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
        const string epilogue =
            "Three shards. One Christmas.\n\n"
            + "The market lights again. The orphanage sleeps warm. The mansion door stands open to love.\n\n"
            + "The spirits step back into the dark — and the living world keeps the fire.";
        BeginStoryCard(title, epilogue, showRoles: false);
    }

    void OpenEpilogueClose()
    {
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

        Shader.SetGlobalFloat("_CarolCamGray", futureView ? 0.12f : 0f);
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
        if (futureOnly)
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

        rend.enabled = show;
    }
}


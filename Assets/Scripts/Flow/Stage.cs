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
    CanvasGroup curtain;
    ulong drawnTasks = ulong.MaxValue;
    byte drawnRole = 255;
    bool drawnIntro;
    bool drawnSolo;
    RectTransform collapseBar;
    GameObject ending;
    CanvasGroup endingGroup;
    Text endingText;
    GameObject story;
    CanvasGroup storyGroup;
    RectTransform storyCard;
    Text storyTitle;
    Text storyText;
    RectTransform storyRoles;
    Button storyButton;
    CanvasGroup storyButtonGroup;
    Text storyWait;
    string storyFullText = string.Empty;
    bool storyPlaying;
    bool storyTyped;
    bool storyClosing;
    RectTransform taskRoot;
    bool tasksExpanded;
    Text hint;
    Text soloHint;
    GameObject ping;
    GameObject splitLabels;
    RectTransform pastBarsRoot;
    Image pastWindFill;
    Image pastHoldFill;
    Text pastWindLabel;
    Text pastHoldLabel;
    Canvas hudCanvas;

    public Camera PingCamera => SoloPlay.Active && camFuture != null ? camFuture : cam;

    public Camera PastCamera
    {
        get
        {
            if (SoloPlay.Active && camPast != null)
            {
                return camPast;
            }

            return PartyMember.LocalRole == RoleId.Past ? cam : null;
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

        storyButton = UiFactory.Button(storyCard, "Continue", new Vector2(0f, -280f), new Vector2(280f, 72f));
        storyButtonGroup = storyButton.gameObject.AddComponent<CanvasGroup>();
        storyButtonGroup.alpha = 0f;
        storyWait = UiFactory.Label(storyCard, "Waiting for the host", 26, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.85f));
        storyWait.rectTransform.anchoredPosition = new Vector2(0f, -280f);
        storyWait.rectTransform.sizeDelta = new Vector2(600f, 80f);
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

        var pingObject = new GameObject("Ping");
        ping = pingObject;
        pingObject.transform.SetParent(transform, false);
        var pingSprite = pingObject.AddComponent<SpriteRenderer>();
        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        pingSprite.sprite = SpriteFactory.Resolve(catalog != null ? catalog.ping : null, new Color(1f, 0.45f, 0.35f));
        pingSprite.color = new Color(1f, 0.35f, 0.28f, 0.9f);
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
    }

    void OnStoryContinuePressed()
    {
        if (storyClosing)
        {
            return;
        }

        if (!storyTyped)
        {
            storyTyped = true;
            storyText.text = storyFullText;
            RevealStoryContinue();
            return;
        }

        var flow = GameFlow.Instance;
        if (flow == null)
        {
            return;
        }

        if (flow.IsServer)
        {
            flow.ServerClearIntro();
        }
        else
        {
            flow.ContinueIntroRpc();
        }

        CloseStory();
    }

    void OpenStory(LevelDefinition level)
    {
        if (storyPlaying || storyClosing)
        {
            return;
        }

        storyPlaying = true;
        storyTyped = false;
        storyClosing = false;
        storyFullText = "Tell each other what you see. Then continue.";
        story.SetActive(true);
        storyTitle.text = string.IsNullOrEmpty(level.displayName) ? "The Play" : level.displayName;
        storyText.text = string.Empty;
        storyButtonGroup.alpha = 0f;
        storyButton.interactable = false;
        storyWait.gameObject.SetActive(false);
        BuildStoryRoleCards();

        var titleColor = storyTitle.color;
        titleColor.a = 0f;
        storyTitle.color = titleColor;

        PlayText.RevealPanel(storyGroup, storyCard).OnComplete(() =>
        {
            PlayText.FadeRise(storyTitle, -18f, 0.45f);
            storyTyped = true;
            storyText.text = storyFullText;
            PlayText.FadeRise(storyText, -12f, 0.35f, 0.15f);
            RevealStoryContinue();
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
            "You clear what already fell.",
            "Wind up, then hold a wreck open — only for a moment.",
            "F to wind up");
        BuildOneStoryRole(
            1,
            "PRESENT",
            new Color(1f, 0.82f, 0.35f),
            "You walk the living world.",
            "Use levers, doors, bells, and objects.",
            "WASD  ·  E to use");
        BuildOneStoryRole(
            2,
            "FUTURE",
            new Color(0.78f, 0.55f, 1f),
            "You see what will fall.",
            "World is gray. Dangers glow. Only you read the tasks.",
            "Tasks card  ·  Q / click to ping");
    }

    void BuildOneStoryRole(int slot, string name, Color accent, string line, string highlight, string controls)
    {
        float x = -380f + slot * 380f;
        var card = UiFactory.Rect(storyRoles, name);
        card.anchorMin = new Vector2(0.5f, 0.5f);
        card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = new Vector2(x, 0f);
        card.sizeDelta = new Vector2(340f, 360f);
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

        var body = UiFactory.Label(card, line, 22, TextAnchor.UpperLeft, new Color(0.92f, 0.9f, 0.86f));
        body.rectTransform.anchorMin = new Vector2(0.08f, 0.45f);
        body.rectTransform.anchorMax = new Vector2(0.92f, 0.78f);
        body.rectTransform.offsetMin = Vector2.zero;
        body.rectTransform.offsetMax = Vector2.zero;

        var key = UiFactory.Label(card, highlight, 22, TextAnchor.UpperLeft, Color.white);
        key.fontStyle = FontStyle.Bold;
        key.rectTransform.anchorMin = new Vector2(0.08f, 0.22f);
        key.rectTransform.anchorMax = new Vector2(0.92f, 0.48f);
        key.rectTransform.offsetMin = Vector2.zero;
        key.rectTransform.offsetMax = Vector2.zero;

        var ctrl = UiFactory.Label(card, controls, 20, TextAnchor.LowerCenter, accent);
        ctrl.rectTransform.anchorMin = new Vector2(0.06f, 0f);
        ctrl.rectTransform.anchorMax = new Vector2(0.94f, 0f);
        ctrl.rectTransform.pivot = new Vector2(0.5f, 0f);
        ctrl.rectTransform.anchoredPosition = new Vector2(0f, 18f);
        ctrl.rectTransform.sizeDelta = new Vector2(0f, 40f);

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

        EnsureSplitScreen();

        var flowNow = GameFlow.Instance;
        var levelNow = LevelDirector.Active;
        byte role = PartyMember.LocalRole;
        ulong mask = flowNow != null && flowNow.IsSpawned ? flowNow.TasksDone.Value : 0;
        bool intro = flowNow != null && flowNow.IsSpawned && flowNow.IntroClear.Value;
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

        if (solo)
        {
            hint.gameObject.SetActive(false);
            soloHint.gameObject.SetActive(false);
        }
        else
        {
            hint.gameObject.SetActive(true);
            soloHint.gameObject.SetActive(false);
            hint.text = Hint();
        }

        if (!solo)
        {
            Shader.SetGlobalFloat("_CarolCamGray", 0f);
            Shader.SetGlobalFloat("_CarolCamFuture", 0f);
            Shader.SetGlobalFloat("_CarolPastView", PartyMember.LocalRole == RoleId.Past ? 1f : 0f);
        }
    }

    void EnsureSplitScreen()
    {
        bool want = SoloPlay.Active && LevelDirector.Active != null;
        if (want && !splitBuilt)
        {
            BuildSplitCameras();
        }

        if (!want && splitBuilt)
        {
            TearDownSplitCameras();
        }

        if (splitLabels != null)
        {
            bool hideForStory = storyPlaying || (story != null && story.activeSelf) || storyClosing;
            splitLabels.SetActive(want && !hideForStory);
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

        cam.rect = new Rect(0.3375f, 0f, 0.325f, 1f);
        cam.orthographicSize = 5.2f;
        ConfigureBaseCamera(cam);
        AttachBias(cam.gameObject, futureView: false, pastView: false);

        camFuture = MakePaneCamera("CameraFuture", new Rect(0.675f, 0f, 0.325f, 1f), 2);
        AttachBias(camFuture.gameObject, futureView: true, pastView: false);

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
            MakePaneLabel(root, "Hold to wind · timed open", new Vector2(0.02f, 0.02f), new Vector2(0.31f, 0.08f), new Color(0.7f, 0.85f, 1f));
            MakePaneLabel(root, "WASD · Use E", new Vector2(0.35f, 0.02f), new Vector2(0.64f, 0.08f), new Color(1f, 0.9f, 0.7f));
            MakePaneLabel(root, "Q / click to ping", new Vector2(0.69f, 0.02f), new Vector2(0.98f, 0.08f), new Color(0.85f, 0.7f, 1f));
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
            Destroy(camPast.gameObject);
            camPast = null;
        }

        if (camFuture != null)
        {
            Destroy(camFuture.gameObject);
            camFuture = null;
        }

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

    static void MakePaneLabel(RectTransform parent, string text, Vector2 min, Vector2 max, Color color)
    {
        var label = UiFactory.Label(parent, text, 26, TextAnchor.MiddleCenter, color);
        label.rectTransform.anchorMin = min;
        label.rectTransform.anchorMax = max;
        label.rectTransform.offsetMin = Vector2.zero;
        label.rectTransform.offsetMax = Vector2.zero;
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
        bool showTasks = SoloPlay.Active || PartyMember.LocalRole == RoleId.Future;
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

        float cardHeight = tasksExpanded ? Mathf.Min(560f, 148f + tasks.Count * 78f) : 118f;
        var card = UiFactory.Rect(taskRoot, "TaskCard");
        card.anchorMin = new Vector2(1f, 1f);
        card.anchorMax = new Vector2(1f, 1f);
        card.pivot = new Vector2(1f, 1f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(340f, cardHeight);
        var cardImage = card.gameObject.AddComponent<Image>();
        cardImage.color = new Color(0.1f, 0.09f, 0.14f, 0.92f);
        var cardButton = card.gameObject.AddComponent<Button>();
        cardButton.targetGraphic = cardImage;
        cardButton.onClick.AddListener(() =>
        {
            tasksExpanded = !tasksExpanded;
            RebuildTasks();
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiSelect : null, 0.45f);
        });

        var header = UiFactory.Label(card, allDone ? "Tasks" : "Current task", 18, TextAnchor.UpperLeft, new Color(0.78f, 0.65f, 1f));
        header.rectTransform.anchorMin = new Vector2(0f, 1f);
        header.rectTransform.anchorMax = new Vector2(1f, 1f);
        header.rectTransform.pivot = new Vector2(0f, 1f);
        header.rectTransform.anchoredPosition = new Vector2(16f, -10f);
        header.rectTransform.sizeDelta = new Vector2(-32f, 24f);

        var progressLabel = UiFactory.Label(card, progress, 18, TextAnchor.UpperRight, new Color(0.75f, 0.72f, 0.8f));
        progressLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
        progressLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        progressLabel.rectTransform.pivot = new Vector2(1f, 1f);
        progressLabel.rectTransform.anchoredPosition = new Vector2(-16f, -10f);
        progressLabel.rectTransform.sizeDelta = new Vector2(-32f, 24f);

        float bodyTop = -38f;
        float textLeft = 16f;
        if (!allDone && tasks[currentIndex].picture && tasks[currentIndex].pictureSprite != null)
        {
            var frame = UiFactory.Rect(card, "CurrentPicture");
            frame.anchorMin = new Vector2(0f, 1f);
            frame.anchorMax = new Vector2(0f, 1f);
            frame.pivot = new Vector2(0f, 1f);
            frame.anchoredPosition = new Vector2(14f, bodyTop + 2f);
            frame.sizeDelta = new Vector2(44f, 44f);
            var image = frame.gameObject.AddComponent<Image>();
            image.sprite = tasks[currentIndex].pictureSprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            textLeft = 68f;
        }

        var current = UiFactory.Label(card, currentLine, 24, TextAnchor.UpperLeft, Color.white);
        current.rectTransform.anchorMin = new Vector2(0f, 1f);
        current.rectTransform.anchorMax = new Vector2(1f, 1f);
        current.rectTransform.pivot = new Vector2(0f, 1f);
        current.rectTransform.anchoredPosition = new Vector2(textLeft, bodyTop - 2f);
        current.rectTransform.sizeDelta = new Vector2(-(textLeft + 16f), 52f);
        current.horizontalOverflow = HorizontalWrapMode.Wrap;
        current.verticalOverflow = VerticalWrapMode.Truncate;

        var tipLabel = UiFactory.Label(card, tip, 16, TextAnchor.LowerLeft, new Color(0.65f, 0.62f, 0.7f));
        tipLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
        tipLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
        tipLabel.rectTransform.pivot = new Vector2(0f, 0f);
        tipLabel.rectTransform.anchoredPosition = new Vector2(16f, 10f);
        tipLabel.rectTransform.sizeDelta = new Vector2(-32f, 22f);

        if (!tasksExpanded)
        {
            PlayText.FadeRise(current, -10f, 0.3f, 0f);
            return;
        }

        float y = -112f;
        for (int i = 0; i < tasks.Count; i++)
        {
            var task = tasks[i];
            bool complete = (done & (1UL << i)) != 0;
            bool isCurrent = i == currentIndex;
            var row = UiFactory.Rect(card, "TaskRow" + i);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, y);
            row.sizeDelta = new Vector2(-20f, 68f);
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
            statusLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            statusLabel.rectTransform.pivot = new Vector2(0f, 1f);
            statusLabel.rectTransform.anchoredPosition = new Vector2(12f, -6f);
            statusLabel.rectTransform.sizeDelta = new Vector2(-24f, 20f);

            float rowTextLeft = 12f;
            if (task.picture && task.pictureSprite != null)
            {
                var frame = UiFactory.Rect(row, "Picture");
                frame.anchorMin = new Vector2(0f, 0.5f);
                frame.anchorMax = new Vector2(0f, 0.5f);
                frame.pivot = new Vector2(0f, 0.5f);
                frame.anchoredPosition = new Vector2(10f, -4f);
                frame.sizeDelta = new Vector2(40f, 40f);
                var image = frame.gameObject.AddComponent<Image>();
                image.sprite = task.pictureSprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                rowTextLeft = 58f;
            }

            var body = UiFactory.Label(row, TaskLine(task), 20, TextAnchor.UpperLeft, complete ? new Color(0.62f, 0.62f, 0.66f) : Color.white);
            body.rectTransform.anchorMin = new Vector2(0f, 0f);
            body.rectTransform.anchorMax = new Vector2(1f, 1f);
            body.rectTransform.offsetMin = new Vector2(rowTextLeft, 8f);
            body.rectTransform.offsetMax = new Vector2(-10f, -26f);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Truncate;
            PlayText.FadeRise(body, -8f, 0.28f, 0.04f * i);
            y -= 76f;
        }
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

    static string Hint()
    {
        switch (PartyMember.LocalRole)
        {
            case RoleId.Present: return "Move  WASD     Use  E";
            case RoleId.Past: return "Hold mouse or F on a fallen way to wind and keep it open";
            case RoleId.Future: return "Tasks in the corner. Point danger  Q or click";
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

    void BuildPastAbilityBars(Transform hud)
    {
        pastBarsRoot = UiFactory.Rect(hud, "PastAbilityBars");
        LayoutPastBarsFullscreen();
        pastBarsRoot.gameObject.SetActive(false);

        pastWindLabel = UiFactory.Label(pastBarsRoot, "Wind-up", 18, TextAnchor.MiddleLeft, new Color(0.75f, 0.88f, 1f));
        pastWindLabel.rectTransform.anchorMin = new Vector2(0f, 0.55f);
        pastWindLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        pastWindLabel.rectTransform.offsetMin = Vector2.zero;
        pastWindLabel.rectTransform.offsetMax = Vector2.zero;

        pastWindFill = MakeBar(pastBarsRoot, "WindFill", new Vector2(0f, 0.32f), new Vector2(1f, 0.52f), new Color(0.35f, 0.7f, 1f));
        pastHoldLabel = UiFactory.Label(pastBarsRoot, "Hold open", 18, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.65f));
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

        bool pastView = SoloPlay.Active || PartyMember.LocalRole == RoleId.Past;
        bool hideForStory = storyPlaying || (story != null && story.activeSelf) || storyClosing;
        if (!pastView || hideForStory || director == null || flow == null || !flow.IsSpawned || director.level == null
            || !flow.IntroClear.Value || flow.Ended.Value)
        {
            pastBarsRoot.gameObject.SetActive(false);
            return;
        }

        if (SoloPlay.Active && splitLabels != null && pastBarsRoot.parent != splitLabels.transform)
        {
            PlacePastBarsInPane(splitLabels.GetComponent<RectTransform>());
        }
        else if (!SoloPlay.Active && hudCanvas != null && pastBarsRoot.parent != hudCanvas.transform)
        {
            pastBarsRoot.SetParent(hudCanvas.transform, false);
            LayoutPastBarsFullscreen();
        }

        pastBarsRoot.gameObject.SetActive(true);

        float wind01 = 0f;
        float hold01 = 0f;
        float now = (float)flow.ServerNow;
        float windup = Mathf.Max(0.05f, director.level.windup);
        float hold = Mathf.Max(0.05f, director.level.openWindow);
        bool winding = false;
        bool holding = false;
        bool aimed = director.HoveredPastIndex >= 0;

        for (int i = 0; i < flow.Pieces.Count; i++)
        {
            var state = flow.Pieces[i];
            if ((state.flags & PieceFlags.Winding) != 0)
            {
                winding = true;
                float left = Mathf.Max(0f, state.until - now);
                wind01 = 1f - Mathf.Clamp01(left / windup);
                break;
            }

            if ((state.flags & PieceFlags.Open) != 0)
            {
                holding = true;
                wind01 = 1f;
                float left = Mathf.Max(0f, state.until - now);
                hold01 = Mathf.Clamp01(left / hold);
                break;
            }
        }

        SetBarFill(pastWindFill, winding ? wind01 : (holding ? 1f : 0f));
        SetBarFill(pastHoldFill, holding ? hold01 : 0f);
        pastWindLabel.text = winding ? "Wind-up" : (holding ? "Holding open" : (aimed ? "Hold mouse / F" : "Aim a wreck"));
        pastHoldLabel.text = holding ? "Hold open" : "Hold open";
        pastHoldLabel.gameObject.SetActive(true);
        pastHoldFill.transform.parent.gameObject.SetActive(true);
    }

    public void Focus(Vector3 world, bool instant)
    {
        world.z = -10f;
        if (instant)
        {
            cam.transform.position = world;
            if (camPast != null)
            {
                camPast.transform.position = world;
            }

            if (camFuture != null)
            {
                camFuture.transform.position = world;
            }
        }
    }

    public void Follow(Vector3 world)
    {
        var feel = FeelSettings.Current;
        world.z = -10f;
        if (Time.unscaledTime < shakeUntil)
        {
            float span = Mathf.Max(0.01f, feel.cameraShakeSeconds);
            float left = (shakeUntil - Time.unscaledTime) / span;
            world += (Vector3)(Random.insideUnitCircle * shakeStrength * left);
        }

        FollowCam(cam, 0, world, feel.cameraFollowTime);
        if (SoloPlay.Active)
        {
            FollowCam(camPast, 1, world, feel.cameraFollowTime);
            FollowCam(camFuture, 2, world, feel.cameraFollowTime);
        }
    }

    void FollowCam(Camera target, int index, Vector3 world, float damp)
    {
        if (target == null)
        {
            return;
        }

        target.transform.position = Vector3.SmoothDamp(target.transform.position, world, ref followVelocities[index], damp);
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
        if (ending.activeSelf)
        {
            return;
        }

        ending.SetActive(true);
        endingGroup.alpha = 0f;
        const string lines = "The play is over.\n\nYou made it back.\nChristmas is saved.";
        endingText.text = string.Empty;
        endingGroup.DOFade(1f, 0.55f).SetEase(Ease.OutQuad).SetLink(ending);
        ending.transform.localScale = Vector3.one * 0.94f;
        ending.transform.DOScale(1f, 0.55f).SetEase(Ease.OutBack).SetLink(ending);
        PlayText.Typewriter(endingText, lines, charsPerSecond: 28f);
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
        if (!SoloPlay.Active || camera != owned)
        {
            return;
        }

        Shader.SetGlobalFloat("_CarolCamGray", futureView ? 1f : 0f);
        Shader.SetGlobalFloat("_CarolCamFuture", futureView ? 1f : 0f);
        Shader.SetGlobalFloat("_CarolPastView", pastView ? 1f : 0f);
    }
}


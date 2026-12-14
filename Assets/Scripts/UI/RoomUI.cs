using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using DG.Tweening;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class RoomUI : MonoBehaviour
{
    enum Screen
    {
        Home,
        Join,
        Lobby
    }

    Screen screen = Screen.Home;
    bool busy;
    bool menuFading;
    string statusMessage = string.Empty;
    /// <summary>Host opened an existing save; Play will resume it.</summary>
    string openedRoomId = string.Empty;

    GameObject homeRow;
    GameObject joinRow;
    GameObject lobbyRow;
    Transform roomsContent;
    TMP_InputField joinCodeField;
    TMP_Text homeStatus;
    TMP_Text joinStatus;
    TMP_Text codeLabel;
    Button copyCode;
    TMP_Text copyCodeLabel;
    float copyFlashUntil;
    Button play;
    Button leave;
    GameObject soloPanel;
    readonly RoleCard[] cards = new RoleCard[3];
    RoleCard timeCard;
    readonly List<GameObject> roomRows = new List<GameObject>();
    GameObject roomRowTemplate;
    GameObject emptyRoomTemplate;

    // Visual order: Past | Present | Future (Present centered).
    static readonly byte[] SlotRoles = { RoleId.Past, RoleId.Present, RoleId.Future };
    static readonly string[] Names = { "Past", "Present", "Future" };
    static readonly string[] Blurbs =
    {
        StoryScripts.MenuPast,
        StoryScripts.MenuPresent,
        StoryScripts.MenuFuture
    };
    static readonly Color[] Colors =
    {
        RoleId.Accent(RoleId.Past),
        RoleId.Accent(RoleId.Present),
        RoleId.Accent(RoleId.Future)
    };

    const string EmptyRoomsCopy = "No rooms yet. Create one — player count sets the available roles.";
    const string SampleRoomName = "Room name";
    const string SampleRoomWhen = "Just now";

    string homeIdle = "1 player = Present & Past & Future · 2 players = Present/Past & Future · 3 players= Present/Past/Future";
    string copyIdle = "Copy";

    public class RoleCard
    {
        public byte role;
        public RectTransform root;
        public Button button;
        public Image fill;
        public Image glow;
        public Image figure;
        public Image figureMate;
        public Image rim;
        public bool hovered;
        public TMP_Text title;
        public TMP_Text blurb;
        public TMP_Text movement;
        public TMP_Text status;
        public GameObject takenBanner;
        public Image takenVeil;
        public TMP_Text takenLabel;
        public bool wasMine;
        public bool wasTakenByOther;
        public Tween shine;
    }

    public struct RoomTemplateReport
    {
        public GameObject roomRow;
        public GameObject emptyRoom;
        public bool addedRow;
        public bool addedEmpty;
    }

    /// <summary>Bump when room chrome (parallax / containers) changes so play rebuilds past the authored scene.</summary>
    const int RoomChromeVersion = 3;

    void Awake()
    {
        Stage.Ensure();
        Stage.Current?.SetLobbyHud(true);
        SoundPlayer.PlayMenuMusic();
        var canvas = transform.Find("RoomCanvas");

        // Play always rebuilds — the Room.unity canvas is an old flat Panel without title parallax / Container frames.
        if (Application.isPlaying)
        {
            if (canvas != null)
                DestroyImmediate(canvas.gameObject);
            homeRow = null;
            joinRow = null;
            lobbyRow = null;
            Build();
            Show(Screen.Home);
            return;
        }

        if (canvas != null)
        {
            Bind(canvas);
            var roomCanvas = canvas.GetComponent<Canvas>();
            if (roomCanvas != null)
                roomCanvas.sortingOrder = 400;
        }

        if (homeRow == null || joinRow == null || lobbyRow == null)
        {
            if (canvas != null)
                DestroyImmediate(canvas.gameObject);
            Build();
        }
        else
        {
            EnsureRoomChrome(canvas != null ? canvas : transform);
        }

        Show(Screen.Home);
    }

    static void EnsureRoomChrome(Transform canvasRoot)
    {
        if (canvasRoot == null)
            return;

        // Kill the old solid full-screen wash — it sat on top of any parallax we added.
        for (int i = canvasRoot.childCount - 1; i >= 0; i--)
        {
            var child = canvasRoot.GetChild(i);
            if (child == null || child.name == "TitleParallax")
                continue;
            if (child.name != "Panel" && child.name != "Background")
                continue;
            var image = child.GetComponent<Image>();
            if (image != null)
                DestroyImmediate(child.gameObject);
        }

        if (canvasRoot.Find("TitleParallax") == null)
            UiArt.BuildTitleParallax(canvasRoot);

        DressNamedContainer(canvasRoot, "RoomsScroll");
        DressNamedContainer(canvasRoot, "SoloPanel");
        DressNamedContainer(canvasRoot, "Input");
        var faces = canvasRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < faces.Length; i++)
        {
            if (faces[i] == null)
                continue;
            if (faces[i].name == "Face" || faces[i].name == "RoomsScroll" || faces[i].name == "SoloPanel")
            {
                var image = faces[i].GetComponent<Image>();
                if (image != null)
                    UiArt.DressContainer(image);
            }

            if (faces[i].parent != null && faces[i].parent.name == "RoomsScroll"
                && faces[i].name != "Viewport" && faces[i].name != "Content"
                && faces[i].GetComponent<HorizontalLayoutGroup>() != null)
            {
                var image = faces[i].GetComponent<Image>();
                if (image != null)
                    UiArt.DressContainer(image);
            }
        }

        // Marker so we can detect stale canvases later if needed.
        var marker = canvasRoot.Find("_RoomChrome");
        if (marker == null)
        {
            var go = new GameObject("_RoomChrome");
            go.transform.SetParent(canvasRoot, false);
            marker = go.transform;
        }

        var tag = marker.GetComponent<RoomChromeMarker>() ?? marker.gameObject.AddComponent<RoomChromeMarker>();
        tag.version = RoomChromeVersion;
    }

    static void DressNamedContainer(Transform root, string name)
    {
        var t = FindDeep(root, name);
        if (t == null)
            return;
        var image = t.GetComponent<Image>();
        if (image != null)
            UiArt.DressContainer(image);
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root == null)
            return null;
        if (root.name == name)
            return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var hit = FindDeep(root.GetChild(i), name);
            if (hit != null)
                return hit;
        }

        return null;
    }

    void OnDestroy()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnDisconnected;
        }
    }

    void Build()
    {
        var canvasObject = new GameObject("RoomCanvas");
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Above Stage HUD (200). Stage.Ensure() runs on this scene and would eat clicks otherwise.
        canvas.sortingOrder = 400;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObject.AddComponent<GraphicRaycaster>();

        // Same title-screen parallax as Main Menu (Back / Middle / Front).
        UiArt.BuildTitleParallax(canvasObject.transform);
        var title = UiFactory.Label(canvasObject.transform, "The Christmas Flee: Feathers and Souls", 52, TextAnchor.MiddleCenter, new Color(0.74f, 0.18f, 0.18f));
        title.gameObject.name = "Title";
        Tag(title.gameObject, RoomMenuTag.Kind.Title);
        title.rectTransform.anchorMin = new Vector2(0.1f, 0.9f);
        title.rectTransform.anchorMax = new Vector2(0.9f, 0.98f);
        title.rectTransform.offsetMin = Vector2.zero;
        title.rectTransform.offsetMax = Vector2.zero;
        var titleRest = title.rectTransform.anchoredPosition;
        if (Application.isPlaying)
        {
            PlayText.FadeRise(title, -24f, 0.7f).OnComplete(() =>
            {
                title.rectTransform.anchoredPosition = titleRest;
                title.rectTransform.DOAnchorPosY(titleRest.y + 6f, 2.4f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetLink(title.gameObject);
            });
        }

        homeRow = FullLayer(canvasObject.transform, "Home");
        Tag(homeRow, RoomMenuTag.Kind.Home);
        var roomsTitle = UiFactory.Label(homeRow.transform, "Your rooms", 32, TextAnchor.MiddleCenter, new Color(0.95f, 0.9f, 0.8f));
        roomsTitle.rectTransform.anchoredPosition = new Vector2(0f, 300f);
        roomsTitle.rectTransform.sizeDelta = new Vector2(800f, 40f);

        var scrollRoot = UiFactory.Rect(homeRow.transform, "RoomsScroll");
        scrollRoot.anchorMin = new Vector2(0.5f, 0.5f);
        scrollRoot.anchorMax = new Vector2(0.5f, 0.5f);
        scrollRoot.anchoredPosition = new Vector2(0f, 24f);
        scrollRoot.sizeDelta = new Vector2(920f, 408f);
        var scrollImage = scrollRoot.gameObject.AddComponent<Image>();
        scrollImage.color = Color.white;
        UiArt.DressContainer(scrollImage);
        var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        var viewport = UiFactory.Rect(scrollRoot, "Viewport");
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(8f, 8f);
        viewport.offsetMax = new Vector2(-8f, -8f);
        viewport.gameObject.AddComponent<RectMask2D>();
        roomsContent = UiFactory.Rect(viewport, "Content");
        var contentRect = (RectTransform)roomsContent;
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = new Vector2(0f, 0f);
        var layout = roomsContent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.spacing = 10f;
        layout.padding = new RectOffset(8, 8, 8, 8);
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        roomsContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = contentRect;
        Tag(roomsContent.gameObject, RoomMenuTag.Kind.RoomsContent);
        roomRowTemplate = CreateRoomRow(roomsContent, "RoomRow", SampleRoomName, SampleRoomWhen, true);
        emptyRoomTemplate = CreateEmptyRow(roomsContent, EmptyRoomsCopy, true);

        var homeButtonSize = new Vector2(320f, 122f);
        var create = UiFactory.Button(homeRow.transform, "Create", new Vector2(-220f, -292f), homeButtonSize);
        Tag(create.gameObject, RoomMenuTag.Kind.CreateRoom);
        create.onClick.AddListener(CreateNewRoom);
        var joinButton = UiFactory.Button(homeRow.transform, "Join", new Vector2(220f, -292f), homeButtonSize);
        Tag(joinButton.gameObject, RoomMenuTag.Kind.JoinRoom);
        joinButton.onClick.AddListener(() =>
            {
                statusMessage = string.Empty;
                if (joinStatus != null)
                {
                    joinStatus.text = string.Empty;
                }

                ShowFaded(Screen.Join);
            });
        var mainMenu = UiFactory.Button(homeRow.transform, "Back", new Vector2(0f, -426f), homeButtonSize);
        Tag(mainMenu.gameObject, RoomMenuTag.Kind.MainMenu);
        mainMenu.onClick.AddListener(GoToMainMenu);
        homeStatus = UiFactory.Label(homeRow.transform, homeIdle, 20, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.82f));
        Tag(homeStatus.gameObject, RoomMenuTag.Kind.HomeStatus);
        homeStatus.rectTransform.anchoredPosition = new Vector2(0f, 254f);
        homeStatus.rectTransform.sizeDelta = new Vector2(1150f, 38f);

        joinRow = FullLayer(canvasObject.transform, "Join");
        Tag(joinRow, RoomMenuTag.Kind.Join);
        var joinTitle = UiFactory.Label(joinRow.transform, "Join with code", 36, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.75f));
        joinTitle.rectTransform.anchoredPosition = new Vector2(0f, 210f);
        joinTitle.rectTransform.sizeDelta = new Vector2(800f, 48f);
        const float codeY = 120f;
        var codeSize = new Vector2(420f, 72f);
        joinCodeField = MakeInput(joinRow.transform, "", new Vector2(0f, codeY), codeSize);
        joinCodeField.characterLimit = 8;
        Tag(joinCodeField.gameObject, RoomMenuTag.Kind.JoinCode);
        // Use the scaled button height and leave room for the hover animation.
        float buttonHeight = UiFactory.MenuButtonSize.y;
        float connectY = codeY - (codeSize.y + buttonHeight) * 0.5f - 48f;
        float backY = connectY - buttonHeight - 30f;
        var connect = UiFactory.MenuButton(joinRow.transform, "Connect", new Vector2(0f, connectY));
        Tag(connect.gameObject, RoomMenuTag.Kind.Connect);
        connect.onClick.AddListener(JoinWithCode);
        var back = UiFactory.MenuButton(joinRow.transform, "Back", new Vector2(0f, backY));
        Tag(back.gameObject, RoomMenuTag.Kind.JoinBack);
        back.onClick.AddListener(() => ShowFaded(Screen.Home));
        joinStatus = UiFactory.Label(joinRow.transform, "", 22, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.82f));
        Tag(joinStatus.gameObject, RoomMenuTag.Kind.JoinStatus);
        joinStatus.rectTransform.anchoredPosition = new Vector2(0f, backY - buttonHeight * 0.5f - 52f);
        joinStatus.rectTransform.sizeDelta = new Vector2(900f, 60f);

        lobbyRow = FullLayer(canvasObject.transform, "Lobby");
        Tag(lobbyRow, RoomMenuTag.Kind.Lobby);

        // Keep Copy close to the rendered join code.
        var codeRow = UiFactory.Rect(lobbyRow.transform, "CodeRow");
        codeRow.anchorMin = new Vector2(0.5f, 1f);
        codeRow.anchorMax = new Vector2(0.5f, 1f);
        codeRow.pivot = new Vector2(0.5f, 1f);
        codeRow.anchoredPosition = new Vector2(0f, -110f);
        codeRow.sizeDelta = new Vector2(980f, 56f);
        var codeLayout = codeRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        codeLayout.childAlignment = TextAnchor.MiddleCenter;
        codeLayout.spacing = 12f;
        codeLayout.childControlWidth = true;
        codeLayout.childControlHeight = false;
        codeLayout.childForceExpandWidth = false;
        codeLayout.childForceExpandHeight = false;
        codeLayout.childScaleWidth = true;
        codeLayout.childScaleHeight = true;

        codeLabel = UiFactory.Label(codeRow, "", 36, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.7f));
        Tag(codeLabel.gameObject, RoomMenuTag.Kind.CodeLabel);
        codeLabel.rectTransform.sizeDelta = new Vector2(0f, 56f);
        codeLabel.textWrappingMode = TextWrappingModes.NoWrap;

        copyCode = UiFactory.Button(codeRow, "Copy", Vector2.zero, new Vector2(122f, 46f));
        Tag(copyCode.gameObject, RoomMenuTag.Kind.CopyCode);
        var copyLayout = copyCode.gameObject.AddComponent<LayoutElement>();
        copyLayout.preferredWidth = UiFactory.MenuButtonNative.x;
        copyCode.onClick.AddListener(CopyJoinCode);
        copyCodeLabel = copyCode.GetComponentInChildren<TMP_Text>();
        copyCode.gameObject.SetActive(false);

        // Middle: role cards (2–3 players) or a solo callout (1 player).
        float[] xs = { -520f, 0f, 520f };
        for (int i = 0; i < 3; i++)
        {
            cards[i] = BuildRoleCard(lobbyRow.transform, i, xs[i]);
        }

        timeCard = BuildTimeCard(lobbyRow.transform);
        soloPanel = BuildSoloPanel(lobbyRow.transform);
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].root.gameObject.SetActive(false);
        }

        if (timeCard != null)
        {
            timeCard.root.gameObject.SetActive(false);
        }


        play = UiFactory.MenuButton(lobbyRow.transform, "Play", Vector2.zero);
        Tag(play.gameObject, RoomMenuTag.Kind.Play);
        var playRect = play.GetComponent<RectTransform>();
        playRect.anchorMin = new Vector2(0.5f, 0f);
        playRect.anchorMax = new Vector2(0.5f, 0f);
        playRect.pivot = new Vector2(0.5f, 0f);
        playRect.anchoredPosition = new Vector2(-260f, 36f);
        play.onClick.AddListener(StartPlay);

        leave = UiFactory.MenuButton(lobbyRow.transform, "Leave", Vector2.zero);
        Tag(leave.gameObject, RoomMenuTag.Kind.Leave);
        var leaveRect = leave.GetComponent<RectTransform>();
        leaveRect.anchorMin = new Vector2(0.5f, 0f);
        leaveRect.anchorMax = new Vector2(0.5f, 0f);
        leaveRect.pivot = new Vector2(0.5f, 0f);
        leaveRect.anchoredPosition = new Vector2(260f, 36f);
        leave.onClick.AddListener(LeaveSession);
        copyIdle = copyCodeLabel != null ? copyCodeLabel.text : "Copy";
        Tag(soloPanel, RoomMenuTag.Kind.SoloPanel);
        ApplyRoomBodyFonts(canvasObject.transform);
        if (!Application.isPlaying)
        {
            joinRow.SetActive(false);
            lobbyRow.SetActive(false);
        }
    }

    static void ApplyRoomBodyFonts(Transform root) => UiArt.ApplyRegularFonts(root);

    static GameObject BuildSoloPanel(Transform parent)
    {
        var shell = UiFactory.Rect(parent, "SoloPanel");
        shell.anchorMin = new Vector2(0.5f, 0.5f);
        shell.anchorMax = new Vector2(0.5f, 0.5f);
        shell.pivot = new Vector2(0.5f, 0.5f);
        shell.anchoredPosition = new Vector2(0f, 24f);
        shell.sizeDelta = new Vector2(720f, 280f);

        var fill = shell.gameObject.AddComponent<Image>();
        fill.color = Color.white;
        fill.raycastTarget = false;
        UiArt.DressContainer(fill);

        var heading = UiFactory.Label(shell, "Hosting alone", 40, TextAnchor.MiddleCenter, new Color(0.52f, 0.34f, 0.1f));
        heading.rectTransform.anchorMin = new Vector2(0.08f, 0.55f);
        heading.rectTransform.anchorMax = new Vector2(0.92f, 0.88f);
        heading.rectTransform.offsetMin = Vector2.zero;
        heading.rectTransform.offsetMax = Vector2.zero;

        var body = UiFactory.Label(
            shell,
            "Press Play to control Present, Past, and Future yourself.\nShare the code for friends to join.",
            24,
            TextAnchor.MiddleCenter,
            new Color(0.34f, 0.22f, 0.12f));
        body.rectTransform.anchorMin = new Vector2(0.1f, 0.12f);
        body.rectTransform.anchorMax = new Vector2(0.9f, 0.55f);
        body.rectTransform.offsetMin = Vector2.zero;
        body.rectTransform.offsetMax = Vector2.zero;

        return shell.gameObject;
    }

    RoleCard BuildRoleCard(Transform parent, int slot, float x, string movementCopy = null)
    {
        byte role = SlotRoles[slot];
        bool present = role == RoleId.Present;
        float width = present ? 460f : 440f;
        float height = present ? 540f : 520f;

        var shell = UiFactory.Rect(parent, Names[slot]);
        shell.anchorMin = new Vector2(0.5f, 0.5f);
        shell.anchorMax = new Vector2(0.5f, 0.5f);
        shell.pivot = new Vector2(0.5f, 0.5f);
        shell.anchoredPosition = new Vector2(x, 36f);
        shell.sizeDelta = new Vector2(width, height);

        var glowRect = UiFactory.Rect(shell, "Glow");
        glowRect.anchorMin = Vector2.zero;
        glowRect.anchorMax = Vector2.one;
        glowRect.offsetMin = new Vector2(-20f, -20f);
        glowRect.offsetMax = new Vector2(20f, 20f);
        var glow = glowRect.gameObject.AddComponent<Image>();
        var glowColor = Colors[slot];
        glowColor.a = 0f;
        glow.color = glowColor;
        glow.raycastTarget = false;

        var face = UiFactory.Rect(shell, "Face");
        face.anchorMin = Vector2.zero;
        face.anchorMax = Vector2.one;
        face.offsetMin = Vector2.zero;
        face.offsetMax = Vector2.zero;
        var fill = face.gameObject.AddComponent<Image>();
        fill.color = Color.white;
        UiArt.DressContainer(fill);
        var button = shell.gameObject.AddComponent<Button>();
        button.targetGraphic = fill;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        colors.pressedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.85f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.transition = Selectable.Transition.None;
        int captured = slot;
        button.onClick.AddListener(() => Choose(SlotRoles[captured]));

        var rim = UiFactory.Rect(face, "Rim");
        rim.anchorMin = Vector2.zero;
        rim.anchorMax = Vector2.one;
        rim.offsetMin = new Vector2(4f, 4f);
        rim.offsetMax = new Vector2(-4f, -4f);
        var rimImage = rim.gameObject.AddComponent<Image>();
        rimImage.color = new Color(Colors[slot].r, Colors[slot].g, Colors[slot].b, 0.22f);
        rimImage.raycastTarget = false;

        var figure = UiFactory.Rect(face, "Figure");
        figure.anchorMin = new Vector2(0.5f, 1f);
        figure.anchorMax = new Vector2(0.5f, 1f);
        figure.pivot = new Vector2(0.5f, 1f);
        figure.anchoredPosition = new Vector2(0f, -36f);
        figure.sizeDelta = new Vector2(present ? 140f : 132f, present ? 140f : 132f);
        var figureImage = figure.gameObject.AddComponent<Image>();
        figureImage.color = Color.white;
        figureImage.preserveAspect = true;
        figureImage.raycastTarget = false;
        ApplyRoleSprite(figureImage, role);

        var name = UiFactory.Label(face, Names[slot], 40, TextAnchor.UpperCenter, Colors[slot]);
        name.gameObject.name = "Title";
        name.rectTransform.anchorMin = new Vector2(0.08f, 1f);
        name.rectTransform.anchorMax = new Vector2(0.92f, 1f);
        name.rectTransform.pivot = new Vector2(0.5f, 1f);
        name.rectTransform.anchoredPosition = new Vector2(0f, -198f);
        name.rectTransform.sizeDelta = new Vector2(0f, 56f);

        const float statusBottom = 28f;
        const float statusHeight = 40f;
        const float textGap = 16f;
        const float movementHeight = 30f;
        const float movementBottom = statusBottom + statusHeight + textGap;
        var bodyColor = new Color(0.9f, 0.88f, 0.84f);
        var body = UiFactory.Label(face, Blurbs[slot], 22, TextAnchor.UpperLeft, bodyColor);
        body.gameObject.name = "Blurb";
        body.rectTransform.anchorMin = new Vector2(0.09f, 0f);
        body.rectTransform.anchorMax = new Vector2(0.91f, 1f);
        body.rectTransform.offsetMin = new Vector2(0f, movementBottom + movementHeight + textGap);
        body.rectTransform.offsetMax = new Vector2(0f, -255f);
        body.enableAutoSizing = true;
        body.fontSizeMin = 18f;
        body.fontSizeMax = 22f;

        movementCopy ??= present ? "Moves the group." : "Follows Present automatically.";
        var movement = UiFactory.Label(face, movementCopy, 20, TextAnchor.MiddleCenter, bodyColor);
        movement.gameObject.name = "Movement";
        movement.fontStyle = FontStyles.Bold;
        movement.textWrappingMode = TextWrappingModes.NoWrap;
        movement.enableAutoSizing = true;
        movement.fontSizeMin = 17f;
        movement.fontSizeMax = 20f;
        movement.rectTransform.anchorMin = new Vector2(0.05f, 0f);
        movement.rectTransform.anchorMax = new Vector2(0.95f, 0f);
        movement.rectTransform.pivot = new Vector2(0.5f, 0f);
        movement.rectTransform.anchoredPosition = new Vector2(0f, movementBottom);
        movement.rectTransform.sizeDelta = new Vector2(0f, movementHeight);

        var status = UiFactory.Label(face, "Tap to choose", 24, TextAnchor.MiddleCenter, new Color(0.95f, 0.92f, 0.86f));
        status.gameObject.name = "Status";
        status.rectTransform.anchorMin = new Vector2(0.08f, 0f);
        status.rectTransform.anchorMax = new Vector2(0.92f, 0f);
        status.rectTransform.pivot = new Vector2(0.5f, 0f);
        status.rectTransform.anchoredPosition = new Vector2(0f, statusBottom);
        status.rectTransform.sizeDelta = new Vector2(0f, statusHeight);

        var takenBanner = new GameObject("TakenBanner");
        takenBanner.transform.SetParent(face, false);
        var takenRect = takenBanner.AddComponent<RectTransform>();
        takenRect.anchorMin = Vector2.zero;
        takenRect.anchorMax = Vector2.one;
        takenRect.offsetMin = Vector2.zero;
        takenRect.offsetMax = Vector2.zero;
        var veil = takenBanner.AddComponent<Image>();
        veil.color = new Color(0.05f, 0.04f, 0.06f, 0.72f);
        veil.raycastTarget = false;
        var takenLabel = UiFactory.Label(takenBanner.transform, "TAKEN", 56, TextAnchor.MiddleCenter, new Color(1f, 0.45f, 0.42f));
        takenLabel.fontStyle = FontStyles.Bold;
        takenLabel.rectTransform.anchorMin = new Vector2(0.1f, 0.35f);
        takenLabel.rectTransform.anchorMax = new Vector2(0.9f, 0.65f);
        takenLabel.rectTransform.offsetMin = Vector2.zero;
        takenLabel.rectTransform.offsetMax = Vector2.zero;
        takenBanner.SetActive(false);

        shell.localScale = Vector3.one;

        Tag(shell.gameObject, slot == 0 ? RoomMenuTag.Kind.CardPast : slot == 1 ? RoomMenuTag.Kind.CardPresent : RoomMenuTag.Kind.CardFuture);
        var card = PackCard(role, shell, button, fill, glow, figureImage, rimImage, name, body, movement, status, takenBanner, veil, takenLabel);
        var hover = shell.gameObject.AddComponent<CardHover>();
        hover.card = card;
        shell.gameObject.AddComponent<UiButtonMotion>();
        ButtonSFX.Ensure(button);
        return card;
    }

    RoleCard BuildTimeCard(Transform parent)
    {
        var card = BuildRoleCard(parent, 0, 300f, "Both follow Present automatically.");
        card.role = RoleId.Timekeeper;
        card.root.name = "PastAndFuture";
        Tag(card.root.gameObject, RoomMenuTag.Kind.CardTime);
        card.root.sizeDelta = new Vector2(460f, 540f);
        card.title.text = "Past & Future";
        card.title.color = RoleId.Accent(RoleId.Timekeeper);
        card.blurb.text = "The secrets of the past and the promises of the future, all in your hands. Both crucial to the Present.";
        card.figure.color = Colors[0];
        card.figure.rectTransform.sizeDelta = new Vector2(108f, 108f);
        card.figure.rectTransform.anchoredPosition = new Vector2(-64f, -48f);
        card.rim.color = new Color(0.7f, 0.65f, 1f, 0.28f);
        Caption(card.figure.transform, "PAST", Colors[0]);

        var second = UiFactory.Rect(card.figure.transform.parent, "FigureFuture");
        second.anchorMin = card.figure.rectTransform.anchorMin;
        second.anchorMax = card.figure.rectTransform.anchorMax;
        second.pivot = card.figure.rectTransform.pivot;
        second.anchoredPosition = new Vector2(64f, -48f);
        second.sizeDelta = new Vector2(108f, 108f);
        var secondImage = second.gameObject.AddComponent<Image>();
        secondImage.color = Color.white;
        secondImage.preserveAspect = true;
        secondImage.raycastTarget = false;
        ApplyRoleSprite(secondImage, RoleId.Future);
        ApplyRoleSprite(card.figure, RoleId.Past);
        card.figureMate = secondImage;
        Caption(second, "FUTURE", Colors[2]);

        ButtonSFX.Ensure(card.button);
        card.button.onClick.RemoveAllListeners();
        card.button.onClick.AddListener(() => Choose(RoleId.Timekeeper));
        card.root.gameObject.SetActive(false);
        return card;
    }

    static RoleCard PackCard(
        byte role,
        RectTransform shell,
        Button button,
        Image fill,
        Image glow,
        Image figure,
        Image rim,
        TMP_Text name,
        TMP_Text body,
        TMP_Text movement,
        TMP_Text status,
        GameObject takenBanner,
        Image veil,
        TMP_Text takenLabel)
    {
        return new RoleCard
        {
            role = role,
            root = shell,
            button = button,
            fill = fill,
            glow = glow,
            figure = figure,
            rim = rim,
            title = name,
            blurb = body,
            movement = movement,
            status = status,
            takenBanner = takenBanner,
            takenVeil = veil,
            takenLabel = takenLabel
        };
    }

    static GameObject FullLayer(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return go;
    }

    static TMP_InputField MakeInput(Transform parent, string value, Vector2 anchored, Vector2 size)
    {
        var rect = UiFactory.Rect(parent, "Input");
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchored;
        rect.sizeDelta = size;
        var inputImage = rect.gameObject.AddComponent<Image>();
        inputImage.color = Color.white;
        UiArt.DressContainer(inputImage);
        var viewport = UiFactory.Rect(rect, "Viewport");
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(12f, 0f);
        viewport.offsetMax = new Vector2(-12f, 0f);
        var text = UiFactory.Label(viewport, value, 28, TextAnchor.MiddleCenter, Color.white);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        text.raycastTarget = false;
        rect.gameObject.SetActive(false);
        var field = rect.gameObject.AddComponent<TMP_InputField>();
        field.textViewport = viewport;
        field.textComponent = text;
        field.fontAsset = text.font;
        field.text = value;
        rect.gameObject.SetActive(true);
        return field;
    }

    /// <summary>Drop the current menu into the open scene so it can be moved in the editor.</summary>
    public void PlaceMenuInEditor()
    {
        Build();
    }

    /// <summary>Add the editable room-row samples to a menu already saved in the scene.</summary>
    public RoomTemplateReport EnsureRoomTemplates()
    {
        var report = new RoomTemplateReport();
        var canvas = transform.Find("RoomCanvas");
        if (canvas == null)
        {
            return report;
        }

        Transform content = null;
        var tags = canvas.GetComponentsInChildren<RoomMenuTag>(true);
        for (int i = 0; i < tags.Length; i++)
        {
            var tagged = tags[i];
            if (tagged.kind == RoomMenuTag.Kind.RoomsContent)
            {
                content = tagged.transform;
            }
            else if (tagged.kind == RoomMenuTag.Kind.RoomRow && report.roomRow == null)
            {
                report.roomRow = tagged.gameObject;
            }
            else if (tagged.kind == RoomMenuTag.Kind.EmptyRoom && report.emptyRoom == null)
            {
                report.emptyRoom = tagged.gameObject;
            }
        }

        roomRowTemplate = report.roomRow;
        emptyRoomTemplate = report.emptyRoom;
        if (content == null)
        {
            return report;
        }

        if (report.roomRow == null)
        {
            report.roomRow = CreateRoomRow(content, "RoomRow", SampleRoomName, SampleRoomWhen, true);
            report.addedRow = true;
            roomRowTemplate = report.roomRow;
        }

        if (report.emptyRoom == null)
        {
            report.emptyRoom = CreateEmptyRow(content, EmptyRoomsCopy, true);
            report.addedEmpty = true;
            emptyRoomTemplate = report.emptyRoom;
        }

        return report;
    }

    void Bind(Transform canvas)
    {
        var tags = canvas.GetComponentsInChildren<RoomMenuTag>(true);
        for (int i = 0; i < tags.Length; i++)
        {
            var tagged = tags[i];
            switch (tagged.kind)
            {
                case RoomMenuTag.Kind.Home:
                    homeRow = tagged.gameObject;
                    break;
                case RoomMenuTag.Kind.Join:
                    joinRow = tagged.gameObject;
                    break;
                case RoomMenuTag.Kind.Lobby:
                    lobbyRow = tagged.gameObject;
                    break;
                case RoomMenuTag.Kind.RoomsContent:
                    roomsContent = tagged.transform;
                    break;
                case RoomMenuTag.Kind.MainMenu:
                    Wire(tagged.GetComponent<Button>(), GoToMainMenu);
                    break;
                case RoomMenuTag.Kind.CreateRoom:
                    Wire(tagged.GetComponent<Button>(), CreateNewRoom);
                    break;
                case RoomMenuTag.Kind.JoinRoom:
                    Wire(tagged.GetComponent<Button>(), () =>
                    {
                        statusMessage = string.Empty;
                        if (joinStatus != null)
                        {
                            joinStatus.text = string.Empty;
                        }

                        ShowFaded(Screen.Join);
                    });
                    break;
                case RoomMenuTag.Kind.HomeStatus:
                    homeStatus = tagged.GetComponent<TMP_Text>();
                    break;
                case RoomMenuTag.Kind.JoinCode:
                    joinCodeField = tagged.GetComponent<TMP_InputField>();
                    break;
                case RoomMenuTag.Kind.Connect:
                    Wire(tagged.GetComponent<Button>(), JoinWithCode);
                    break;
                case RoomMenuTag.Kind.JoinBack:
                    Wire(tagged.GetComponent<Button>(), () => ShowFaded(Screen.Home));
                    break;
                case RoomMenuTag.Kind.JoinStatus:
                    joinStatus = tagged.GetComponent<TMP_Text>();
                    break;
                case RoomMenuTag.Kind.CodeLabel:
                    codeLabel = tagged.GetComponent<TMP_Text>();
                    break;
                case RoomMenuTag.Kind.CopyCode:
                    copyCode = tagged.GetComponent<Button>();
                    copyCodeLabel = copyCode != null ? copyCode.GetComponentInChildren<TMP_Text>() : null;
                    Wire(copyCode, CopyJoinCode);
                    break;
                case RoomMenuTag.Kind.CardPast:
                    cards[0] = BindRoleCard(tagged.transform, RoleId.Past);
                    break;
                case RoomMenuTag.Kind.CardPresent:
                    cards[1] = BindRoleCard(tagged.transform, RoleId.Present);
                    break;
                case RoomMenuTag.Kind.CardFuture:
                    cards[2] = BindRoleCard(tagged.transform, RoleId.Future);
                    break;
                case RoomMenuTag.Kind.CardTime:
                    timeCard = BindRoleCard(tagged.transform, RoleId.Timekeeper);
                    break;
                case RoomMenuTag.Kind.SoloPanel:
                    soloPanel = tagged.gameObject;
                    break;
                case RoomMenuTag.Kind.LobbyStatus:
                    tagged.gameObject.SetActive(false); // Legacy caption behind Play and Leave.
                    break;
                case RoomMenuTag.Kind.Play:
                    play = tagged.GetComponent<Button>();
                    Wire(play, StartPlay);
                    break;
                case RoomMenuTag.Kind.Leave:
                    leave = tagged.GetComponent<Button>();
                    Wire(leave, LeaveSession);
                    break;
                case RoomMenuTag.Kind.RoomRow:
                    if (roomRowTemplate == null)
                    {
                        roomRowTemplate = tagged.gameObject;
                    }

                    break;
                case RoomMenuTag.Kind.EmptyRoom:
                    if (emptyRoomTemplate == null)
                    {
                        emptyRoomTemplate = tagged.gameObject;
                    }

                    break;
            }
        }

        if (Application.isPlaying)
        {
            HideRoomTemplates();
        }

        if (homeStatus != null && !string.IsNullOrEmpty(homeStatus.text))
        {
            homeIdle = homeStatus.text;
        }

        if (copyCodeLabel != null && !string.IsNullOrEmpty(copyCodeLabel.text))
        {
            copyIdle = copyCodeLabel.text;
        }

        ApplyRoomBodyFonts(canvas);
    }

    RoleCard BindRoleCard(Transform shell, byte role)
    {
        var face = shell.Find("Face");
        var glow = shell.Find("Glow").GetComponent<Image>();
        var fill = face.GetComponent<Image>();
        var button = shell.GetComponent<Button>();
        var rim = face.Find("Rim").GetComponent<Image>();
        var figure = face.Find("Figure").GetComponent<Image>();
        var title = face.Find("Title").GetComponent<TMP_Text>();
        var blurb = face.Find("Blurb").GetComponent<TMP_Text>();
        var movement = face.Find("Movement")?.GetComponent<TMP_Text>();
        var status = face.Find("Status").GetComponent<TMP_Text>();
        var taken = face.Find("TakenBanner").gameObject;
        var veil = taken.GetComponent<Image>();
        var takenLabel = taken.GetComponentInChildren<TMP_Text>(true);
        var card = PackCard(role, shell as RectTransform, button, fill, glow, figure, rim, title, blurb, movement, status, taken, veil, takenLabel);
        var mate = face.Find("FigureFuture");
        if (mate != null)
        {
            card.figureMate = mate.GetComponent<Image>();
        }

        var hover = shell.GetComponent<CardHover>();
        if (hover == null)
        {
            hover = shell.gameObject.AddComponent<CardHover>();
        }

        hover.card = card;
        if (shell.GetComponent<UiButtonMotion>() == null)
        {
            shell.gameObject.AddComponent<UiButtonMotion>();
        }

        if (button != null)
        {
            ButtonSFX.Ensure(button);
            button.onClick.RemoveAllListeners();
            byte chosen = role;
            button.onClick.AddListener(() => Choose(chosen));
        }

        return card;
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

    static void Tag(GameObject go, RoomMenuTag.Kind kind)
    {
        if (go == null)
        {
            return;
        }

        var tag = go.GetComponent<RoomMenuTag>();
        if (tag == null)
        {
            tag = go.AddComponent<RoomMenuTag>();
        }

        tag.kind = kind;
    }

    void Show(Screen next)
    {
        screen = next;
        if (homeRow != null)
        {
            homeRow.SetActive(next == Screen.Home);
        }

        if (joinRow != null)
        {
            joinRow.SetActive(next == Screen.Join);
        }

        if (lobbyRow != null)
        {
            lobbyRow.SetActive(next == Screen.Lobby);
        }
        if (next == Screen.Lobby)
        {
            if (soloPanel != null && !soloPanel.activeSelf)
            {
                ApplyCast(1, false);
            }

            if (codeLabel != null && string.IsNullOrEmpty(codeLabel.text))
            {
                var code = RelayConnection.LastJoinCode;
                codeLabel.text = string.IsNullOrEmpty(code) ? "Room open" : "Join Code: " + code;
            }
        }

        if (next == Screen.Home)
        {
            RefreshRoomsList();
            if (homeStatus != null)
            {
                homeStatus.text = string.IsNullOrEmpty(statusMessage) ? homeIdle : statusMessage;
            }
        }
    }

    void ShowFaded(Screen next)
    {
        if (screen == next || menuFading)
        {
            return;
        }

        menuFading = true;
        SceneFade.OutThen(() =>
        {
            if (this == null)
            {
                return;
            }

            // Swap only once fully covered, then fade the cutscene out onto the new screen.
            Show(next);
            SceneFade.In(-1f, () =>
            {
                if (this != null)
                {
                    menuFading = false;
                }
            });
        });
    }

    async Task FadeOutThenWorkAsync(Func<Task> work, Screen successScreen)
    {
        menuFading = true;
        await SceneFade.OutAsync();
        try
        {
            await work();
            if (this == null)
            {
                return;
            }

            Show(successScreen);
            await FadeInMenuAsync();
        }
        catch
        {
            if (this != null)
            {
                await FadeInMenuAsync();
            }

            throw;
        }
    }

    Task FadeInMenuAsync()
    {
        var done = new TaskCompletionSource<bool>();
        SceneFade.In(-1f, () =>
        {
            menuFading = false;
            done.TrySetResult(true);
        });
        return done.Task;
    }

    void RefreshRoomsList()
    {
        try
        {
            RebuildRoomRows();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Room list could not be built: " + exception.Message);
        }
    }

    void RebuildRoomRows()
    {
        HideRoomTemplates();
        foreach (var row in roomRows)
        {
            if (row == null || row == roomRowTemplate || row == emptyRoomTemplate)
            {
                continue;
            }

            Destroy(row);
        }

        roomRows.Clear();
        var saves = new List<RoomSaveData>();
        var seen = new HashSet<string>();
        void AddUnique(List<RoomSaveData> batch)
        {
            for (int i = 0; i < batch.Count; i++)
            {
                var save = batch[i];
                if (save == null || string.IsNullOrEmpty(save.roomId) || !seen.Add(save.roomId))
                {
                    continue;
                }

                saves.Add(save);
            }
        }

        AddUnique(HostRoomAutosave.List(false));
        AddUnique(HostRoomAutosave.List(true));
        saves.Sort((a, b) => string.CompareOrdinal(b.savedAtIso, a.savedAtIso));

        if (saves.Count == 0)
        {
            AddEmptyRow(EmptyRoomsCopy);
        }
        else
        {
            foreach (var save in saves)
            {
                AddSaveRow(save);
            }
        }

        if (roomsContent != null)
            ApplyRoomBodyFonts(roomsContent);
    }

    void HideRoomTemplates()
    {
        if (roomRowTemplate != null && roomRowTemplate.activeSelf)
        {
            roomRowTemplate.SetActive(false);
        }

        if (emptyRoomTemplate != null && emptyRoomTemplate.activeSelf)
        {
            emptyRoomTemplate.SetActive(false);
        }
    }

    void AddListHeader(string text)
    {
        var header = UiFactory.Label(roomsContent, text, 22, TextAnchor.MiddleLeft, new Color(0.42f, 0.28f, 0.55f));
        header.rectTransform.sizeDelta = new Vector2(0f, 36f);
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
        roomRows.Add(header.gameObject);
    }

    void AddEmptyRow(string text)
    {
        GameObject empty;
        if (emptyRoomTemplate != null && roomsContent != null)
        {
            empty = Instantiate(emptyRoomTemplate, roomsContent);
            empty.SetActive(true);
            empty.name = "Empty";
            StripKind(empty, RoomMenuTag.Kind.EmptyRoom);
            var label = empty.GetComponent<TMP_Text>();
            if (label == null)
            {
                label = empty.GetComponentInChildren<TMP_Text>(true);
            }

            if (label != null && string.IsNullOrEmpty(label.text))
            {
                label.text = text;
            }
        }
        else
        {
            empty = CreateEmptyRow(roomsContent, text, false);
        }

        roomRows.Add(empty);
    }

    void AddSaveRow(RoomSaveData save)
    {
        var id = save.roomId;
        var title = HostRoomAutosave.DisplayName(save);
        var whenText = RoomWhenText(save);
        GameObject row;
        if (roomRowTemplate != null && roomsContent != null)
        {
            row = Instantiate(roomRowTemplate, roomsContent);
            row.SetActive(true);
            row.name = id;
            StripKind(row, RoomMenuTag.Kind.RoomRow);
        }
        else
        {
            row = CreateRoomRow(roomsContent, id, title, whenText, false);
        }

        ApplyRoomRow(row, id, title, whenText);
        roomRows.Add(row);
    }

    void ApplyRoomRow(GameObject row, string id, string title, string whenText)
    {
        var nameLabel = FindTagged<TMP_Text>(row, RoomMenuTag.Kind.RoomRowName, "Name");
        if (nameLabel != null)
        {
            nameLabel.text = title;
        }

        var whenLabel = FindTagged<TMP_Text>(row, RoomMenuTag.Kind.RoomRowWhen, "When");
        if (whenLabel != null)
        {
            whenLabel.text = whenText;
        }

        var open = FindTagged<Button>(row, RoomMenuTag.Kind.RoomRowJoin, "Join");
        if (open != null)
        {
            DressRoomRowButton(open);
            open.onClick.RemoveAllListeners();
            open.onClick.AddListener(() => OpenRoom(id));
        }

        var delete = FindTagged<Button>(row, RoomMenuTag.Kind.RoomRowDelete, "Delete");
        if (delete != null)
        {
            DressRoomRowButton(delete);
            delete.onClick.RemoveAllListeners();
            delete.onClick.AddListener(() => DeleteRoom(id));
        }
    }

    static string RoomWhenText(RoomSaveData save)
    {
        string when = string.Empty;
        try
        {
            when = HostRoomAutosave.SavedWhen(save);
        }
        catch (Exception)
        {
            when = string.Empty;
        }

        return string.IsNullOrEmpty(when) ? "New" : when;
    }

    GameObject CreateRoomRow(Transform parent, string rowName, string title, string when, bool template)
    {
        var row = UiFactory.Rect(parent, rowName);
        var rowLayout = row.gameObject.AddComponent<LayoutElement>();
        rowLayout.preferredHeight = 76f;
        rowLayout.minHeight = 76f;
        rowLayout.flexibleWidth = 1f;
        var rowImage = row.gameObject.AddComponent<Image>();
        rowImage.color = Color.white;
        UiArt.DressContainer(rowImage);
        var line = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        line.padding = new RectOffset(16, 12, 10, 10);
        line.spacing = 16f;
        line.childAlignment = TextAnchor.MiddleLeft;
        line.childControlWidth = true;
        line.childControlHeight = true;
        line.childForceExpandWidth = false;
        line.childForceExpandHeight = false;

        var label = UiFactory.Label(row, title, 24, TextAnchor.MiddleLeft, new Color(0.32f, 0.2f, 0.1f));
        label.gameObject.name = "Name";
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        var nameLayout = label.gameObject.AddComponent<LayoutElement>();
        nameLayout.flexibleWidth = 1f;
        nameLayout.minWidth = 160f;
        Tag(label.gameObject, RoomMenuTag.Kind.RoomRowName);

        var time = UiFactory.Label(row, when, 22, TextAnchor.MiddleRight, new Color(0.48f, 0.34f, 0.16f));
        time.gameObject.name = "When";
        time.textWrappingMode = TextWrappingModes.NoWrap;
        time.overflowMode = TextOverflowModes.Overflow;
        var timeLayout = time.gameObject.AddComponent<LayoutElement>();
        timeLayout.preferredWidth = 168f;
        timeLayout.minWidth = 168f;
        Tag(time.gameObject, RoomMenuTag.Kind.RoomRowWhen);

        var open = RoomRowButton(row, "Join");
        Tag(open.gameObject, RoomMenuTag.Kind.RoomRowJoin);
        var delete = RoomRowButton(row, "Delete");
        Tag(delete.gameObject, RoomMenuTag.Kind.RoomRowDelete);

        if (template)
        {
            Tag(row.gameObject, RoomMenuTag.Kind.RoomRow);
        }

        return row.gameObject;
    }

    GameObject CreateEmptyRow(Transform parent, string text, bool template)
    {
        var empty = UiFactory.Label(parent, text, 22, TextAnchor.MiddleCenter, new Color(0.4f, 0.28f, 0.16f));
        empty.gameObject.name = template ? "EmptyRoom" : "Empty";
        empty.rectTransform.sizeDelta = new Vector2(0f, 48f);
        empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
        if (template)
        {
            Tag(empty.gameObject, RoomMenuTag.Kind.EmptyRoom);
            empty.gameObject.SetActive(false);
        }

        return empty.gameObject;
    }

    static void StripKind(GameObject go, RoomMenuTag.Kind kind)
    {
        var tag = go.GetComponent<RoomMenuTag>();
        if (tag != null && tag.kind == kind)
        {
            Destroy(tag);
        }
    }

    static T FindTagged<T>(GameObject root, RoomMenuTag.Kind kind, string childName) where T : Component
    {
        var tags = root.GetComponentsInChildren<RoomMenuTag>(true);
        for (int i = 0; i < tags.Length; i++)
        {
            if (tags[i].kind != kind)
            {
                continue;
            }

            var onTag = tags[i].GetComponent<T>();
            if (onTag != null)
            {
                return onTag;
            }

            var nested = tags[i].GetComponentInChildren<T>(true);
            if (nested != null)
            {
                return nested;
            }
        }

        if (string.IsNullOrEmpty(childName))
        {
            return null;
        }

        var child = root.transform.Find(childName);
        if (child == null)
        {
            return null;
        }

        var component = child.GetComponent<T>();
        return component != null ? component : child.GetComponentInChildren<T>(true);
    }

    /// <summary>Compact oval for list rows — smaller than MainMenu Play/Settings bulbs.</summary>
    const float RoomRowButtonScale = 1.15f;
    const int RoomRowButtonFont = 13;

    static Button RoomRowButton(Transform parent, string label)
    {
        var slot = EnsureRoomRowButtonSlot(parent, label + "Slot");
        var button = UiFactory.Button(slot, label, Vector2.zero, UiFactory.MenuButtonNative * RoomRowButtonScale);
        DressRoomRowButton(button);
        return button;
    }

    static RectTransform EnsureRoomRowButtonSlot(Transform row, string slotName)
    {
        float scale = RoomRowButtonScale;
        var visual = UiFactory.MenuButtonNative * scale;
        var slot = UiFactory.Rect(row, slotName);
        var layout = slot.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = visual.x;
        layout.minWidth = visual.x;
        layout.preferredHeight = visual.y;
        layout.minHeight = visual.y;
        layout.flexibleWidth = 0f;
        layout.flexibleHeight = 0f;
        return slot;
    }

    static void DressRoomRowButton(Button button)
    {
        if (button == null)
            return;

        float scale = RoomRowButtonScale;
        var visual = UiFactory.MenuButtonNative * scale;

        // Layout groups ignore localScale — wrap (or size an existing slot) to the visual footprint.
        var parent = button.transform.parent as RectTransform;
        var rowLayout = parent != null ? parent.GetComponent<HorizontalLayoutGroup>() : null;
        if (rowLayout != null)
        {
            var slot = EnsureRoomRowButtonSlot(parent, button.gameObject.name + "Slot");
            button.transform.SetParent(slot, false);
            parent = slot;
        }

        if (parent != null && parent.GetComponent<HorizontalLayoutGroup>() == null)
        {
            var slotLayout = parent.GetComponent<LayoutElement>() ?? parent.gameObject.AddComponent<LayoutElement>();
            slotLayout.preferredWidth = visual.x;
            slotLayout.minWidth = visual.x;
            slotLayout.preferredHeight = visual.y;
            slotLayout.minHeight = visual.y;
            slotLayout.flexibleWidth = 0f;
            slotLayout.flexibleHeight = 0f;
        }

        var onButton = button.GetComponent<LayoutElement>();
        if (onButton != null)
            UnityEngine.Object.Destroy(onButton);

        var rect = button.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = UiFactory.MenuButtonNative;
            rect.localScale = Vector3.one * scale;
        }

        var motion = button.GetComponent<UiButtonMotion>();
        if (motion != null)
            motion.SetRest(scale);

        var text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null && text.gameObject.activeSelf)
            text.fontSize = RoomRowButtonFont;

        ButtonSFX.Ensure(button);
    }

    void DeleteRoom(string roomId)
    {
        HostRoomAutosave.Delete(roomId);
        if (openedRoomId == roomId)
        {
            openedRoomId = string.Empty;
        }

        // Rebuild after the click finishes — destroying the row mid-onClick freezes further UI.
        StartCoroutine(RefreshRoomsNextFrame());
    }

    IEnumerator RefreshRoomsNextFrame()
    {
        yield return null;
        RefreshRoomsList();
    }

    async void CreateNewRoom()
    {
        if (busy)
        {
            return;
        }

        busy = true;
        statusMessage = "Creating room...";
        if (homeStatus != null)
        {
            homeStatus.text = statusMessage;
        }

        openedRoomId = string.Empty;
        SoloPlay.End();
        try
        {
            string code = null;
            await FadeOutThenWorkAsync(async () =>
            {
                await EnsureOfflineAsync();
                code = await RelayConnection.HostAsync(3);
                openedRoomId = HostRoomAutosave.BeginNewRoom("The Christmas Flee", false);
                BindDisconnect();
                statusMessage = string.Empty;
            }, Screen.Lobby);
            Debug.Log("Room join code: " + code);
        }
        catch (Exception exception)
        {
            statusMessage = FriendlyError(exception);
            if (homeStatus != null)
            {
                homeStatus.text = statusMessage;
            }

            Show(Screen.Home);
            Debug.LogWarning("Create room failed: " + exception);
        }
        finally
        {
            busy = false;
        }
    }

    async void OpenRoom(string roomId)
    {
        if (busy)
        {
            return;
        }

        if (!HostRoomAutosave.ActivateExisting(roomId))
        {
            statusMessage = "That room could not be opened.";
            RefreshRoomsList();
            return;
        }

        busy = true;
        openedRoomId = roomId;
        statusMessage = "Opening room...";
        if (homeStatus != null)
        {
            homeStatus.text = statusMessage;
        }

        SoloPlay.End();
        try
        {
            string code = null;
            await FadeOutThenWorkAsync(async () =>
            {
                await EnsureOfflineAsync();
                code = await RelayConnection.HostAsync(3);
                BindDisconnect();
                statusMessage = string.Empty;
            }, Screen.Lobby);
            Debug.Log("Room join code: " + code);
        }
        catch (Exception exception)
        {
            openedRoomId = string.Empty;
            statusMessage = FriendlyError(exception);
            Show(Screen.Home);
            Debug.LogWarning("Open room failed: " + exception);
        }
        finally
        {
            busy = false;
        }
    }

    async void JoinWithCode()
    {
        if (busy)
        {
            return;
        }

        busy = true;
        if (joinStatus != null)
        {
            joinStatus.text = "Connecting...";
        }

        openedRoomId = string.Empty;
        SoloPlay.End();
        try
        {
            await FadeOutThenWorkAsync(async () =>
            {
                await EnsureOfflineAsync();
                await RelayConnection.ClientAsync(joinCodeField.text);
                BindDisconnect();
                statusMessage = string.Empty;
            }, Screen.Lobby);
        }
        catch (Exception exception)
        {
            if (joinStatus != null)
            {
                joinStatus.text = FriendlyError(exception);
            }

            Show(Screen.Join);
            Debug.LogWarning("Join failed: " + exception);
        }
        finally
        {
            busy = false;
        }
    }

    static async Task EnsureOfflineAsync()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening)
        {
            return;
        }

        nm.Shutdown();
        var deadline = Time.realtimeSinceStartup + 3f;
        while (nm != null && nm.IsListening && Time.realtimeSinceStartup < deadline)
        {
            await Task.Yield();
        }

        RelayConnection.ClearJoinCode();
        SoloPlay.End();
    }

    void BindDisconnect()
    {
        if (NetworkManager.Singleton == null)
        {
            return;
        }

        NetworkManager.Singleton.OnClientDisconnectCallback -= OnDisconnected;
        NetworkManager.Singleton.OnClientDisconnectCallback += OnDisconnected;
    }

    void OnDisconnected(ulong clientId)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null)
        {
            return;
        }

        if (nm.IsServer && clientId != nm.LocalClientId)
        {
            return;
        }

        RelayConnection.ClearJoinCode();
        SoloPlay.End();
        openedRoomId = string.Empty;
        HostRoomAutosave.SetActiveRoom(string.Empty);
        statusMessage = "Left the room";
        if (this != null)
        {
            ShowFaded(Screen.Home);
        }
    }

    async void LeaveSession()
    {
        StopAllCoroutines();
        busy = false;
        menuFading = true;
        openedRoomId = string.Empty;
        try
        {
            await SceneFade.OutAsync();
            await EnsureOfflineAsync();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Leave failed: " + exception);
            RelayConnection.ClearJoinCode();
            SoloPlay.End();
        }

        if (this == null)
        {
            return;
        }

        Show(Screen.Home);
        await FadeInMenuAsync();
    }

    async void GoToMainMenu()
    {
        if (busy)
            return;

        busy = true;
        StopAllCoroutines();
        openedRoomId = string.Empty;
        try
        {
            await SceneFade.OutAsync();
            await EnsureOfflineAsync();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Return to main menu failed: " + exception);
            RelayConnection.ClearJoinCode();
            SoloPlay.End();
        }

        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }

    void CopyJoinCode()
    {
        var code = RelayConnection.LastJoinCode;
        if (string.IsNullOrEmpty(code))
        {
            return;
        }

        GUIUtility.systemCopyBuffer = code;
        copyFlashUntil = Time.unscaledTime + 1.2f;
        if (copyCodeLabel != null)
        {
            copyCodeLabel.text = "Copied";
        }
    }

    void StartPlay()
    {
        if (GameFlow.Instance == null || !NetworkManager.Singleton.IsServer)
        {
            return;
        }

        play.transform.DOPunchScale(Vector3.one * 0.06f, 0.22f, 6, 0.5f).SetLink(play.gameObject);

        if (!string.IsNullOrEmpty(openedRoomId))
        {
            GameFlow.Instance.PrepareContinueRoom(openedRoomId);
        }
        else
        {
            // Don't create a save yet — PlayRpc seats the party first, then opens one room.
            GameFlow.Instance.SetResumeOnPlay(false);
            HostRoomAutosave.SetActiveRoom(string.Empty);
        }

        SetMenuVisible(false);
        Stage.Current?.SetLobbyHud(false);
        GameFlow.Instance.PlayRpc();
    }

    void SetMenuVisible(bool visible)
    {
        var canvas = transform.Find("RoomCanvas");
        if (canvas != null)
            canvas.gameObject.SetActive(visible);
    }

    void Choose(byte role)
    {
        if (GameFlow.Instance == null || GameFlow.Instance.RolesLocked.Value)
        {
            return;
        }

        byte next = PartyMember.LocalRole == role ? RoleId.None : role;
        GameFlow.Instance.SelectRoleRpc(next);

        RoleCard chosen = timeCard != null && timeCard.role == role ? timeCard : null;
        if (chosen == null)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i].role == role)
                {
                    chosen = cards[i];
                    break;
                }
            }
        }

        if (chosen == null)
        {
            return;
        }

        var root = chosen.root;
        root.DOKill(true);
        root.localScale = Vector3.one;
        root.DOPunchScale(Vector3.one * 0.1f, 0.32f, 8, 0.55f).SetLink(root.gameObject);
    }

    void RefreshCardVisual(RoleCard card, PartyMember owner, ulong localId, bool locked)
    {
        bool taken = owner != null;
        bool mine = taken && owner.ClientId.Value == localId;
        bool takenByOther = taken && !mine;
        bool available = !taken;
        int slot = IndexOfRole(card.role);
        var accent = card.role == RoleId.Timekeeper
            ? new Color(0.78f, 0.72f, 1f)
            : Colors[slot];

        card.button.interactable = !locked && (available || mine);
        card.status.text = locked
            ? (mine ? "Ready" : takenByOther ? "Taken" : "")
            : available
                ? "Tap to choose"
                : mine
                    ? "Yours — tap to drop"
                    : "Claimed by another player";
        card.status.color = mine
            ? accent
            : available
                ? new Color(0.95f, 0.92f, 0.86f)
                : new Color(1f, 0.5f, 0.48f);

        if (card.takenBanner != null)
        {
            bool showTaken = takenByOther;
            if (card.takenBanner.activeSelf != showTaken)
            {
                card.takenBanner.SetActive(showTaken);
                if (showTaken && !card.wasTakenByOther)
                {
                    card.takenBanner.transform.DOKill(true);
                    card.takenBanner.transform.localScale = Vector3.one * 1.12f;
                    card.takenBanner.transform.DOScale(1f, 0.22f).SetEase(Ease.OutBack).SetLink(card.takenBanner);
                }
            }

            if (showTaken && card.takenLabel != null)
            {
                card.takenLabel.text = "TAKEN";
                card.takenLabel.color = new Color(1f, 0.42f, 0.4f);
            }
        }

        bool hover = card.hovered && card.button.interactable;
        var motion = card.root.GetComponent<UiButtonMotion>();
        if (motion != null)
        {
            motion.SetRest(mine ? 1.04f : takenByOther ? 0.97f : 1f);
        }

        Color fillTarget = mine
            ? Color.Lerp(new Color(0.13f, 0.11f, 0.15f, 1f), accent, 0.28f)
            : hover
                ? Color.Lerp(new Color(0.13f, 0.11f, 0.15f, 1f), accent, 0.22f)
                : available
                    ? new Color(0.13f, 0.11f, 0.15f, 1f)
                    : new Color(0.08f, 0.07f, 0.09f, 1f);
        card.fill.color = Color.Lerp(card.fill.color, fillTarget, 10f * Time.deltaTime);

        Color figureTarget = available || mine ? accent : new Color(0.35f, 0.34f, 0.36f, 1f);
        var pictured = takenByOther ? new Color(0.55f, 0.55f, 0.55f, 1f) : Color.white;
        if (card.figure.sprite != null)
        {
            card.figure.color = Color.Lerp(card.figure.color, pictured, 10f * Time.deltaTime);
        }
        else
        {
            card.figure.color = Color.Lerp(card.figure.color, figureTarget, 10f * Time.deltaTime);
        }

        if (card.figureMate != null)
        {
            var mate = card.figureMate.sprite != null ? pictured : (takenByOther ? new Color(0.35f, 0.34f, 0.36f, 1f) : Colors[2]);
            card.figureMate.color = Color.Lerp(card.figureMate.color, mate, 10f * Time.deltaTime);
        }

        if (card.rim != null)
        {
            Color rimTarget = mine
                ? new Color(accent.r, accent.g, accent.b, 0.55f)
                : hover
                    ? new Color(accent.r, accent.g, accent.b, 0.7f)
                    : available
                        ? new Color(accent.r, accent.g, accent.b, 0.22f)
                        : new Color(0.45f, 0.2f, 0.2f, 0.55f);
            card.rim.color = Color.Lerp(card.rim.color, rimTarget, 10f * Time.deltaTime);
        }

        if (card.title != null)
        {
            card.title.color = Color.Lerp(card.title.color, takenByOther ? new Color(0.45f, 0.43f, 0.46f) : accent, 10f * Time.deltaTime);
        }

        if (card.blurb != null)
        {
            card.blurb.color = Color.Lerp(
                card.blurb.color,
                takenByOther ? new Color(0.4f, 0.38f, 0.4f, 0f) : new Color(0.9f, 0.88f, 0.84f, 1f),
                10f * Time.deltaTime);
            if (card.movement != null)
                card.movement.color = card.blurb.color;
        }

        if (mine && !card.wasMine)
        {
            StartShine(card, accent);
        }
        else if (!mine && card.wasMine)
        {
            StopShine(card);
        }
        else if (mine && card.shine == null)
        {
            StartShine(card, accent);
        }
        else if (!mine)
        {
            var glow = card.glow.color;
            glow.a = Mathf.Lerp(glow.a, 0f, 10f * Time.deltaTime);
            card.glow.color = glow;
        }

        card.wasMine = mine;
        card.wasTakenByOther = takenByOther;
    }

    void StartShine(RoleCard card, Color accent)
    {
        card.shine?.Kill();
        var bright = accent;
        bright.a = 0.75f;
        var soft = accent;
        soft.a = 0.22f;
        card.glow.color = soft;
        card.shine = card.glow.DOColor(bright, 0.7f)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetLink(card.glow.gameObject);
        card.figure.transform.DOKill(false);
        card.figure.transform.localScale = Vector3.one;
        card.figure.transform.DOPunchScale(Vector3.one * 0.18f, 0.4f, 6, 0.5f).SetLink(card.figure.gameObject);
    }

    void StopShine(RoleCard card)
    {
        card.shine?.Kill();
        card.shine = null;
        card.glow.DOKill();
        var c = card.glow.color;
        c.a = 0f;
        card.glow.DOColor(c, 0.2f).SetLink(card.glow.gameObject);
    }

    void ApplyCast(int players, bool locked)
    {
        bool showCards = players >= 2 && !locked;
        bool showSolo = players <= 1 && !locked;
        bool duo = players == 2;
        if (soloPanel != null && soloPanel.activeSelf != showSolo)
        {
            soloPanel.SetActive(showSolo);
        }

        cards[0].root.gameObject.SetActive(showCards && !duo);
        cards[2].root.gameObject.SetActive(showCards && !duo);
        cards[1].root.gameObject.SetActive(showCards);
        cards[1].root.anchoredPosition = new Vector2(duo ? -300f : 0f, 36f);
        if (timeCard != null)
        {
            timeCard.root.gameObject.SetActive(showCards && duo);
            timeCard.root.anchoredPosition = new Vector2(300f, 36f);
        }
    }

    static int IndexOfRole(byte role)
    {
        for (int i = 0; i < SlotRoles.Length; i++)
        {
            if (SlotRoles[i] == role)
            {
                return i;
            }
        }

        return 0;
    }

    void Update()
    {
        var nm = NetworkManager.Singleton;
        bool inRoom = nm != null && nm.IsListening;
        var flow = GameFlow.Instance;
        // Level is up (or locking in) — don't keep the lobby canvas over the story / board.
        bool playing = flow != null && flow.IsSpawned
            && (flow.RolesLocked.Value || LevelDirector.Active != null);
        if (playing)
        {
            SetMenuVisible(false);
            return;
        }

        SetMenuVisible(true);

        // Don't snap screens while a faded create/join/leave is mid-flight.
        if (!busy && !menuFading && !SceneFade.IsCovering)
        {
            if (inRoom && screen != Screen.Lobby)
            {
                Show(Screen.Lobby);
            }
            else if (!inRoom && screen == Screen.Lobby)
            {
                Show(Screen.Home);
            }
        }

        if (!inRoom || flow == null)
        {
            if (inRoom && screen == Screen.Lobby)
            {
                ApplyCast(1, false);
            }

            return;
        }

        int players = nm.ConnectedClientsIds.Count;
        var code = RelayConnection.LastJoinCode;
        bool hasCode = !string.IsNullOrEmpty(code);
        codeLabel.text = hasCode
            ? "Join Code: " + code
            : (nm.IsServer ? "Room open" : "Connected");
        if (copyCode != null)
        {
            copyCode.gameObject.SetActive(hasCode);
            if (copyCodeLabel != null)
            {
                copyCodeLabel.text = Time.unscaledTime < copyFlashUntil ? "Copied" : copyIdle;
            }
        }

        bool locked = GameFlow.Instance.RolesLocked.Value;
        ApplyCast(players <= 0 ? 1 : players, locked);

        for (int i = 0; i < cards.Length; i++)
        {
            if (!cards[i].root.gameObject.activeSelf)
            {
                continue;
            }

            PartyMember owner = PartyMember.WithRole(cards[i].role);
            RefreshCardVisual(cards[i], owner, nm.LocalClientId, locked);
        }

        if (timeCard != null && timeCard.root.gameObject.activeSelf)
        {
            RefreshCardVisual(timeCard, PartyMember.WithRole(RoleId.Timekeeper), nm.LocalClientId, locked);
        }

        bool hostReady = nm.IsServer && GameFlow.Instance.CanStartPlay();
        play.gameObject.SetActive(hostReady);
        if (leave != null)
        {
            leave.GetComponent<RectTransform>().anchoredPosition = hostReady
                ? new Vector2(220f, 36f)
                : new Vector2(0f, 36f);
        }

    }

    static string FriendlyError(Exception exception)
    {
        var message = exception?.Message ?? "Something went wrong.";
        if (message.IndexOf("project", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("organization", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("UGS", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("services", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "Link this Unity project to Gaming Services (Project Settings → Services), then try again.";
        }

        if (message.IndexOf("join", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("allocation", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "Could not use that join code. Check it and try again.";
        }

        return message.Length > 120 ? message.Substring(0, 117) + "..." : message;
    }

    static void ApplyRoleSprite(Image image, byte role)
    {
        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        var sprite = catalog != null ? catalog.ForRole(role) : null;
        if (sprite == null)
        {
            image.color = RoleId.Accent(role);
            return;
        }

        image.sprite = sprite;
        image.color = Color.white;
        image.preserveAspect = true;
        if (catalog.spriteMaterial != null)
        {
            image.material = catalog.spriteMaterial;
        }
    }

    static void Caption(Transform figure, string text, Color color)
    {
        var label = UiFactory.Label(figure, text, 16, TextAnchor.MiddleCenter, color);
        label.fontStyle = FontStyles.Bold;
        label.rectTransform.anchorMin = new Vector2(0f, 0f);
        label.rectTransform.anchorMax = new Vector2(1f, 0f);
        label.rectTransform.pivot = new Vector2(0.5f, 1f);
        label.rectTransform.anchoredPosition = new Vector2(0f, -6f);
        label.rectTransform.sizeDelta = new Vector2(0f, 22f);
    }
}

/// <summary>Stamped on RoomCanvas after chrome is applied.</summary>
public sealed class RoomChromeMarker : MonoBehaviour
{
    public int version;
}

using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

[InitializeOnLoad]
public static class ContentBuilder
{
    const string Marker = "Assets/Levels/Day1.asset";

    static ContentBuilder()
    {
        EditorApplication.delayCall += TryBuild;
    }

    static void TryBuild()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryBuild;
            return;
        }

        if (!File.Exists(Marker) || !File.Exists("Assets/Scenes/Room.unity"))
        {
            Build();
        }
        else
        {
            EnsureFeel();
            EnsurePlayStartsAtMainMenu();
        }
    }

    [MenuItem("Tools/Christmas/Build Game Content")]
    public static void Build()
    {
        Directory.CreateDirectory("Assets/Levels");
        Directory.CreateDirectory("Assets/Resources/Carol");
        Directory.CreateDirectory("Assets/Prefabs");

        var material = EnsureMaterial();
        TileArtWiring.Wire();
        PropArtWiring.Wire();
        var catalog = EnsureCatalog(material);
        EnsureSounds();
        EnsureFeel();
        var party = EnsurePartyPrefab(catalog, material);
        var flow = EnsureFlowPrefab(party);
        var list = EnsurePrefabList(party, flow);
        var prologue = EnsureLevel("Assets/Levels/Prologue.asset", RecipePrologue);
        var day1 = EnsureLevel("Assets/Levels/Day1.asset", RecipeDay1);
        var day2 = EnsureLevel("Assets/Levels/Day2.asset", RecipeDay2);
        var day3 = EnsureLevel("Assets/Levels/Day3.asset", RecipeDay3);
        EnsureRoom(list, flow);
        EnsureLevelScene("Assets/Scenes/Prologue.unity", prologue);
        EnsureLevelScene("Assets/Scenes/Day1.unity", day1);
        EnsureLevelScene("Assets/Scenes/Day2.unity", day2);
        EnsureLevelScene("Assets/Scenes/Day3.unity", day3);
        var scenes = new[]
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Scenes/Room.unity",
            "Assets/Scenes/Prologue.unity",
            "Assets/Scenes/Day1.unity",
            "Assets/Scenes/Day2.unity",
            "Assets/Scenes/Day3.unity"
        };
        var build = new EditorBuildSettingsScene[scenes.Length];
        for (int i = 0; i < scenes.Length; i++)
        {
            build[i] = new EditorBuildSettingsScene(scenes[i], true);
        }

        EditorBuildSettings.scenes = build;
        EnsurePlayStartsAtMainMenu();
        if (File.Exists(scenes[0]))
        {
            EditorSceneManager.OpenScene(scenes[0], OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("The Christmas Flee content is ready. Press Play to open the main menu.");
    }

    static void EnsurePlayStartsAtMainMenu()
    {
        const string mainMenuPath = "Assets/Scenes/MainMenu.unity";
        if (!File.Exists(mainMenuPath))
        {
            return;
        }

        var mainMenu = AssetDatabase.LoadAssetAtPath<SceneAsset>(mainMenuPath);
        if (mainMenu != null)
        {
            EditorSceneManager.playModeStartScene = mainMenu;
        }

        // Keep MainMenu first in Build Settings without wiping the rest.
        var existing = EditorBuildSettings.scenes;
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        list.Add(new EditorBuildSettingsScene(mainMenuPath, true));
        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i].path == mainMenuPath)
            {
                continue;
            }

            list.Add(existing[i]);
        }

        EditorBuildSettings.scenes = list.ToArray();
    }

    static Material EnsureMaterial()
    {
        const string path = "Assets/Art/SpriteColor.mat";
        var shader = Shader.Find("Carol/SpriteColor");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            if (shader != null && material.shader != shader)
            {
                material.shader = shader;
                EditorUtility.SetDirty(material);
            }

            return material;
        }

        material = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static ArtCatalog EnsureCatalog(Material material)
    {
        const string path = "Assets/Resources/Carol/ArtCatalog.asset";
        var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(path);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<ArtCatalog>();
            AssetDatabase.CreateAsset(catalog, path);
        }

        catalog.spriteMaterial = material;
        TileArtWiring.ApplyToCatalog(catalog);
        PropArtWiring.ApplyToCatalog(catalog);
        EditorUtility.SetDirty(catalog);
        return catalog;
    }

    [MenuItem("Tools/Christmas/Rebuild Level Recipes")]
    public static void RebuildLevelRecipes()
    {
        Directory.CreateDirectory("Assets/Levels");
        WriteLevel("Assets/Levels/Prologue.asset", RecipePrologue);
        WriteLevel("Assets/Levels/Day1.asset", RecipeDay1);
        WriteLevel("Assets/Levels/Day2.asset", RecipeDay2);
        WriteLevel("Assets/Levels/Day3.asset", RecipeDay3);
        AssetDatabase.SaveAssets();
        Debug.Log("Level recipes rebuilt for Prologue / Day1 / Day2 / Day3.");
    }

    [MenuItem("Tools/Christmas/Rebuild Act 3")]
    public static void RebuildAct3()
    {
        Directory.CreateDirectory("Assets/Levels");
        WriteLevel("Assets/Levels/Day3.asset", RecipeDay3);
        AssetDatabase.SaveAssets();
        Debug.Log("Act 3 rebuilt. Prologue, Act 1, and Act 2 were left as they are.");
    }

    static LevelDefinition WriteLevel(string path, System.Action<LevelDefinition> fill)
    {
        var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
        if (level == null)
        {
            level = ScriptableObject.CreateInstance<LevelDefinition>();
            AssetDatabase.CreateAsset(level, path);
        }

        level.pieces.Clear();
        level.tasks.Clear();
        fill(level);
        EditorUtility.SetDirty(level);
        return level;
    }

    [MenuItem("Tools/Christmas/Ensure Level Tilemaps")]
    public static void EnsureLevelTilemapsMenu()
    {
        Directory.CreateDirectory("Assets/Art/Tiles");
        EnsureLevelTiles();

        var paths = new[]
        {
            "Assets/Scenes/Prologue.unity",
            "Assets/Scenes/Day1.unity",
            "Assets/Scenes/Day2.unity",
            "Assets/Scenes/Day3.unity"
        };

        var returnPath = EditorSceneManager.GetActiveScene().path;
        foreach (var path in paths)
        {
            if (!File.Exists(path))
            {
                continue;
            }

            EnsureLevelSceneTilemaps(path);
        }

        if (!string.IsNullOrEmpty(returnPath) && File.Exists(returnPath))
        {
            EditorSceneManager.OpenScene(returnPath, OpenSceneMode.Single);
        }
        else if (File.Exists("Assets/Scenes/MainMenu.unity"))
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        }
        else if (File.Exists("Assets/Scenes/Room.unity"))
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Room.unity", OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Level tilemaps ensured on Prologue/Day scenes. Pieces were left alone.");
    }

    static void EnsureSounds()
    {
        const string path = "Assets/Resources/Carol/SoundBank.asset";
        if (AssetDatabase.LoadAssetAtPath<SoundBank>(path) != null)
        {
            return;
        }

        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SoundBank>(), path);
    }

    static void EnsureFeel()
    {
        const string path = "Assets/Resources/Carol/Feel.asset";
        if (AssetDatabase.LoadAssetAtPath<FeelSettings>(path) != null)
        {
            return;
        }

        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<FeelSettings>(), path);
    }

    static GameObject EnsurePartyPrefab(ArtCatalog catalog, Material material)
    {
        const string path = "Assets/Prefabs/PartyMember.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            return existing;
        }

        var go = new GameObject("PartyMember");
        var body = go.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var circle = go.AddComponent<CircleCollider2D>();
        circle.radius = 0.28f;
        var sprite = go.AddComponent<SpriteRenderer>();
        sprite.sprite = catalog.present;
        sprite.sharedMaterial = material;
        sprite.sortingOrder = 20;
        go.AddComponent<PartyMember>();
        var net = go.AddComponent<NetworkObject>();
        net.DestroyWithScene = false;
        net.ActiveSceneSynchronization = true;
        var sync = go.AddComponent<NetworkTransform>();
        sync.AuthorityMode = NetworkTransform.AuthorityModes.Server;
        sync.Interpolate = true;
        sync.PositionThreshold = 0.001f;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject EnsureFlowPrefab(GameObject party)
    {
        const string path = "Assets/Prefabs/GameFlow.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            return existing;
        }

        var go = new GameObject("GameFlow");
        var flow = go.AddComponent<GameFlow>();
        var net = go.AddComponent<NetworkObject>();
        net.DestroyWithScene = false;
        net.ActiveSceneSynchronization = true;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        var so = new SerializedObject(prefab.GetComponent<GameFlow>());
        so.FindProperty("partyPrefab").objectReferenceValue = party;
        so.ApplyModifiedPropertiesWithoutUndo();
        return prefab;
    }

    static NetworkPrefabsList EnsurePrefabList(GameObject party, GameObject flow)
    {
        const string path = "Assets/Resources/Carol/NetworkPrefabs.asset";
        var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(path);
        if (list == null)
        {
            list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            AssetDatabase.CreateAsset(list, path);
        }

        if (!list.Contains(party))
        {
            list.Add(new NetworkPrefab { Prefab = party });
        }

        if (!list.Contains(flow))
        {
            list.Add(new NetworkPrefab { Prefab = flow });
        }

        EditorUtility.SetDirty(list);
        return list;
    }

    static void EnsureRoom(NetworkPrefabsList list, GameObject flow)
    {
        const string path = "Assets/Scenes/Room.unity";
        if (File.Exists(path))
        {
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var manager = new GameObject("NetworkManager");
        var network = manager.AddComponent<NetworkManager>();
        var transport = manager.AddComponent<UnityTransport>();
        transport.SetConnectionData("127.0.0.1", 7777);
        network.NetworkConfig.NetworkTransport = transport;
        network.NetworkConfig.EnableSceneManagement = true;
        network.NetworkConfig.PlayerPrefab = null;
        network.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
        var bootstrap = manager.AddComponent<SessionBootstrap>();
        var so = new SerializedObject(bootstrap);
        so.FindProperty("gameFlowPrefab").objectReferenceValue = flow;
        so.ApplyModifiedPropertiesWithoutUndo();
        new GameObject("Room").AddComponent<RoomUI>();
        EditorSceneManager.SaveScene(scene, path);
    }

    static void EnsureLevelScene(string path, LevelDefinition level)
    {
        if (File.Exists(path))
        {
            EnsureLevelSceneTilemaps(path, level);
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var go = new GameObject("Level");
        var directorNew = go.AddComponent<LevelDirector>();
        var serialized = new SerializedObject(directorNew);
        serialized.FindProperty("level").objectReferenceValue = level;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EnsureLevelWorld(go, level);
        EditorSceneManager.SaveScene(scene, path);
        if (UnityEngine.SceneManagement.SceneManager.loadedSceneCount > 1)
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    static void EnsureLevelSceneTilemaps(string path, LevelDefinition level = null)
    {
        var alreadyOpen = false;
        for (var i = 0; i < EditorSceneManager.sceneCount; i++)
        {
            if (EditorSceneManager.GetSceneAt(i).path == path)
            {
                alreadyOpen = true;
                break;
            }
        }

        var existing = alreadyOpen
            ? EditorSceneManager.GetSceneByPath(path)
            : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

        LevelDirector director = null;
        foreach (var root in existing.GetRootGameObjects())
        {
            director = root.GetComponentInChildren<LevelDirector>(true);
            if (director != null)
            {
                break;
            }
        }

        if (director != null)
        {
            if (director.level == null && level != null)
            {
                var so = new SerializedObject(director);
                so.FindProperty("level").objectReferenceValue = level;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var levelDef = director.level != null ? director.level : level;
            EnsureLevelWorld(director.gameObject, levelDef);
            EditorSceneManager.MarkSceneDirty(existing);
            EditorSceneManager.SaveScene(existing);
        }

        // Unity forbids unloading the last open scene.
        if (!alreadyOpen && existing.isLoaded && UnityEngine.SceneManagement.SceneManager.loadedSceneCount > 1)
        {
            EditorSceneManager.CloseScene(existing, true);
        }
    }

    static void EnsureLevelWorld(GameObject levelRoot, LevelDefinition levelDef)
    {
        if (levelRoot == null)
        {
            return;
        }

        var world = levelRoot.GetComponent<LevelWorld>();
        if (world == null)
        {
            world = levelRoot.AddComponent<LevelWorld>();
        }

        var gridTransform = levelRoot.transform.Find("Grid");
        Grid grid;
        if (gridTransform == null)
        {
            var gridGo = new GameObject("Grid");
            gridGo.transform.SetParent(levelRoot.transform, false);
            grid = gridGo.AddComponent<Grid>();
        }
        else
        {
            grid = gridTransform.GetComponent<Grid>();
            if (grid == null)
            {
                grid = gridTransform.gameObject.AddComponent<Grid>();
            }
        }

        grid.cellSize = Vector3.one;

        var ground = EnsureTilemapLayer(grid.transform, "Ground", 0, false);
        var roads = EnsureTilemapLayer(grid.transform, "Roads", 1, false);
        var background = EnsureTilemapLayer(grid.transform, "Background", -1, false);
        var collision = EnsureTilemapLayer(grid.transform, "Collision", 2, true);

        var tiles = EnsureLevelTiles();
        world.grid = grid;
        world.ground = ground;
        world.roads = roads;
        world.background = background;
        world.collision = collision;
        if (world.defaultGroundTile == null)
        {
            world.defaultGroundTile = tiles.ground;
        }

        if (levelDef != null)
        {
            world.FillDefaultGroundIfEmpty(levelDef.width, levelDef.height);
        }

        EditorUtility.SetDirty(world);
        EditorUtility.SetDirty(levelRoot);
    }

    static Tilemap EnsureTilemapLayer(Transform grid, string name, int sortingOrder, bool collision)
    {
        var child = grid.Find(name);
        GameObject go;
        if (child == null)
        {
            go = new GameObject(name);
            go.transform.SetParent(grid, false);
        }
        else
        {
            go = child.gameObject;
        }

        var map = go.GetComponent<Tilemap>();
        if (map == null)
        {
            map = go.AddComponent<Tilemap>();
        }

        var renderer = go.GetComponent<TilemapRenderer>();
        if (renderer == null)
        {
            renderer = go.AddComponent<TilemapRenderer>();
        }

        renderer.sortingOrder = sortingOrder;

        if (collision)
        {
            var body = go.GetComponent<Rigidbody2D>();
            if (body == null)
            {
                body = go.AddComponent<Rigidbody2D>();
            }

            body.bodyType = RigidbodyType2D.Static;

            var composite = go.GetComponent<CompositeCollider2D>();
            if (composite == null)
            {
                composite = go.AddComponent<CompositeCollider2D>();
            }

            var tileCollider = go.GetComponent<TilemapCollider2D>();
            if (tileCollider == null)
            {
                tileCollider = go.AddComponent<TilemapCollider2D>();
            }

            tileCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
        }

        return map;
    }

    struct LevelTiles
    {
        public Tile ground;
        public Tile road;
        public Tile wall;
    }

    static LevelTiles EnsureLevelTiles()
    {
        Directory.CreateDirectory("Assets/Art/Tiles");
        TileArtWiring.Wire();
        var ground = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/Tiles/ground.asset");
        var road = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/Tiles/road.asset");
        var wall = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/Tiles/wall.asset");
        return new LevelTiles { ground = ground, road = road, wall = wall };
    }

    static LevelDefinition EnsureLevel(string path, System.Action<LevelDefinition> fill)
    {
        var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
        if (level != null)
        {
            return level;
        }

        level = ScriptableObject.CreateInstance<LevelDefinition>();
        fill(level);
        AssetDatabase.CreateAsset(level, path);
        return level;
    }

    // Default recipes mirror the authored boards, including interactive order for room saves.
    // Default recipes mirror the authored boards, including interactive order for room saves.
    static void Put(LevelDefinition level, PieceKind kind, int x, int y, string task = "",
        PieceKind look = PieceKind.Floor, string label = "", string needs = "",
        PieceKind doneLook = PieceKind.Floor, int width = 1, int height = 1, float scale = 1f,
        string past = "", string future = "", string group = "", string during = "",
        bool fragile = false, bool real = false, bool shuffle = false, float place = 0f, string placeId = "")
    {
        level.pieces.Add(new PlacedPiece
        {
            kind = kind, x = x, y = y, taskId = task, label = label,
            look = look, doneLook = doneLook, needs = needs,
            spanX = width, spanY = height, visualScale = scale,
            pastHint = past, futureHint = future, choiceGroup = group, duringTask = during,
            fragile = fragile, startsReal = real, shuffle = shuffle, placeRadius = place, placeTask = placeId
        });
    }

    static void Task(LevelDefinition level, string id, string clue, string carry = "", int wave = 0)
    {
        level.tasks.Add(new LevelTask { id = id, futureText = clue, carryText = carry, wave = wave });
    }

    static void Border(LevelDefinition level)
    {
        for (int x = 0; x < level.width; x++)
        {
            Put(level, PieceKind.Wall, x, 0);
            Put(level, PieceKind.Wall, x, level.height - 1);
        }
        for (int y = 1; y < level.height - 1; y++)
        {
            Put(level, PieceKind.Wall, 0, y);
            Put(level, PieceKind.Wall, level.width - 1, y);
        }
    }

    static void Rail(LevelDefinition level, int x, int end, int y)
    {
        for (; x <= end; x++)
            Put(level, PieceKind.Fence, x, y);
    }

    static void AssignStoryArt(LevelDefinition level, int cutsceneCount, params string[] cutscenePaths)
    {
        level.storyImage = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Story/theatre_back.png");
        level.storyHolly = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Story/holly1.png");
        level.storyHollyTalk = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Story/holly2.png");
        if (cutsceneCount <= 0 && (cutscenePaths == null || cutscenePaths.Length == 0))
        {
            level.storyCutscene = null;
            level.storyCutscenes = System.Array.Empty<Sprite>();
            return;
        }

        Sprite[] list;
        if (cutscenePaths != null && cutscenePaths.Length > 0)
        {
            list = new Sprite[cutscenePaths.Length];
            for (int i = 0; i < cutscenePaths.Length; i++)
                list[i] = AssetDatabase.LoadAssetAtPath<Sprite>(cutscenePaths[i]);
        }
        else
        {
            list = new Sprite[cutsceneCount];
            for (int i = 0; i < cutsceneCount; i++)
                list[i] = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Story/cutscene-{i + 1}.png");
        }

        level.storyCutscenes = list;
        level.storyCutscene = list.Length > 0 ? list[0] : null;
    }

    static void RecipePrologue(LevelDefinition level)
    {
        level.displayName = "Prologue";
        level.teachControls = true;
        level.nextScene = "Day1";
        level.collapseOnComplete = true;
        level.width = 14;
        level.height = 10;
        level.safeCell = new Vector2Int(7, 8);
        level.windup = 0.7f;
        level.openWindow = 2.2f;
        level.collapseSpeed = 0.97f;
        level.warmthTasks = "";
        level.escapeHint = "Run Present back to the entrance.";
        level.story = StoryScripts.Prologue;
        level.endingStory = "";
        level.storyDark = true;
        // [Cutscene] order in StoryScripts.Prologue: Wrath → Past → Future → Present
        AssignStoryArt(level, cutsceneCount: 4,
            "Assets/Art/Story/wrath_intro.png",
            "Assets/Art/Story/past_intro.png",
            "Assets/Art/Story/future_intro.png",
            "Assets/Art/Story/present_intro.png");
        level.endingCutscene = null;
        level.storyRolesImage = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Story/flee.png");

        Border(level);
        Put(level, PieceKind.Entrance, 7, 1, label: "Entrance wreath");
        Rail(level, 1, 6, 4);
        Put(level, PieceKind.FallenObstacle, 7, 4, label: "Wait for Past to clear the snow pile.");
        Rail(level, 8, 12, 4);
        Rail(level, 1, 6, 6);
        Rail(level, 8, 12, 6);
        Put(level, PieceKind.FutureFall, 7, 6, future: "Right-click to set this off.");
        Put(level, PieceKind.LostItem, 6, 8, "toy", PieceKind.Toy1, label: "Teddy", past: "I see a lost teddy.");
        Put(level, PieceKind.ItemSocket, 8, 8, "toy", PieceKind.Stocking, label: "Stocking");

        Task(level, "toy",
            "A teddy is missing beyond the snow pile. Past can reveal it. Press Q when it glows beneath you.",
            "An empty stocking is waiting for the teddy.");
    }

    static void RecipeDay1(LevelDefinition level)
    {
        level.displayName = "Act 1  ·  Joy";
        level.teachControls = false;
        level.nextScene = "Day2";
        level.collapseOnComplete = true;
        level.width = 24;
        level.height = 20;
        level.safeCell = new Vector2Int(13, 10);
        level.windup = 0.7f;
        level.openWindow = 1.8f;
        level.collapseSpeed = 2.3f;
        level.warmthTasks = "";
        level.escapeHint = "Back to the market gate!";
        level.story = StoryScripts.Act1;
        level.endingStory = StoryScripts.Act1Ending;
        level.storyDark = false;
        AssignStoryArt(level, cutsceneCount: 1, "Assets/Art/Story/act_cutscene.png");
        level.endingCutscene = null;

        Border(level);
        Put(level, PieceKind.SolidProp, 1, 4, look: PieceKind.House, label: "South house", width: 3, height: 3);
        Put(level, PieceKind.SolidProp, 1, 15, look: PieceKind.Building2, label: "North house", width: 3, height: 3);
        Put(level, PieceKind.SolidProp, 20, 15, look: PieceKind.Building1, label: "East house", width: 4, height: 3);
        Put(level, PieceKind.Assemble, 10, 9, look: PieceKind.Tree, doneLook: PieceKind.Tree,
            width: 2, height: 3, scale: 0.94f);
        Put(level, PieceKind.TreeSnowy, 4, 12, label: "Snowy tree", width: 2, height: 3, scale: 0.86f);
        Put(level, PieceKind.TreeSnowy, 18, 8, label: "Snowy tree", width: 2, height: 3, scale: 0.86f);
        Rail(level, 1, 3, 3);
        Put(level, PieceKind.FallenObstacle, 4, 3, label: "Snow pile");
        Rail(level, 5, 10, 3);
        Rail(level, 12, 17, 3);
        Put(level, PieceKind.FallenObstacle, 18, 3, label: "Snow pile");
        Rail(level, 19, 22, 3);
        Put(level, PieceKind.Entrance, 11, 1, label: "Entrance wreath");
        Put(level, PieceKind.FallenObstacle, 11, 3, label: "Snow pile");
        Put(level, PieceKind.Fence, 7, 4);
        Put(level, PieceKind.Fence, 16, 4);
        Put(level, PieceKind.Fence, 7, 5);
        Put(level, PieceKind.Fence, 16, 5);
        Put(level, PieceKind.Fence, 16, 6);
        Put(level, PieceKind.Fence, 16, 7);
        Put(level, PieceKind.Fence, 7, 8);
        Put(level, PieceKind.Fence, 7, 9);
        Put(level, PieceKind.Fence, 16, 10);
        Put(level, PieceKind.Fence, 7, 12);
        Put(level, PieceKind.Fence, 7, 13);
        Put(level, PieceKind.Fence, 16, 13);
        Put(level, PieceKind.Fence, 4, 12);
        Put(level, PieceKind.Fence, 6, 12);
        Put(level, PieceKind.Fence, 17, 6);
        Rail(level, 19, 22, 6);
        Put(level, PieceKind.FallenObstacle, 5, 12, label: "Snow pile");
        Put(level, PieceKind.FallenObstacle, 18, 6, label: "Snow pile");
        Put(level, PieceKind.FutureFall, 4, 10);
        Put(level, PieceKind.FutureFall, 18, 13);
        Put(level, PieceKind.FutureFall, 14, 7);
        Put(level, PieceKind.SolidProp, 2, 8, look: PieceKind.PresentBox, label: "Yellow parcel", width: 2,
            scale: 1.28f);
        Put(level, PieceKind.LostItem, 5, 8, "shovel", PieceKind.Shovel, label: "Shovel",
            past: "I marked the right drift with a parcel just like this one.");
        Put(level, PieceKind.SolidProp, 5, 16, look: PieceKind.Box1, label: "Red parcel", width: 2, scale: 1.28f);
        Put(level, PieceKind.SolidProp, 9, 14, look: PieceKind.PresentBox, label: "Yellow parcel", width: 2,
            scale: 1.28f);
        Put(level, PieceKind.SolidProp, 12, 14, look: PieceKind.PresentBox, label: "Yellow parcel", width: 2,
            scale: 1.28f);
        Put(level, PieceKind.SolidProp, 17, 16, look: PieceKind.PresentBox, label: "Yellow parcel", width: 2,
            scale: 1.28f);
        Put(level, PieceKind.ToolTarget, 6, 14, look: PieceKind.SnowMound, label: "West drift", needs: "shovel",
            during: "snow", fragile: true);
        Put(level, PieceKind.ToolTarget, 5, 17, "snow", PieceKind.SnowMound, label: "Middle drift", needs: "shovel",
            during: "snow");
        Put(level, PieceKind.ToolTarget, 3, 13, look: PieceKind.SnowMound, label: "East drift", needs: "shovel",
            during: "snow", fragile: true);
        Put(level, PieceKind.Assemble, 12, 17, "snowman", PieceKind.SnowmanBroken, label: "Snowman",
            needs: "build,hat,scarf,carrot,oldStones,newStones", doneLook: PieceKind.SnowmanBuilt, width: 2);
        Put(level, PieceKind.Crate, 5, 18, label: "Scarf chest", width: 2);
        Put(level, PieceKind.LostItem, 8, 17, "scarf", PieceKind.Scarf, label: "Scarf",
            past: "Someone left it beside the wooden chest.");
        Put(level, PieceKind.FuturePick, 20, 13, "hat", PieceKind.Hat, label: "Hat");
        Put(level, PieceKind.LostItem, 17, 11, "carrot", PieceKind.Nose, label: "Snowman’s nose",
            past: "The orange cat ran off with his nose.");
        Put(level, PieceKind.NpcFemale, 17, 10);
        Put(level, PieceKind.LostItem, 20, 10, "oldStones", PieceKind.Stones, label: "Large button stone",
            past: "We stitched these stones onto his coat.");
        Put(level, PieceKind.FuturePick, 13, 12, "newStones", PieceKind.SmallStone, label: "Small button stone");
        Put(level, PieceKind.LostItem, 5, 5, "lights", PieceKind.Ornament, label: "Tree ornament",
            past: "It used to hang in the wreath by the market tree.");
        Put(level, PieceKind.ItemSocket, 9, 6, "lights", PieceKind.Wreath, label: "Wreath");
        Put(level, PieceKind.Speaker, 8, 4, label: "West music box", during: "music", fragile: true);
        Put(level, PieceKind.Speaker, 12, 4, label: "Middle music box", during: "music", fragile: true);
        Put(level, PieceKind.Speaker, 15, 4, "music", label: "East music box");
        Put(level, PieceKind.Shard, 13, 10, "joy", PieceKind.Ornament, label: "Shard of Joy",
            needs: "snowman,lights,music", scale: 1.36f);
        Put(level, PieceKind.FutureFall, 8, 12, future: "The west side of the tree will drop.");
        Put(level, PieceKind.FutureFall, 9, 12, future: "The west side of the tree will drop.");
        Put(level, PieceKind.FutureFall, 15, 11, future: "Don't cut between the tree and the cat.");
        Put(level, PieceKind.FallenObstacle, 8, 5, label: "Snow pile", width: 8);
        Put(level, PieceKind.FutureFall, 8, 2, future: "The left side of the gate path will drop.");
        Put(level, PieceKind.FutureFall, 15, 2, future: "The right side of the gate path will drop.");
        Put(level, PieceKind.FutureFall, 6, 9, future: "Snow will fall beside the shovel.");
        Put(level, PieceKind.FutureFall, 17, 9, future: "Snow will fall from the fir below the east house.");
        Put(level, PieceKind.Crumble, 12, 8, future: "The snow here will give way.");

        Task(level, "shovel", "The snowman was the market's pride... find a tool to rebuild it.",
            "One of the snow mounds can be shoveled.");
        Task(level, "snow", "Go north and find the right snowmound to use the shovel on.");
        Task(level, "build", "Pack the cleared snow into a snowman in the north plaza.");
        Task(level, "hat",
            "The snowman was dressed as a fine gentleman. And fine gentlemen have top hats. Search near the eastern cabin.",
            "Take the top hat to the snowman in the north plaza.");
        Task(level, "scarf", "Look for a scarf beside the chest by the north house.",
            "Wrap the scarf around the snowman.");
        Task(level, "carrot", "The orange cat hid the snowman's nose...",
            "Return the nose to the snowman.");
        Task(level, "oldStones", "A stone by the east house would make a fine button.",
            "Put the large button on the snowman.");
        Task(level, "newStones", "A little stone fell near the market tree.",
            "Put the small button on the snowman.");
        Task(level, "snowman", "Complete your work.");
        Task(level, "lights", "The tree used to be covered in wreaths. Find one in the southeast corner.",
            "Hang it in the chrismtas tree.");
        Task(level, "music",
            "South of the market tree are three speakers. Only one still plays. Past should wind it so Present can start the dance.");
        Task(level, "joy", "The dance brought Joy back. Find its ornament beside the market tree.");
    }

    static void RecipeDay2(LevelDefinition level)
    {
        level.displayName = "Act 2  ·  Kindness";
        level.teachControls = false;
        level.nextScene = "Day3";
        level.collapseOnComplete = true;
        level.width = 24;
        level.height = 21;
        level.safeCell = new Vector2Int(4, 11);
        level.windup = 0.7f;
        level.openWindow = 1.8f;
        level.collapseSpeed = 2.16f;
        level.warmthTasks = "";
        level.escapeHint = "Back to the front door!";
        level.story = StoryScripts.Act2;
        level.endingStory = StoryScripts.Act2Ending;
        level.storyDark = false;
        AssignStoryArt(level, cutsceneCount: 1, "Assets/Art/Story/act_cutscene.png");
        level.endingCutscene = null;

        Put(level, PieceKind.Entrance, 11, 1, label: "Entrance wreath");
        Put(level, PieceKind.Crate, 1, 7, label: "Stocking chest", width: 2);
        Put(level, PieceKind.Crate, 5, 7, label: "Stocking chest", width: 2);
        Put(level, PieceKind.LostItem, 3, 5, "stocking1", PieceKind.Stocking, label: "Old stocking",
            past: "I mended this stocking by the fire.", group: "stockings");
        Put(level, PieceKind.FuturePick, 5, 3, "stocking2", PieceKind.Stocking, label: "New stocking",
            future: "The youngest wears a top hat.", group: "stockings");
        Put(level, PieceKind.PictureSpot, 8, 7, look: PieceKind.FireplaceLit, label: "Fireplace", width: 2);
        Put(level, PieceKind.PictureSpot, 15, 7, look: PieceKind.Hat, label: "Top hat");
        Put(level, PieceKind.ItemSocket, 9, 6, "stocking1", PieceKind.Post, label: "Post by the fire",
            group: "stockings");
        Put(level, PieceKind.ItemSocket, 14, 6, "stocking2", PieceKind.Post, label: "Post by the hat",
            group: "stockings");
        Put(level, PieceKind.ItemSocket, 9, 4, "candy1", PieceKind.Bowl, label: "Bowl by the fire",
            needs: "stocking1", group: "sweets");
        Put(level, PieceKind.ItemSocket, 14, 4, "candy2", PieceKind.Bowl, label: "Bowl by the hat",
            needs: "stocking2", group: "sweets");
        Put(level, PieceKind.Crate, 17, 7, label: "Pantry chest", width: 2);
        Put(level, PieceKind.Crate, 21, 7, label: "Pantry chest", width: 2);
        Put(level, PieceKind.LostItem, 18, 5, "candy1", PieceKind.Box1, label: "Red sweets", scale: 0.78f,
            past: "I wrapped berry drops for the child by the fire.", group: "sweets");
        Put(level, PieceKind.LostItem, 21, 5, "candy2", PieceKind.PresentBox, label: "Yellow sweets", scale: 0.78f,
            past: "The child in the top hat loved lemon drops.", group: "sweets");
        Put(level, PieceKind.Gate, 11, 8, look: PieceKind.NpcMale, label: "The cats are guarding the hall.",
            needs: "stocking1,stocking2");
        Put(level, PieceKind.Gate, 12, 8, look: PieceKind.NpcFemale,
            label: "The cats are waiting for both stockings.", needs: "stocking1,stocking2");
        Put(level, PieceKind.FallenObstacle, 7, 11, label: "Snow pile");
        Put(level, PieceKind.Crate, 1, 12, label: "Shelter for the strays", width: 2);
        Put(level, PieceKind.LostItem, 10, 11, "petfood", PieceKind.PetFood, label: "Cat food",
            past: "They knew the rattle of this tin.");
        Put(level, PieceKind.Assemble, 4, 12, "bowl", PieceKind.PetBowl, label: "Cat bowl", needs: "petfood",
            doneLook: PieceKind.PetBowlFilled);
        Put(level, PieceKind.NpcMale, 2, 11, label: "Purring stray", needs: "bowl");
        Put(level, PieceKind.NpcFemale, 5, 13, label: "Purring stray", needs: "bowl");
        Put(level, PieceKind.Shard, 4, 11, "kindness", PieceKind.Ornament, label: "Shard of Kindness",
            needs: "stocking1,stocking2,candy1,candy2,toy1,toy2,toy3,apple,bowl", scale: 1.36f);
        Put(level, PieceKind.PictureSpot, 1, 6, look: PieceKind.Wreath, scale: 0.83f);
        Put(level, PieceKind.PictureSpot, 22, 6, look: PieceKind.Wreath, scale: 0.83f);
        Put(level, PieceKind.PictureSpot, 1, 10, look: PieceKind.SnowMound, scale: 0.83f);
        Put(level, PieceKind.PictureSpot, 22, 13, look: PieceKind.SnowMound, scale: 0.83f);
        Put(level, PieceKind.TreeApple, 20, 9, label: "Apple tree", width: 2, height: 3, scale: 0.86f);
        Put(level, PieceKind.TreeSnowy, 16, 8, label: "Snowy tree", width: 2, height: 3, scale: 0.86f);
        Put(level, PieceKind.TreeSnowy, 7, 17, label: "Snowy tree", width: 2, height: 3, scale: 0.86f);
        Put(level, PieceKind.FuturePick, 18, 10, "apple", PieceKind.Feast, label: "Bowl of apples",
            future: "The last apples are still ripe.");
        Put(level, PieceKind.FutureFall, 13, 14, future: "Loose wall bits on the east edge");
        Put(level, PieceKind.FutureFall, 14, 10, future: "Loose hanging light");
        Put(level, PieceKind.FutureFall, 17, 12, future: "Icicles on the north edge");
        Put(level, PieceKind.FutureFall, 4, 7, future: "The right side of the closet gap will drop.");
        Put(level, PieceKind.FutureFall, 19, 7, future: "The left side of the pantry gap will drop.");
        Put(level, PieceKind.FutureFall, 9, 5, future: "The rug beside the fire will give way.");
        Put(level, PieceKind.FutureFall, 14, 5, future: "The floor below the hat will give way.");
        Put(level, PieceKind.FutureFall, 8, 16, future: "Loose boards in front of the beds.");
        Put(level, PieceKind.LostItem, 2, 16, "toy1", PieceKind.Box1, label: "Red gift",
            past: "Ivy asked me to wrap hers in red.", group: "toys");
        Put(level, PieceKind.LostItem, 5, 16, "toy2", PieceKind.Toy1, label: "Teddy",
            past: "Pip slept with the bear.", group: "toys");
        Put(level, PieceKind.LostItem, 4, 18, "toy3", PieceKind.PresentBox, label: "Yellow gift",
            past: "Robin chose the yellow wrapping.", group: "toys");
        Put(level, PieceKind.PictureSpot, 9, 19, look: PieceKind.Hat, label: "Top hat");
        Put(level, PieceKind.PictureSpot, 15, 19, look: PieceKind.FireplaceLit, label: "Fireplace");
        Put(level, PieceKind.ItemSocket, 9, 17, "toy1", PieceKind.Bed, label: "Bed by the hat", width: 2);
        Put(level, PieceKind.ItemSocket, 12, 17, "toy2", PieceKind.Bed, label: "Middle bed", width: 2);
        Put(level, PieceKind.ItemSocket, 15, 17, "toy3", PieceKind.Bed, label: "Bed by the fire", width: 2);
        Put(level, PieceKind.Crate, 20, 17, label: "Dining chest", width: 3);
        Put(level, PieceKind.ItemSocket, 19, 17, "apple", PieceKind.Table, label: "Dining table", width: 2);
        Put(level, PieceKind.Crate, 20, 19, label: "Dish chest", width: 2);
        Put(level, PieceKind.FutureFall, 5, 14, future: "The right side of the playroom door will give way.");
        Put(level, PieceKind.FallenObstacle, 3, 14, label: "Snow pile", width: 2);
        Put(level, PieceKind.FallenObstacle, 11, 14, label: "Snow pile", width: 2);
        Put(level, PieceKind.FutureFall, 10, 14, future: "The left side of the upstairs door will give way.");
        Put(level, PieceKind.FallenObstacle, 18, 14, label: "Snow pile", width: 3);

        Task(level, "stocking1",
            "Two stockings in the west room. Past remembers one. Future sees the other. Where did the children hang them?",
            "Where did Past mend this stocking? Find the post nearby.", wave: 1);
        Task(level, "stocking2", "The youngest is still waiting for a stocking. Look in the west room.",
            "The youngest always left a top hat beside the stocking post.", wave: 1);
        Task(level, "candy1", "Two parcels of sweets in the east pantry. Ask Past who liked each flavour.",
            "Who liked berry drops? Put the red parcel in the bowl below their stocking.", wave: 2);
        Task(level, "candy2", "The yellow sweets are still in the pantry.",
            "Who liked lemon drops? Leave the yellow parcel in their bowl.", wave: 2);
        Task(level, "toy1",
            "The children switched beds. Ivy sleeps by the hat, Pip between friends and Robin by the fire. Past remembers their gifts.",
            "Ivy sleeps by the hat, Pip in the middle and Robin by the fire.", wave: 3);
        Task(level, "toy2", "Who sleeps with the teddy? Pip is between friends. Robin sleeps by the fire.",
            "Pip sleeps in the middle, Ivy by the hat and Robin by the fire.", wave: 3);
        Task(level, "toy3", "The yellow gift is still in the playroom. Ask Past who chose the wrapping.",
            "Ivy sleeps by the hat, Pip in the middle and Robin by the fire.", wave: 3);
        Task(level, "apple",
            "The children need breakfast. Find the last bowl of winter apples by the courtyard tree.",
            "Serve the apples on the dining table.");
        Task(level, "petfood", "The strays are hungry, too. There’s a tin of food in the hall.",
            "Fill the bowl by the little shelter.");
        Task(level, "bowl", "Feed the strays by their shelter.");
        Task(level, "kindness", "The strays have come home. Find the ornament of Kindness beside them.");
    }

    static void RecipeDay3(LevelDefinition level)
    {
        level.displayName = "Act 3  ·  Love";
        level.teachControls = false;
        level.nextScene = "";
        level.collapseOnComplete = true;
        level.width = 24;
        level.height = 22;
        level.safeCell = new Vector2Int(10, 18);
        level.windup = 0.7f;
        level.openWindow = 1.8f;
        level.collapseSpeed = 1.79f;
        level.warmthTasks = "deco1,deco2,hearth,chair1,chair2,feast,tree_done,gift";
        level.escapeHint = "Back to the mansion doors!";
        level.story = StoryScripts.Act3;
        level.endingStory = StoryScripts.Act3Ending;
        level.storyDark = false;
        AssignStoryArt(level, cutsceneCount: 1, "Assets/Art/Story/act_cutscene.png");
        level.endingCutscene = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Story/christmasstory.png");

        Put(level, PieceKind.Entrance, 11, 1, label: "Mansion doors");
        Put(level, PieceKind.TreeSnowy, 4, 7, label: "Snowy fir", width: 2, height: 3, scale: 0.86f);
        Put(level, PieceKind.Crate, 1, 7, label: "Closet", width: 2);
        Put(level, PieceKind.Crate, 5, 7, label: "Closet", width: 2);
        Put(level, PieceKind.LostItem, 3, 5, "deco1", PieceKind.Wreath, label: "Pine wreath",
            past: "We hung this wreath where we could see the snowy fir.", group: "trim");
        Put(level, PieceKind.LostItem, 6, 5, "deco2", PieceKind.Stocking, label: "Little stocking",
            past: "This stocking hung on the rail nearest the study.", group: "trim");
        Put(level, PieceKind.ItemSocket, 8, 6, "deco1", PieceKind.Fence, label: "West rail", width: 2,
            future: "The wreath goes here, facing the fir.", group: "trim");
        Put(level, PieceKind.ItemSocket, 14, 6, "deco2", PieceKind.Fence, label: "East rail", width: 2,
            future: "The stocking goes on the rail nearest the study.", group: "trim");

        Put(level, PieceKind.LostItem, 12, 5, "wood", PieceKind.Crate, label: "Firewood",
            past: "A crate of dry wood was kept in the front hall.");
        Put(level, PieceKind.FuturePick, 19, 11, "matches", PieceKind.Packet, label: "Match packet",
            future: "These matches are still dry.");
        Put(level, PieceKind.Assemble, 12, 11, "hearth", PieceKind.Fireplace, label: "Fireplace",
            needs: "wood,matches", doneLook: PieceKind.FireplaceLit, width: 2);

        Put(level, PieceKind.FuturePick, 18, 3, "tree_key", PieceKind.Packet, label: "Key", shuffle: true);
        Put(level, PieceKind.FuturePick, 21, 3, "tree_key", PieceKind.Packet, label: "Key", shuffle: true);
        Put(level, PieceKind.FuturePick, 18, 6, "tree_key", PieceKind.Packet, label: "Key", shuffle: true);
        Put(level, PieceKind.FuturePick, 21, 6, "tree_key", PieceKind.Packet, label: "Key", shuffle: true);
        Put(level, PieceKind.Gate, 7, 11, "tree_key", PieceKind.Fence, label: "Storeroom gate");
        Put(level, PieceKind.Crate, 1, 13, label: "Locked chest", width: 2);
        Put(level, PieceKind.Crate, 5, 13, label: "Locked chest", width: 2);
        Put(level, PieceKind.LostItem, 2, 11, "lights", PieceKind.Ornament, label: "Tree topper",
            past: "This hung at the very top of the tree.");
        Put(level, PieceKind.LostItem, 4, 11, "garland", PieceKind.Wreath, label: "Tree wreath",
            past: "This wreath sat on the left of the tree.");
        Put(level, PieceKind.LostItem, 6, 12, "stocking_deco", PieceKind.Stocking, label: "Tree stocking",
            past: "A tiny stocking hung on the lowest branch.");
        Put(level, PieceKind.Assemble, 12, 16, "tree_done", PieceKind.Tree, label: "Grand tree",
            needs: "lights,garland,stocking_deco", width: 2, height: 3, scale: 0.94f);

        Put(level, PieceKind.LostItem, 2, 15, "chair1", PieceKind.Chair, label: "Left chair",
            past: "This chair stood on the left at the head of the table.");
        Put(level, PieceKind.LostItem, 5, 15, "chair2", PieceKind.Chair, label: "Right chair",
            past: "This chair stood on the right at the head of the table.");
        Put(level, PieceKind.FuturePick, 4, 19, "feast", PieceKind.Feast, label: "Supper",
            future: "Set the food in the middle of the table, away from the draft.");
        Put(level, PieceKind.Assemble, 2, 17, "table_set", PieceKind.Table, label: "Christmas table",
            needs: "chair1,chair2,feast", width: 3);
        Put(level, PieceKind.PictureSpot, 1, 17, look: PieceKind.Chair, label: "Left of the table",
            past: "Her chair stood on this side.", during: "chair1", scale: 0.72f, place: 1.25f, placeId: "chair1");
        Put(level, PieceKind.PictureSpot, 5, 17, look: PieceKind.Chair, label: "Right of the table",
            past: "His chair stood on this side.", during: "chair2", scale: 0.72f, place: 1.25f, placeId: "chair2");

        Put(level, PieceKind.PictureSpot, 19, 17, look: PieceKind.Stocking, label: "Child's wish",
            past: "She used to sleep with the red parcel.",
            future: "The yellow parcel will tear. The red one will last.", during: "gift");
        Put(level, PieceKind.LostItem, 18, 16, "wagon", PieceKind.PresentBox, label: "Yellow parcel",
            group: "gift", during: "gift", fragile: true, real: true);
        Put(level, PieceKind.LostItem, 21, 16, "gift", PieceKind.Box1, label: "Red parcel",
            past: "This is the parcel she used to have.", group: "gift", during: "gift", real: true);
        Put(level, PieceKind.LostItem, 18, 19, "handbell", PieceKind.Ornament, label: "Red ornament",
            group: "gift", during: "gift", fragile: true, real: true);
        Put(level, PieceKind.ItemSocket, 13, 15, "gift", PieceKind.Ornament, label: "Under the tree", group: "gift");
        Put(level, PieceKind.Shard, 10, 18, "love", PieceKind.Ornament, label: "Shard of Love",
            needs: "deco1,deco2,hearth,table_set,tree_done,gift", scale: 1.36f);

        Put(level, PieceKind.Crumble, 13, 8, future: "Cracked boards on the east edge");
        Put(level, PieceKind.FutureFall, 20, 14, future: "A loose hanging light");
        Put(level, PieceKind.FutureFall, 9, 10, future: "Loose wall bits near storage");
        Put(level, PieceKind.FallenObstacle, 11, 14, label: "Snow pile");
        Put(level, PieceKind.FutureFall, 8, 4, future: "The left side of the front hall will drop.");
        Put(level, PieceKind.FutureFall, 14, 4, future: "The right side of the front hall will drop.");
        Put(level, PieceKind.FutureFall, 6, 6, future: "A board beside the west rail will drop.");
        Put(level, PieceKind.FutureFall, 12, 6, future: "Just off the middle of the hall, the floor will drop.");
        Put(level, PieceKind.FutureFall, 17, 6, future: "The floor beside the keys will drop.");
        Put(level, PieceKind.FutureFall, 20, 13, future: "The right side of the study will drop.");
        Put(level, PieceKind.FallenObstacle, 3, 13, label: "Snow pile", width: 2);
        Put(level, PieceKind.FallenObstacle, 18, 14, label: "Snow pile", width: 2);
        Put(level, PieceKind.FallenObstacle, 18, 8, label: "Snow pile", width: 3);

        Task(level, "deco1", "Past left a wreath in the west closet.",
            "Hang it on the rail that faces the snowy fir.", wave: 1);
        Task(level, "deco2", "A little stocking was left in the same closet.",
            "Hang it on the rail nearest the study.", wave: 1);
        Task(level, "wood", "The house is cold. Firewood is in the front hall.",
            "Bring the wood to the fireplace.", wave: 2);
        Task(level, "matches", "Dry matches are in the east study.",
            "Bring the matches to the fireplace.", wave: 2);
        Task(level, "hearth", "Light the fireplace.");
        Task(level, "tree_key", "The tree decorations are locked away. One key among the set still fits.",
            "Future knows the right key. Unlock the storeroom gate.");
        Task(level, "lights", "Past remembers the topper.",
            "Hang it at the top of the tree.", wave: 3);
        Task(level, "garland", "Past remembers the wreath on the left of the tree.",
            "Hang it on the left of the tree.", wave: 3);
        Task(level, "stocking_deco", "Past remembers a tiny stocking on the lowest branch.",
            "Hang it on the lowest branch.", wave: 3);
        Task(level, "tree_done", "The tree wears what the family used before.");
        Task(level, "chair1", "The left chair is in storage. Past knows which side of the table was hers.",
            "Set it on the left of the table.", wave: 4);
        Task(level, "chair2", "The right chair is in storage.",
            "Set it on the right of the table.", wave: 4);
        Task(level, "feast", "Supper is in the kitchen. Future sees where the food belongs.",
            "Set it in the middle of the table.", wave: 4);
        Task(level, "table_set", "The table is set.");
        Task(level, "gift", "A child left a wish. Past knows what she used to have. Future knows which gift will last.",
            "Put that gift under the tree.");
        Task(level, "love", "Love is back in the house. Take the ornament beside the tree.");
    }
}

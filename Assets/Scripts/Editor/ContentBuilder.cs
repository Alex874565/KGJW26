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
        Directory.CreateDirectory("Assets/Art/Placeholders");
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
        Debug.Log("Christmas play content is ready. Press Play to open the main menu.");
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
        // Only fill empty slots so real art (TileArtWiring) is never overwritten.
        catalog.present = Prefer(catalog.present, Square("present", RoleId.Accent(RoleId.Present)));
        catalog.past = Prefer(catalog.past, Square("past", RoleId.Accent(RoleId.Past)));
        catalog.future = Prefer(catalog.future, Square("future", RoleId.Accent(RoleId.Future)));
        // Floor/tree come from TileArtWiring when the sheet exists; placeholders only as fallback.
        catalog.floor = Prefer(catalog.floor, Square("floor", new Color(0.28f, 0.36f, 0.3f)));
        // Walls are collision-only (SPRITES.md) — do not force a placeholder sprite.
        catalog.fallenObstacle = Prefer(catalog.fallenObstacle, Square("beam", new Color(0.55f, 0.36f, 0.22f)));
        catalog.fallenPath = Prefer(catalog.fallenPath, Square("gap", new Color(0.12f, 0.14f, 0.18f)));
        catalog.futureFall = Prefer(catalog.futureFall, Square("fall", new Color(1f, 0.35f, 0.2f)));
        catalog.crumble = Prefer(catalog.crumble, Square("crumble", new Color(0.28f, 0.36f, 0.3f)));
        catalog.entrance = Prefer(catalog.entrance, Square("entrance", new Color(0.95f, 0.82f, 0.35f)));
        catalog.bell = Prefer(catalog.bell, Square("bell", Color.white));
        catalog.door = Prefer(catalog.door, Square("door", new Color(0.45f, 0.28f, 0.18f)));
        catalog.feast = Prefer(catalog.feast, Square("feast", Color.white));
        catalog.tree = Prefer(catalog.tree, Square("tree", new Color(0.25f, 0.6f, 0.32f)));
        catalog.house = Prefer(catalog.house, Square("house", new Color(0.55f, 0.35f, 0.28f)));
        catalog.pictureSpot = Prefer(catalog.pictureSpot, Square("picture", new Color(0.7f, 0.7f, 0.85f)));
        catalog.interactable = Prefer(catalog.interactable, Square("interactable", new Color(0.55f, 0.7f, 0.9f)));
        catalog.ping = Prefer(catalog.ping, Square("ping", new Color(1f, 0.4f, 0.3f)));
        catalog.christmasLights = Prefer(catalog.christmasLights, Square("lights", new Color(1f, 0.85f, 0.35f)));
        catalog.presentBox = Prefer(catalog.presentBox, Square("present-box", new Color(0.8f, 0.2f, 0.25f)));
        catalog.snowmanBroken = Prefer(catalog.snowmanBroken, Square("snowman-broken", new Color(0.75f, 0.8f, 0.85f)));
        catalog.snowmanBuilt = Prefer(catalog.snowmanBuilt, Square("snowman-built", new Color(0.9f, 0.95f, 1f)));
        catalog.stones = Prefer(catalog.stones, Square("stones", new Color(0.45f, 0.45f, 0.48f)));
        catalog.carrotBox = Prefer(catalog.carrotBox, Square("carrots", new Color(0.9f, 0.5f, 0.15f)));
        catalog.speaker = Prefer(catalog.speaker, Square("speaker", new Color(0.25f, 0.25f, 0.3f)));
        catalog.building1 = Prefer(catalog.building1, Square("building1", new Color(0.45f, 0.32f, 0.22f)));
        catalog.building2 = Prefer(catalog.building2, Square("building2", new Color(0.5f, 0.28f, 0.25f)));
        catalog.table = Prefer(catalog.table, Square("table", new Color(0.62f, 0.45f, 0.28f)));
        catalog.tableCloth = Prefer(catalog.tableCloth, Square("table-cloth", new Color(0.7f, 0.25f, 0.28f)));
        catalog.box1 = Prefer(catalog.box1, Square("box1", new Color(0.72f, 0.55f, 0.32f)));
        catalog.box2 = Prefer(catalog.box2, Square("box2", new Color(0.55f, 0.4f, 0.25f)));
        catalog.fence = Prefer(catalog.fence, Square("fence", new Color(0.4f, 0.28f, 0.16f)));
        catalog.stocking = Prefer(catalog.stocking, Square("stocking", new Color(0.75f, 0.15f, 0.2f)));
        catalog.petBowl = Prefer(catalog.petBowl, Square("pet-bowl", new Color(0.35f, 0.55f, 0.75f)));
        catalog.petBowlFilled = Prefer(catalog.petBowlFilled, Square("pet-bowl-filled", new Color(0.25f, 0.45f, 0.7f)));
        catalog.toy1 = Prefer(catalog.toy1, Square("toy1", new Color(0.85f, 0.45f, 0.6f)));
        catalog.toy2 = Prefer(catalog.toy2, Square("toy2", new Color(0.4f, 0.7f, 0.45f)));
        catalog.toy3 = Prefer(catalog.toy3, Square("toy3", new Color(0.55f, 0.4f, 0.75f)));
        catalog.npcMale = Prefer(catalog.npcMale, Square("npc-male", new Color(0.35f, 0.45f, 0.65f)));
        catalog.npcFemale = Prefer(catalog.npcFemale, Square("npc-female", new Color(0.65f, 0.4f, 0.5f)));
        catalog.shardJoy = Prefer(catalog.shardJoy, Square("shard-joy", new Color(1f, 0.85f, 0.35f)));
        catalog.shardKindness = Prefer(catalog.shardKindness, Square("shard-kindness", new Color(0.45f, 0.85f, 0.55f)));
        catalog.shardLove = Prefer(catalog.shardLove, Square("shard-love", new Color(0.95f, 0.45f, 0.55f)));
        TileArtWiring.ApplyToCatalog(catalog);
        PropArtWiring.ApplyToCatalog(catalog);
        EditorUtility.SetDirty(catalog);
        return catalog;
    }

    static Sprite Prefer(Sprite current, Sprite fallback)
    {
        return current != null ? current : fallback;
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
        EnsurePlaceholderTiles();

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

    static Sprite Square(string name, Color color)
    {
        string path = "Assets/Art/Placeholders/" + name + ".png";
        if (!File.Exists(path))
        {
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var pixels = new Color[256];
            for (int i = 0; i < pixels.Length; i++)
            {
                int x = i % 16;
                int y = i / 16;
                bool edge = x == 0 || y == 0 || x == 15 || y == 15;
                pixels[i] = edge ? color * 0.7f : color;
                pixels[i].a = 1f;
            }

            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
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

        var tiles = EnsurePlaceholderTiles();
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

    struct PlaceholderTiles
    {
        public Tile ground;
        public Tile road;
        public Tile wall;
    }

    static PlaceholderTiles EnsurePlaceholderTiles()
    {
        Directory.CreateDirectory("Assets/Art/Tiles");
        TileArtWiring.Wire();
        var ground = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/Tiles/ground.asset");
        var road = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/Tiles/road.asset");
        var wall = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/Tiles/wall.asset");
        if (ground != null && road != null && wall != null)
        {
            return new PlaceholderTiles { ground = ground, road = road, wall = wall };
        }

        var groundSprite = Square("floor", new Color(0.28f, 0.36f, 0.3f));
        var roadSprite = Square("road", new Color(0.42f, 0.38f, 0.34f));
        var wallSprite = Square("wall", new Color(0.22f, 0.18f, 0.2f));
        return new PlaceholderTiles
        {
            ground = EnsureTileAsset("ground", groundSprite, Tile.ColliderType.None),
            road = EnsureTileAsset("road", roadSprite, Tile.ColliderType.None),
            wall = EnsureTileAsset("wall", wallSprite, Tile.ColliderType.Grid)
        };
    }

    static Tile EnsureTileAsset(string name, Sprite sprite, Tile.ColliderType colliderType)
    {
        var path = "Assets/Art/Tiles/" + name + ".asset";
        var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.colliderType = colliderType;
            tile.color = Color.white;
            AssetDatabase.CreateAsset(tile, path);
            return tile;
        }

        if (tile.sprite == null && sprite != null)
        {
            tile.sprite = sprite;
        }

        tile.colliderType = colliderType;
        EditorUtility.SetDirty(tile);
        return tile;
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

    static void Put(
        LevelDefinition level,
        PieceKind kind,
        int x,
        int y,
        string task = null,
        PieceKind look = PieceKind.Toy1,
        string needs = null,
        PieceKind doneLook = PieceKind.Floor,
        string hint = null,
        bool fragile = false)
    {
        level.pieces.Add(new PlacedPiece
        {
            kind = kind,
            x = x,
            y = y,
            spanX = PieceLayout.SpanX(kind),
            spanY = PieceLayout.SpanY(kind),
            taskId = task,
            look = look,
            needs = needs ?? string.Empty,
            doneLook = doneLook,
            futureHint = hint ?? string.Empty,
            fragile = fragile
        });
    }

    static void Border(LevelDefinition level)
    {
        // Outer bounds: invisible Wall colliders (not a drawn sprite — use Collision tiles for art).
        for (int x = 0; x < level.width; x++)
        {
            PutInvisibleWall(level, x, 0);
            PutInvisibleWall(level, x, level.height - 1);
        }

        for (int y = 1; y < level.height - 1; y++)
        {
            PutInvisibleWall(level, 0, y);
            PutInvisibleWall(level, level.width - 1, y);
        }
    }

    static void PutInvisibleWall(LevelDefinition level, int x, int y)
    {
        Put(level, PieceKind.Wall, x, y);
    }

    struct Pocket
    {
        public int x0, y0, x1, y1;
        public Pocket(int x0, int y0, int x1, int y1)
        {
            this.x0 = x0;
            this.y0 = y0;
            this.x1 = x1;
            this.y1 = y1;
        }

        public bool Contains(int x, int y)
        {
            return x >= x0 && x <= x1 && y >= y0 && y <= y1;
        }
    }

    static bool CellTaken(LevelDefinition level, int x, int y)
    {
        for (int i = 0; i < level.pieces.Count; i++)
        {
            if (level.pieces[i].Covers(x, y))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Invisible blockers outside the walkable lane (and optional side rooms).
    /// Stops walk-arounds without drawing fence corridors.
    /// </summary>
    static void SealOutsideLane(
        LevelDefinition level,
        int laneL,
        int laneR,
        int y0,
        int y1,
        params Pocket[] pockets)
    {
        for (int y = y0; y <= y1; y++)
        {
            for (int x = 1; x < level.width - 1; x++)
            {
                if (x >= laneL && x <= laneR)
                {
                    continue;
                }

                bool inPocket = false;
                if (pockets != null)
                {
                    for (int p = 0; p < pockets.Length; p++)
                    {
                        if (pockets[p].Contains(x, y))
                        {
                            inPocket = true;
                            break;
                        }
                    }
                }

                if (inPocket || CellTaken(level, x, y))
                {
                    continue;
                }

                PutInvisibleWall(level, x, y);
            }
        }
    }

    /// <summary>Past hold across a lane — fence only on the path, danger as the false gap.</summary>
    static void LaneChoke(
        LevelDefinition level,
        int y,
        int laneL,
        int laneR,
        int pastX,
        int dangerX = -1,
        string dangerHint = null,
        bool bridge = false)
    {
        for (int x = laneL; x <= laneR; x++)
        {
            if (x == pastX)
            {
                Put(level, bridge ? PieceKind.FallenPath : PieceKind.FallenObstacle, x, y);
            }
            else if (x == dangerX)
            {
                Put(level, PieceKind.FutureFall, x, y, hint: dangerHint ?? "Will fall");
            }
            else
            {
                Put(level, PieceKind.Fence, x, y);
            }
        }
    }

    /// <summary>
    /// Barrier across the whole interior width — one Past gap, optional Future danger.
    /// Stops walk-arounds without carpeting the level in invisible walls.
    /// </summary>
    static void FullWidthChoke(
        LevelDefinition level,
        int y,
        int pastX,
        int dangerX = -1,
        string dangerHint = null,
        bool bridge = false)
    {
        for (int x = 1; x < level.width - 1; x++)
        {
            if (CellTaken(level, x, y))
            {
                continue;
            }

            if (x == pastX)
            {
                Put(level, bridge ? PieceKind.FallenPath : PieceKind.FallenObstacle, x, y);
            }
            else if (x == dangerX)
            {
                Put(level, PieceKind.FutureFall, x, y, hint: dangerHint ?? "Will fall");
            }
            else
            {
                Put(level, PieceKind.Fence, x, y);
            }
        }
    }

    /// <summary>Past-held door from the lane into a side room.</summary>
    static void SideDoor(LevelDefinition level, int x, int y)
    {
        Put(level, PieceKind.FallenObstacle, x, y);
    }

    /// <summary>Seal the pocket's edge against the lane except the Past door cell.</summary>
    static void SealPocketMouth(LevelDefinition level, Pocket pocket, int mouthX, int doorY)
    {
        for (int y = pocket.y0; y <= pocket.y1; y++)
        {
            if (y == doorY || CellTaken(level, mouthX, y))
            {
                continue;
            }

            PutInvisibleWall(level, mouthX, y);
        }
    }

    static void RecipePrologue(LevelDefinition level)
    {
        level.displayName = "Prologue";
        level.teachControls = true;
        level.collapseOnComplete = true;
        level.collapseSpeed = 1.05f;
        level.escapeHint = "Run Present back to the entrance.";
        level.nextScene = "Day1";
        level.width = 14;
        level.height = 10;
        level.safeCell = new Vector2Int(7, 8);
        level.windup = 0.7f;
        level.openWindow = 2.2f;
        level.story = "Christmas is coming apart.\n\nThree spirits are called back to the living world — not to haunt it, but to save what joy, kindness, and love still remain.\n\nBefore the night is done, they must learn to work as one.";
        Border(level);
        Put(level, PieceKind.Entrance, 7, 1);

        // Start is the cell above the entrance. Gates run away from it, deeper into the map.
        // 1. Hold only — one beam, no danger.
        FullWidthChoke(level, 4, pastX: 7);
        // 2. The only gap is a danger: ping it, hold it, then cross.
        FullWidthChoke(level, 6, pastX: -1, dangerX: 7, dangerHint: "Ping this. Only Past sees it.");
        // 3. Past object, only after both gates.
        Put(level, PieceKind.LostItem, 6, 8, "toy", PieceKind.Toy1);
        Put(level, PieceKind.ItemSocket, 8, 8, "toy", PieceKind.Stocking);

        level.tasks.Add(new LevelTask
        {
            id = "toy",
            futureText = "Bring the toy to the stocking"
        });
    }

    /// <summary>
    /// Act 1 graybox: a ring around the tree. West lane (shovel, W1, snow), north plaza
    /// (snowman, hat, scarf), east lane (stones ghost, W2), south junction (lights, speakers).
    /// Timings stay on the level asset. 1.4s open window covers a 1-cell wreck at 5.4 u/s plus latency.
    /// Collapse from y=21.5 to the entrance is about 18s at speed 1.15; the direct run is under 4s.
    /// </summary>
    static void RecipeDay1(LevelDefinition level)
    {
        level.displayName = "Act 1  ·  Shard of Joy";
        level.nextScene = "Day2";
        level.collapseOnComplete = true;
        level.collapseSpeed = 1.15f;
        level.width = 24;
        level.height = 20;
        level.safeCell = new Vector2Int(12, 13);
        level.windup = 0.7f;
        level.openWindow = 1.4f;
        level.story = "The Christmas market has gone quiet.\n\nStalls stand dark around the tree. Joy is still in the square — if the spirits can wake the snowman, the lights, and the song before the night takes it.\n\nFind the Shard of Joy. Then run.";
        Border(level);

        var walk = new bool[level.width, level.height];
        var hold = new bool[level.width, level.height];

        void Room(int x0, int y0, int x1, int y1)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    walk[x, y] = true;
                }
            }
        }

        void Hold(int x, int y, int spanX, int spanY)
        {
            for (int yy = y; yy < y + spanY; yy++)
            {
                for (int xx = x; xx < x + spanX; xx++)
                {
                    hold[xx, yy] = true;
                }
            }
        }

        Room(11, 1, 11, 1);
        Room(8, 2, 12, 4);
        Room(8, 4, 15, 8);
        Room(4, 4, 6, 13);
        Room(7, 5, 7, 7);
        Room(17, 4, 19, 13);
        Room(16, 4, 16, 5);
        Room(16, 10, 16, 11);
        Room(8, 9, 15, 13);
        Room(20, 9, 21, 11);
        Room(1, 14, 8, 18);
        Room(9, 14, 15, 18);
        Room(16, 14, 22, 18);

        // Stalls sit in the corners — mix house / shop / awning so the market isn't one prop.
        Put(level, PieceKind.House, 1, 4);
        Hold(1, 4, 3, 3);
        Put(level, PieceKind.Building2, 1, 15);
        Hold(1, 15, 3, 3);
        Put(level, PieceKind.TableCloth, 11, 6);
        Hold(11, 6, 2, 1);
        Put(level, PieceKind.Building1, 20, 15);
        Hold(20, 15, 4, 3);
        Put(level, PieceKind.Tree, 10, 9);
        Hold(10, 9, 2, 3);
        Put(level, PieceKind.TreeSnowy, 4, 12);
        Hold(4, 12, 2, 3);
        Put(level, PieceKind.TreeSnowy, 18, 8);
        Hold(18, 8, 2, 3);

        for (int y = 1; y < level.height - 1; y++)
        {
            for (int x = 1; x < level.width - 1; x++)
            {
                if (hold[x, y] || walk[x, y])
                {
                    continue;
                }

                Put(level, PieceKind.Fence, x, y);
            }
        }

        // Direct south lane is one wreck wide. The side lane is the other way out: one fall, one safe tile.
        Put(level, PieceKind.Fence, 10, 3);
        Put(level, PieceKind.FallenObstacle, 11, 3);
        Put(level, PieceKind.Fence, 12, 3);
        Put(level, PieceKind.FutureFall, 8, 3, hint: "West tile of the side lane will fall");

        // W1 spans the west lane only. The plaza loop does not use it.
        Put(level, PieceKind.Fence, 4, 12);
        Put(level, PieceKind.FallenObstacle, 5, 12);
        Put(level, PieceKind.Fence, 6, 12);
        Put(level, PieceKind.FutureFall, 4, 10, hint: "Snow will slide off the west awning");

        // W2 spans the east lane below the stones. H1 is two tiles north of the ghost stop.
        Put(level, PieceKind.Fence, 17, 6);
        Put(level, PieceKind.FallenObstacle, 18, 6);
        Put(level, PieceKind.Fence, 19, 6);
        Put(level, PieceKind.FutureFall, 19, 13, hint: "Loose snow on the east awning");

        Put(level, PieceKind.Entrance, 11, 1);
        Put(level, PieceKind.LostItem, 4, 5, "shovel", PieceKind.Shovel, hint: "By the west tool stall");

        // All three piles use the same snow sprite. Loose ones are fragile, so Future sees the red X.
        Put(level, PieceKind.ToolTarget, 4, 15, "snow", PieceKind.SnowMound, "shovel", hint: "Packed against the stall");
        Put(level, PieceKind.ToolTarget, 6, 17, look: PieceKind.SnowMound, fragile: true, hint: "Loose pile");
        Put(level, PieceKind.ToolTarget, 7, 14, look: PieceKind.SnowMound, fragile: true, hint: "Loose pile");

        Put(level, PieceKind.Assemble, 12, 16, "snowman", PieceKind.SnowMound,
            "snow,hat,scarf,carrot,rocks", PieceKind.SnowmanBuilt, hint: "He is incomplete");
        // West face of the stall. Present at (18,17) facing north puts Future on this cell.
        // Hat starts as a present parcel; Future reveals it.
        Put(level, PieceKind.FuturePick, 19, 16, "hat", PieceKind.PresentBox, hint: "This present is the hat");
        Put(level, PieceKind.LostItem, 18, 15, "scarf", PieceKind.Scarf, hint: "Left beside the stall");
        Put(level, PieceKind.CarrotBox, 14, 13, "carrot");
        Put(level, PieceKind.NpcFemale, 15, 13);

        // Ghost on the east tile. Walking north up the lane center and stopping on (18,11) puts Future on it.
        Put(level, PieceKind.LostItem, 19, 10, "rocks", PieceKind.Stones, hint: "Stones that used to be here");

        Put(level, PieceKind.LostItem, 14, 5, "lights", PieceKind.ChristmasLights);
        Put(level, PieceKind.ItemSocket, 10, 6, "lights", PieceKind.ChristmasLights, hint: "Dark stall");
        Put(level, PieceKind.Speaker, 13, 4, fragile: true, hint: "Dead speaker");
        Put(level, PieceKind.Speaker, 15, 4, fragile: true, hint: "Dead speaker");
        Put(level, PieceKind.Speaker, 15, 8, "music", hint: "This one still plays");

        Put(level, PieceKind.Shard, 13, 11, "joy", PieceKind.PresentBox, "snowman,lights,music");

        level.tasks.Add(new LevelTask
        {
            id = "shovel",
            futureText = "Past remembers a shovel by the west tool stall — dig out the snow"
        });
        level.tasks.Add(new LevelTask
        {
            id = "snow",
            futureText = "Dig the pile touching the west stall. The other piles are loose — Future sees a red mark on them"
        });
        level.tasks.Add(new LevelTask
        {
            id = "hat",
            futureText = "The hat is the present only Future can see, on the west side of the north-east stall. Stop one step south-west of it and make it real"
        });
        level.tasks.Add(new LevelTask
        {
            id = "scarf",
            futureText = "A scarf is beside that stall. Past sees it as a stocking"
        });
        level.tasks.Add(new LevelTask
        {
            id = "carrot",
            futureText = "The stall just south of the plaza still has a carrot for the nose"
        });
        level.tasks.Add(new LevelTask
        {
            id = "rocks",
            futureText = "Button stones are a ghost on the east side of the east lane. Walk up the middle and stop one tile north of them"
        });
        level.tasks.Add(new LevelTask
        {
            id = "snowman",
            futureText = "Carry the hat, scarf, carrot, and stones to the snowman in the north plaza"
        });
        level.tasks.Add(new LevelTask
        {
            id = "lights",
            futureText = "The south stall is dark. Past sees the missing lights — hang them on that stall"
        });
        level.tasks.Add(new LevelTask
        {
            id = "music",
            futureText = "Three speakers sit in the south square. Two are dead. Turn on the one without Future's red mark"
        });
        level.tasks.Add(new LevelTask
        {
            id = "joy",
            futureText = "The Shard of Joy is beside the tree once the snowman, the lights, and the song are back"
        });
    }

    static void RecipeDay2(LevelDefinition level)
    {
        level.displayName = "Act 2  ·  Shard of Kindness";
        level.nextScene = "Day3";
        level.collapseOnComplete = true;
        level.collapseSpeed = 1.15f;
        level.width = 24;
        level.height = 21;
        level.safeCell = new Vector2Int(13, 19);
        level.windup = 0.7f;
        level.openWindow = 1.2f;
        level.story = "The orphanage waits with empty pegs and quiet rooms.\n\nStockings should hang. Toys should find their children. A table should not sit hungry, and even the strays deserve a full bowl.\n\nWhen Kindness returns, the cats will know. Then run.";
        Border(level);
        Put(level, PieceKind.Entrance, 11, 1);

        // Lower wing: closet (west) and fireplace mantel (east).
        Put(level, PieceKind.House, 2, 5);
        Put(level, PieceKind.Building2, 19, 5);
        // Upper wing: playroom (west) and dormitories (east).
        Put(level, PieceKind.Building1, 2, 12);
        Put(level, PieceKind.House, 18, 12);

        FullWidthChoke(level, 3, pastX: 11, dangerX: 13, dangerHint: "Loose chandelier");

        // Band 1: Stockings in closet (Future knows where they go) + Candy (Past finds where candy used to be).
        Put(level, PieceKind.LostItem, 6, 6, "stocking1", PieceKind.Stocking);
        Put(level, PieceKind.LostItem, 6, 8, "stocking2", PieceKind.Stocking);
        Put(level, PieceKind.LostItem, 7, 5, "candy1", PieceKind.PresentBox);
        Put(level, PieceKind.LostItem, 7, 9, "candy2", PieceKind.PresentBox);

        Put(level, PieceKind.ItemSocket, 16, 6, "stocking1", PieceKind.Stocking, hint: "West mantel peg");
        Put(level, PieceKind.ItemSocket, 18, 6, "stocking2", PieceKind.Stocking, hint: "East mantel peg");
        Put(level, PieceKind.ItemSocket, 16, 8, "candy1", PieceKind.PresentBox, hint: "Sweet for the west stocking");
        Put(level, PieceKind.ItemSocket, 18, 8, "candy2", PieceKind.PresentBox, hint: "Sweet for the east stocking");

        // Children block the upstairs hall until both stockings are hung.
        for (int x = 1; x < level.width - 1; x++)
        {
            if (x == 11)
            {
                Put(level, PieceKind.Gate, 11, 11, null, PieceKind.NpcMale, "stocking1,stocking2");
            }
            else if (x == 12)
            {
                Put(level, PieceKind.Gate, 12, 11, null, PieceKind.NpcFemale, "stocking1,stocking2");
            }
            else if (!CellTaken(level, x, 11))
            {
                Put(level, PieceKind.Fence, x, 11);
            }
        }

        // Band 2: Find toys in playroom & return to the kids (Past knows which belongs to which kid).
        Put(level, PieceKind.LostItem, 7, 13, "toy1", PieceKind.Toy1);
        Put(level, PieceKind.LostItem, 7, 15, "toy2", PieceKind.Toy2);
        Put(level, PieceKind.LostItem, 9, 14, "toy3", PieceKind.Toy3);
        Put(level, PieceKind.ItemSocket, 16, 12, "toy1", PieceKind.Toy1, hint: "South dormitory bed");
        Put(level, PieceKind.ItemSocket, 16, 14, "toy2", PieceKind.Toy2, hint: "Middle dormitory bed");
        Put(level, PieceKind.ItemSocket, 17, 15, "toy3", PieceKind.Toy3, hint: "North window bed");
        Put(level, PieceKind.FutureFall, 13, 13, hint: "Loose ceiling beam");

        // Band 3: Winter courtyard — Future picks apples from the apple tree, Present feeds children,
        // abandoned pet house bowl brings stray cats -> Shard of Kindness.
        FullWidthChoke(level, 16, pastX: 11, dangerX: 13, dangerHint: "Icicles will drop", bridge: true);
        Put(level, PieceKind.TreeApple, 3, 17);
        Put(level, PieceKind.TreeSnowy, 7, 17);
        Put(level, PieceKind.FuturePick, 5, 18, "apple", PieceKind.Floor,
            hint: "Winter apples still hang for Future");
        level.pieces[level.pieces.Count - 1].icon = PieceIcon.Apple;
        level.pieces[level.pieces.Count - 1].label = "Apples";
        Put(level, PieceKind.ItemSocket, 16, 18, "apple", PieceKind.Table,
            hint: "Hungry table waiting for fruit");
        level.pieces[level.pieces.Count - 1].icon = PieceIcon.Plate;
        Put(level, PieceKind.LostItem, 8, 18, "petfood", PieceKind.CarrotBox);
        Put(level, PieceKind.Assemble, 11, 18, "bowl", PieceKind.PetBowl, "petfood", PieceKind.PetBowlFilled,
            hint: "Dry bowl by the abandoned pet house");
        Put(level, PieceKind.Shard, 13, 19, "kindness", PieceKind.PresentBox,
            "stocking1,stocking2,candy1,candy2,toy1,toy2,toy3,apple,bowl");

        level.tasks.Add(new LevelTask
        {
            id = "stocking1",
            futureText = "A stocking hides in the west closet — hang it on the west mantel peg"
        });
        level.tasks.Add(new LevelTask
        {
            id = "stocking2",
            futureText = "The second stocking belongs on the east peg — the kids will clear the hall once both hang"
        });
        level.tasks.Add(new LevelTask
        {
            id = "candy1",
            futureText = "There used to be candy near the pantry — Past can find a sweet for the west stocking"
        });
        level.tasks.Add(new LevelTask
        {
            id = "candy2",
            futureText = "Past remembers a second sweet — fill the east stocking too"
        });
        level.tasks.Add(new LevelTask
        {
            id = "toy1",
            futureText = "A lost toy in the playroom belongs to the south dormitory bed"
        });
        level.tasks.Add(new LevelTask
        {
            id = "toy2",
            futureText = "Past remembers which toy belongs by the middle bed"
        });
        level.tasks.Add(new LevelTask
        {
            id = "toy3",
            futureText = "Return the last toy to the child by the north window"
        });
        level.tasks.Add(new LevelTask
        {
            id = "apple",
            futureText = "Even in winter, Future can pick apples by the yard tree — bring them to the children's table"
        });
        level.tasks.Add(new LevelTask
        {
            id = "petfood",
            futureText = "Something for the strays still sits in the yard"
        });
        level.tasks.Add(new LevelTask
        {
            id = "bowl",
            futureText = "Fill the dry bowl by the abandoned pet house — stray cats will come to visit"
        });
        level.tasks.Add(new LevelTask
        {
            id = "kindness",
            futureText = "When every child and stray is cared for, Kindness is yours"
        });
    }

    static void RecipeDay3(LevelDefinition level)
    {
        level.displayName = "Act 3  ·  Shard of Love";
        level.nextScene = "";
        level.collapseOnComplete = true;
        level.width = 24;
        level.height = 22;
        level.safeCell = new Vector2Int(14, 18);
        level.collapseSpeed = 1.15f;
        level.windup = 0.7f;
        level.openWindow = 1.1f;
        level.story = "The mansion is cold as a held breath.\n\nNo fire on the hearth. No warmth in the halls. Love has not left — it has only gone still, waiting for someone to open the house again.\n\nWake the Shard of Love. Then run for the door.";
        Border(level);
        Put(level, PieceKind.Entrance, 11, 1);

        // Band 1: Foyer, Closet (west), Fireplace (center), Study & Keys (east).
        Put(level, PieceKind.House, 2, 5);
        Put(level, PieceKind.Building2, 19, 5);
        FullWidthChoke(level, 3, pastX: 11, dangerX: 13, dangerHint: "Loose plaster above");

        // Decorations: Past finds them in the closet; Future sees where they go.
        Put(level, PieceKind.LostItem, 6, 6, "deco1", PieceKind.ChristmasLights);
        Put(level, PieceKind.LostItem, 6, 8, "deco2", PieceKind.Stocking);
        Put(level, PieceKind.ItemSocket, 9, 8, "deco1", PieceKind.ChristmasLights, hint: "Over the west archway");
        Put(level, PieceKind.ItemSocket, 14, 8, "deco2", PieceKind.Stocking, hint: "By the east banister");

        // Light up the fireplace: wood (Past) + matches (Future) -> hearth.
        Put(level, PieceKind.LostItem, 7, 5, "wood", PieceKind.Box1);
        Put(level, PieceKind.FuturePick, 17, 6, "matches", PieceKind.PresentBox,
            hint: "Dry matches on the study shelf");
        Put(level, PieceKind.Assemble, 11, 6, "hearth", PieceKind.Box1, "wood,matches", PieceKind.Box2,
            hint: "Cold hearth");

        // Random keys — Future sees red X on the 3 wrong keys; Present takes the right key to unlock the tree room.
        Put(level, PieceKind.Interactable, 16, 5, look: PieceKind.Box1, fragile: true, hint: "Rusted key — will snap");
        Put(level, PieceKind.Interactable, 17, 5, "tree_key", PieceKind.Box2);
        Put(level, PieceKind.Interactable, 18, 5, look: PieceKind.Box1, fragile: true, hint: "Wrong teeth");
        Put(level, PieceKind.Interactable, 16, 7, look: PieceKind.Box1, fragile: true, hint: "Bent brass key");

        // Band 2: Dining Hall (west) & Toy/Gift Room (east).
        FullWidthChoke(level, 9, pastX: 11, dangerX: 9, dangerHint: "Rotten floorboards", bridge: true);
        Put(level, PieceKind.Building1, 2, 11);
        Put(level, PieceKind.House, 18, 11);
        Put(level, PieceKind.TreeSnowy, 4, 7);

        // Set the table: Past sees where chairs used to be; Future sees where food goes; Present sets it.
        Put(level, PieceKind.LostItem, 7, 12, "chairs", PieceKind.Box2);
        Put(level, PieceKind.FuturePick, 10, 14, "feast", PieceKind.Feast,
            hint: "Where the Christmas feast belongs");
        Put(level, PieceKind.Assemble, 8, 12, "table_set", PieceKind.Table, "chairs,feast", PieceKind.TableCloth,
            hint: "Bare dining table");

        // Gift for the child: Past sees what the kid used to have; Future sees which toys will last (2 break!).
        Put(level, PieceKind.Toy1, 15, 11, fragile: true, hint: "Will break by morning");
        Put(level, PieceKind.LostItem, 15, 13, "gift", PieceKind.Toy2);
        Put(level, PieceKind.Toy3, 16, 13, fragile: true, hint: "Cracked wood — won't last");

        // Band 3: Locked tree & ornament room — unlocked by the right key!
        for (int x = 1; x < level.width - 1; x++)
        {
            if (x == 11)
            {
                Put(level, PieceKind.Gate, 11, 15, "tree_key", PieceKind.Door);
            }
            else if (!CellTaken(level, x, 15))
            {
                Put(level, PieceKind.Fence, x, 15);
            }
        }

        // Past sees which decorations were used on the tree before (decoy nearby).
        Put(level, PieceKind.LostItem, 6, 17, "tree_deco", PieceKind.ChristmasLights);
        Put(level, PieceKind.ChristmasLights, 5, 19, fragile: true, hint: "Tangled — won't light");

        // Grand Tree: accepts old decorations + the lasting gift for the child.
        Put(level, PieceKind.Assemble, 10, 17, "tree_done", PieceKind.Tree, "tree_deco,gift", PieceKind.Tree,
            hint: "The mansion tree waits for its ornaments and a gift");
        Put(level, PieceKind.Shard, 14, 18, "love", PieceKind.PresentBox,
            "deco1,deco2,hearth,table_set,tree_done");

        level.tasks.Add(new LevelTask
        {
            id = "deco1",
            futureText = "Past finds decorations in the west closet — hang the lights over the west archway"
        });
        level.tasks.Add(new LevelTask
        {
            id = "deco2",
            futureText = "The second decoration from the closet belongs by the east banister"
        });
        level.tasks.Add(new LevelTask
        {
            id = "wood",
            futureText = "The hearth is cold — Past remembers firewood by the cellar"
        });
        level.tasks.Add(new LevelTask
        {
            id = "matches",
            futureText = "Future can spot dry matches in the east study"
        });
        level.tasks.Add(new LevelTask
        {
            id = "hearth",
            futureText = "Bring wood and matches to the fireplace to warm the mansion"
        });
        level.tasks.Add(new LevelTask
        {
            id = "tree_key",
            futureText = "The tree room is locked — four keys sit in the study, but only one is right"
        });
        level.tasks.Add(new LevelTask
        {
            id = "chairs",
            futureText = "Past remembers where the dining chairs used to be"
        });
        level.tasks.Add(new LevelTask
        {
            id = "feast",
            futureText = "Future sees where the feast goes — bring it to the dining table"
        });
        level.tasks.Add(new LevelTask
        {
            id = "table_set",
            futureText = "Set both chairs and food at the dining table"
        });
        level.tasks.Add(new LevelTask
        {
            id = "gift",
            futureText = "Pick a gift for the child — Past remembers what they loved, Future sees which toy will last"
        });
        level.tasks.Add(new LevelTask
        {
            id = "tree_deco",
            futureText = "Inside the locked room, Past sees which decorations were used on the tree before"
        });
        level.tasks.Add(new LevelTask
        {
            id = "tree_done",
            futureText = "Dress the mansion tree with its old decorations and put the child's gift beneath it"
        });
        level.tasks.Add(new LevelTask
        {
            id = "love",
            futureText = "When the house is warm, dressed, set, and gifted, Love returns"
        });
    }
}

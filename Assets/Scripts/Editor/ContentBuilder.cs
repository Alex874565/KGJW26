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
            var room = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Room.unity");
            if (room != null)
            {
                EditorSceneManager.playModeStartScene = room;
            }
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
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenes[0]);
        // Finish in the lobby scene so we never leave a lone level scene open to close.
        if (File.Exists(scenes[0]))
        {
            EditorSceneManager.OpenScene(scenes[0], OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Christmas play content is ready. Press Play to open the room.");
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
        catalog.present = Prefer(catalog.present, Square("present", new Color(1f, 0.82f, 0.35f)));
        catalog.past = Prefer(catalog.past, Square("past", new Color(0.55f, 0.75f, 1f)));
        catalog.future = Prefer(catalog.future, Square("future", new Color(0.78f, 0.55f, 1f)));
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
        catalog.shardGenerosity = Prefer(catalog.shardGenerosity, Square("shard-generosity", new Color(0.45f, 0.85f, 0.55f)));
        catalog.shardLove = Prefer(catalog.shardLove, Square("shard-love", new Color(0.95f, 0.45f, 0.55f)));
        TileArtWiring.ApplyToCatalog(catalog);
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
        level.nextScene = "Day1";
        level.width = 14;
        level.height = 10;
        level.safeCell = new Vector2Int(7, 8);
        level.windup = 0.7f;
        level.openWindow = 1.0f;
        level.story = "Christmas is coming apart.\n\nThree spirits are called back to the living world — not to haunt it, but to save what joy, generosity, and love still remain.\n\nBefore the night is done, they must learn to work as one.";
        Border(level);
        Put(level, PieceKind.Entrance, 7, 1);

        // One clear Past gate — the rest of the street stays open.
        FullWidthChoke(level, 4, pastX: 7, dangerX: 9, dangerHint: "Will fall");

        Put(level, PieceKind.LostItem, 6, 7, "toy", PieceKind.Toy1);
        Put(level, PieceKind.ItemSocket, 8, 7, "toy", PieceKind.Stocking);

        level.tasks.Add(new LevelTask
        {
            id = "toy",
            futureText = "Bring the toy to the stocking"
        });
    }

    static void RecipeDay1(LevelDefinition level)
    {
        level.displayName = "Act 1  ·  Shard of Joy";
        level.nextScene = "Day2";
        level.collapseOnComplete = true;
        level.collapseSpeed = 1.15f;
        level.width = 24;
        level.height = 20;
        level.safeCell = new Vector2Int(12, 17);
        level.windup = 0.7f;
        level.openWindow = 1.2f;
        level.story = "The Christmas market has gone quiet.\n\nStalls stand dark. Snow covers what should be bright. Joy is still here — buried under the cold — if the spirits can wake the square before the night takes it.\n\nFind the Shard of Joy. Then run.";
        Border(level);
        Put(level, PieceKind.Entrance, 11, 1);

        // Open market bands between full-width Past gates (no invisible side seals).
        Put(level, PieceKind.Building2, 2, 5);
        Put(level, PieceKind.Building2, 18, 5);
        Put(level, PieceKind.Building1, 2, 11);
        Put(level, PieceKind.Building1, 17, 11);

        FullWidthChoke(level, 3, pastX: 11, dangerX: 13, dangerHint: "Load about to fall");

        // Lower market: shovel + stones west, one safe dig east.
        Put(level, PieceKind.LostItem, 11, 5, "shovel", PieceKind.Box1,
            hint: "Buried just past the first fallen beam");
        Put(level, PieceKind.LostItem, 7, 8, "rocks", PieceKind.Stones);
        Put(level, PieceKind.ToolTarget, 16, 7, "snow", PieceKind.FallenObstacle, "shovel",
            hint: "This drift will hold");
        Put(level, PieceKind.FutureFall, 15, 7, hint: "Looks like snow — is not");
        Put(level, PieceKind.Crumble, 16, 8, hint: "Hollow drift");

        FullWidthChoke(level, 9, pastX: 11, dangerX: 9, dangerHint: "Crust only", bridge: true);

        // Market square — snowman center; hat/scarf/music west, carrot/lights east.
        Put(level, PieceKind.Assemble, 11, 12, "snowman", PieceKind.SnowmanBroken,
            "snow,hat,scarf,carrot,rocks", PieceKind.SnowmanBuilt,
            hint: "He is incomplete");
        Put(level, PieceKind.LostItem, 6, 12, "hat", PieceKind.PresentBox);
        Put(level, PieceKind.LostItem, 7, 14, "scarf", PieceKind.Stocking);
        Put(level, PieceKind.Speaker, 6, 13, "music");
        Put(level, PieceKind.LostItem, 16, 12, "carrot", PieceKind.CarrotBox);
        Put(level, PieceKind.ChristmasLights, 16, 14, "lights");

        FullWidthChoke(level, 15, pastX: 11, dangerX: 13, dangerHint: "Awning will drop");
        Put(level, PieceKind.Tree, 9, 16, null);
        Put(level, PieceKind.Shard, 12, 17, "joy", PieceKind.PresentBox, "snowman,lights,music");

        level.tasks.Add(new LevelTask
        {
            id = "shovel",
            futureText = "Just past the first blocked path, Past can still see a shovel — show it, then make it solid"
        });
        level.tasks.Add(new LevelTask
        {
            id = "snow",
            futureText = "Only one snowdrift is safe to dig — the others will give way"
        });
        level.tasks.Add(new LevelTask
        {
            id = "hat",
            futureText = "The snowman is missing a warm hat"
        });
        level.tasks.Add(new LevelTask
        {
            id = "scarf",
            futureText = "His neck is bare — something soft belongs there"
        });
        level.tasks.Add(new LevelTask
        {
            id = "carrot",
            futureText = "A stall still has the nose he used to wear"
        });
        level.tasks.Add(new LevelTask
        {
            id = "rocks",
            futureText = "His buttons are under snow Past can still see"
        });
        level.tasks.Add(new LevelTask
        {
            id = "snowman",
            futureText = "When he looks whole again, this part of the market is ready"
        });
        level.tasks.Add(new LevelTask
        {
            id = "lights",
            futureText = "The market stalls are dark"
        });
        level.tasks.Add(new LevelTask
        {
            id = "music",
            futureText = "The square is silent — it should not be"
        });
        level.tasks.Add(new LevelTask
        {
            id = "joy",
            futureText = "Joy waits by the big tree once the market feels like Christmas"
        });
    }

    static void RecipeDay2(LevelDefinition level)
    {
        level.displayName = "Act 2  ·  Shard of Generosity";
        level.nextScene = "Day3";
        level.collapseOnComplete = true;
        level.collapseSpeed = 1.15f;
        level.width = 24;
        level.height = 20;
        level.safeCell = new Vector2Int(11, 17);
        level.windup = 0.7f;
        level.openWindow = 1.2f;
        level.story = "The orphanage waits with empty pegs and quiet rooms.\n\nStockings should hang. Toys should find their doors. A table should not sit hungry, and even the strays deserve a full bowl.\n\nWhen Generosity returns, the cats will know. Then run.";
        Border(level);
        Put(level, PieceKind.Entrance, 11, 1);

        // Open halls between full-width gates — rooms are reachable without invisible side seals.
        Put(level, PieceKind.Building2, 2, 5);
        Put(level, PieceKind.Building2, 18, 5);
        Put(level, PieceKind.Building1, 2, 13);
        Put(level, PieceKind.Building1, 17, 13);

        FullWidthChoke(level, 3, pastX: 11, dangerX: 13, dangerHint: "Chandelier will drop");

        // Lower wing — stockings & candy west, mantel pegs east.
        Put(level, PieceKind.LostItem, 6, 6, "stocking1", PieceKind.Stocking);
        Put(level, PieceKind.LostItem, 6, 8, "stocking2", PieceKind.Stocking);
        Put(level, PieceKind.LostItem, 7, 10, "stocking3", PieceKind.Stocking);
        Put(level, PieceKind.LostItem, 7, 6, "candy1", PieceKind.PresentBox);
        Put(level, PieceKind.LostItem, 7, 8, "candy2", PieceKind.PresentBox);
        Put(level, PieceKind.LostItem, 5, 9, "candy3", PieceKind.PresentBox);
        Put(level, PieceKind.ItemSocket, 16, 6, "stocking1", PieceKind.Stocking, hint: "West peg — empty");
        Put(level, PieceKind.ItemSocket, 18, 6, "stocking2", PieceKind.Stocking, hint: "Middle peg — empty");
        Put(level, PieceKind.ItemSocket, 20, 6, "stocking3", PieceKind.Stocking, hint: "East peg — empty");
        Put(level, PieceKind.ItemSocket, 16, 8, "candy1", PieceKind.PresentBox, hint: "West peg wants a sweet");
        Put(level, PieceKind.ItemSocket, 18, 8, "candy2", PieceKind.PresentBox, hint: "Middle peg wants a sweet");
        Put(level, PieceKind.ItemSocket, 20, 8, "candy3", PieceKind.PresentBox, hint: "East peg wants a sweet");

        // Kids block the mid hall until the first stocking is hung (full width).
        for (int x = 1; x < level.width - 1; x++)
        {
            if (x == 11)
            {
                Put(level, PieceKind.Gate, 11, 11, "stocking1", PieceKind.NpcMale);
            }
            else if (!CellTaken(level, x, 11))
            {
                Put(level, PieceKind.Fence, x, 11);
            }
        }

        // Upper wing — toys west, doors east.
        Put(level, PieceKind.LostItem, 6, 14, "toy1", PieceKind.Toy1);
        Put(level, PieceKind.LostItem, 7, 16, "toy2", PieceKind.Toy2);
        Put(level, PieceKind.LostItem, 6, 16, "toy3", PieceKind.Toy3);
        Put(level, PieceKind.ItemSocket, 16, 14, "toy1", PieceKind.Toy1, hint: "Door: pink ribbon");
        Put(level, PieceKind.ItemSocket, 16, 16, "toy2", PieceKind.Toy2, hint: "Door: green leaf");
        Put(level, PieceKind.ItemSocket, 18, 15, "toy3", PieceKind.Toy3, hint: "Door: violet star");

        // Yard behind a Past bridge — apples, table, pets, shard.
        FullWidthChoke(level, 16, pastX: 11, dangerX: 13, dangerHint: "Ice will drop", bridge: true);
        Put(level, PieceKind.FuturePick, 6, 18, "apple", PieceKind.CarrotBox, hint: "Fruit in winter");
        Put(level, PieceKind.ItemSocket, 16, 18, "apple", PieceKind.Table, hint: "Hungry places set");
        Put(level, PieceKind.LostItem, 9, 18, "petfood", PieceKind.CarrotBox);
        Put(level, PieceKind.Assemble, 11, 18, "bowl", PieceKind.PetBowl, "petfood", PieceKind.PetBowlFilled,
            hint: "Bowl is dry");
        Put(level, PieceKind.Shard, 13, 18, "generosity", PieceKind.PresentBox, "bowl");

        level.tasks.Add(new LevelTask
        {
            id = "stocking1",
            futureText = "The west mantel peg still waits for a stocking"
        });
        level.tasks.Add(new LevelTask
        {
            id = "stocking2",
            futureText = "The middle peg is bare"
        });
        level.tasks.Add(new LevelTask
        {
            id = "stocking3",
            futureText = "The east peg is bare"
        });
        level.tasks.Add(new LevelTask
        {
            id = "candy1",
            futureText = "Past remembers sweets in the west stocking"
        });
        level.tasks.Add(new LevelTask
        {
            id = "candy2",
            futureText = "Past remembers sweets in the middle stocking"
        });
        level.tasks.Add(new LevelTask
        {
            id = "candy3",
            futureText = "Past remembers sweets in the east stocking"
        });
        level.tasks.Add(new LevelTask
        {
            id = "toy1",
            futureText = "One lost toy matches the pink-ribbon door — which?"
        });
        level.tasks.Add(new LevelTask
        {
            id = "toy2",
            futureText = "One lost toy matches the green-leaf door — which?"
        });
        level.tasks.Add(new LevelTask
        {
            id = "toy3",
            futureText = "One lost toy matches the violet-star door — which?"
        });
        level.tasks.Add(new LevelTask
        {
            id = "apple",
            futureText = "Winter still hides fruit only Future can reach — the table is waiting"
        });
        level.tasks.Add(new LevelTask
        {
            id = "petfood",
            futureText = "Something for a stray sits near the yard"
        });
        level.tasks.Add(new LevelTask
        {
            id = "bowl",
            futureText = "When the bowl is no longer empty, company will come"
        });
        level.tasks.Add(new LevelTask
        {
            id = "generosity",
            futureText = "After the visitors eat, Generosity is theirs to take"
        });
    }

    static void RecipeDay3(LevelDefinition level)
    {
        level.displayName = "Act 3  ·  Shard of Love";
        level.nextScene = "";
        level.collapseOnComplete = true;
        level.width = 18;
        level.height = 16;
        level.safeCell = new Vector2Int(9, 13);
        level.collapseSpeed = 1.15f;
        level.windup = 0.7f;
        level.openWindow = 1.1f;
        level.story = "The mansion is cold as a held breath.\n\nNo fire on the hearth. No warmth in the halls. Love has not left — it has only gone still, waiting for someone to open the house again.\n\nWake the Shard of Love. Then run for the door.";
        Border(level);
        Put(level, PieceKind.Entrance, 9, 1);

        Put(level, PieceKind.Building2, 2, 5);
        Put(level, PieceKind.Building2, 13, 5);
        Put(level, PieceKind.Building1, 2, 11);

        FullWidthChoke(level, 3, pastX: 9, dangerX: 11, dangerHint: "Will fall");

        Put(level, PieceKind.LostItem, 5, 8, "wood", PieceKind.Box1);
        Put(level, PieceKind.LostItem, 14, 8, "matches", PieceKind.PresentBox);
        Put(level, PieceKind.Assemble, 9, 8, "hearth", PieceKind.Box1, "wood,matches", PieceKind.Box2);

        FullWidthChoke(level, 11, pastX: 9, dangerX: 7, dangerHint: "Rotten rug", bridge: true);
        Put(level, PieceKind.Shard, 9, 13, "love", PieceKind.PresentBox, "hearth");

        level.tasks.Add(new LevelTask
        {
            id = "wood",
            futureText = "The hearth is cold — it needs something that burns"
        });
        level.tasks.Add(new LevelTask
        {
            id = "matches",
            futureText = "Fuel alone will not wake the fire"
        });
        level.tasks.Add(new LevelTask
        {
            id = "hearth",
            futureText = "When flame returns, the house can soften"
        });
        level.tasks.Add(new LevelTask
        {
            id = "love",
            futureText = "Love appears once the cold has lost"
        });
    }
}

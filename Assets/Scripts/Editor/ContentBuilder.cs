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
        catalog.present = Square("present", new Color(1f, 0.82f, 0.35f));
        catalog.past = Square("past", new Color(0.55f, 0.75f, 1f));
        catalog.future = Square("future", new Color(0.78f, 0.55f, 1f));
        catalog.floor = Square("floor", new Color(0.28f, 0.36f, 0.3f));
        catalog.wall = Square("wall", new Color(0.22f, 0.18f, 0.2f));
        catalog.fallenObstacle = Square("beam", new Color(0.55f, 0.36f, 0.22f));
        catalog.fallenPath = Square("gap", new Color(0.12f, 0.14f, 0.18f));
        catalog.futureFall = Square("fall", new Color(1f, 0.35f, 0.2f));
        catalog.crumble = Square("crumble", new Color(0.28f, 0.36f, 0.3f));
        catalog.entrance = Square("entrance", new Color(0.95f, 0.82f, 0.35f));
        catalog.bell = Square("bell", Color.white);
        catalog.door = Square("door", new Color(0.45f, 0.28f, 0.18f));
        catalog.feast = Square("feast", Color.white);
        catalog.tree = Square("tree", new Color(0.25f, 0.6f, 0.32f));
        catalog.house = Square("house", new Color(0.55f, 0.35f, 0.28f));
        catalog.pictureSpot = Square("picture", new Color(0.7f, 0.7f, 0.85f));
        catalog.interactable = Square("interactable", new Color(0.55f, 0.7f, 0.9f));
        catalog.ping = Square("ping", new Color(1f, 0.4f, 0.3f));
        EditorUtility.SetDirty(catalog);
        return catalog;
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

            tileCollider.usedByComposite = true;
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

    static void Put(LevelDefinition level, PieceKind kind, int x, int y, string task = null)
    {
        level.pieces.Add(new PlacedPiece { kind = kind, x = x, y = y, taskId = task });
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

    static void RecipePrologue(LevelDefinition level)
    {
        level.displayName = "Prologue";
        level.nextScene = "Day1";
        level.width = 12;
        level.height = 9;
        level.safeCell = new Vector2Int(6, 2);
        level.windup = 0.7f;
        level.openWindow = 1.7f;
        level.story = "Three spirits, one Christmas.\n\nPresent walks and uses the living world. Past winds up, then holds a fallen way open for a moment. Future sees the world in gray, the dangers highlighted, and the only copy of the task.\n\nTell each other. Ring the bell.";
        Border(level);
        Put(level, PieceKind.Entrance, 6, 1);
        Put(level, PieceKind.Wall, 4, 3);
        Put(level, PieceKind.Wall, 4, 4);
        Put(level, PieceKind.Wall, 4, 5);
        Put(level, PieceKind.Wall, 8, 3);
        Put(level, PieceKind.Wall, 8, 4);
        Put(level, PieceKind.Wall, 8, 5);
        Put(level, PieceKind.FallenObstacle, 5, 4);
        Put(level, PieceKind.FallenObstacle, 6, 4);
        Put(level, PieceKind.FallenObstacle, 7, 4);
        Put(level, PieceKind.FutureFall, 6, 3);
        Put(level, PieceKind.Bell, 6, 6, "bell");
        level.tasks.Add(new LevelTask
        {
            id = "bell",
            futureText = "Ring the bell"
        });
    }

    static void RecipeDay1(LevelDefinition level)
    {
        level.displayName = "Act 1  ·  Christmas Eve";
        level.nextScene = "Day2";
        level.width = 16;
        level.height = 11;
        level.safeCell = new Vector2Int(8, 2);
        level.story = "Act 1. Christmas Eve is already in ruins. Get to the bell.";
        Border(level);
        Put(level, PieceKind.Entrance, 8, 1);
        for (int x = 5; x <= 11; x++)
        {
            if (x != 8)
            {
                Put(level, PieceKind.Wall, x, 4);
            }
        }

        Put(level, PieceKind.FallenObstacle, 8, 4);
        Put(level, PieceKind.FutureFall, 7, 3);
        Put(level, PieceKind.Crumble, 9, 3);
        for (int x = 5; x <= 11; x++)
        {
            if (x != 8)
            {
                Put(level, PieceKind.Wall, x, 7);
            }
        }

        Put(level, PieceKind.FallenPath, 8, 7);
        Put(level, PieceKind.PictureSpot, 8, 8, "bridge");
        Put(level, PieceKind.Bell, 12, 8, "bell");
        level.tasks.Add(new LevelTask
        {
            id = "bridge",
            futureText = "Cross to the pictured footbridge",
            picture = true,
            pictureCaption = "the gap in the upper hall"
        });
        level.tasks.Add(new LevelTask
        {
            id = "bell",
            futureText = "Ring the bell"
        });
    }

    static void RecipeDay2(LevelDefinition level)
    {
        level.displayName = "Act 2  ·  The Feast";
        level.nextScene = "Day3";
        level.width = 16;
        level.height = 12;
        level.safeCell = new Vector2Int(3, 2);
        level.story = "Act 2. The feast has to reach the hall.";
        Border(level);
        Put(level, PieceKind.Entrance, 3, 1);
        for (int y = 1; y <= 10; y++)
        {
            if (y == 4)
            {
                continue;
            }

            Put(level, PieceKind.Wall, 4, y);
            Put(level, PieceKind.Wall, 8, y);
        }

        Put(level, PieceKind.FallenObstacle, 5, 4);
        Put(level, PieceKind.FallenObstacle, 6, 4);
        Put(level, PieceKind.FallenObstacle, 7, 4);
        Put(level, PieceKind.Crumble, 6, 5);
        Put(level, PieceKind.FutureFall, 6, 6);
        Put(level, PieceKind.Feast, 11, 3, "feast");
        Put(level, PieceKind.Door, 13, 8, "door");
        level.tasks.Add(new LevelTask
        {
            id = "feast",
            futureText = "Take the feast dish"
        });
        level.tasks.Add(new LevelTask
        {
            id = "door",
            futureText = "Open the hall door"
        });
    }

    static void RecipeDay3(LevelDefinition level)
    {
        level.displayName = "Act 3  ·  The Tree";
        level.collapseOnComplete = true;
        level.width = 14;
        level.height = 16;
        level.safeCell = new Vector2Int(7, 12);
        level.collapseSpeed = 1.35f;
        level.story = "Act 3. Light the tree. Then run back to the entrance before the street collapses.";
        Border(level);
        Put(level, PieceKind.Entrance, 7, 1);
        for (int y = 2; y <= 14; y++)
        {
            Put(level, PieceKind.Wall, 5, y);
            Put(level, PieceKind.Wall, 9, y);
        }

        Put(level, PieceKind.FallenPath, 6, 5);
        Put(level, PieceKind.FallenPath, 7, 5);
        Put(level, PieceKind.FallenPath, 8, 5);
        Put(level, PieceKind.FutureFall, 7, 7);
        Put(level, PieceKind.Crumble, 7, 8);
        Put(level, PieceKind.PictureSpot, 7, 10, "stand");
        Put(level, PieceKind.Tree, 7, 13, "tree");
        level.tasks.Add(new LevelTask
        {
            id = "stand",
            futureText = "Stand where the picture shows, above the gap",
            picture = true,
            pictureCaption = "the tile just past the broken street"
        });
        level.tasks.Add(new LevelTask
        {
            id = "tree",
            futureText = "Light the tree"
        });
    }
}

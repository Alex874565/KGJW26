using System.IO;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class NetcodeProjectSetup
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string DefaultPrefabListPath = "Assets/Resources/Carol/NetworkPrefabs.asset";
    const string LegacyDefaultPrefabListPath = "Assets/DefaultNetworkPrefabs.asset";
    const string DuplicatePrefabListPath = "Assets/ScriptableObjects/DefaultNetworkPrefabs.asset";
    const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    const string PartyPrefabPath = "Assets/Prefabs/PartyMember.prefab";
    const string GameFlowPrefabPath = "Assets/Prefabs/GameFlow.prefab";
    const string LobbySetupDoneKey = "KGJW26.LobbyMenuSetupComplete.v3";

    static bool s_Scheduled;

    [MenuItem("Tools/Netcode/Setup NetworkManager")]
    public static void SetupFromMenu()
    {
        Setup(forceLog: true);
    }

    [MenuItem("Tools/Netcode/Setup Lobby Menus")]
    public static void SetupLobbyFromMenu()
    {
        EditorPrefs.DeleteKey(LobbySetupDoneKey);
        Setup(forceLog: true);
    }

    static void Schedule()
    {
        if (s_Scheduled)
        {
            return;
        }

        s_Scheduled = true;
        EditorApplication.delayCall += () =>
        {
            s_Scheduled = false;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                Schedule();
                return;
            }

            Setup(forceLog: false);
        };
    }

    const string SetupDoneKey = "KGJW26.NetcodeSetupComplete";

    static void Setup(bool forceLog)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        var lobbyAlreadyDone = EditorPrefs.GetBool(LobbySetupDoneKey, false);
        if (!forceLog && EditorPrefs.GetBool(SetupDoneKey, false) && lobbyAlreadyDone)
        {
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!forceLog && lobbyAlreadyDone)
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        RemoveDuplicatePrefabList();

        var networkManager = Object.FindAnyObjectByType<NetworkManager>(FindObjectsInactive.Include);
        if (networkManager == null)
        {
            networkManager = CreateNetworkManager(scene);
        }

        EnsureLobbyObjects(networkManager);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        EditorPrefs.SetBool(SetupDoneKey, true);
        EditorPrefs.SetBool(LobbySetupDoneKey, true);

        if (forceLog)
        {
            Debug.Log("Lobby menus are set up. Press Play, Host a room, then pick Present, Past, or Future.");
        }
    }

    static NetworkManager CreateNetworkManager(UnityEngine.SceneManagement.Scene scene)
    {
        var playerPrefab = EnsurePlayerPrefab();
        var prefabList = EnsurePrefabList(playerPrefab);

        var managerObject = new GameObject("NetworkManager");
        Undo.RegisterCreatedObjectUndo(managerObject, "Create NetworkManager");
        var transport = managerObject.AddComponent<UnityTransport>();
        transport.SetConnectionData("127.0.0.1", 7777);
        var networkManager = managerObject.AddComponent<NetworkManager>();
        networkManager.RunInBackground = true;
        networkManager.NetworkConfig.NetworkTransport = transport;
        networkManager.NetworkConfig.PlayerPrefab = null;
        if (!networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(prefabList))
        {
            networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabList);
        }

        managerObject.AddComponent<NetworkSessionControls>();
        EditorSceneManager.MarkSceneDirty(scene);
        return networkManager;
    }

    static void EnsureLobbyObjects(NetworkManager networkManager)
    {
        var partyPrefab = EnsurePartyPrefab();
        var gameFlowPrefab = EnsureGameFlowPrefab(partyPrefab);

        EnsureInPrefabList(networkManager, partyPrefab);
        EnsureInPrefabList(networkManager, gameFlowPrefab);

        networkManager.NetworkConfig.PlayerPrefab = null;
        EditorUtility.SetDirty(networkManager);

        var bootstrap = networkManager.GetComponent<SessionBootstrap>();
        if (bootstrap == null)
        {
            bootstrap = Undo.AddComponent<SessionBootstrap>(networkManager.gameObject);
        }

        bootstrap.gameFlowPrefab = gameFlowPrefab;
        EditorUtility.SetDirty(bootstrap);

        // Drop earlier lobby helpers that fought RoomUI.
        DestroyIfPresent("LobbySession");
        DestroyIfPresent("LobbyMenu");
        DestroyIfPresent("GameFlow");

        if (Object.FindAnyObjectByType<RoomUI>(FindObjectsInactive.Include) == null)
        {
            var roomObject = new GameObject("RoomUI");
            Undo.RegisterCreatedObjectUndo(roomObject, "Create RoomUI");
            roomObject.AddComponent<RoomUI>();
        }
    }

    static void EnsureInPrefabList(NetworkManager networkManager, GameObject prefab)
    {
        var prefabList = EnsurePrefabList(prefab);
        if (!networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(prefabList))
        {
            networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabList);
        }
    }

    static void DestroyIfPresent(string objectName)
    {
        var found = GameObject.Find(objectName);
        if (found != null)
        {
            Undo.DestroyObjectImmediate(found);
        }
    }

    static GameObject EnsureGameFlowPrefab(GameObject partyPrefab)
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(GameFlowPrefabPath);
        if (existing != null)
        {
            var flow = existing.GetComponent<GameFlow>();
            if (flow != null)
            {
                flow.partyPrefab = partyPrefab;
                EditorUtility.SetDirty(existing);
            }

            return existing;
        }

        var temp = new GameObject("GameFlow");
        temp.AddComponent<NetworkObject>();
        var component = temp.AddComponent<GameFlow>();
        component.partyPrefab = partyPrefab;
        var prefab = PrefabUtility.SaveAsPrefabAsset(temp, GameFlowPrefabPath);
        Object.DestroyImmediate(temp);

        var networkObject = prefab.GetComponent<NetworkObject>();
        typeof(NetworkObject)
            .GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(networkObject, null);
        EditorUtility.SetDirty(prefab);
        AssetDatabase.SaveAssets();
        return prefab;
    }

    static GameObject EnsurePartyPrefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PartyPrefabPath);
        if (existing != null)
        {
            if (existing.GetComponent<PartyMember>() == null)
            {
                ConfigurePartyPrefab(existing);
            }

            return existing;
        }

        var temp = new GameObject("PartyMember");
        ConfigurePartyPrefab(temp);
        var prefab = PrefabUtility.SaveAsPrefabAsset(temp, PartyPrefabPath);
        Object.DestroyImmediate(temp);

        var networkObject = prefab.GetComponent<NetworkObject>();
        typeof(NetworkObject)
            .GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(networkObject, null);
        EditorUtility.SetDirty(prefab);
        AssetDatabase.SaveAssets();
        return prefab;
    }

    static void ConfigurePartyPrefab(GameObject target)
    {
        if (target.GetComponent<NetworkObject>() == null)
        {
            target.AddComponent<NetworkObject>();
        }

        if (target.GetComponent<NetworkTransform>() == null)
        {
            target.AddComponent<NetworkTransform>();
        }

        var body = target.GetComponent<Rigidbody2D>();
        if (body == null)
        {
            body = target.AddComponent<Rigidbody2D>();
        }

        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (target.GetComponent<SpriteRenderer>() == null)
        {
            target.AddComponent<SpriteRenderer>();
        }

        if (target.GetComponent<CircleCollider2D>() == null)
        {
            var collider = target.AddComponent<CircleCollider2D>();
            collider.radius = 0.35f;
        }

        if (target.GetComponent<PartyMember>() == null)
        {
            target.AddComponent<PartyMember>();
        }

        EditorUtility.SetDirty(target);
    }

    static GameObject EnsurePlayerPrefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (existing != null)
        {
            return existing;
        }

        var temp = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        temp.name = "Player";
        temp.transform.position = new Vector3(0f, 1f, 0f);
        temp.AddComponent<NetworkObject>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(temp, PlayerPrefabPath);
        Object.DestroyImmediate(temp);

        var networkObject = prefab.GetComponent<NetworkObject>();
        typeof(NetworkObject)
            .GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(networkObject, null);
        EditorUtility.SetDirty(prefab);
        AssetDatabase.SaveAssets();
        return prefab;
    }

    static NetworkPrefabsList EnsurePrefabList(GameObject prefab)
    {
        Directory.CreateDirectory("Assets/Resources/Carol");
        var prefabList = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DefaultPrefabListPath);
        if (prefabList == null)
        {
            prefabList = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            AssetDatabase.CreateAsset(prefabList, DefaultPrefabListPath);
        }

        if (!prefabList.Contains(prefab))
        {
            prefabList.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(prefabList);
        }

        ClearLegacyDefaultList();
        return prefabList;
    }

    static void ClearLegacyDefaultList()
    {
        var legacy = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(LegacyDefaultPrefabListPath);
        if (legacy == null || legacy.PrefabList == null || legacy.PrefabList.Count == 0)
        {
            return;
        }

        while (legacy.PrefabList.Count > 0)
        {
            legacy.Remove(legacy.PrefabList[0]);
        }

        EditorUtility.SetDirty(legacy);
    }

    static void RemoveDuplicatePrefabList()
    {
        ClearLegacyDefaultList();
        var carol = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DefaultPrefabListPath);
        var networkManager = Object.FindAnyObjectByType<NetworkManager>(FindObjectsInactive.Include);
        if (networkManager != null)
        {
            var lists = networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists;
            var legacy = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(LegacyDefaultPrefabListPath);
            bool dirty = false;
            if (legacy != null && lists.Remove(legacy))
            {
                dirty = true;
            }

            var duplicate = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DuplicatePrefabListPath);
            if (duplicate != null && lists.Remove(duplicate))
            {
                dirty = true;
            }

            if (carol != null && !lists.Contains(carol))
            {
                lists.Add(carol);
                dirty = true;
            }

            // Keep a single list entry for Carol prefabs.
            for (int i = lists.Count - 1; i >= 0; i--)
            {
                if (lists[i] == carol)
                {
                    continue;
                }

                if (lists[i] == null || lists[i] == legacy)
                {
                    lists.RemoveAt(i);
                    dirty = true;
                }
            }

            if (dirty)
            {
                EditorUtility.SetDirty(networkManager);
                EditorSceneManager.MarkSceneDirty(networkManager.gameObject.scene);
                EditorSceneManager.SaveScene(networkManager.gameObject.scene);
            }
        }

        var stray = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DuplicatePrefabListPath);
        if (stray != null)
        {
            AssetDatabase.DeleteAsset(DuplicatePrefabListPath);
        }
    }
}

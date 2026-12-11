using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class NetcodeProjectSetup
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string DefaultPrefabListPath = "Assets/DefaultNetworkPrefabs.asset";
    const string DuplicatePrefabListPath = "Assets/ScriptableObjects/DefaultNetworkPrefabs.asset";
    const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";

    static bool s_Scheduled;

    static NetcodeProjectSetup()
    {
        Schedule();
    }

    [MenuItem("Tools/Netcode/Setup NetworkManager")]
    public static void SetupFromMenu()
    {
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

        if (!forceLog && EditorPrefs.GetBool(SetupDoneKey, false))
        {
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        RemoveDuplicatePrefabList();

        if (Object.FindAnyObjectByType<NetworkManager>(FindObjectsInactive.Include) != null)
        {
            EditorPrefs.SetBool(SetupDoneKey, true);
            if (forceLog)
            {
                Debug.Log("NetworkManager is already in the open scene.");
            }

            return;
        }

        var playerPrefab = EnsurePlayerPrefab();
        var prefabList = EnsurePrefabList(playerPrefab);

        var managerObject = new GameObject("NetworkManager");
        Undo.RegisterCreatedObjectUndo(managerObject, "Create NetworkManager");
        var transport = managerObject.AddComponent<UnityTransport>();
        transport.SetConnectionData("127.0.0.1", 7777);
        var networkManager = managerObject.AddComponent<NetworkManager>();
        networkManager.RunInBackground = true;
        networkManager.NetworkConfig.NetworkTransport = transport;
        networkManager.NetworkConfig.PlayerPrefab = playerPrefab;
        if (!networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(prefabList))
        {
            networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabList);
        }

        managerObject.AddComponent<NetworkSessionControls>();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        EditorPrefs.SetBool(SetupDoneKey, true);
        Debug.Log("Netcode for GameObjects is set up in SampleScene. Press Play, then Host. A second player can join with Client on 127.0.0.1:7777.");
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

    static NetworkPrefabsList EnsurePrefabList(GameObject playerPrefab)
    {
        var prefabList = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DefaultPrefabListPath);
        if (prefabList == null)
        {
            prefabList = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            AssetDatabase.CreateAsset(prefabList, DefaultPrefabListPath);
        }

        if (!prefabList.Contains(playerPrefab))
        {
            prefabList.Add(new NetworkPrefab { Prefab = playerPrefab });
            EditorUtility.SetDirty(prefabList);
        }

        return prefabList;
    }

    static void RemoveDuplicatePrefabList()
    {
        var duplicate = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DuplicatePrefabListPath);
        var networkManager = Object.FindAnyObjectByType<NetworkManager>(FindObjectsInactive.Include);
        if (networkManager != null && duplicate != null)
        {
            var lists = networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists;
            if (lists.Remove(duplicate))
            {
                EditorUtility.SetDirty(networkManager);
                EditorSceneManager.MarkSceneDirty(networkManager.gameObject.scene);
                EditorSceneManager.SaveScene(networkManager.gameObject.scene);
            }
        }

        if (duplicate != null)
        {
            AssetDatabase.DeleteAsset(DuplicatePrefabListPath);
        }
    }
}

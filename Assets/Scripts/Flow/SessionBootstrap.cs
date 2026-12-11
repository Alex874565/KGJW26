using Unity.Netcode;
using UnityEngine;

public class SessionBootstrap : MonoBehaviour
{
    public GameObject gameFlowPrefab;

    bool spawned;

    void OnEnable()
    {
        var manager = GetComponent<NetworkManager>();
        if (manager == null)
        {
            return;
        }

        manager.OnServerStarted += SpawnFlow;
        manager.OnClientStopped += HandleStopped;
        manager.OnServerStopped += HandleStopped;
    }

    void OnDisable()
    {
        var manager = GetComponent<NetworkManager>();
        if (manager == null)
        {
            return;
        }

        manager.OnServerStarted -= SpawnFlow;
        manager.OnClientStopped -= HandleStopped;
        manager.OnServerStopped -= HandleStopped;
    }

    void SpawnFlow()
    {
        if (spawned || gameFlowPrefab == null)
        {
            return;
        }

        spawned = true;
        var flow = Instantiate(gameFlowPrefab);
        flow.GetComponent<NetworkObject>().Spawn();
    }

    void HandleStopped(bool _)
    {
        spawned = false;
        SoloPlay.End();
    }
}

using Unity.Netcode;
using UnityEngine;

public class NetworkSessionControls : MonoBehaviour
{
    void OnGUI()
    {
        var networkManager = NetworkManager.Singleton;
        if (networkManager == null)
        {
            return;
        }

        GUILayout.BeginArea(new Rect(10f, 10f, 220f, 160f));
        if (!networkManager.IsClient && !networkManager.IsServer)
        {
            if (GUILayout.Button("Host"))
            {
                networkManager.StartHost();
            }

            if (GUILayout.Button("Client"))
            {
                networkManager.StartClient();
            }

            if (GUILayout.Button("Server"))
            {
                networkManager.StartServer();
            }
        }
        else
        {
            GUILayout.Label("Mode: " + CurrentMode(networkManager));
            GUILayout.Label("Connected clients: " + networkManager.ConnectedClientsIds.Count);
            if (GUILayout.Button("Shutdown"))
            {
                networkManager.Shutdown();
            }
        }

        GUILayout.EndArea();
    }

    static string CurrentMode(NetworkManager networkManager)
    {
        if (networkManager.IsHost)
        {
            return "Host";
        }

        if (networkManager.IsServer)
        {
            return "Server";
        }

        return "Client";
    }
}

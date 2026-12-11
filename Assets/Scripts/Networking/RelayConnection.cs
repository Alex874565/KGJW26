using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

/// <summary>
/// Unity Relay join codes over Netcode's Unity Transport.
/// Uses Multiplayer Services' Relay API (do not also install the standalone Relay package).
/// Requires the Unity project to be linked to Unity Gaming Services (Project Settings → Services).
/// </summary>
public static class RelayConnection
{
    const string ConnectionType = "dtls";
    const int MaxPlayers = 3;

    public static string LastJoinCode { get; private set; } = string.Empty;

    public static async Task EnsureAuthAsync()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            await UnityServices.InitializeAsync();
        }

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
    }

    /// <summary>
    /// Creates a Relay allocation, configures UTP, starts host, returns the join code.
    /// </summary>
    public static async Task<string> HostAsync(int maxPlayers = MaxPlayers)
    {
        if (NetworkManager.Singleton == null)
        {
            throw new InvalidOperationException("NetworkManager is missing.");
        }

        if (NetworkManager.Singleton.IsListening)
        {
            throw new InvalidOperationException("Already in a session.");
        }

        await EnsureAuthAsync();

        var allocation = await RelayService.Instance.CreateAllocationAsync(Mathf.Max(1, maxPlayers - 1));
        var transport = RequireTransport();
        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        LastJoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

        if (!NetworkManager.Singleton.StartHost())
        {
            LastJoinCode = string.Empty;
            throw new InvalidOperationException("StartHost failed after Relay setup.");
        }

        return LastJoinCode;
    }

    /// <summary>
    /// Joins a Relay allocation by code, configures UTP, starts client.
    /// </summary>
    public static async Task ClientAsync(string joinCode)
    {
        if (NetworkManager.Singleton == null)
        {
            throw new InvalidOperationException("NetworkManager is missing.");
        }

        if (NetworkManager.Singleton.IsListening)
        {
            throw new InvalidOperationException("Already in a session.");
        }

        if (string.IsNullOrWhiteSpace(joinCode))
        {
            throw new ArgumentException("Join code is empty.");
        }

        await EnsureAuthAsync();

        var code = joinCode.Trim().ToUpperInvariant();
        var allocation = await RelayService.Instance.JoinAllocationAsync(code);
        var transport = RequireTransport();
        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        LastJoinCode = code;

        if (!NetworkManager.Singleton.StartClient())
        {
            LastJoinCode = string.Empty;
            throw new InvalidOperationException("StartClient failed after Relay setup.");
        }
    }

    public static void ClearJoinCode()
    {
        LastJoinCode = string.Empty;
    }

    static UnityTransport RequireTransport()
    {
        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        if (transport == null)
        {
            throw new InvalidOperationException("UnityTransport is missing on NetworkManager.");
        }

        return transport;
    }
}

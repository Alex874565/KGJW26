using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public struct PieceSync : System.IEquatable<PieceSync>, INetworkSerializeByMemcpy
{
    public byte flags;
    public float until;

    public bool Equals(PieceSync other)
    {
        return flags == other.flags && until.Equals(other.until);
    }

    public override bool Equals(object obj)
    {
        return obj is PieceSync other && Equals(other);
    }

    public override int GetHashCode()
    {
        return (flags * 397) ^ until.GetHashCode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void RegisterNetworkSerialization()
    {
        UserNetworkVariableSerialization<PieceSync>.WriteValue = static (FastBufferWriter writer, in PieceSync value) =>
        {
            writer.WriteValueSafe(value.flags);
            writer.WriteValueSafe(value.until);
        };
        UserNetworkVariableSerialization<PieceSync>.ReadValue = static (FastBufferReader reader, out PieceSync value) =>
        {
            reader.ReadValueSafe(out byte flags);
            reader.ReadValueSafe(out float until);
            value = new PieceSync { flags = flags, until = until };
        };
        UserNetworkVariableSerialization<PieceSync>.DuplicateValue = static (in PieceSync value, ref PieceSync duplicatedValue) =>
        {
            duplicatedValue = value;
        };
    }
}

[GenerateSerializationForType(typeof(PieceSync))]
public class GameFlow : NetworkBehaviour
{
    public static GameFlow Instance { get; private set; }

    public NetworkList<PieceSync> Pieces = new NetworkList<PieceSync>();
    public NetworkVariable<ulong> TasksDone = new NetworkVariable<ulong>(0);
    public NetworkVariable<float> CollapseStart = new NetworkVariable<float>(-1f);
    public NetworkVariable<int> CollapseResets = new NetworkVariable<int>(0);
    public NetworkVariable<bool> IntroClear = new NetworkVariable<bool>(true);
    public NetworkVariable<bool> RolesLocked = new NetworkVariable<bool>(false);
    public NetworkVariable<bool> Ended = new NetworkVariable<bool>(false);
    public NetworkVariable<bool> Solo = new NetworkVariable<bool>(false);

    public GameObject partyPrefab;

    readonly Dictionary<ulong, PartyMember> spawned = new Dictionary<ulong, PartyMember>();
    readonly List<PartyMember> soloMembers = new List<PartyMember>();
    RoomSaveData pendingRestore;
    bool resumeOnPlay;
    float nextAutosaveAt;
    bool pendingSolo;

    public double ServerNow => NetworkManager.ServerTime.Time;
    public bool WillResumeOnPlay => resumeOnPlay && HostRoomAutosave.TryLoad() != null;

    public string ActiveRoomId => HostRoomAutosave.ActiveRoomId;

    void Awake()
    {
        Instance = this;
        if (NetworkObject != null)
        {
            NetworkObject.DestroyWithScene = false;
            NetworkObject.ActiveSceneSynchronization = true;
        }
    }

    public override void OnNetworkSpawn()
    {
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (IsServer)
        {
            if (SoloPlay.Active)
            {
                pendingSolo = true;
                Solo.Value = true;
            }

            NetworkManager.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
            foreach (var id in NetworkManager.ConnectedClientsIds)
            {
                OnClientConnected(id);
            }
        }
        else if (Solo.Value)
        {
            SoloPlay.Begin();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer)
        {
            ServerAutosave();
        }

        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        soloMembers.Clear();
        pendingSolo = false;
        SoloPlay.End();
        if (Instance == this)
        {
            Instance = null;
        }
    }


    void Update()
    {
        if (!IsServer || !IsSpawned || !RolesLocked.Value || Ended.Value)
        {
            return;
        }

        if (Time.unscaledTime < nextAutosaveAt)
        {
            return;
        }

        nextAutosaveAt = Time.unscaledTime + 5f;
        ServerAutosave();
    }

    void OnClientConnected(ulong clientId)
    {
        if (!IsServer || partyPrefab == null)
        {
            return;
        }

        if (pendingSolo || Solo.Value)
        {
            if (soloMembers.Count > 0)
            {
                return;
            }

            Solo.Value = true;
            pendingSolo = false;
            SoloPlay.Begin();
            SpawnSoloParty(clientId);
            return;
        }

        if (spawned.ContainsKey(clientId))
        {
            return;
        }

        spawned[clientId] = SpawnMember(clientId, spawned.Count);
    }

    void OnClientDisconnected(ulong clientId)
    {
        if (!IsServer)
        {
            return;
        }

        if (Solo.Value)
        {
            for (int i = 0; i < soloMembers.Count; i++)
            {
                var member = soloMembers[i];
                if (member != null && member.IsSpawned)
                {
                    member.GetComponent<NetworkObject>().Despawn();
                }
            }

            soloMembers.Clear();
            spawned.Remove(clientId);
            Solo.Value = false;
            SoloPlay.End();
            return;
        }

        if (!spawned.TryGetValue(clientId, out var one))
        {
            return;
        }

        spawned.Remove(clientId);
        if (one != null && one.IsSpawned)
        {
            one.GetComponent<NetworkObject>().Despawn();
        }
    }

    void SpawnSoloParty(ulong clientId)
    {
        byte[] roles = { RoleId.Present, RoleId.Past, RoleId.Future };
        for (int i = 0; i < roles.Length; i++)
        {
            var member = SpawnMember(clientId, i);
            member.Role.Value = roles[i];
            soloMembers.Add(member);
        }

        spawned[clientId] = soloMembers[0];
    }

    PartyMember SpawnMember(ulong clientId, int slot)
    {
        var go = Instantiate(partyPrefab);
        go.GetComponent<NetworkObject>().Spawn();
        var member = go.GetComponent<PartyMember>();
        member.ClientId.Value = clientId;
        member.ServerPlace(new Vector3(-4f + slot * 1.4f, -20f, 0f));
        return member;
    }

    public void ServerStartSoloPlay(bool resume = false, string roomId = null)
    {
        if (!IsServer || !Solo.Value || RolesLocked.Value || !RolesReady())
        {
            return;
        }

        RolesLocked.Value = true;
        pendingRestore = null;
        string scene = "Prologue";

        if (resume && !string.IsNullOrEmpty(roomId) && HostRoomAutosave.ActivateExisting(roomId))
        {
            var save = HostRoomAutosave.TryLoad();
            if (save != null && save.IsValid && save.singleplayer)
            {
                pendingRestore = save;
                scene = save.sceneName;
                resumeOnPlay = true;
            }
            else
            {
                PrepareNewRoom(true);
                resumeOnPlay = false;
            }
        }
        else
        {
            PrepareNewRoom(true);
            resumeOnPlay = false;
        }

        NetworkManager.SceneManager.LoadScene(scene, LoadSceneMode.Single);
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiPlay : null);
    }

    public bool RolesReady()
    {
        bool present = false, past = false, future = false;
        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            switch (PartyMember.All[i].Role.Value)
            {
                case RoleId.Present: present = true; break;
                case RoleId.Past: past = true; break;
                case RoleId.Future: future = true; break;
            }
        }

        return present && past && future;
    }

    public void ServerResetPieces(int count)
    {
        if (!IsServer)
        {
            return;
        }

        Pieces.Clear();
        for (int i = 0; i < count; i++)
        {
            Pieces.Add(default);
        }

        TasksDone.Value = 0;
        CollapseStart.Value = -1f;
        Ended.Value = false;
    }

    public void ServerSetPiece(int index, PieceSync value)
    {
        if (!IsServer || index < 0 || index >= Pieces.Count)
        {
            return;
        }

        Pieces[index] = value;
    }

    [Rpc(SendTo.Server)]
    public void SelectRoleRpc(byte role, RpcParams rpcParams = default)
    {
        if (RolesLocked.Value || role > RoleId.Future)
        {
            return;
        }

        var sender = rpcParams.Receive.SenderClientId;
        if (role != RoleId.None)
        {
            for (int i = 0; i < PartyMember.All.Count; i++)
            {
                var member = PartyMember.All[i];
                if (member.Role.Value == role && member.ClientId.Value != sender)
                {
                    return;
                }
            }
        }

        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            var member = PartyMember.All[i];
            if (member.ClientId.Value == sender)
            {
                member.Role.Value = role;
            }
        }
    }

    /// <summary>
    /// Host-only. When resume is true, Play loads the active named room save.
    /// When false, starts a fresh room id (call after BeginNewRoom or let Play create one).
    /// </summary>
    public void SetResumeOnPlay(bool resume)
    {
        if (!IsServer)
        {
            return;
        }

        resumeOnPlay = resume && HostRoomAutosave.TryLoad() != null;
    }

    public void PrepareNewRoom(bool singleplayer = false)
    {
        if (!IsServer)
        {
            return;
        }

        resumeOnPlay = false;
        HostRoomAutosave.BeginNewRoom(singleplayer ? "Singleplayer" : "Christmas play", singleplayer);
    }

    public bool PrepareContinueRoom(string roomId)
    {
        if (!IsServer)
        {
            return false;
        }

        if (!HostRoomAutosave.ActivateExisting(roomId))
        {
            resumeOnPlay = false;
            return false;
        }

        var save = HostRoomAutosave.TryLoad();
        if (save == null || !save.IsValid || save.singleplayer)
        {
            HostRoomAutosave.SetActiveRoom(string.Empty);
            resumeOnPlay = false;
            return false;
        }

        resumeOnPlay = true;
        return true;
    }

    [Rpc(SendTo.Server)]
    public void PlayRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || RolesLocked.Value || !RolesReady())
        {
            return;
        }

        RolesLocked.Value = true;
        string scene = "Prologue";
        pendingRestore = null;

        if (resumeOnPlay)
        {
            var save = HostRoomAutosave.TryLoad();
            if (save != null && save.IsValid)
            {
                pendingRestore = save;
                scene = save.sceneName;
                HostRoomAutosave.SetActiveRoom(save.roomId, save.singleplayer);
            }
            else
            {
                resumeOnPlay = false;
                HostRoomAutosave.BeginNewRoom(Solo.Value ? "Singleplayer" : "Christmas play", Solo.Value);
            }
        }
        else
        {
            if (string.IsNullOrEmpty(HostRoomAutosave.ActiveRoomId))
            {
                HostRoomAutosave.BeginNewRoom(Solo.Value ? "Singleplayer" : "Christmas play", Solo.Value);
            }
        }

        NetworkManager.SceneManager.LoadScene(scene, LoadSceneMode.Single);
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiPlay : null);
    }

    public void ServerClearIntro()
    {
        if (!IsServer)
        {
            return;
        }

        IntroClear.Value = true;
        ServerAutosave();
    }

    [Rpc(SendTo.Server)]
    public void ContinueIntroRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
        {
            return;
        }

        ServerClearIntro();
    }

    public bool TryConsumeRestore(string sceneName, out RoomSaveData data)
    {
        data = null;
        if (!IsServer || pendingRestore == null)
        {
            return false;
        }

        if (!string.Equals(pendingRestore.sceneName, sceneName, System.StringComparison.Ordinal))
        {
            return false;
        }

        data = pendingRestore;
        pendingRestore = null;
        resumeOnPlay = false;
        return true;
    }

    public void ServerApplyRestore(RoomSaveData save, int pieceCount)
    {
        if (!IsServer || save == null)
        {
            return;
        }

        ServerResetPieces(pieceCount);
        TasksDone.Value = save.tasksDone;
        IntroClear.Value = save.introClear;
        Ended.Value = false;
        CollapseResets.Value = save.collapseResets;
        CollapseStart.Value = save.collapseActive
            ? (float)ServerNow - Mathf.Max(0f, save.collapseElapsed)
            : -1f;

        var now = (float)ServerNow;
        var flags = save.pieceFlags;
        var remaining = save.pieceRemaining;
        for (var i = 0; i < Pieces.Count; i++)
        {
            byte flag = 0;
            float until = 0f;
            if (flags != null && i < flags.Length)
            {
                flag = (byte)flags[i];
            }

            if (remaining != null && i < remaining.Length && remaining[i] > 0f
                && (flag & (PieceFlags.Winding | PieceFlags.Open)) != 0)
            {
                until = now + remaining[i];
            }
            else
            {
                flag = (byte)(flag & PieceFlags.Triggered);
            }

            Pieces[i] = new PieceSync { flags = flag, until = until };
        }

        var present = PartyMember.WithRole(RoleId.Present);
        present?.ServerPlace(new Vector3(save.presentX, save.presentY, 0f));
        nextAutosaveAt = Time.unscaledTime + 5f;
    }

    public void ServerAutosave()
    {
        if (!IsServer || !IsSpawned || !RolesLocked.Value)
        {
            return;
        }

        if (Ended.Value)
        {
            // Finished runs drop the active save so Continue only shows unfinished rooms.
            HostRoomAutosave.Clear();
            return;
        }

        var snapshot = HostRoomAutosave.Capture(this, LevelDirector.Active);
        if (snapshot != null)
        {
            HostRoomAutosave.Save(snapshot);
        }
    }

    public void ServerPing(ulong sender, Vector2 world)
    {
        if (!IsServer)
        {
            return;
        }

        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            var member = PartyMember.All[i];
            if (member.ClientId.Value == sender && member.Role.Value == RoleId.Future)
            {
                RevealPingRpc(world);
                return;
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    void RevealPingRpc(Vector2 world)
    {
        Stage.Ensure().Ping(world);
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.ping : null, 0.85f);
    }

    public void ServerLoad(string scene)
    {
        if (!IsServer || string.IsNullOrEmpty(scene))
        {
            return;
        }

        // Do not snapshot a finished day; the next level writes a fresh save on open.
        NetworkManager.SceneManager.LoadScene(scene, LoadSceneMode.Single);
    }
}

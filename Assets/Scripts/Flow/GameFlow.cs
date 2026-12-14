using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public struct PieceSync : System.IEquatable<PieceSync>, INetworkSerializeByMemcpy
{
    public byte flags;
    public float until;
    /// <summary>Ground position for carryables (where it sits when not carried).</summary>
    public float x;
    public float y;

    public bool Equals(PieceSync other)
    {
        return flags == other.flags
            && until.Equals(other.until)
            && x.Equals(other.x)
            && y.Equals(other.y);
    }

    public override bool Equals(object obj)
    {
        return obj is PieceSync other && Equals(other);
    }

    public override int GetHashCode()
    {
        return (((flags * 397) ^ until.GetHashCode()) * 397 ^ x.GetHashCode()) * 397 ^ y.GetHashCode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void RegisterNetworkSerialization()
    {
        UserNetworkVariableSerialization<PieceSync>.WriteValue = static (FastBufferWriter writer, in PieceSync value) =>
        {
            writer.WriteValueSafe(value.flags);
            writer.WriteValueSafe(value.until);
            writer.WriteValueSafe(value.x);
            writer.WriteValueSafe(value.y);
        };
        UserNetworkVariableSerialization<PieceSync>.ReadValue = static (FastBufferReader reader, out PieceSync value) =>
        {
            reader.ReadValueSafe(out byte flags);
            reader.ReadValueSafe(out float until);
            reader.ReadValueSafe(out float x);
            reader.ReadValueSafe(out float y);
            value = new PieceSync { flags = flags, until = until, x = x, y = y };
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
    // False until the act story is finished (or skipped on retry). Default true hid the card
    // whenever LevelDirector.ServerOpen raced after Stage already sampled this flag.
    public NetworkVariable<bool> IntroClear = new NetworkVariable<bool>(false);
    public enum StoryPhase : byte { None, Intro, EscapeBriefing, ActEnding, Epilogue }
    public NetworkVariable<int> StoryScene = new NetworkVariable<int>(-1);
    public NetworkVariable<StoryPhase> Story = new NetworkVariable<StoryPhase>(StoryPhase.None);
    readonly HashSet<ulong> storyReady = new HashSet<ulong>();
    public NetworkVariable<bool> RolesLocked = new NetworkVariable<bool>(false);
    public NetworkVariable<bool> Ended = new NetworkVariable<bool>(false);
    public NetworkVariable<bool> Solo = new NetworkVariable<bool>(false);
    /// <summary>0 = playing. See <see cref="FailKind"/>.</summary>
    public NetworkVariable<byte> Failed = new NetworkVariable<byte>(0);
    /// <summary>Server time when a hazard sent the party back. Negative means no windup.</summary>
    public NetworkVariable<double> HitStunStart = new NetworkVariable<double>(-1d);
    public const double HitStunSeconds = 1.7d;
    /// <summary>Server time when a hazard started falling. The rewind waits until this beat ends.</summary>
    public NetworkVariable<double> HitFallStart = new NetworkVariable<double>(-1d);
    /// <summary>Drop, then the rubble fades. Respawn waits until that object is gone.</summary>
    public const double HitFallSeconds = 0.92d;

    public GameObject partyPrefab;

    public bool HasFailed => Failed.Value != FailKind.None;

    public bool InHitStun => IsSpawned && HitStunStart.Value >= 0d
        && ServerNow < HitStunStart.Value + HitStunSeconds;

    public bool InHitFall => IsSpawned && HitFallStart.Value >= 0d
        && ServerNow < HitFallStart.Value + HitFallSeconds;

    public bool InHitRecover => InHitFall || InHitStun;

    readonly Dictionary<ulong, PartyMember> spawned = new Dictionary<ulong, PartyMember>();
    readonly List<PartyMember> soloMembers = new List<PartyMember>();
    RoomSaveData pendingRestore;
    bool resumeOnPlay;
    float nextAutosaveAt;
    bool pendingSolo;
    /// <summary>Next level open skips the act story card (retries).</summary>
    bool skipIntroOnOpen;

    double? soloPauseStart;
    double soloPausedSeconds;
    public double ServerNow => (soloPauseStart ?? NetworkManager.ServerTime.Time) - soloPausedSeconds;

    // Keep solo puzzle deadlines still while the menu is up. Network time itself keeps running.
    public void SetSoloPaused(bool paused)
    {
        if (!IsSpawned || !IsServer || !SoloPlay.Active)
            return;
        double now = NetworkManager.ServerTime.Time;
        if (paused && !soloPauseStart.HasValue)
        {
            soloPauseStart = now;
            var present = PartyMember.WithRole(RoleId.Present);
            if (present != null)
                present.ServerPlace(present.transform.position);
        }
        else if (!paused && soloPauseStart.HasValue)
        {
            soloPausedSeconds += now - soloPauseStart.Value;
            soloPauseStart = null;
        }
    }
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
        Solo.OnValueChanged += OnSoloChanged;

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

        ApplySoloFlag(Solo.Value);
    }

    public override void OnNetworkDespawn()
    {
        Solo.OnValueChanged -= OnSoloChanged;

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

    void OnSoloChanged(bool previous, bool next)
    {
        ApplySoloFlag(next);
    }

    static void ApplySoloFlag(bool solo)
    {
        if (solo)
        {
            SoloPlay.Begin();
        }
        else
        {
            SoloPlay.End();
        }
    }


    void Update()
    {
        if (!IsServer || !IsSpawned || !RolesLocked.Value)
            return;

        if (Story.Value != StoryPhase.None)
            TryFinishStory();

        if (Ended.Value || Time.unscaledTime < nextAutosaveAt)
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
        ClearTimekeeperUnlessDuo();
    }

    void ClearTimekeeperUnlessDuo()
    {
        if (NetworkManager == null || NetworkManager.ConnectedClientsIds.Count == 2 || RolesLocked.Value)
        {
            return;
        }

        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            var member = PartyMember.All[i];
            if (member.Role.Value == RoleId.Timekeeper)
            {
                member.Role.Value = RoleId.None;
            }
        }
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

        ClearTimekeeperUnlessDuo();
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

        // Reset before the level loads so Stage can open the story on the first frames.
        if (!skipIntroOnOpen)
            IntroClear.Value = false;

        SoundPlayer.PlayUiPlay();
        ServerLoadFaded(scene);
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

    /// <summary>Host can press Play: 1P/2P auto-seat; 3P needs all roles claimed.</summary>
    public bool CanStartPlay()
    {
        if (!IsServer || !IsSpawned || RolesLocked.Value || NetworkManager == null)
        {
            return false;
        }

        int players = NetworkManager.ConnectedClientsIds.Count;
        if (players <= 1)
        {
            return true;
        }

        if (players == 2)
        {
            return true;
        }

        return RolesReady();
    }

    /// <summary>
    /// Seat spirits from connected player count: 1 = solo, 2 = Present + Timekeeper, 3+ = claimed roles.
    /// </summary>
    public bool ServerPreparePartyForStart()
    {
        if (!IsServer || NetworkManager == null)
        {
            return false;
        }

        var clients = new List<ulong>(NetworkManager.ConnectedClientsIds);
        if (clients.Count <= 0)
        {
            return false;
        }

        if (clients.Count == 1)
        {
            return ServerConvertToSolo(clients[0]);
        }

        Solo.Value = false;
        SoloPlay.End();
        pendingSolo = false;
        ClearSoloMemberList();

        if (clients.Count == 2)
        {
            return ServerConfigureDuo(clients[0], clients[1]);
        }

        return RolesReady();
    }

    void ClearSoloMemberList()
    {
        soloMembers.Clear();
    }

    bool ServerConvertToSolo(ulong clientId)
    {
        ServerDespawnAllParty();
        Solo.Value = true;
        SoloPlay.Begin();
        pendingSolo = false;
        SpawnSoloParty(clientId);
        return RolesReady();
    }

    bool ServerConfigureDuo(ulong clientA, ulong clientB)
    {
        ulong presentClient = 0;
        ulong timeClient = 0;
        bool foundPresent = false;
        bool foundTime = false;
        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            var member = PartyMember.All[i];
            if (member.ClientId.Value != clientA && member.ClientId.Value != clientB)
            {
                continue;
            }

            if (!foundPresent && member.Role.Value == RoleId.Present)
            {
                presentClient = member.ClientId.Value;
                foundPresent = true;
            }
            else if (!foundTime && member.Role.Value == RoleId.Timekeeper)
            {
                timeClient = member.ClientId.Value;
                foundTime = true;
            }
        }

        if (foundPresent && foundTime && presentClient == timeClient)
        {
            foundTime = false;
        }

        if (!foundPresent && !foundTime)
        {
            presentClient = clientA;
            timeClient = clientB;
        }
        else if (foundPresent && !foundTime)
        {
            timeClient = presentClient == clientA ? clientB : clientA;
        }
        else if (!foundPresent && foundTime)
        {
            presentClient = timeClient == clientA ? clientB : clientA;
        }
        var presentMembers = MembersForClient(presentClient);
        var timeMembers = MembersForClient(timeClient);

        while (presentMembers.Count > 1)
        {
            ServerDespawnMember(presentMembers[presentMembers.Count - 1]);
            presentMembers.RemoveAt(presentMembers.Count - 1);
        }

        if (presentMembers.Count == 0)
        {
            presentMembers.Add(SpawnMember(presentClient, 0));
        }

        presentMembers[0].Role.Value = RoleId.Present;
        spawned[presentClient] = presentMembers[0];

        while (timeMembers.Count > 2)
        {
            ServerDespawnMember(timeMembers[timeMembers.Count - 1]);
            timeMembers.RemoveAt(timeMembers.Count - 1);
        }

        while (timeMembers.Count < 2)
        {
            timeMembers.Add(SpawnMember(timeClient, timeMembers.Count));
        }

        timeMembers[0].Role.Value = RoleId.Past;
        timeMembers[1].Role.Value = RoleId.Future;
        spawned[timeClient] = timeMembers[0];
        return RolesReady();
    }

    static List<PartyMember> MembersForClient(ulong clientId)
    {
        var list = new List<PartyMember>();
        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            if (PartyMember.All[i].ClientId.Value == clientId)
            {
                list.Add(PartyMember.All[i]);
            }
        }

        return list;
    }

    void ServerDespawnAllParty()
    {
        var snapshot = new List<PartyMember>(PartyMember.All);
        for (int i = 0; i < snapshot.Count; i++)
        {
            ServerDespawnMember(snapshot[i]);
        }

        spawned.Clear();
        soloMembers.Clear();
    }

    static void ServerDespawnMember(PartyMember member)
    {
        if (member == null)
        {
            return;
        }

        var net = member.GetComponent<NetworkObject>();
        if (net != null && net.IsSpawned)
        {
            net.Despawn();
        }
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
        ServerSetStory(StoryPhase.None);
        Ended.Value = false;
        Failed.Value = FailKind.None;
    }

    public void ServerFail(byte kind)
    {
        if (!IsServer || !IsSpawned || Ended.Value || kind == FailKind.None)
        {
            return;
        }

        if (Failed.Value != FailKind.None)
        {
            return;
        }

        // Snapshot before the fail UI — quitting on that screen still keeps the room.
        ServerAutosave();
        Failed.Value = kind;
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.hazard : null, 0.9f);
    }

    [Rpc(SendTo.Server)]
    public void RequestRetryRpc(RpcParams rpcParams = default)
    {
        if (!IsServer || Failed.Value == FailKind.None)
        {
            return;
        }

        ServerRetryAfterFail();
    }

    [Rpc(SendTo.Server)]
    public void RequestLeaveFailRpc(RpcParams rpcParams = default)
    {
        if (!IsServer || Failed.Value == FailKind.None)
        {
            return;
        }

        ServerLeaveAfterFail();
    }

    [Rpc(SendTo.Server)]
    public void RequestStuckRespawnRpc(RpcParams rpcParams = default)
    {
        if (!IsServer || !IsSpawned || Ended.Value || HasFailed || InHitRecover || !IntroClear.Value)
            return;
        if (HitFallStart.Value >= 0d || LevelDirector.Active == null || LevelDirector.Active.level == null)
            return;

        // Same beat as walking into a hazard: the fall, then back to the entrance.
        // During a flee that ends the run, just as a real hit would.
        HitFallStart.Value = ServerNow;
        StuckHitClientRpc();
    }

    [Rpc(SendTo.Everyone)]
    void StuckHitClientRpc()
    {
        SoundPlayer.PlayHazardWhoosh();
        PartyMember.WithRole(RoleId.Present)?.PlayHazardHit();
    }

    [Rpc(SendTo.Server)]
    public void RequestLeaveMenuRpc(RpcParams rpcParams = default)
    {
        if (!IsServer || !IsSpawned || Ended.Value)
        {
            return;
        }

        if (CollapseStart.Value >= 0f && LevelDirector.Active != null)
            LevelDirector.Active.ServerRestartEscape(this);
        Failed.Value = FailKind.None;
        CollapseStart.Value = -1f;
        ServerAutosave();
        if (Stage.Current != null)
        {
            Stage.Current.ClosePause();
        }

        ReturnPartyToRoom();
    }

    void ServerRetryAfterFail()
    {
        byte kind = Failed.Value;
        Failed.Value = FailKind.None;

        if (kind == FailKind.Collapse && LevelDirector.Active != null && LevelDirector.Active.level != null)
        {
            LevelDirector.Active.ServerRestartEscape(this);
            CollapseStart.Value = (float)ServerNow;
            CollapseResets.Value++;
            ServerAutosave();
            return;
        }

        // Hazard / fall: reload this day without restoring mid-fail piece timers.
        // Keep the room id — Clear() used to wipe the save and stop all later autosaves.
        string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (string.IsNullOrEmpty(scene))
        {
            return;
        }

        pendingRestore = null;
        resumeOnPlay = false;
        skipIntroOnOpen = true;
        IntroClear.Value = true;
        if (string.IsNullOrEmpty(HostRoomAutosave.ActiveRoomId))
        {
            HostRoomAutosave.BeginNewRoom("The Christmas Flee", Solo.Value || SoloPlay.Active);
        }

        ServerLoadFaded(scene);
    }

    /// <summary>True once when a retry reloads the day — gameplay starts with no story card.</summary>
    public bool ServerConsumeSkipIntro()
    {
        if (!IsServer || !skipIntroOnOpen)
        {
            return false;
        }

        skipIntroOnOpen = false;
        return true;
    }

    void ServerLeaveAfterFail()
    {
        if (Failed.Value == FailKind.Collapse && LevelDirector.Active != null)
            LevelDirector.Active.ServerRestartEscape(this);
        Failed.Value = FailKind.None;
        CollapseStart.Value = -1f;
        Ended.Value = false;
        // Flush while still on the level scene — Capture ignores the Room lobby.
        ServerAutosave();
        ReturnPartyToRoom();
    }

    public void ServerLeaveEnding()
    {
        if (!IsServer || !Ended.Value || !RolesLocked.Value)
            return;
        // The epilogue cleared the completed save. Do not write it back on exit.
        resumeOnPlay = false;
        pendingRestore = null;
        ReturnPartyToRoom();
    }

    void ReturnPartyToRoom()
    {
        ServerSetStory(StoryPhase.None);
        RolesLocked.Value = false;
        if (Solo.Value || SoloPlay.Active)
        {
            // Solo → Room lobby. Keep the last good save if any.
            SceneFade.OutThen(() =>
            {
                SoloPlay.End();
                if (Stage.Current != null)
                {
                    Object.Destroy(Stage.Current.gameObject);
                }

                var nm = NetworkManager;
                if (nm != null)
                {
                    nm.Shutdown();
                }

                UnityEngine.SceneManagement.SceneManager.LoadScene("Room", LoadSceneMode.Single);
            });
            return;
        }

        // Multiplayer → Room lobby (needs NetworkManager in-scene).
        ServerLoadFaded("Room", () =>
        {
            if (Stage.Current != null)
            {
                Object.Destroy(Stage.Current.gameObject);
            }
        });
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
        if (RolesLocked.Value || (role != RoleId.None && role != RoleId.Present && role != RoleId.Past
            && role != RoleId.Future && role != RoleId.Timekeeper))
        {
            return;
        }

        var sender = rpcParams.Receive.SenderClientId;
        int players = NetworkManager.ConnectedClientsIds.Count;
        if (role == RoleId.Timekeeper && players != 2)
        {
            return;
        }

        if (players != 2)
        {
            for (int i = 0; i < PartyMember.All.Count; i++)
            {
                var seated = PartyMember.All[i];
                if (seated.Role.Value == RoleId.Timekeeper)
                {
                    seated.Role.Value = RoleId.None;
                }
            }
        }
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
        HostRoomAutosave.BeginNewRoom(singleplayer ? "Singleplayer" : "The Christmas Flee", singleplayer);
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
        if (save == null || !save.IsValid)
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
        if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || RolesLocked.Value)
        {
            return;
        }

        if (!ServerPreparePartyForStart() || !RolesReady())
        {
            return;
        }

        RolesLocked.Value = true;
        string scene = "Prologue";
        pendingRestore = null;
        // One room file only — 1P still uses the same list (solo flag is just storage).
        bool soloSave = Solo.Value;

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
                HostRoomAutosave.BeginNewRoom("The Christmas Flee", soloSave);
            }
        }
        else if (string.IsNullOrEmpty(HostRoomAutosave.ActiveRoomId) || HostRoomAutosave.TryLoad() == null)
        {
            HostRoomAutosave.BeginNewRoom("The Christmas Flee", soloSave);
        }

        // Reset before the level loads so Stage can open the story on the first frames.
        if (!skipIntroOnOpen)
            IntroClear.Value = false;

        SoundPlayer.PlayUiPlay();
        ServerLoadFaded(scene);
    }

    public void ServerSetStory(StoryPhase phase)
    {
        if (!IsServer || !IsSpawned)
            return;

        int scene = LevelDirector.Active != null ? LevelDirector.Active.gameObject.scene.buildIndex : -1;
        if (StoryScene.Value == scene && Story.Value == phase)
            return;

        storyReady.Clear();
        StoryScene.Value = scene;
        Story.Value = phase;
    }

    [Rpc(SendTo.Server)]
    public void StoryReadyRpc(int scene, StoryPhase phase, RpcParams rpcParams = default)
    {
        if (!IsServer || !RolesLocked.Value || phase == StoryPhase.None
            || scene != StoryScene.Value || phase != Story.Value)
            return;

        // Count connections, not spirits. Solo and the Timekeeper own multiple roles.
        storyReady.Add(rpcParams.Receive.SenderClientId);
    }

    void TryFinishStory()
    {
        var director = LevelDirector.Active;
        if (director == null || director.gameObject.scene.buildIndex != StoryScene.Value)
            return;

        // Re-check the live roster so a disconnected reader cannot hold up the party.
        var players = NetworkManager.ConnectedClientsIds;
        if (players.Count == 0)
            return;
        for (int i = 0; i < players.Count; i++)
            if (!storyReady.Contains(players[i]))
                return;

        var phase = Story.Value;
        ServerSetStory(StoryPhase.None);
        switch (phase)
        {
            case StoryPhase.Intro:
                IntroClear.Value = true;
                ServerAutosave();
                break;
            case StoryPhase.EscapeBriefing:
                director.ReleaseTaughtEscape();
                break;
            case StoryPhase.ActEnding:
                ServerLoad(director.level.nextScene);
                break;
            case StoryPhase.Epilogue:
                ServerLeaveEnding();
                break;
        }
    }

    float nextStoryRefresh;

    // A guest may still be loading when the host skips. Re-send the authoritative
    // values, even if they haven't changed since the last network tick.
    [Rpc(SendTo.Server)]
    public void RequestStoryRefreshRpc()
    {
        if (!IsServer || !IsSpawned || Time.unscaledTime < nextStoryRefresh)
            return;

        nextStoryRefresh = Time.unscaledTime + 1f;
        IntroClear.SetDirty(true);
        StoryScene.SetDirty(true);
        Story.SetDirty(true);
        CollapseStart.SetDirty(true);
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
        // Fresh room shells were saved with introClear before any board existed — still show story.
        bool freshShell = save.pieceFlags == null || save.pieceFlags.Length == 0;
        IntroClear.Value = save.introClear && !freshShell;
        Ended.Value = false;
        Failed.Value = FailKind.None;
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
                flag = (byte)(flag & PieceFlags.Kept);
            }

            float x = 0f;
            float y = 0f;
            if (save.pieceX != null && i < save.pieceX.Length)
            {
                x = save.pieceX[i];
            }

            if (save.pieceY != null && i < save.pieceY.Length)
            {
                y = save.pieceY[i];
            }

            Pieces[i] = new PieceSync { flags = flag, until = until, x = x, y = y };
        }

        var present = PartyMember.WithRole(RoleId.Present);
        present?.ServerPlace(new Vector3(save.presentX, save.presentY, 0f));
        nextAutosaveAt = Time.unscaledTime + 5f;
    }

    public void ServerSeedPieceGround(int index, Vector3 world)
    {
        if (!IsServer || index < 0 || index >= Pieces.Count)
        {
            return;
        }

        var state = Pieces[index];
        state.x = world.x;
        state.y = world.y;
        Pieces[index] = state;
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

        if (HasFailed)
        {
            return;
        }

        var snapshot = HostRoomAutosave.Capture(this, LevelDirector.Active);
        if (snapshot != null)
        {
            HostRoomAutosave.Save(snapshot);
        }
    }

    const float PingCooldown = 0.35f;
    readonly Dictionary<byte, float> lastPingAt = new Dictionary<byte, float>();

    public void ServerPing(ulong sender, Vector2 world, byte role)
    {
        if (!IsServer || !OwnsPingRole(sender, role))
        {
            return;
        }

        float now = Time.unscaledTime;
        if (lastPingAt.TryGetValue(role, out float previous) && now - previous < PingCooldown)
        {
            return;
        }

        lastPingAt[role] = now;
        // Only Future's ping sets a hazard off.
        bool danger = role == RoleId.Future
            && LevelDirector.Active != null
            && LevelDirector.Active.ServerApplyPlayerPing(role, world);
        RevealPingRpc(world, role, danger);
    }

    bool OwnsPingRole(ulong sender, byte role)
    {
        if (role != RoleId.Present && role != RoleId.Past && role != RoleId.Future)
        {
            return false;
        }

        if ((Solo.Value || SoloPlay.Active) && sender == NetworkManager.ServerClientId)
        {
            return true;
        }

        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            var member = PartyMember.All[i];
            if (member == null || member.ClientId.Value != sender)
            {
                continue;
            }

            byte owned = member.Role.Value;
            if (owned == role)
            {
                return true;
            }

            if (owned == RoleId.Timekeeper && (role == RoleId.Past || role == RoleId.Future))
            {
                return true;
            }
        }

        return false;
    }

    [Rpc(SendTo.Everyone)]
    void RevealPingRpc(Vector2 world, byte role, bool danger)
    {
        Stage.Ensure().SetPlayerPing(role, world, PartyMember.RoleColor(role), danger);
        SoundPlayer.PlayPingAt(new Vector3(world.x, world.y, 0f));
    }

    public void ServerLoad(string scene)
    {
        // Do not snapshot a finished day; the next level writes a fresh save on open.
        ServerLoadFaded(scene);
    }

    void ServerLoadFaded(string scene, System.Action beforeLoad = null)
    {
        if (!IsServer || string.IsNullOrEmpty(scene))
        {
            return;
        }

        ArmSceneFadeClientRpc();
        SceneFade.OutThen(() =>
        {
            beforeLoad?.Invoke();
            if (NetworkManager != null && NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.LoadScene(scene, LoadSceneMode.Single);
            }
        });
    }

    [Rpc(SendTo.NotServer)]
    void ArmSceneFadeClientRpc()
    {
        SceneFade.OutThen(null);
    }
}

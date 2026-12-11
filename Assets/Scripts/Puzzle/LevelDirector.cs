using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelDirector : MonoBehaviour
{
    public static LevelDirector Active { get; private set; }

    public LevelDefinition level;

    readonly List<PieceView> interactive = new List<PieceView>();
    readonly List<byte> seen = new List<byte>();
    bool built;
    bool leaving;
    bool collapseAnnounced;
    bool endingShown;
    int seenResets = -1;
    ulong seenTasks;
    int hoveredPastIndex = -1;
    int serverPastHoldIndex = -1;
    float serverPastHoldSeenAt = -999f;
    bool serverPastHoldNeedsRelease;

    public int HoveredPastIndex => hoveredPastIndex;
    public int ServerPastHoldIndex => serverPastHoldIndex;

    public static bool AllowsControl
    {
        get
        {
            var flow = GameFlow.Instance;
            var level = Active;
            if (flow == null || !flow.IsSpawned || level == null || !level.built)
            {
                return false;
            }

            if (flow.Ended.Value)
            {
                return false;
            }

            return flow.IntroClear.Value;
        }
    }

    void Start()
    {
        Active = this;
        Build();
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && GameFlow.Instance != null)
        {
            ServerOpen();
        }
    }

    void OnDestroy()
    {
        if (Active == this)
        {
            Active = null;
        }
    }

    void Build()
    {
        if (built || level == null)
        {
            return;
        }

        built = true;
        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        var world = GetComponent<LevelWorld>() ?? GetComponentInChildren<LevelWorld>(true);
        if (world != null && world.HasEnvironment)
        {
            world.FillDefaultGroundIfEmpty(level.width, level.height);
        }
        else
        {
            for (int y = 0; y < level.height; y++)
            {
                for (int x = 0; x < level.width; x++)
                {
                    if (!HasPiece(x, y, PieceKind.Wall))
                    {
                        Spawn(new PlacedPiece { kind = PieceKind.Floor, x = x, y = y }, -1, catalog);
                    }
                }
            }
        }

        bool skipWalls = world != null && world.HasCollision;
        int interactiveIndex = 0;
        for (int i = 0; i < level.pieces.Count; i++)
        {
            var piece = level.pieces[i];
            if (skipWalls && piece.kind == PieceKind.Wall)
            {
                continue;
            }

            int index = -1;
            if (PieceRules.IsInteractive(piece.kind))
            {
                index = interactiveIndex++;
            }

            var view = Spawn(piece, index, catalog);
            if (index >= 0)
            {
                interactive.Add(view);
                seen.Add(0);
            }
        }

        var present = PartyMember.WithRole(RoleId.Present);
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && present != null)
        {
            present.ServerPlace(level.CellCenter(level.safeCell.x, level.safeCell.y));
        }

        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            PartyMember.All[i].ShowForLevel();
        }

        Stage.Ensure().Focus(level.CellCenter(level.safeCell.x, level.safeCell.y), true);
        Stage.Ensure().FadeIn();
        if (!string.IsNullOrEmpty(level.story))
        {
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.story : null, 0.6f);
        }
    }

    bool HasPiece(int x, int y, PieceKind kind)
    {
        for (int i = 0; i < level.pieces.Count; i++)
        {
            if (level.pieces[i].x == x && level.pieces[i].y == y && level.pieces[i].kind == kind)
            {
                return true;
            }
        }

        return false;
    }

    PieceView Spawn(PlacedPiece piece, int interactiveIndex, ArtCatalog catalog)
    {
        var go = new GameObject(piece.kind + " " + piece.x + "," + piece.y);
        go.transform.SetParent(transform, false);
        go.transform.position = level.CellCenter(piece.x, piece.y);
        var view = go.AddComponent<PieceView>();
        view.Setup(piece, interactiveIndex, catalog);
        return view;
    }

    void ServerOpen()
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsServer || level == null)
        {
            Debug.LogError("LevelDirector.ServerOpen skipped: missing GameFlow or LevelDefinition on " + gameObject.scene.name);
            return;
        }

        var sceneName = SceneManager.GetActiveScene().name;
        if (flow.TryConsumeRestore(sceneName, out var save))
        {
            flow.ServerApplyRestore(save, interactive.Count);
            flow.ServerAutosave();
            return;
        }

        flow.ServerResetPieces(interactive.Count);
        flow.IntroClear.Value = string.IsNullOrEmpty(level.story);
        var present = PartyMember.WithRole(RoleId.Present);
        if (present != null)
        {
            present.ServerPlace(level.CellCenter(level.safeCell.x, level.safeCell.y));
        }

        flow.ServerAutosave();
    }

    void Update()
    {
        var flow = GameFlow.Instance;
        var nm = NetworkManager.Singleton;
        if (flow == null || !flow.IsSpawned || !built)
        {
            return;
        }

        if (nm != null && nm.IsServer)
        {
            ServerTick(flow);
        }

        RefreshViews(flow);
        RefreshPastAimVisuals(flow);
        Stage.Ensure().UpdatePastAbilityBars(this, flow);
        var present = PartyMember.WithRole(RoleId.Present);
        if (present != null)
        {
            Stage.Ensure().Follow(present.transform.position);
        }
    }

    /// <summary>Past aim + hover. Call from the local Past PartyMember each frame.</summary>
    public void ClientTickPastAim(int lockedHoldIndex = -1)
    {
        hoveredPastIndex = -1;
        var flow = GameFlow.Instance;
        var stage = Stage.Ensure();
        if (flow == null || !flow.IsSpawned || !built || level == null || !flow.IntroClear.Value || flow.Ended.Value)
        {
            return;
        }

        if (lockedHoldIndex >= 0 && lockedHoldIndex < interactive.Count)
        {
            hoveredPastIndex = lockedHoldIndex;
            return;
        }

        if (!stage.TryPastPointerWorld(out var world))
        {
            return;
        }

        float best = FeelSettings.Current.pastAimRadius;
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            var flags = flow.Pieces[i].flags;
            if (!PieceRules.CanPastWind(view.kind, flags))
            {
                continue;
            }

            if ((flags & (PieceFlags.Winding | PieceFlags.Open)) != 0)
            {
                continue;
            }

            float distance = Vector2.Distance(world, view.home);
            if (distance < best)
            {
                best = distance;
                hoveredPastIndex = i;
            }
        }
    }

    public bool TryGetPieceAbility(int index, GameFlow flow, out PieceView view, out byte flags, out float until)
    {
        view = null;
        flags = 0;
        until = 0f;
        if (flow == null || index < 0 || index >= interactive.Count || index >= flow.Pieces.Count)
        {
            return false;
        }

        view = interactive[index];
        var state = flow.Pieces[index];
        flags = state.flags;
        until = state.until;
        return true;
    }

    void RefreshPastAimVisuals(GameFlow flow)
    {
        bool showPastJuice = SoloPlay.Active || PartyMember.LocalRole == RoleId.Past;
        for (int i = 0; i < interactive.Count; i++)
        {
            bool windable = false;
            bool hovered = false;
            if (showPastJuice && i < flow.Pieces.Count)
            {
                var flags = flow.Pieces[i].flags;
                bool busy = (flags & (PieceFlags.Winding | PieceFlags.Open)) != 0;
                windable = (PieceRules.CanPastWind(interactive[i].kind, flags) && !busy) || (busy && i == hoveredPastIndex);
                hovered = i == hoveredPastIndex;
            }

            interactive[i].SetPastAim(windable, hovered);
        }
    }

    void ServerTick(GameFlow flow)
    {
        if (flow.Ended.Value)
        {
            return;
        }

        var present = PartyMember.WithRole(RoleId.Present);
        var past = PartyMember.WithRole(RoleId.Past);
        var future = PartyMember.WithRole(RoleId.Future);
        if (present != null && flow.IntroClear.Value)
        {
            present.ServerMove(present.ConsumeInput(), Time.deltaTime);
            Vector3 spot = present.transform.position;
            var feel = FeelSettings.Current;
            if (past != null)
            {
                past.ServerPlace(spot + (Vector3)feel.pastOffset);
            }

            if (future != null)
            {
                future.ServerPlace(spot + (Vector3)feel.futureOffset);
            }

            TickWindows(flow);
            TickHazards(flow, present.transform.position);
            TickGoals(flow, present.transform.position);
        }
    }

    void TickWindows(GameFlow flow)
    {
        float now = (float)flow.ServerNow;
        bool holdLive = serverPastHoldIndex >= 0 && now - serverPastHoldSeenAt < 0.28f;

        if (serverPastHoldIndex >= 0 && !holdLive)
        {
            ServerClearPastHold(flow);
        }

        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var state = flow.Pieces[i];
            bool heldHere = holdLive && i == serverPastHoldIndex;

            if ((state.flags & PieceFlags.Winding) != 0)
            {
                if (!heldHere)
                {
                    ServerClearPieceAbility(flow, i);
                    continue;
                }

                if (now >= state.until)
                {
                    state.flags = (byte)((state.flags & PieceFlags.Triggered) | PieceFlags.Open);
                    state.until = now + Mathf.Max(0.05f, level.openWindow);
                    flow.ServerSetPiece(i, state);
                }
            }
            else if ((state.flags & PieceFlags.Open) != 0)
            {
                // Must keep holding, and open only lasts for openWindow.
                if (!heldHere || now >= state.until)
                {
                    if (now >= state.until)
                    {
                        serverPastHoldNeedsRelease = true;
                    }

                    ServerClearPieceAbility(flow, i);
                }
            }
        }
    }

    void ServerClearPieceAbility(GameFlow flow, int index)
    {
        if (flow == null || index < 0 || index >= flow.Pieces.Count)
        {
            return;
        }

        var state = flow.Pieces[index];
        if ((state.flags & (PieceFlags.Winding | PieceFlags.Open)) == 0)
        {
            return;
        }

        state.flags = (byte)(state.flags & PieceFlags.Triggered);
        state.until = 0f;
        flow.ServerSetPiece(index, state);
        if (serverPastHoldIndex == index)
        {
            serverPastHoldIndex = -1;
        }
    }

    void ServerClearPastHold(GameFlow flow)
    {
        int index = serverPastHoldIndex;
        serverPastHoldIndex = -1;
        if (index >= 0)
        {
            ServerClearPieceAbility(flow, index);
            flow.ServerAutosave();
        }
    }

    void TickHazards(GameFlow flow, Vector3 present)
    {
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            if (!PieceRules.IsDanger(view.kind))
            {
                continue;
            }

            var state = flow.Pieces[i];
            if ((state.flags & PieceFlags.Triggered) != 0)
            {
                continue;
            }

            if (Vector2.Distance(present, view.home) < FeelSettings.Current.hazardRadius)
            {
                state.flags |= PieceFlags.Triggered;
                flow.ServerSetPiece(i, state);
                flow.ServerAutosave();
            }
        }
    }

    void TickGoals(GameFlow flow, Vector3 present)
    {
        if (flow.CollapseStart.Value < 0f && AllTasks(flow) && !leaving)
        {
            if (level.collapseOnComplete)
            {
                flow.CollapseStart.Value = (float)flow.ServerNow;
                flow.ServerAutosave();
            }
            else
            {
                leaving = true;
                flow.ServerLoad(level.nextScene);
            }
        }

        if (flow.CollapseStart.Value < 0f || flow.Ended.Value)
        {
            return;
        }

        float front = CollapseFront(flow);
        if (present.y > front)
        {
            var safe = level.CellCenter(level.safeCell.x, level.safeCell.y);
            PartyMember.WithRole(RoleId.Present)?.ServerPlace(safe);
            flow.CollapseStart.Value = (float)flow.ServerNow;
            flow.CollapseResets.Value++;
            flow.ServerAutosave();
            return;
        }

        for (int i = 0; i < level.pieces.Count; i++)
        {
            var piece = level.pieces[i];
            if (piece.kind != PieceKind.Entrance)
            {
                continue;
            }

            if (Vector2.Distance(present, level.CellCenter(piece.x, piece.y)) < FeelSettings.Current.entranceRadius)
            {
                flow.Ended.Value = true;
                HostRoomAutosave.Clear();
            }
        }
    }

    public float CollapseFront(GameFlow flow)
    {
        float elapsed = (float)flow.ServerNow - flow.CollapseStart.Value;
        return level.height + 1.5f - elapsed * level.collapseSpeed;
    }

    bool AllTasks(GameFlow flow)
    {
        if (level.tasks == null || level.tasks.Count == 0)
        {
            return false;
        }

        ulong mask = flow.TasksDone.Value;
        for (int i = 0; i < level.tasks.Count; i++)
        {
            if ((mask & (1UL << i)) == 0)
            {
                return false;
            }
        }

        return true;
    }

    public void ServerInteract()
    {
        var flow = GameFlow.Instance;
        var present = PartyMember.WithRole(RoleId.Present);
        if (flow == null || !flow.IsServer || present == null || !flow.IntroClear.Value || flow.Ended.Value)
        {
            return;
        }

        PieceView best = null;
        float bestDistance = FeelSettings.Current.interactRadius;
        for (int i = 0; i < interactive.Count; i++)
        {
            var view = interactive[i];
            if (!PieceRules.IsAction(view.kind) || string.IsNullOrEmpty(view.taskId))
            {
                continue;
            }

            int task = level.TaskIndex(view.taskId);
            if (task < 0 || (flow.TasksDone.Value & (1UL << task)) != 0)
            {
                continue;
            }

            float distance = Vector2.Distance(present.transform.position, view.home);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = view;
            }
        }

        if (best == null)
        {
            return;
        }

        int index = level.TaskIndex(best.taskId);
        flow.TasksDone.Value |= 1UL << index;
        flow.ServerAutosave();
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.interact : null);
    }

    /// <summary>Past hold-to-wind / hold-to-keep-open. Call every frame while held; release with holding=false.</summary>
    public void ServerPastHold(int pieceIndex, bool holding)
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsServer || !flow.IntroClear.Value || flow.Ended.Value || level == null)
        {
            return;
        }

        float now = (float)flow.ServerNow;
        if (!holding || pieceIndex < 0)
        {
            serverPastHoldNeedsRelease = false;
            ServerClearPastHold(flow);
            return;
        }

        if (pieceIndex >= interactive.Count || pieceIndex >= flow.Pieces.Count)
        {
            return;
        }

        serverPastHoldSeenAt = now;
        if (serverPastHoldNeedsRelease)
        {
            return;
        }

        if (serverPastHoldIndex >= 0 && serverPastHoldIndex != pieceIndex)
        {
            ServerClearPieceAbility(flow, serverPastHoldIndex);
            serverPastHoldIndex = -1;
        }

        var state = flow.Pieces[pieceIndex];
        if ((state.flags & (PieceFlags.Winding | PieceFlags.Open)) != 0)
        {
            serverPastHoldIndex = pieceIndex;
            return;
        }

        for (int i = 0; i < flow.Pieces.Count; i++)
        {
            if (i == pieceIndex)
            {
                continue;
            }

            byte flags = flow.Pieces[i].flags;
            if ((flags & (PieceFlags.Winding | PieceFlags.Open)) != 0)
            {
                return;
            }
        }

        var view = interactive[pieceIndex];
        if (!PieceRules.CanPastWind(view.kind, state.flags))
        {
            return;
        }

        serverPastHoldIndex = pieceIndex;
        var next = state;
        next.flags = (byte)((next.flags & PieceFlags.Triggered) | PieceFlags.Winding);
        next.until = now + level.windup;
        flow.ServerSetPiece(pieceIndex, next);
        flow.ServerAutosave();
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.windup : null, 0.55f);
    }

    void RefreshViews(GameFlow flow)
    {
        if (flow.CollapseResets.Value != seenResets)
        {
            if (seenResets >= 0)
            {
                Stage.Ensure().Shake();
            }

            seenResets = flow.CollapseResets.Value;
        }

        if (flow.CollapseStart.Value >= 0f && !collapseAnnounced)
        {
            collapseAnnounced = true;
            Stage.Ensure().Shake();
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.collapse : null);
            Stage.Ensure().ShowCollapse(true);
        }

        Stage.Ensure().SetCollapse(flow.CollapseStart.Value >= 0f ? CollapseFront(flow) : 999f, level.height);

        ulong tasks = flow.TasksDone.Value;
        if (tasks != seenTasks)
        {
            ulong gained = tasks & ~seenTasks;
            seenTasks = tasks;
            for (int i = 0; i < interactive.Count; i++)
            {
                int task = level.TaskIndex(interactive[i].taskId);
                if (task >= 0 && (gained & (1UL << task)) != 0)
                {
                    interactive[i].MarkTaskDone();
                }
            }
        }

        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            byte flags = flow.Pieces[i].flags;
            interactive[i].ApplyFlags(flags, false);
            seen[i] = flags;
        }

        if (flow.Ended.Value && !endingShown)
        {
            endingShown = true;
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.ending : null);
            Stage.Ensure().ShowEnding(level.displayName);
        }
    }
}

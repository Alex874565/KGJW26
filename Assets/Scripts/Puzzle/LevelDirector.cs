using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelDirector : MonoBehaviour
{
    public static LevelDirector Active { get; private set; }

    public LevelDefinition level;

    readonly List<PieceView> interactive = new List<PieceView>();
    readonly Dictionary<string, PieceView> sockets = new Dictionary<string, PieceView>();
    readonly List<byte> seen = new List<byte>();
    PressureLinks pressure;
    bool built;
    bool physicsCold;
    bool collisionBaked;
    bool leaving;
    bool collapseAnnounced;
    bool endingShown;
    bool actCurtainShown;
    int seenResets = -1;
    ulong seenTasks;
    bool sceneryReady;
    LevelWorld world;
    int hoveredPastIndex = -1;
    int hoveredFutureIndex = -1;
    int serverPastHoldIndex = -1;
    float serverPastHoldSeenAt = -999f;
    bool serverPastHoldNeedsRelease;
    // Passage indexes Present stepped into while Past held them open. Moved is set only on exit.
    readonly HashSet<int> pastOpenEntered = new HashSet<int>();
    float rearmHazardsAt = -1f;
    Vector3? lastSafeFloor;
    Vector3? lastCheckedCell;
    string notice;
    float noticeUntil;
    Vector2 followHeading = Vector2.up;
    Vector2 carryHeading = Vector2.right;
    Vector2 lastPresentSample;
    bool hasPresentSample;

    const int TrailCapacity = 64;
    readonly Vector2[] presentTrail = new Vector2[TrailCapacity];
    int trailHead;
    int trailCount;
    float trailDistAcc;

    public int HoveredPastIndex => hoveredPastIndex;
    public int HoveredFutureIndex => hoveredFutureIndex;
    public int ServerPastHoldIndex => serverPastHoldIndex;
    bool escapeReleased;
    bool serverOpened;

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

            if (flow.Ended.Value || flow.HasFailed)
            {
                return false;
            }

            if (Stage.Current != null && Stage.Current.IsStoryOpen)
            {
                return false;
            }

            return flow.StoryScene.Value == level.gameObject.scene.buildIndex
                && flow.Story.Value == GameFlow.StoryPhase.None && flow.IntroClear.Value;
        }
    }

    void Start()
    {
        Active = this;
        SoundPlayer.StopMenuMusic();
        SoundPlayer.StopPastClock();
        Build();
        SoundPlayer.PlayJoyMusic(level);
        TryServerOpen();
        // No story card on a resumed act or a retry. Warm before the first step anyway.
        WarmForPlay();
    }

    void TryServerOpen()
    {
        if (serverOpened || level == null)
            return;

        var nm = NetworkManager.Singleton;
        var flow = GameFlow.Instance;
        if (nm == null || flow == null || !flow.IsSpawned)
            return;

        // Clients wait for the host IntroClear sync; only the server opens the board.
        if (!nm.IsServer)
        {
            serverOpened = true;
            return;
        }

        ServerOpen();
        flow.ServerSetStory(flow.IntroClear.Value ? GameFlow.StoryPhase.None : GameFlow.StoryPhase.Intro);
        serverOpened = true;
    }

    void OnDestroy()
    {
        if (Active == this)
        {
            Active = null;
            SoundPlayer.StopMenuMusic();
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
        world = GetComponent<LevelWorld>() ?? GetComponentInChildren<LevelWorld>(true);
        if (world != null && world.HasEnvironment)
        {
            world.FillDefaultGroundIfEmpty(level.width, level.height);
            var grade = catalog != null ? catalog.spriteMaterial : null;
            if (grade == null)
            {
                var shader = Shader.Find("Carol/SpriteColor");
                if (shader != null)
                {
                    grade = new Material(shader);
                }
            }

            world.ApplyGradeMaterial(grade);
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

        // Skip a recipe Wall only when that cell already has a Collision tile. Skipping every
        // Wall whenever any tile is painted wiped SealOutsideLane blockers and let players walk around fences.
        int interactiveIndex = 0;
        var fences = new System.Collections.Generic.List<PieceView>();
        for (int i = 0; i < level.pieces.Count; i++)
        {
            var piece = level.pieces[i];
            if (piece.kind == PieceKind.Wall && HasCollisionTile(world, piece.x, piece.y))
            {
                continue;
            }

            int index = -1;
            if (PieceRules.IsInteractive(piece.kind))
            {
                index = interactiveIndex++;
            }

            var view = Spawn(piece, index, catalog);
            if (piece.kind == PieceKind.Fence)
            {
                fences.Add(view);
            }

            if (index >= 0)
            {
                interactive.Add(view);
                if (piece.kind == PieceKind.ItemSocket && !string.IsNullOrEmpty(piece.taskId))
                    sockets[piece.taskId] = view;
                seen.Add(0);
            }
        }

        OrientFences(fences);

        var present = PartyMember.WithRole(RoleId.Present);
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && present != null)
        {
            present.ServerPlace(level.StartWorld());
            ServerSnapCompanionsTo(level.StartWorld(), present);
        }

        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            PartyMember.All[i].ShowForLevel();
        }

        Stage.Ensure().SetLobbyHud(false);
        Stage.Ensure().Focus(level.StartWorld(), true);
        // Don't drop a full-screen curtain over the act story card.
        if (string.IsNullOrWhiteSpace(StoryScripts.ForLevel(level)))
            Stage.Ensure().FadeIn();
        if (world != null)
        {
            world.BakeCollision();
            collisionBaked = true;
        }

        SoundPlayer.WarmFootsteps();
        MarkPhysicsCold();
    }

    static void OrientFences(System.Collections.Generic.List<PieceView> fences)
    {
        if (fences == null || fences.Count == 0)
        {
            return;
        }

        var at = new System.Collections.Generic.Dictionary<long, PieceView>(fences.Count);
        for (int i = 0; i < fences.Count; i++)
        {
            var view = fences[i];
            long key = ((long)view.Definition.x << 32) | (uint)view.Definition.y;
            at[key] = view;
        }

        bool Has(int x, int y)
        {
            return at.ContainsKey(((long)x << 32) | (uint)y);
        }

        for (int i = 0; i < fences.Count; i++)
        {
            var view = fences[i];
            int x = view.Definition.x;
            int y = view.Definition.y;
            view.ApplyFenceFacing(Has(x - 1, y), Has(x + 1, y), Has(x, y + 1), Has(x, y - 1));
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

    static bool HasCollisionTile(LevelWorld world, int x, int y)
    {
        if (world == null || world.collision == null)
        {
            return false;
        }

        return world.collision.GetTile(new Vector3Int(x, y, 0)) != null;
    }

    PieceView Spawn(PlacedPiece piece, int interactiveIndex, ArtCatalog catalog)
    {
        var go = new GameObject(piece.kind + " " + piece.x + "," + piece.y);
        go.transform.SetParent(transform, false);
        go.transform.position = level.FootprintCenter(piece);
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

        if (interactive.Exists(view => view.Definition.IsPlate || view.Definition.HasLink))
        {
            pressure = new PressureLinks(interactive.ConvertAll(view => view.Definition),
                i => flow.Pieces[i], flow.ServerSetPiece, i =>
                {
                    var view = interactive[i];
                    if (view.IsPickup)
                        return CanWeighPlate(flow, view);
                    return view.kind != PieceKind.Gate || GateTasksReady(flow, view);
                });
        }

        var sceneName = SceneManager.GetActiveScene().name;
        // The save stores piece states by index. Never apply an older layout's
        // carried flag, positions or task mask to a different set of pieces.
        if (flow.TryConsumeRestore(sceneName, out var save))
        {
            if (save.pieceFlags?.Length == interactive.Count)
            {
                flow.ServerApplyRestore(save, interactive.Count);
                RestorePendingDig(flow);
                SeedPieceGround(flow);
                // Older saves could be carrying an item from a later task.
                for (int i = 0; i < interactive.Count; i++)
                {
                    var view = interactive[i];
                    if (!view.IsPickup || TaskDone(flow, view.taskId))
                        continue;
                    var state = flow.Pieces[i];
                    // Previous boards stored the key draw in Materialized and the carrot as a fixed stall.
                    if (view.Definition.shuffle && (state.flags & (PieceFlags.Working | PieceFlags.Materialized)) == PieceFlags.Materialized)
                    {
                        state.flags = PieceFlags.Working;
                        flow.ServerSetPiece(i, state);
                    }
                    if (!IsCurrent(flow, view) || (view.Definition.startsReal && (state.flags & PieceFlags.Materialized) == 0))
                        ResetPickup(flow, view);
                }
                RefreshScenery(flow);
                RearmHazards(flow, restoring: true);
                // A restored position can be on the entrance side of a previously crossed passage.
                ClearPastMoves(flow);
                UpdatePressure(flow, true);
                RefreshGates(flow);
                ApplyIntroClear(flow, restored: true, save);
                ServerFinishRestore();
                flow.ServerAutosave();
                return;
            }

            if (save.pieceFlags != null && save.pieceFlags.Length > 0)
            {
                HostRoomAutosave.BeginNewRoom(save.displayName + " (new layout)", save.singleplayer);
                Debug.LogWarning("Saved board has changed. Keeping the original save and restarting this act in a new room.");
            }
        }

        flow.ServerResetPieces(interactive.Count);
        SeedPieceGround(flow);
        SeedChoices(flow);
        ApplyIntroClear(flow, restored: false, save: null);

        var present = PartyMember.WithRole(RoleId.Present);
        if (present != null)
        {
            present.ServerPlace(level.StartWorld());
        }

        UpdatePressure(flow, true);
        flow.ServerAutosave();
    }

    void ApplyIntroClear(GameFlow flow, bool restored, RoomSaveData save)
    {
        string storyText = StoryScripts.ForLevel(level);
        if (flow.ServerConsumeSkipIntro() || string.IsNullOrWhiteSpace(storyText))
        {
            flow.IntroClear.Value = true;
            return;
        }

        // Prologue always opens the story unless this is an explicit retry — bad saves
        // were restoring introClear=true and skipping the card entirely.
        if (IsPrologueDay(level))
        {
            flow.IntroClear.Value = false;
            return;
        }

        if (restored && save != null)
            flow.IntroClear.Value = save.introClear;
        else
            flow.IntroClear.Value = false;
    }

    static bool IsPrologueDay(LevelDefinition level)
    {
        if (level == null)
            return false;
        if (!string.IsNullOrEmpty(level.displayName)
            && level.displayName.IndexOf("Prologue", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return level.nextScene == "Day1";
    }

    bool CanWeighPlate(GameFlow flow, PieceView item)
    {
        // Ground deliveries stay at their saved drop position after the task advances.
        // Hidden future pickups and parts absorbed by an assembly have no weight here.
        return TaskDone(flow, item.taskId)
            ? level.HasGroundPlacement(item.taskId)
            : IsCurrent(flow, item);
    }

    void UpdatePressure(GameFlow flow, bool resetCrossings = false)
    {
        if (pressure == null || flow.Pieces.Count != interactive.Count)
            return;
        var present = PartyMember.WithRole(RoleId.Present);
        if (present == null)
            return;
        var pos = present.transform.position;
        var circle = present.GetComponent<CircleCollider2D>();
        if (pressure.Evaluate(pos.x, pos.y, circle != null ? circle.radius : 0.28f, resetCrossings))
            flow.ServerAutosave();
    }

    void SeedChoices(GameFlow flow)
    {
        // One draw per group. A shuffled pickup still needs Future to bring it into the world.
        var choices = new Dictionary<string, List<int>>();
        for (int i = 0; i < interactive.Count; i++)
        {
            var piece = interactive[i].Definition;
            if (piece.kind == PieceKind.LostItem && piece.startsReal)
            {
                var state = flow.Pieces[i];
                state.flags |= PieceFlags.Materialized;
                flow.ServerSetPiece(i, state);
            }
            if ((piece.kind != PieceKind.Interactable && piece.kind != PieceKind.FuturePick)
                || !piece.shuffle || string.IsNullOrEmpty(piece.taskId))
                continue;

            if (!choices.TryGetValue(piece.taskId, out var group))
                choices.Add(piece.taskId, group = new List<int>());
            group.Add(i);
        }

        foreach (var group in choices.Values)
        {
            int index = group[Random.Range(0, group.Count)];
            var state = flow.Pieces[index];
            state.flags |= interactive[index].IsPickup ? PieceFlags.Working : PieceFlags.Materialized;
            flow.ServerSetPiece(index, state);
        }
    }

    void SeedPieceGround(GameFlow flow)
    {
        if (flow == null || !flow.IsServer)
        {
            return;
        }

        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var home = interactive[i].home;
            var state = flow.Pieces[i];
            if (Mathf.Abs(state.x) > 0.0001f || Mathf.Abs(state.y) > 0.0001f)
            {
                // Saved world coordinates describe dropped items. Furniture follows its edited footprint.
                if (interactive[i].IsPickup)
                    interactive[i].home = new Vector3(state.x, state.y, 0f);
                continue;
            }

            state.x = home.x;
            state.y = home.y;
            flow.ServerSetPiece(i, state);
        }
    }

    /// <summary>
    /// After a save load: free Present if they landed in a solid, snap spirits, aim cameras.
    /// </summary>
    public void ServerFinishRestore()
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsServer || level == null)
        {
            return;
        }

        // Soft-lock guard: no story text means we must not keep IntroClear false.
        if (!flow.IntroClear.Value && string.IsNullOrWhiteSpace(StoryScripts.ForLevel(level)))
            flow.IntroClear.Value = true;

        var present = PartyMember.WithRole(RoleId.Present);
        if (present == null)
        {
            return;
        }

        Vector3 safe = FindSafePresentWorld(present.transform.position);
        present.ServerPlace(safe);
        ServerSnapCompanionsTo(safe, present);
        Stage.Ensure().Focus(safe, true);
        MarkPhysicsCold();
    }

    public Vector3 FindSafePresentWorld(Vector3 desired)
    {
        desired.z = 0f;
        if (!CellBlockedForPresent(desired))
        {
            return desired;
        }

        Vector3 start = level.StartWorld();
        if (!CellBlockedForPresent(start))
        {
            return start;
        }

        int ox = Mathf.FloorToInt(desired.x);
        int oy = Mathf.FloorToInt(desired.y);
        for (int radius = 1; radius <= 6; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (Mathf.Abs(dx) != radius && Mathf.Abs(dy) != radius)
                    {
                        continue;
                    }

                    var candidate = level.CellCenter(ox + dx, oy + dy);
                    if (!CellBlockedForPresent(candidate))
                    {
                        return candidate;
                    }
                }
            }
        }

        return start;
    }

    bool CellBlockedForPresent(Vector3 world)
    {
        if (level == null)
        {
            return false;
        }

        int x = Mathf.FloorToInt(world.x);
        int y = Mathf.FloorToInt(world.y);
        if (x < 0 || y < 0 || x >= level.width || y >= level.height)
        {
            return true;
        }

        var worldMap = GetComponent<LevelWorld>();
        if (HasCollisionTile(worldMap, x, y))
        {
            return true;
        }

        var flow = GameFlow.Instance;
        for (int i = 0; i < interactive.Count; i++)
        {
            var view = interactive[i];
            if (!view.CoversWorldCell(x, y))
            {
                continue;
            }

            byte flags = 0;
            if (flow != null && flow.IsSpawned && i < flow.Pieces.Count)
            {
                flags = flow.Pieces[i].flags;
            }

            if (IsSolidForPresent(view, flags))
            {
                return true;
            }
        }

        for (int i = 0; i < level.pieces.Count; i++)
        {
            var piece = level.pieces[i];
            if (piece.collision == 2)
            {
                continue;
            }

            if (piece.collision != 1
                && piece.kind != PieceKind.Wall
                && piece.kind != PieceKind.Fence
                && !PieceLayout.Blocks(piece.kind))
            {
                continue;
            }

            if (piece.Covers(x, y))
            {
                // Interactive solids are handled above with live flags.
                if (PieceRules.IsInteractive(piece.kind))
                {
                    continue;
                }

                return true;
            }
        }

        return false;
    }

    static bool IsSolidForPresent(PieceView view, byte flags)
    {
        if (view == null || !view.gameObject.activeSelf || view.Definition == null)
        {
            return false;
        }

        if (view.Definition.collision == 2)
        {
            return false;
        }

        if (view.Definition.collision == 1)
        {
            return true;
        }

        bool open = PieceRules.PassageOpen(view.kind, flags);
        bool triggered = (flags & PieceFlags.Triggered) != 0;
        switch (view.kind)
        {
            case PieceKind.Fence:
            case PieceKind.Wall:
            case PieceKind.House:
            case PieceKind.Building1:
            case PieceKind.Building2:
                return true;
            case PieceKind.FallenObstacle:
            case PieceKind.FallenPath:
                return !open;
            case PieceKind.FutureFall:
            case PieceKind.Crumble:
                return triggered && !open;
            case PieceKind.ToolTarget:
                return (flags & PieceFlags.Triggered) == 0;
            case PieceKind.Gate:
                return !view.IsGateOpen;
            case PieceKind.Assemble:
                return view.AssemblyBlocks((flags & PieceFlags.Materialized) != 0);
            default:
                return PieceLayout.Blocks(view.kind) || view.Definition.SolidFurniture;
        }
    }

    void ServerSnapCompanionsTo(Vector3 presentWorld, PartyMember present)
    {
        trailCount = 0;
        RecordPresentTrail(presentWorld, 0f);
        CompanionTargets(present, out var pastTarget, out var futureTarget);
        PartyMember.WithRole(RoleId.Past)?.ServerPlace(pastTarget);
        PartyMember.WithRole(RoleId.Future)?.ServerPlace(futureTarget);
    }

    void CompanionTargets(PartyMember present, out Vector3 pastTarget, out Vector3 futureTarget)
    {
        var feel = FeelSettings.Current;
        float body = present.HoldReach();
        float backPad = feel.companionBack > 0.02f ? feel.companionBack : 0.42f;
        float sidePad = feel.companionSpread > 0.02f ? feel.companionSpread : 0.28f;
        pastTarget = TrailFollowPoint(body + backPad + 0.35f, -(body * 0.35f + sidePad));
        futureTarget = TrailFollowPoint(body + backPad * 0.85f + 0.18f, body * 0.32f + sidePad);
    }

    void Update()
    {
        if (!serverOpened)
            TryServerOpen();

        var flow = GameFlow.Instance;
        var nm = NetworkManager.Singleton;
        if (flow == null || !flow.IsSpawned || !built)
        {
            return;
        }

        if (nm != null && nm.IsServer)
        {
            FinishHitFall(flow);
            ServerTick(flow);
        }

        RefreshViews(flow);
        RefreshPastAimVisuals(flow);
        RefreshFutureAimVisuals();
        RefreshOfferHighlights(flow);
        Stage.Ensure().UpdatePastAbilityBars(this, flow);
        var present = PartyMember.WithRole(RoleId.Present);
        if (physicsCold)
            WarmColdPhysics();

        if (present != null)
        {
            var stage = Stage.Ensure();
            stage.Follow(present.transform.position, this, flow);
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
            if (!view.TaskRelevant || !PieceRules.CanPastWind(view.kind, flags))
            {
                continue;
            }

            if ((flags & (PieceFlags.Winding | PieceFlags.Open)) != 0)
            {
                continue;
            }

            float distance = view.AimDistance(world, true);
            if (distance < best)
            {
                best = distance;
                hoveredPastIndex = i;
            }
        }
    }

    /// <summary>Nearest pinged danger Past can aim and hold.</summary>
    public int ResolvePastPingedDangerIndex()
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned || !built)
        {
            return -1;
        }

        var present = PartyMember.WithRole(RoleId.Present);
        Vector3 origin = present != null ? present.transform.position : Vector3.zero;
        float best = float.MaxValue;
        int bestIndex = -1;
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            var flags = flow.Pieces[i].flags;
            if (!view.TaskRelevant || !PieceRules.IsDanger(view.kind))
            {
                continue;
            }

            if (!PieceRules.CanPastWind(view.kind, flags))
            {
                continue;
            }

            if ((flags & (PieceFlags.Winding | PieceFlags.Open)) != 0 && i != serverPastHoldIndex)
            {
                continue;
            }

            float distance = present != null ? view.DistanceTo(origin) : 0f;
            // A fallen wreck is only the no-aim target while Present is beside it.
            if (present != null && distance > 3f)
            {
                continue;
            }

            if (distance < best)
            {
                best = distance;
                bestIndex = i;
            }
        }

        return bestIndex;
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
        bool showPastJuice = SoloPlay.LocalControls(RoleId.Past);
        for (int i = 0; i < interactive.Count; i++)
        {
            bool windable = false;
            bool hovered = false;
            if (showPastJuice && i < flow.Pieces.Count)
            {
                var flags = flow.Pieces[i].flags;
                bool busy = (flags & (PieceFlags.Winding | PieceFlags.Open)) != 0;
                bool focus = i == hoveredPastIndex || i == serverPastHoldIndex;
                windable = interactive[i].TaskRelevant && ((PieceRules.CanPastWind(interactive[i].kind, flags) && !busy) || (busy && focus));
                hovered = focus;
            }

            interactive[i].SetPastAim(windable, hovered);
        }
    }

    /// <summary>Future aims at a restore underfoot (Q). Danger callouts use map ping.</summary>
    public void ClientTickFutureAim()
    {
        hoveredFutureIndex = -1;
        var flow = GameFlow.Instance;
        var stage = Stage.Ensure();
        if (flow == null || !flow.IsSpawned || !built || level == null || !flow.IntroClear.Value || flow.Ended.Value)
        {
            return;
        }

        if (!stage.TryFuturePointerWorld(out var world))
        {
            return;
        }

        float best = FeelSettings.Current.pastAimRadius;
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            var flags = flow.Pieces[i].flags;
            if (!view.TaskRelevant)
                continue;
            if (!PieceRules.CanRestore(view.Definition, flags) || !FutureSitsOn(view))
            {
                continue;
            }

            float distance = view.AimDistance(world, false);
            if (distance < best)
            {
                best = distance;
                hoveredFutureIndex = i;
            }
        }
    }

    public bool FutureCardObscuresPiece(Camera camera, Rect screenRect)
    {
        foreach (var piece in interactive)
            if (piece.OverlapsFutureCard(camera, screenRect))
                return true;
        return false;
    }

    void RefreshFutureAimVisuals()
    {
        bool show = SoloPlay.LocalControls(RoleId.Future);
        int aim = -1;
        if (show)
        {
            ClientTickFutureAim();
            aim = ResolveFutureActionIndex();
        }

        for (int i = 0; i < interactive.Count; i++)
        {
            interactive[i].SetFutureAim(show && i == aim);
        }
    }

    bool CanMove(GameFlow flow)
    {
        return !leaving && flow.RolesLocked.Value && flow.IntroClear.Value && !flow.Ended.Value
            && flow.Story.Value == GameFlow.StoryPhase.None
            && !flow.HasFailed && !flow.InHitRecover && !(SoloPlay.Active && Stage.IsPaused);
    }

    // Sample input in Update, accelerate exactly once per physics step on the authority.
    void FixedUpdate()
    {
        var flow = GameFlow.Instance;
        if (!built || flow == null || !flow.IsSpawned || !flow.IsServer)
            return;
        var present = PartyMember.WithRole(RoleId.Present);
        if (present == null)
            return;
        if (CanMove(flow))
            present.ServerMove(flow.CollapseStart.Value >= 0f);
        else
            present.ServerStop();
    }

    void ServerTick(GameFlow flow)
    {
        if (!CanMove(flow))
        {
            return;
        }

        var present = PartyMember.WithRole(RoleId.Present);
        var past = PartyMember.WithRole(RoleId.Past);
        var future = PartyMember.WithRole(RoleId.Future);
        if (present != null)
        {
            Vector2 moveInput = present.ConsumeInput();
            Vector3 spot = present.transform.position;
            var presentBody = present.GetComponent<Rigidbody2D>();
            Vector2 travel = presentBody != null ? presentBody.linearVelocity : Vector2.zero;
            float presentSpeed = travel.magnitude;
            UpdateFollowHeading(travel, moveInput, Time.deltaTime);
            UpdateCarryHeading(present, travel, moveInput, Time.deltaTime);
            if (trailCount > 0 && Vector2.Distance(presentTrail[trailHead], spot) > 2f)
                ServerSnapCompanionsTo(spot, present);
            else
                RecordPresentTrail(spot, Time.deltaTime);
            float facing = present.FacingX;
            CompanionTargets(present, out var pastTarget, out var futureNatural);
            if (past != null)
            {
                past.ServerFollow(pastTarget, presentSpeed, facing, Time.deltaTime);
            }

            if (future != null)
            {
                Vector2 naturalSlot = (Vector2)futureNatural - (Vector2)spot;
                Vector2 assisted = FutureFollowSlot(flow, spot, naturalSlot, out float driftScale);
                Vector3 futureTarget = new Vector3(spot.x + assisted.x, spot.y + assisted.y, 0f);
                future.ServerFollow(futureTarget, presentSpeed, facing, Time.deltaTime, driftScale);
            }

            RememberFloor(spot);
            TickWindows(flow);
            TickHazards(flow, present.transform.position);
            UpdatePressure(flow);
            TickGoals(flow, present.transform.position);
        }
    }

    void UpdateFollowHeading(Vector2 travel, Vector2 input, float deltaTime)
    {
        Vector2 desired = Vector2.zero;
        if (input.sqrMagnitude > 0.01f)
        {
            desired = input.normalized;
        }
        else if (travel.sqrMagnitude > 0.08f)
        {
            desired = travel.normalized;
        }

        if (desired.sqrMagnitude < 0.01f)
        {
            return;
        }

        // Trails Present's walk so Past/Future stay behind — snappy enough not to feel sticky.
        float rate = 1f - Mathf.Exp(-14f * deltaTime);
        // Normalizing a lerp of exact opposites otherwise locks the group facing backwards.
        followHeading = Vector2.Dot(followHeading, desired) < -0.95f
            ? desired : Vector2.Lerp(followHeading, desired, rate);
        if (followHeading.sqrMagnitude > 0.0001f)
        {
            followHeading.Normalize();
        }
    }

    /// <summary>Hold point tracks move direction immediately so carried props don't lag the bird.</summary>
    void UpdateCarryHeading(PartyMember present, Vector2 travel, Vector2 input, float deltaTime)
    {
        Vector2 desired;
        if (input.sqrMagnitude > 0.01f)
        {
            desired = input.normalized;
        }
        else if (travel.sqrMagnitude > 0.08f)
        {
            desired = travel.normalized;
        }
        else if (carryHeading.sqrMagnitude > 0.01f)
        {
            // Keep last move heading while idle — don't yank toward beak.
            return;
        }
        else
        {
            desired = Vector2.down;
        }

        carryHeading = desired;
    }

    void RecordPresentTrail(Vector3 spot, float deltaTime)
    {
        Vector2 p = spot;
        if (trailCount == 0)
        {
            presentTrail[0] = p;
            trailHead = 0;
            trailCount = 1;
            trailDistAcc = 0f;
            return;
        }

        float step = Vector2.Distance(presentTrail[trailHead], p);
        trailDistAcc += step;
        // Dense enough to curve with Present, sparse enough to stay cheap.
        if (trailDistAcc < 0.06f && step < 0.06f)
        {
            presentTrail[trailHead] = p;
            return;
        }

        trailDistAcc = 0f;
        trailHead = (trailHead + 1) % TrailCapacity;
        presentTrail[trailHead] = p;
        if (trailCount < TrailCapacity)
        {
            trailCount++;
        }
    }

    /// <summary>
    /// Point along Present's recent path, <paramref name="distanceBack"/> world-units behind,
    /// nudged <paramref name="sideOffset"/> left/right of the path tangent.
    /// </summary>
    Vector3 TrailFollowPoint(float distanceBack, float sideOffset)
    {
        Vector2 heading = followHeading.sqrMagnitude > 0.01f ? followHeading.normalized : Vector2.down;
        if (trailCount <= 1)
        {
            Vector2 fallbackSide = new Vector2(heading.y, -heading.x);
            Vector2 fallback = presentTrail[trailHead] - heading * distanceBack + fallbackSide * sideOffset;
            return new Vector3(fallback.x, fallback.y, 0f);
        }

        float left = Mathf.Max(0.05f, distanceBack);
        Vector2 point = presentTrail[trailHead];
        Vector2 tangent = heading;
        for (int i = 0; i < trailCount - 1 && left > 0f; i++)
        {
            int newer = (trailHead - i + TrailCapacity) % TrailCapacity;
            int older = (trailHead - i - 1 + TrailCapacity) % TrailCapacity;
            Vector2 a = presentTrail[newer];
            Vector2 b = presentTrail[older];
            Vector2 seg = b - a;
            float len = seg.magnitude;
            if (len < 0.0001f)
            {
                continue;
            }

            tangent = seg / len;
            if (len >= left)
            {
                point = a + tangent * left;
                left = 0f;
                break;
            }

            point = b;
            left -= len;
        }

        if (left > 0f)
        {
            point -= heading * left;
            tangent = -heading;
        }

        Vector2 side = new Vector2(-tangent.y, tangent.x);
        point += side * sideOffset;
        return new Vector3(point.x, point.y, 0f);
    }

    void TickWindows(GameFlow flow)
    {
        float now = (float)flow.ServerNow;
        if (rearmHazardsAt >= 0f && now >= rearmHazardsAt)
        {
            rearmHazardsAt = -1f;
            RearmHazards(flow);
        }

        bool holdLive = serverPastHoldIndex >= 0 && now - serverPastHoldSeenAt < 0.28f;

        // A dropped release packet must not permanently lock Past out.
        if (serverPastHoldNeedsRelease && now - serverPastHoldSeenAt > 0.35f)
            serverPastHoldNeedsRelease = false;

        if (serverPastHoldIndex >= 0 && !holdLive)
        {
            ServerClearPastHold(flow);
        }

        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var state = flow.Pieces[i];
            bool heldHere = holdLive && i == serverPastHoldIndex;
            // Sticky player pings use until <= 0. Timed warns (Past release flash) expire.
            // Sticky pings use until <= 0. A positive until is only the brief flash after a hold.
            // Never expire that while Past is still winding or holding — until is the window clock then.
            if ((state.flags & PieceFlags.Warned) != 0
                && (state.flags & (PieceFlags.Winding | PieceFlags.Open)) == 0
                && state.until > 0f && now >= state.until)
            {
                state.flags &= PieceFlags.Kept;
                state.until = 0f;
                flow.ServerSetPiece(i, state);
                continue;
            }

            if ((state.flags & PieceFlags.Winding) != 0)
            {
                if (!heldHere)
                {
                    ServerClearPieceAbility(flow, i);
                    continue;
                }

                if (now >= state.until)
                {
                    byte warned = (byte)(state.flags & PieceFlags.Warned);
                    // Do not set Moved yet — Present must pass through the gap first.
                    state.flags = (byte)((state.flags & PieceFlags.Kept) | PieceFlags.Open | warned);
                    state.until = now + Mathf.Max(0.05f, level.openWindow);
                    flow.ServerSetPiece(i, state);
                    pastOpenEntered.Remove(i);
                }
            }
            else if ((state.flags & PieceFlags.Open) != 0)
            {
                if (PieceRules.IsPassage(interactive[i].kind, state.flags)
                    && (state.flags & PieceFlags.Moved) == 0)
                {
                    var present = PartyMember.WithRole(RoleId.Present);
                    if (PresentOverlapsPassage(interactive[i], present))
                        pastOpenEntered.Add(i);
                    else if (pastOpenEntered.Remove(i))
                    {
                        state.flags |= PieceFlags.Moved;
                        flow.ServerSetPiece(i, state);
                    }
                }

                // Must keep holding, and open only lasts for openWindow.
                if (!heldHere || now >= state.until)
                {
                    if (state.until > 0f && now >= state.until)
                    {
                        serverPastHoldNeedsRelease = true;
                    }

                    ServerClearPieceAbility(flow, i);
                }
            }
        }
    }

    static bool PresentOverlapsPassage(PieceView wreck, PartyMember present)
    {
        if (wreck == null || present == null)
            return false;
        // Use the physics pose rather than the interpolated sprite position at the closing edge.
        var circle = present.GetComponent<CircleCollider2D>();
        Vector2 center = present.PhysicsPosition;
        if (circle != null)
            center += (Vector2)circle.transform.TransformVector(circle.offset);
        Vector2 d = center - (Vector2)wreck.home;
        float dx = Mathf.Max(0f, Mathf.Abs(d.x) - wreck.Definition.UsedSpanX() * 0.46f);
        float dy = Mathf.Max(0f, Mathf.Abs(d.y) - wreck.Definition.UsedSpanY() * 0.46f);
        float radius = circle != null ? circle.radius * Mathf.Max(Mathf.Abs(circle.transform.lossyScale.x),
            Mathf.Abs(circle.transform.lossyScale.y)) : 0.28f;
        radius += Physics2D.defaultContactOffset;
        return dx * dx + dy * dy < radius * radius;
    }

    void ServerClearPieceAbility(GameFlow flow, int index, bool restarting = false)
    {
        if (flow == null || index < 0 || index >= flow.Pieces.Count)
        {
            return;
        }

        var state = flow.Pieces[index];
        if ((state.flags & (PieceFlags.Winding | PieceFlags.Open | PieceFlags.Warned)) == 0)
            return;

        var kind = interactive[index].kind;
        bool passage = (state.flags & PieceFlags.Open) != 0 && PieceRules.IsPassage(kind, state.flags);
        if (!restarting && passage && !flow.HasFailed
            && PresentOverlapsPassage(interactive[index], PartyMember.WithRole(RoleId.Present)))
        {
            // Past is free to aim again. Open with no timer lasts only until Present clears the footprint.
            pastOpenEntered.Add(index);
            if (serverPastHoldIndex == index)
                serverPastHoldIndex = -1;
            if (state.until != 0f)
            {
                state.until = 0f;
                flow.ServerSetPiece(index, state);
            }
            return;
        }
        if (pastOpenEntered.Remove(index) && passage && !restarting)
            state.flags |= PieceFlags.Moved;
        state.flags &= PieceFlags.Kept;
        state.until = 0f;
        // A ping that is still on this danger stays. Otherwise the mark only flashes, then Past cannot hold it again.
        if (!restarting && PieceRules.IsDanger(kind) && (state.flags & PieceFlags.Triggered) == 0)
        {
            state.flags |= PieceFlags.Warned;
            state.until = PingStillOn(index) ? 0f : (float)flow.ServerNow + 1.25f;
        }
        flow.ServerSetPiece(index, state);
        if (serverPastHoldIndex == index)
            serverPastHoldIndex = -1;
    }

    bool StableFloor(Vector3 center)
    {
        int x = Mathf.FloorToInt(center.x);
        int y = Mathf.FloorToInt(center.y);
        foreach (var piece in interactive)
        {
            if ((PieceRules.IsDanger(piece.kind) || piece.kind == PieceKind.FallenPath
                || piece.kind == PieceKind.FallenObstacle) && piece.CoversWorldCell(x, y))
                return false;
        }
        return !CellBlockedForPresent(center);
    }

    void RememberFloor(Vector3 position)
    {
        var cell = level.CellCenter(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));
        if (lastCheckedCell == cell)
            return;
        lastCheckedCell = cell;
        if (StableFloor(cell))
            lastSafeFloor = cell;
    }


    public void ServerRestartEscape(GameFlow flow)
    {
        serverPastHoldIndex = -1;
        serverPastHoldNeedsRelease = false;
        var present = PartyMember.WithRole(RoleId.Present);
        if (present == null)
            return;
        var safe = level.EscapeSafeWorld();
        present.ServerPlace(safe);
        followHeading = Vector2.down;
        ServerSnapCompanionsTo(safe, present);
        RememberFloor(safe);
        Stage.Ensure().Focus(safe, true);
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
            ServerClearPieceAbility(flow, i, restarting: true);
        RearmHazards(flow);
        ClearPastMoves(flow);
        UpdatePressure(flow, true);
        WarmForPlay();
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
        float radius = FeelSettings.Current.hazardRadius;
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            if (!PieceRules.IsDanger(view.kind))
            {
                continue;
            }

            var state = flow.Pieces[i];
            if ((state.flags & (PieceFlags.Triggered | PieceFlags.Open)) != 0)
                continue;

            // Footprint distance — home-center only missed Present on the cell edge.
            if (view.DistanceTo(present) < radius)
            {
                SpringHazard(flow, i);
                return;
            }
        }
    }

    void ResetPickup(GameFlow flow, PieceView view)
    {
        var spawn = level.FootprintCenter(view.Definition);
        view.home = spawn;
        flow.ServerSetPiece(view.interactiveIndex, new PieceSync
        {
            flags = view.Definition.startsReal ? PieceFlags.Materialized
                : (byte)(flow.Pieces[view.interactiveIndex].flags & PieceFlags.Working),
            x = spawn.x, y = spawn.y
        });
    }

    void FinishHitFall(GameFlow flow)
    {
        if (flow.HitFallStart.Value < 0d || flow.ServerNow < flow.HitFallStart.Value + GameFlow.HitFallSeconds)
            return;

        flow.HitFallStart.Value = -1d;
        if (flow.CollapseStart.Value >= 0f)
            flow.ServerFail(FailKind.Collapse);
        else
            RestartCurrentTask(flow);
    }

    void RestartCurrentTask(GameFlow flow)
    {
        flow.HitStunStart.Value = flow.ServerNow;
        serverPastHoldNeedsRelease = serverPastHoldIndex >= 0;
        serverPastHoldIndex = -1;
        serverPastHoldSeenAt = (float)flow.ServerNow;
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            var state = flow.Pieces[i];
            if ((view.IsPickup || view.kind == PieceKind.Shard) && IsCurrent(flow, view))
            {
                ResetPickup(flow, view);
            }
            else if ((state.flags & (PieceFlags.Open | PieceFlags.Winding | PieceFlags.Warned)) != 0)
            {
                state.flags &= PieceFlags.Kept;
                state.until = 0f;
                flow.ServerSetPiece(i, state);
            }
        }
        var present = PartyMember.WithRole(RoleId.Present);
        var start = level.StartWorld();
        if (present != null)
        {
            present.ServerPlace(start);
            followHeading = Vector2.up;
            ServerSnapCompanionsTo(start, present);
            RememberFloor(start);
            Stage.Ensure().Focus(start, true);
        }

        // The rubble has already faded. Clear it before the player can see it pop back.
        RearmHazards(flow);
        ClearPastMoves(flow);
        UpdatePressure(flow, true);
        MarkPhysicsCold();
        flow.ServerAutosave();
    }

    void MarkPhysicsCold()
    {
        physicsCold = true;
    }

    /// <summary>Run the first-step warmup now, before the next physics step can move Present.</summary>
    public void WarmForPlay()
    {
        physicsCold = true;
        WarmColdPhysics();
        Stage.Current?.SetLobbyHud(false);
    }

    // Contacts, tile shapes, and wing-flap audio are built the first time Present
    // actually moves. Do that work while the curtain or the hit wash is up.
    void WarmColdPhysics()
    {
        var nm = NetworkManager.Singleton;
        bool server = nm != null && nm.IsServer;
        var present = PartyMember.WithRole(RoleId.Present);
        if (server && (present == null || !present.HasDynamicBody))
        {
            Stage.Current?.WarmPointer();
            return;
        }

        physicsCold = false;
        if (!collisionBaked && world != null)
        {
            world.BakeCollision();
            collisionBaked = true;
        }

        SoundPlayer.WarmFootsteps();
        Stage.Current?.WarmPointer();
        if (!server)
            return;

        Vector2 pin = present.PhysicsPosition;
        present.WarmupSweep();
        StepPhysics();
        present.PinPhysics(pin);
        StepPhysics();
    }

    static void StepPhysics()
    {
        var mode = Physics2D.simulationMode;
        if (mode == SimulationMode2D.Script)
        {
            Physics2D.Simulate(Time.fixedDeltaTime);
            return;
        }

        Physics2D.simulationMode = SimulationMode2D.Script;
        try
        {
            Physics2D.Simulate(Time.fixedDeltaTime);
        }
        finally
        {
            Physics2D.simulationMode = mode;
        }
    }

    void ClearPastMoves(GameFlow flow)
    {
        pastOpenEntered.Clear();
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var state = flow.Pieces[i];
            if ((state.flags & PieceFlags.Moved) == 0)
                continue;
            state.flags = (byte)(state.flags & ~PieceFlags.Moved);
            state.until = 0f;
            flow.ServerSetPiece(i, state);
        }
    }

    void RearmHazards(GameFlow flow, bool restoring = false)
    {
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            if (!PieceRules.IsDanger(interactive[i].kind))
                continue;
            var state = flow.Pieces[i];
            // A saved counterweight must still be down on resume. A solved exit stays solved.
            if (pressure != null && ((interactive[i].Definition.HasLink && (state.flags & PieceFlags.LinkLockedOpen) != 0)
                || (restoring && (interactive[i].Definition.HasLink || pressure.UsesWreck(i)))))
                continue;
            if ((state.flags & (PieceFlags.Triggered | PieceFlags.Open | PieceFlags.Winding | PieceFlags.Warned)) == 0)
                continue;
            state.flags = 0;
            state.until = 0f;
            flow.ServerSetPiece(i, state);
        }
    }

    void TickGoals(GameFlow flow, Vector3 present)
    {
        if (flow.CollapseStart.Value < 0f && AllTasks(flow) && !leaving)
        {
            if (level.collapseOnComplete)
            {
                // Prologue explains the escape on a card, then the clock starts.
                if (level.teachControls && !escapeReleased)
                {
                    flow.ServerSetStory(GameFlow.StoryPhase.EscapeBriefing);
                    return;
                }

                flow.CollapseStart.Value = (float)flow.ServerNow;
                flow.ServerAutosave();
            }
            else
            {
                leaving = true;
                flow.ServerLoad(level.nextScene);
            }
        }

        if (flow.CollapseStart.Value < 0f || flow.Ended.Value || flow.HasFailed)
        {
            return;
        }

        float front = CollapseFront(flow);
        if (present.y > front)
        {
            flow.ServerFail(FailKind.Collapse);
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
                leaving = true;
                if (!string.IsNullOrWhiteSpace(StoryScripts.EndingForLevel(level))
                    && !string.IsNullOrEmpty(level.nextScene))
                {
                    flow.ServerSetStory(GameFlow.StoryPhase.ActEnding);
                }
                else if (!string.IsNullOrEmpty(level.nextScene))
                {
                    flow.ServerLoad(level.nextScene);
                }
                else
                {
                    flow.Ended.Value = true;
                    flow.ServerSetStory(GameFlow.StoryPhase.Epilogue);
                    HostRoomAutosave.Clear();
                }

                return;
            }
        }
    }

    public void ReleaseTaughtEscape()
    {
        escapeReleased = true;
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

    PieceView PresentTarget(GameFlow flow, PartyMember present, int carried)
    {
        return Nearest(present.transform.position, p => PresentCanOffer(flow, p, carried));
    }

    string Rejection(GameFlow flow, PieceView target, int carried)
    {
        if (target == null)
            return "";
        if (carried >= 0)
        {
            if (target.kind == PieceKind.ItemSocket)
            {
                if (!PieceRules.NeedsAllDone(target.needs, id => TaskDone(flow, id)))
                    return target.clueLabel + " isn't ready yet.";
                if (target.taskId != interactive[carried].taskId)
                    return "That doesn't fit here.";
            }
            if (target.kind == PieceKind.ToolTarget && (string.IsNullOrEmpty(target.taskId) || target.fragile))
                return "Nothing buried here.";
            return "";
        }
        if (target.kind == PieceKind.Speaker && (flow.Pieces[target.interactiveIndex].flags & PieceFlags.Open) == 0)
            return "Past needs to wind the music box.";
        if (target.Definition.shuffle && !target.IsPickup)
            return (flow.Pieces[target.interactiveIndex].flags & PieceFlags.Materialized) == 0
                ? "This one won't work." : "";
        return !target.IsPickup && target.fragile ? "It's broken." : "";
    }

    // Only Present sees feedback for a failed attempt. Never preview the answer on hover.
    public void NoteLocalInteraction()
    {
        var flow = GameFlow.Instance;
        var present = PartyMember.WithRole(RoleId.Present);
        if (!AllowsControl || present == null)
            return;
        int carried = FindCarried(flow);
        var target = PresentTarget(flow, present, carried);
        string reason = Rejection(flow, target, carried);
        if (string.IsNullOrEmpty(reason) && carried >= 0 && target == null)
        {
            var item = interactive[carried];
            var drop = DropPoint(present, item);
            if (ForeignDropSpot(item.taskId, drop) != null)
                reason = "That doesn't sit here.";
            else if (DropMissedNearby(item.taskId, drop))
                reason = "Closer to where it stood.";
            if (!string.IsNullOrEmpty(reason))
            {
                Notify(reason, 1.65f);
                SoundPlayer.PlayWrong();
                return;
            }
        }
        if (string.IsNullOrEmpty(reason))
        {
            noticeUntil = 0f;
            return;
        }
        Notify(reason + (carried < 0 ? "" : " Still carrying " + interactive[carried].clueLabel + "."), 1.65f);
        SoundPlayer.PlayWrong();
    }

    void Notify(string message, float seconds = 2.4f)
    {
        notice = message;
        noticeUntil = Time.unscaledTime + seconds;
    }

    public void ServerInteract()
    {
        var flow = GameFlow.Instance;
        var present = PartyMember.WithRole(RoleId.Present);
        if (flow == null || !flow.IsServer || !AllowsControl || present == null || flow.CollapseStart.Value >= 0f)
            return;

        int carried = FindCarried(flow);
        var target = PresentTarget(flow, present, carried);
        if (target == null)
        {
            if (carried >= 0)
            {
                var item = interactive[carried];
                var world = DropPoint(present, item);
                var spot = DropSpotHit(item.taskId, world);
                if (spot != null)
                    world = level.FootprintCenter(spot.Definition);
                DropCarried(flow, carried, world);
                if (spot != null)
                    CompleteTask(flow, item.taskId);
                UpdatePressure(flow);
            }
            return;
        }

        if (!string.IsNullOrEmpty(Rejection(flow, target, carried)))
        {
            return;
        }
        if (carried < 0 && target.IsPickup)
        {
            // Keep the tool recoverable until a successful dig completes both tasks.
            SetCarried(flow, target.interactiveIndex, true);
            return;
        }

        if (carried >= 0)
        {
            var item = interactive[carried];
            if (target.Definition.IsPlate)
            {
                var world = PlateDropPoint(target, present.transform.position);
                var spot = DropSpotHit(item.taskId, world);
                if (spot != null)
                    world = level.FootprintCenter(spot.Definition);
                DropCarried(flow, carried, world);
                if (spot != null)
                    CompleteTask(flow, item.taskId);
                UpdatePressure(flow);
                return;
            }
            DropCarried(flow, carried, target.home, true);
            if (target.kind == PieceKind.ToolTarget)
            {
                var state = flow.Pieces[target.interactiveIndex];
                state.flags |= PieceFlags.Triggered;
                flow.ServerSetPiece(target.interactiveIndex, state);
                CompleteTask(flow, target.taskId);
            }
            CompleteTask(flow, item.taskId);
        }
        else
        {
            if (target.kind == PieceKind.Speaker)
                ServerClearPieceAbility(flow, target.interactiveIndex);
            if (target.kind == PieceKind.Assemble && TryPackTaskId(flow, target, out string packId))
                CompleteTask(flow, packId);
            else
                CompleteTask(flow, target.taskId);
        }
        RefreshGates(flow);
    }

    float DangerReveal => Mathf.Max(1f, FeelSettings.Current.dangerRevealRadius);
    float DangerHide => Mathf.Max(DangerReveal, FeelSettings.Current.dangerHideRadius);

    public void ServerMaterialize(int pieceIndex)
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsServer || !AllowsControl || pieceIndex < 0
            || pieceIndex >= interactive.Count || pieceIndex >= flow.Pieces.Count)
            return;

        var view = interactive[pieceIndex];
        var state = flow.Pieces[pieceIndex];
        if (!IsCurrent(flow, view))
            return;

        if (flow.CollapseStart.Value >= 0f || !PieceRules.CanRestore(view.Definition, state.flags)
            || !FutureSitsOn(view) || (view.kind == PieceKind.Shard
                && !PieceRules.NeedsAllDone(view.needs, id => TaskDone(flow, id))))
            return;

        state.flags = (byte)((state.flags & PieceFlags.Kept) | PieceFlags.Materialized);
        state.until = 0f;
        state.x = view.home.x;
        state.y = view.home.y;
        flow.ServerSetPiece(pieceIndex, state);
        if (serverPastHoldIndex == pieceIndex)
        {
            serverPastHoldIndex = -1;
            serverPastHoldNeedsRelease = true;
        }

        flow.ServerAutosave();
    }

    bool FutureSitsOn(PieceView view)
    {
        var future = PartyMember.WithRole(RoleId.Future);
        if (future == null || view == null)
        {
            return false;
        }

        return view.DistanceTo(future.transform.position) <= FeelSettings.Current.futureSitRadius;
    }

    Vector2 FutureFollowSlot(GameFlow flow, Vector3 present, Vector2 naturalSlot, out float driftScale)
    {
        driftScale = 1f;
        if (flow == null)
        {
            return naturalSlot;
        }

        var feel = FeelSettings.Current;
        Vector2 natural = (Vector2)present + naturalSlot;
        float assist = Mathf.Max(feel.futureSitRadius + 0.05f, feel.futureAssistRadius);
        if (!TryNearestFutureSit(flow, natural, assist, out Vector2 target, out float dist))
        {
            return naturalSlot;
        }

        // Only quiet the wander / nudge a little once already almost on the spot.
        float t = 1f - Mathf.InverseLerp(feel.futureSitRadius * 0.85f, assist, dist);
        t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        if (t <= 0.001f)
        {
            return naturalSlot;
        }

        float pull = t * Mathf.Clamp01(feel.futureAssistStrength);
        driftScale = Mathf.Lerp(1f, 0.35f, t);
        Vector2 assisted = Vector2.Lerp(natural, target, pull) - (Vector2)present;

        // Never let sit-assist drag Future farther from Present than the normal follow slot.
        float maxLen = Mathf.Max(0.5f, naturalSlot.magnitude);
        if (assisted.sqrMagnitude > maxLen * maxLen)
        {
            assisted = assisted.normalized * maxLen;
        }

        return assisted;
    }

    bool TryNearestFutureSit(GameFlow flow, Vector2 from, float maxDist, out Vector2 center, out float dist)
    {
        center = default;
        dist = maxDist;
        bool found = false;
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            var flags = flow.Pieces[i].flags;
            if (!view.TaskRelevant || !PieceRules.CanRestore(view.Definition, flags))
            {
                continue;
            }

            float d = view.DistanceTo(from);
            if (d >= dist)
            {
                continue;
            }

            dist = d;
            center = view.home;
            found = true;
        }

        return found;
    }

    int FindCarried(GameFlow flow)
    {
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            if ((interactive[i].kind == PieceKind.LostItem || interactive[i].kind == PieceKind.FuturePick)
                && (flow.Pieces[i].flags & PieceFlags.Carried) != 0)
            {
                return i;
            }
        }

        return -1;
    }

    void SetCarried(GameFlow flow, int index, bool carried)
    {
        if (index < 0 || index >= flow.Pieces.Count)
        {
            return;
        }

        var state = flow.Pieces[index];
        state.flags = carried
            ? (byte)(state.flags | PieceFlags.Carried)
            : (byte)(state.flags & ~PieceFlags.Carried);
        flow.ServerSetPiece(index, state);
        flow.ServerAutosave();
    }

    bool ClearForDrop(Vector3 point, PieceView item)
    {
        foreach (var other in interactive)
            if (other != item && other.gameObject.activeSelf && other.OverlapsDrop(point, item))
                return false;
        return StableFloor(point);
    }

    Vector3 PlateDropPoint(PieceView plate, Vector3 position)
    {
        // Keep weights on the nearest tile of a large plate, within pickup range.
        var p = plate.Definition;
        int x = Mathf.Clamp(Mathf.FloorToInt(position.x), p.x, p.x + p.UsedSpanX() - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt(position.y), p.y, p.y + p.UsedSpanY() - 1);
        return level.CellCenter(x, y);
    }

    Vector3 DropPoint(PartyMember present, PieceView item)
    {
        // Prefer the beak, then the nearest clear floor within immediate pickup range.
        Vector3 origin = present.transform.position;
        Vector3 world = origin + CarryOffset(present, lifted: false);
        world.z = 0f;
        if (ClearForDrop(world, item))
            return world;
        Vector3 best = StableFloor(world) ? world : StableFloor(origin) ? origin : lastSafeFloor ?? level.StartWorld();
        float distance = float.PositiveInfinity;
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            var cell = level.CellCenter(Mathf.FloorToInt(origin.x) + x, Mathf.FloorToInt(origin.y) + y);
            float d = Vector2.Distance(cell, world);
            if (d >= distance || Vector2.Distance(cell, origin) >= FeelSettings.Current.interactRadius
                || !ClearForDrop(cell, item))
                continue;
            best = cell;
            distance = d;
        }
        return best;
    }

    void DropCarried(GameFlow flow, int index, Vector3 world, bool delivered = false)
    {
        if (index < 0 || index >= flow.Pieces.Count || index >= interactive.Count)
        {
            return;
        }

        world.z = 0f;
        var state = flow.Pieces[index];
        state.flags = (byte)(state.flags & ~PieceFlags.Carried);
        state.x = world.x;
        state.y = world.y;
        flow.ServerSetPiece(index, state);
        // A delivery animates to its fitted pose once the task mask reaches each client.
        if (!delivered)
        {
            interactive[index].home = world;
            interactive[index].DropTo(world);
            flow.ServerAutosave();
        }
    }

    public bool Carrying(GameFlow flow) => FindCarried(flow) >= 0;

    // The first unfinished task leads. Other unfinished tasks in its wave are live too.
    bool IsCurrent(GameFlow flow, PieceView view)
    {
        string id = view.Definition.duringTask;
        if (string.IsNullOrEmpty(id) && view.kind == PieceKind.PictureSpot)
            id = view.Definition.placeTask;
        if (string.IsNullOrEmpty(id))
            id = view.taskId;
        if (string.IsNullOrEmpty(id))
            return !view.fragile && (!view.IsPickup || !view.Definition.shuffle);
        return TaskLive(flow, id);
    }

    bool TaskLive(GameFlow flow, string id)
    {
        int index = level.TaskIndex(id);
        if (index < 0 || TaskDone(flow, id))
            return false;
        int current = level.CurrentTaskIndex(flow.TasksDone.Value);
        if (current < 0)
            return false;
        if (current == index)
            return true;
        int wave = level.tasks[current].wave;
        return wave > 0 && level.tasks[index].wave == wave;
    }

    public int CarriedTaskIndex(GameFlow flow)
    {
        int carried = FindCarried(flow);
        if (carried < 0 || level == null)
            return -1;
        return level.TaskIndex(interactive[carried].taskId);
    }

    void RestorePendingDig(GameFlow flow)
    {
        // Old saves credited the shovel on pickup. Reopen it only while its dig is pending.
        int shovel = level.TaskIndex("shovel");
        int current = level.CurrentTaskIndex(flow.TasksDone.Value);
        if (shovel < 0 || current <= shovel || !TaskDone(flow, "shovel"))
            return;

        foreach (var target in interactive)
        {
            if (target.kind == PieceKind.ToolTarget && target.taskId == level.tasks[current].id
                && PieceRules.NeedsListHas(target.needs, "shovel"))
            {
                flow.TasksDone.Value &= ~(1UL << shovel);
                return;
            }
        }
    }

    bool TaskDone(GameFlow flow, string taskId)
    {
        return level.TaskDone(flow.TasksDone.Value, taskId);
    }

    bool CanTrySocket(GameFlow flow, PieceView socket, PieceView item)
    {
        if (!SocketAccepts(flow, socket, item) || ItemNeedsDropSpot(item))
            return false;

        // A locked socket still accepts an attempt so E cannot drop the item by accident.
        return true;
    }

    bool CanPlacePart(GameFlow flow, PieceView target, PieceView item)
    {
        // A part with a dedicated socket must go there, even when the object
        // it helps finish (such as the dining table) is within reach.
        // An object with a ground place is set by putting it down there.
        return AssemblyAccepts(flow, target, item) && !ItemNeedsDropSpot(item);
    }

    bool AssemblyAccepts(GameFlow flow, PieceView target, PieceView item)
    {
        return target.kind == PieceKind.Assemble && !string.IsNullOrEmpty(item.taskId)
            && !sockets.ContainsKey(item.taskId) && PieceRules.NeedsListHas(target.needs, item.taskId)
            && !TaskDone(flow, item.taskId)
            && !level.IsBuried(target.Definition, flow.TasksDone.Value);
    }

    // Day 1: dig first, then Present packs the snowman base before dressing it.
    bool TryPackTaskId(GameFlow flow, PieceView view, out string packId)
    {
        packId = null;
        if (view == null || view.kind != PieceKind.Assemble || view.look != PieceKind.SnowmanBroken
            || string.IsNullOrEmpty(view.needs))
            return false;
        if (level.TaskIndex("snow") >= 0 && !TaskDone(flow, "snow"))
            return false;

        int comma = view.needs.IndexOf(',');
        packId = (comma < 0 ? view.needs : view.needs.Substring(0, comma)).Trim();
        return !string.IsNullOrEmpty(packId) && !TaskDone(flow, packId);
    }

    bool SocketAccepts(GameFlow flow, PieceView socket, PieceView item)
    {
        if (socket.kind != PieceKind.ItemSocket || string.IsNullOrEmpty(socket.taskId)
            || TaskDone(flow, socket.taskId))
            return false;

        string group = socket.Definition.choiceGroup;
        return socket.taskId == item.taskId
            || (!string.IsNullOrEmpty(group) && group == item.Definition.choiceGroup);
    }

    bool ItemNeedsDropSpot(PieceView item)
    {
        return item != null && FirstDropSpot(item.taskId) != null;
    }

    PieceView FirstDropSpot(string taskId)
    {
        if (string.IsNullOrEmpty(taskId))
            return null;
        for (int i = 0; i < interactive.Count; i++)
        {
            var spot = interactive[i];
            if (spot.gameObject.activeInHierarchy && spot.Definition.IsDropSpot
                && spot.Definition.PlaceObjectId == taskId)
                return spot;
        }
        return null;
    }

    // The put-down landed inside a ring assigned to this object.
    PieceView DropSpotHit(string taskId, Vector3 point)
    {
        PieceView best = null;
        float bestDistance = float.MaxValue;
        if (string.IsNullOrEmpty(taskId))
            return null;
        for (int i = 0; i < interactive.Count; i++)
        {
            var spot = interactive[i];
            if (!spot.gameObject.activeInHierarchy || !spot.Definition.IsDropSpot
                || spot.Definition.PlaceObjectId != taskId)
                continue;
            float distance = spot.DistanceTo(point);
            if (distance <= spot.Definition.placeRadius && distance < bestDistance)
            {
                bestDistance = distance;
                best = spot;
            }
        }
        return best;
    }

    PieceView ForeignDropSpot(string taskId, Vector3 point)
    {
        if (FirstDropSpot(taskId) == null)
            return null;
        PieceView best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < interactive.Count; i++)
        {
            var spot = interactive[i];
            if (!spot.gameObject.activeInHierarchy || !spot.Definition.IsDropSpot
                || spot.Definition.PlaceObjectId == taskId)
                continue;
            float distance = spot.DistanceTo(point);
            if (distance <= spot.Definition.placeRadius && distance < bestDistance)
            {
                bestDistance = distance;
                best = spot;
            }
        }
        return best;
    }

    bool DropMissedNearby(string taskId, Vector3 point)
    {
        if (DropSpotHit(taskId, point) != null || FirstDropSpot(taskId) == null)
            return false;
        for (int i = 0; i < interactive.Count; i++)
        {
            var spot = interactive[i];
            if (!spot.gameObject.activeInHierarchy || !spot.Definition.IsDropSpot
                || spot.Definition.PlaceObjectId != taskId)
                continue;
            if (spot.DistanceTo(point) <= spot.Definition.placeRadius + 1f)
                return true;
        }
        return false;
    }

    void CompleteTask(GameFlow flow, string taskId)
    {
        int task = level.TaskIndex(taskId);
        if (task < 0 || (flow.TasksDone.Value & (1UL << task)) != 0)
        {
            return;
        }

        flow.TasksDone.Value |= 1UL << task;
        // Socket deliveries, direct parts and living-world actions can all be last.
        foreach (var target in interactive)
            if (target.kind == PieceKind.Assemble && PieceRules.NeedsListHas(target.needs, taskId))
                TryFinishAssemble(flow, target);
        flow.ServerAutosave();
    }

    PieceView Nearest(Vector3 present, System.Predicate<PieceView> match)
    {
        PieceView best = null;
        float bestDistance = FeelSettings.Current.interactRadius;
        for (int i = 0; i < interactive.Count; i++)
        {
            var view = interactive[i];
            if (!match(view))
            {
                continue;
            }

            float distance = view.DistanceTo(present);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = view;
            }
        }

        return best;
    }


    void TryFinishAssemble(GameFlow flow, PieceView assemble)
    {
        if (assemble == null || !PieceRules.NeedsAllDone(assemble.needs, id => TaskDone(flow, id)))
        {
            return;
        }

        int index = assemble.interactiveIndex;
        if (index >= 0 && index < flow.Pieces.Count)
        {
            var state = flow.Pieces[index];
            state.flags = (byte)(state.flags | PieceFlags.Materialized);
            flow.ServerSetPiece(index, state);
        }

        if (!string.IsNullOrEmpty(assemble.taskId))
        {
            CompleteTask(flow, assemble.taskId);
        }
    }

    bool GateTasksReady(GameFlow flow, PieceView view)
    {
        return (string.IsNullOrEmpty(view.taskId) || TaskDone(flow, view.taskId))
            && PieceRules.NeedsAllDone(view.needs, id => TaskDone(flow, id));
    }

    void RefreshGates(GameFlow flow)
    {
        for (int i = 0; i < interactive.Count; i++)
        {
            var view = interactive[i];
            if (view.kind != PieceKind.Gate)
            {
                continue;
            }

            bool open = view.Definition.HasLink
                ? i < flow.Pieces.Count && (flow.Pieces[i].flags & PieceFlags.LinkOpen) != 0
                : GateTasksReady(flow, view);
            if (open != view.IsGateOpen)
            {
                var cell = view.Definition;
                bool pairedOnRight = HasPiece(cell.x + 1, cell.y, PieceKind.Gate);
                view.SetGateOpen(open, pairedOnRight);
            }
        }
    }

    /// <summary>
    /// Soft pulse on every piece Present can use right now while in range.
    /// Same look for all offers — does not mark which object solves the puzzle.
    /// </summary>
    void RefreshOfferHighlights(GameFlow flow)
    {
        var present = PartyMember.WithRole(RoleId.Present);
        bool show = present != null
            && SoloPlay.LocalControls(RoleId.Present)
            && flow != null
            && flow.IntroClear.Value
            && !flow.Ended.Value && !flow.HasFailed && flow.CollapseStart.Value < 0f;

        int carried = show ? FindCarried(flow) : -1;
        Vector3 pos = present != null ? present.transform.position : Vector3.zero;
        float radius = FeelSettings.Current.interactRadius;

        for (int i = 0; i < interactive.Count; i++)
        {
            bool offer = false;
            if (show && interactive[i].DistanceTo(pos) <= radius)
            {
                offer = PresentCanOffer(flow, interactive[i], carried);
            }

            interactive[i].SetOfferHighlight(offer);
        }
    }

    bool PresentCanOffer(GameFlow flow, PieceView view, int carried)
    {
        if (view == null || !view.gameObject.activeSelf || flow == null
            || view.interactiveIndex < 0 || view.interactiveIndex >= flow.Pieces.Count)
        {
            return false;
        }

        byte flags = flow.Pieces[view.interactiveIndex].flags;
        if (carried >= 0)
        {
            var item = interactive[carried];
            // A matching landmark can turn a plate drop into a permanent delivery.
            if (view.Definition.IsPlate)
            {
                var present = PartyMember.WithRole(RoleId.Present);
                if (present == null || (view.Definition.plateWeights & PlateWeight.LooseItems) == 0)
                    return false;
                // Landmark drop rings win over a bare plate press for objects that have a place clue.
                if (ItemNeedsDropSpot(item)
                    && DropSpotHit(item.taskId, PlateDropPoint(view, present.transform.position)) == null)
                    return false;
                var pos = present.transform.position;
                var point = PlateDropPoint(view, pos);
                if (Vector2.Distance(point, pos) >= FeelSettings.Current.interactRadius || !StableFloor(point))
                    return false;
                for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
                {
                    if (i == carried || !interactive[i].IsPickup)
                        continue;
                    var state = flow.Pieces[i];
                    if ((state.flags & (PieceFlags.Materialized | PieceFlags.Carried)) == PieceFlags.Materialized
                        && view.CoversWorldCell(Mathf.FloorToInt(state.x), Mathf.FloorToInt(state.y))
                        && CanWeighPlate(flow, interactive[i]))
                        return false;
                }
                return true;
            }
            if (view.kind == PieceKind.Gate && !view.IsGateOpen && !string.IsNullOrEmpty(item.taskId)
                && view.taskId == item.taskId && PieceRules.NeedsAllDone(view.needs, id => TaskDone(flow, id)))
                return true;

            if (CanTrySocket(flow, view, item))
            {
                return true;
            }

            if (CanPlacePart(flow, view, item))
            {
                return true;
            }

            if (view.kind == PieceKind.ToolTarget
                && (flags & PieceFlags.Triggered) == 0
                && PieceRules.NeedsListHas(view.needs, item.taskId))
            {
                return true;
            }

            return false;
        }

        if (TryPackTaskId(flow, view, out _))
            return true;

        if (!IsCurrent(flow, view))
            return false;

        if ((view.kind == PieceKind.LostItem || view.kind == PieceKind.FuturePick)
            && !TaskDone(flow, view.taskId)
            && (flags & PieceFlags.Materialized) != 0
            && (flags & PieceFlags.Carried) == 0)
        {
            return true;
        }

        if (view.kind == PieceKind.ToolTarget || view.IsPickup)
            return false;

        if (view.Definition.shuffle)
            return !TaskDone(flow, view.taskId);

        if (view.fragile)
        {
            // Decoys pulse like real actions so Present still needs Future to spot the slashed circle.
            return true;
        }

        if (view.kind == PieceKind.Shard)
        {
            return (flags & PieceFlags.Materialized) != 0 && !string.IsNullOrEmpty(view.taskId)
                && !TaskDone(flow, view.taskId)
                && PieceRules.NeedsAllDone(view.needs, id => TaskDone(flow, id));
        }

        if (PieceRules.IsAction(view.kind) && !string.IsNullOrEmpty(view.taskId) && !TaskDone(flow, view.taskId))
        {
            return true;
        }

        return false;
    }

    public string ControlPrompt()
    {
        if (SoloPlay.Active)
        {
            return ControlPromptFor(RoleId.Present);
        }

        if (SoloPlay.LocalIsTimekeeper)
        {
            return ControlPromptFor(RoleId.Past);
        }

        return ControlPromptFor(PartyMember.LocalRole);
    }

    public string ControlPromptFor(byte role)
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned || !built || level == null || !flow.IntroClear.Value || flow.Ended.Value)
            return "";

        if (flow.HasFailed)
            return "";
        if (flow.CollapseStart.Value >= 0f)
        {
            if (role == RoleId.Past && hoveredPastIndex >= 0)
                return PastPrompt(flow);
            if (role == RoleId.Future && ResolveFutureActionIndex() >= 0)
                return FuturePrompt(flow);
            if (SoloPlay.SplitActive && role != (SoloPlay.Active ? RoleId.Present : RoleId.Future))
                return "";
            return string.IsNullOrEmpty(level.escapeHint) ? "Flee! Back to the entrance." : level.escapeHint;
        }

        if (Time.unscaledTime < noticeUntil && (role == RoleId.Present || !SoloPlay.LocalControls(RoleId.Present)))
            return notice;

        if (role == RoleId.Past)
        {
            return PastPrompt(flow);
        }

        if (role == RoleId.Future)
        {
            return FuturePrompt(flow);
        }

        if (role == RoleId.Present)
        {
            return PresentPrompt(flow);
        }

        return FallbackPrompt(role);
    }

    // Q only restores underfoot. Danger callouts are map pings.
    public int ResolveFutureActionIndex()
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned || !built)
            return -1;

        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            var flags = flow.Pieces[i].flags;
            if (!view.TaskRelevant)
                continue;
            if (PieceRules.CanRestore(view.Definition, flags) && FutureSitsOn(view))
                return i;
        }

        return -1;
    }

    public bool IsFutureRestoreTarget(int pieceIndex)
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned || pieceIndex < 0
            || pieceIndex >= interactive.Count || pieceIndex >= flow.Pieces.Count)
            return false;

        var view = interactive[pieceIndex];
        return view.TaskRelevant && PieceRules.CanRestore(view.Definition, flow.Pieces[pieceIndex].flags);
    }

    readonly Dictionary<byte, int> playerPingDanger = new Dictionary<byte, int>();

    bool PingStillOn(int pieceIndex)
    {
        foreach (var pair in playerPingDanger)
        {
            if (pair.Value == pieceIndex)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// One ping per spirit. Future's ping on an armed danger sets that hazard off.
    /// If Present is standing on it, the party is sent back. Otherwise the wreck stays for Past to move.
    /// </summary>
    public bool ServerApplyPlayerPing(byte role, Vector2 world)
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsServer || !AllowsControl || !built)
        {
            return false;
        }

        // Present and Past pings never set a hazard off. Only Future's ping does.
        if (role != RoleId.Future)
        {
            return false;
        }

        ClearPlayerPingDanger(flow, role);

        int danger = FindPingDangerIndex(flow, world);
        if (danger < 0)
        {
            return false;
        }

        SpringHazard(flow, danger);
        playerPingDanger[role] = danger;
        return true;
    }

    void SpringHazard(GameFlow flow, int index)
    {
        if (flow == null || index < 0 || index >= flow.Pieces.Count || index >= interactive.Count)
        {
            return;
        }

        var state = flow.Pieces[index];
        if ((state.flags & PieceFlags.Triggered) != 0)
        {
            return;
        }

        if (serverPastHoldIndex == index)
        {
            serverPastHoldIndex = -1;
        }

        state.flags = (byte)((state.flags & (PieceFlags.Materialized | PieceFlags.Carried | PieceFlags.Working))
            | PieceFlags.Triggered);
        state.until = 0f;
        flow.ServerSetPiece(index, state);

        var present = PartyMember.WithRole(RoleId.Present);
        if (present != null
            && interactive[index].DistanceTo(present.transform.position) < FeelSettings.Current.hazardRadius)
        {
            // Standing on it when it falls sends the party back, same as walking in.
            flow.HitFallStart.Value = flow.ServerNow;
        }
    }

    void ClearPlayerPingDanger(GameFlow flow, byte role)
    {
        if (!playerPingDanger.TryGetValue(role, out int previous) || previous < 0)
        {
            playerPingDanger[role] = -1;
            return;
        }

        playerPingDanger[role] = -1;
        if (flow == null || previous >= interactive.Count || previous >= flow.Pieces.Count)
        {
            return;
        }

        var state = flow.Pieces[previous];
        if ((state.flags & PieceFlags.Warned) == 0)
        {
            return;
        }

        // Don't strip a danger Past is already freezing.
        if ((state.flags & (PieceFlags.Winding | PieceFlags.Open)) != 0)
        {
            return;
        }

        // Keep Warned if another player's ping still points here.
        foreach (var pair in playerPingDanger)
        {
            if (pair.Value == previous)
            {
                return;
            }
        }

        state.flags &= PieceFlags.Kept;
        state.until = 0f;
        flow.ServerSetPiece(previous, state);
    }

    int FindPingDangerIndex(GameFlow flow, Vector2 world)
    {
        // Wide enough to catch a click on the red X, which sits above the cell.
        float best = Mathf.Max(1.35f, FeelSettings.Current.pastAimRadius * 2f);
        int bestIndex = -1;
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            var flags = flow.Pieces[i].flags;
            if (!view.TaskRelevant || !PieceRules.CanFutureWarn(view.kind, flags))
            {
                continue;
            }

            float distance = view.AimDistance(world, false);
            if (distance < best)
            {
                best = distance;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    string FallbackPrompt(byte role)
    {
        if (!level.teachControls)
            return "";
        return TeachLine(role, GameFlow.Instance);
    }

    enum TeachBeat
    {
        None,
        HoldPath,
        CrossWhileHeld,
        PingDanger,
        ClearFallenTrap,
        CrossFallenTrap,
        PastObject
    }

    TeachBeat CurrentTeachBeat(GameFlow flow)
    {
        if (level == null || !level.teachControls || flow == null)
        {
            return TeachBeat.None;
        }

        var present = PartyMember.WithRole(RoleId.Present);
        PieceView beam = FirstPiece(p => p.kind == PieceKind.FallenObstacle || p.kind == PieceKind.FallenPath);
        if (beam != null && beam.interactiveIndex >= 0 && beam.interactiveIndex < flow.Pieces.Count)
        {
            byte flags = flow.Pieces[beam.interactiveIndex].flags;
            bool held = (flags & (PieceFlags.Winding | PieceFlags.Open)) != 0;
            // Play starts beside the entrance and walks up the map, so "past the gate" is higher Y.
            bool crossed = present != null && present.transform.position.y > beam.home.y + 0.35f;
            if (!crossed && !held)
            {
                return TeachBeat.HoldPath;
            }

            if (!crossed && held)
            {
                return TeachBeat.CrossWhileHeld;
            }
        }

        PieceView danger = FirstPiece(p =>
            PieceRules.IsDanger(p.kind)
            && p.interactiveIndex >= 0
            && p.interactiveIndex < flow.Pieces.Count
            && (present == null || present.transform.position.y <= p.home.y + 0.6f));
        if (danger != null)
        {
            byte flags = flow.Pieces[danger.interactiveIndex].flags;
            if ((flags & PieceFlags.Triggered) != 0)
                return (flags & PieceFlags.Open) != 0 ? TeachBeat.CrossFallenTrap : TeachBeat.ClearFallenTrap;

            return TeachBeat.PingDanger;
        }

        PieceView echo = FirstPiece(p => PieceRules.IsEcho(p.kind) && p.kind != PieceKind.Shard
            && p.interactiveIndex >= 0 && p.interactiveIndex < flow.Pieces.Count
            && (flow.Pieces[p.interactiveIndex].flags & PieceFlags.Materialized) == 0);
        if (echo != null)
        {
            return TeachBeat.PastObject;
        }

        return TeachBeat.None;
    }

    PieceView FirstPiece(System.Predicate<PieceView> match)
    {
        for (int i = 0; i < interactive.Count; i++)
        {
            if (match(interactive[i]))
            {
                return interactive[i];
            }
        }

        return null;
    }

    string TeachLine(byte role, GameFlow flow)
    {
        switch (CurrentTeachBeat(flow))
        {
            case TeachBeat.HoldPath:
                if (role == RoleId.Present) return "Wait for Past to move the obstacles.";
                if (role == RoleId.Past) return "Hold left-click on the snow mounds.";
                if (role == RoleId.Future) return "Right-click the crosses to trigger the traps.";
                return "";
            case TeachBeat.CrossWhileHeld:
                if (role == RoleId.Present) return "Cross now.";
                if (role == RoleId.Past) return "Once Present passes, the object will not be movable anymore.";
                if (role == RoleId.Future) return "Right-click the crosses to trigger the traps.";
                return "";
            case TeachBeat.PingDanger:
                if (role == RoleId.Present) return "Wait for Future to trigger the traps.";
                if (role == RoleId.Future) return "Right-click the crosses.";
                return "";
            case TeachBeat.ClearFallenTrap:
                if (role == RoleId.Past) return "Hold left-click on the fallen objects.";
                if (role == RoleId.Present) return "Wait for Past to clear the fallen object.";
                return "";
            case TeachBeat.CrossFallenTrap:
                if (role == RoleId.Past) return "Once Present passes, the object will not be movable anymore.";
                if (role == RoleId.Present) return "Cross now.";
                return "";
            case TeachBeat.PastObject:
                if (role == RoleId.Past) return "Only you can see the Teddy. Hold left click on it, it will appear to Future.";
                if (role == RoleId.Future) return "Past will reveal a Teddy. Tell Present to place you on top of it. Press Q when it's visible.";
                if (role == RoleId.Present) return "Future will tell you where you have to maneuver it in order to materialize an object.";
                return "";
            default:
                return "";
        }
    }

    string PresentPrompt(GameFlow flow)
    {
        var present = PartyMember.WithRole(RoleId.Present);
        if (present == null)
        {
            return "";
        }

        int carried = FindCarried(flow);
        Vector3 pos = present.transform.position;
        var view = PresentTarget(flow, present, carried);
        if (view != null)
        {
            string detail = string.IsNullOrEmpty(view.clueLabel) ? "" : " · " + view.clueLabel;
            if (carried >= 0)
            {
                if (view.kind == PieceKind.ToolTarget)
                {
                    return string.IsNullOrEmpty(view.clueLabel)
                        ? "E · Dig here" : "E · Dig here — " + view.clueLabel;
                }

                if (view.kind == PieceKind.Gate)
                    return "E · Unlock" + detail;
                if (view.Definition.IsPlate)
                    return "E · Put weight on plate" + detail;

                if (view.kind == PieceKind.ItemSocket || view.kind == PieceKind.Assemble)
                {
                    if (view.kind == PieceKind.ItemSocket && !PieceRules.NeedsAllDone(view.needs, id => TaskDone(flow, id)))
                        return view.clueLabel + " isn't ready yet. Move away to put down.";
                    return "E · Place " + interactive[carried].clueLabel + detail;
                }

                return "E · Put down";
            }

            if (view.IsPickup)
            {
                return "E · Pick up" + detail;
            }

            if (view.kind == PieceKind.Shard)
            {
                return "E · Take it";
            }

            if (TryPackTaskId(flow, view, out _))
                return "E · Build snowman" + detail;

            if (view.kind == PieceKind.Speaker)
                return (flow.Pieces[view.interactiveIndex].flags & PieceFlags.Open) != 0
                    ? "E · Play music" + detail : "Past can wind this music box";

            return "E · Use" + detail;
        }

        string lesson = TeachLine(RoleId.Present, flow);
        if (!string.IsNullOrEmpty(lesson))
        {
            return lesson;
        }

        if (carried >= 0 && view == null)
        {
            var item = interactive[carried];
            var drop = DropPoint(present, item);
            if (DropSpotHit(item.taskId, drop) != null)
                return "E · Put " + item.clueLabel + " here";
            if (ForeignDropSpot(item.taskId, drop) != null)
                return "That doesn't sit here.";
            if (DropMissedNearby(item.taskId, drop))
                return "Closer to where it stood.";
        }

        var landmark = Nearest(pos, p => p.gameObject.activeSelf && !p.IsPickup && !PieceRules.IsDanger(p.kind)
            && (p.TaskRelevant || p.kind == PieceKind.Assemble || p.kind == PieceKind.ItemSocket)
            && !string.IsNullOrEmpty(p.clueLabel) && !(p.kind == PieceKind.Gate && p.IsGateOpen));
        if (landmark != null && landmark.kind == PieceKind.Shard && carried < 0)
            return "Needs Past and Future first";
        string description = landmark != null ? landmark.clueLabel : "";
        if (carried >= 0)
        {
            string name = interactive[carried].clueLabel;
            return (string.IsNullOrEmpty(description) ? "" : description + " · ") + "E · Put down " + name;
        }

        var armed = Nearest(pos, p =>
        {
            if (!p.gameObject.activeSelf || p.interactiveIndex < 0 || p.interactiveIndex >= flow.Pieces.Count)
                return false;
            return PieceRules.CanFutureWarn(p.kind, flow.Pieces[p.interactiveIndex].flags);
        });
        if (armed != null && armed.DistanceTo(pos) < 4.5f)
            return "Stay off it — Future can right-click to set it off";

        return string.IsNullOrEmpty(description) ? FallbackPrompt(RoleId.Present) : description;
    }

    string PastPrompt(GameFlow flow)
    {
        string lesson = TeachLine(RoleId.Past, flow);
        if (!string.IsNullOrEmpty(lesson) && hoveredPastIndex < 0)
        {
            return lesson;
        }

        if (hoveredPastIndex >= 0 && hoveredPastIndex < interactive.Count && hoveredPastIndex < flow.Pieces.Count)
        {
            var view = interactive[hoveredPastIndex];
            byte flags = flow.Pieces[hoveredPastIndex].flags;
            bool echo = PieceRules.IsEcho(view.kind);
            bool fallen = PieceRules.IsDanger(view.kind) && (flags & PieceFlags.Triggered) != 0;
            bool freeze = PieceRules.IsDanger(view.kind) && !fallen;
            bool speaker = view.kind == PieceKind.Speaker;
            if ((flags & PieceFlags.Open) != 0)
                return echo ? "Revealed · Future can restore it" : speaker ? "Wound up · Present can play"
                    : fallen ? "Held aside" : freeze ? "Frozen · Safe to cross" : "Path open";
            if ((flags & PieceFlags.Winding) != 0)
                return "Keep holding.";
            string action = "Hold F or left click";
            string memory = echo ? view.Definition.PastMemory : "";
            string verb = echo ? "reveal" : speaker ? "wind the music box" : fallen ? "move it" : freeze ? "freeze danger" : "clear";
            return (string.IsNullOrEmpty(memory) ? "" : memory + " ") + action + " to " + verb + ".";
        }

        int pinged = ResolvePastPingedDangerIndex();
        if (pinged >= 0)
        {
            return "Aim at the danger. Hold left click or F.";
        }

        var present = PartyMember.WithRole(RoleId.Present);
        if (present != null)
        {
            var memory = Nearest(present.transform.position, p => p.gameObject.activeSelf
                && p.TaskRelevant && !string.IsNullOrEmpty(p.Definition.PastMemory));
            if (memory != null)
                return memory.Definition.PastMemory;
        }

        return level.teachControls && SoloPlay.PastLatchAllowed
            ? "Aim at a clock · Hold F or left click"
            : FallbackPrompt(RoleId.Past);
    }

    string FuturePrompt(GameFlow flow)
    {
        var beat = CurrentTeachBeat(flow);
        string lesson = TeachLine(RoleId.Future, flow);
        if (!string.IsNullOrEmpty(lesson))
        {
            return lesson;
        }

        if (beat == TeachBeat.HoldPath || beat == TeachBeat.CrossWhileHeld)
        {
            return "";
        }

        int target = ResolveFutureActionIndex();
        if (target >= 0 && target < interactive.Count && target < flow.Pieces.Count)
        {
            var view = interactive[target];
            byte flags = flow.Pieces[target].flags;
            if (PieceRules.CanRestore(view.Definition, flags))
            {
                string item = string.IsNullOrEmpty(view.clueLabel) ? "the item" : view.clueLabel;
                return "Q or left click · Make " + item + " real";
            }
        }

        var future = PartyMember.WithRole(RoleId.Future);
        var present = PartyMember.WithRole(RoleId.Present);
        if (future != null)
        {
            var danger = Nearest(future.transform.position, p =>
            {
                if (!p.gameObject.activeSelf || !p.TaskRelevant || p.interactiveIndex < 0
                    || p.interactiveIndex >= flow.Pieces.Count)
                    return false;
                return PieceRules.CanFutureWarn(p.kind, flow.Pieces[p.interactiveIndex].flags);
            });
            if (danger != null && danger.DistanceTo(future.transform.position) < DangerReveal)
                return "Right-click · Trigger this danger";
        }

        if (present != null)
        {
            for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
            {
                var view = interactive[i];
                if (!view.TaskRelevant)
                    continue;
                byte flags = flow.Pieces[i].flags;
                if (PieceRules.CanRestore(view.Definition, flags)
                    && ((flags & PieceFlags.Open) != 0 || view.DistanceTo(present.transform.position) < 3f))
                    return level.teachControls
                        ? "Have Present walk one step past the item, then stop. Press Q or left click when it glows."
                        : "Move closer to restore it";
            }
            var hint = Nearest(present.transform.position, p => p.gameObject.activeSelf
                && p.TaskRelevant && !string.IsNullOrEmpty(p.futureHint)
                && (flow.Pieces[p.interactiveIndex].flags & (PieceFlags.Triggered | PieceFlags.Materialized)) == 0);
            if (hint != null)
                return hint.futureHint;
        }
        return FallbackPrompt(RoleId.Future);
    }

    /// <summary>Clients never run ServerTick velocity, so infer travel from Present's synced position.</summary>
    void SyncFollowHeadingFromPresent()
    {
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsServer)
        {
            return;
        }

        var present = PartyMember.WithRole(RoleId.Present);
        if (present == null)
        {
            return;
        }

        Vector2 pos = present.transform.position;
        if (hasPresentSample)
        {
            Vector2 delta = pos - lastPresentSample;
            if (delta.sqrMagnitude > 0.00002f)
            {
                float dt = Mathf.Max(Time.deltaTime, 0.0001f);
                Vector2 travel = delta / dt;
                UpdateFollowHeading(travel, Vector2.zero, Time.deltaTime);
                UpdateCarryHeading(present, travel, Vector2.zero, Time.deltaTime);
            }
            else
            {
                UpdateCarryHeading(present, Vector2.zero, Vector2.zero, Time.deltaTime);
            }
        }
        else
        {
            UpdateCarryHeading(present, Vector2.zero, Vector2.zero, Time.deltaTime);
        }

        lastPresentSample = pos;
        hasPresentSample = true;
    }

    Vector3 CarryOffset(PartyMember present, bool lifted = true)
    {
        var feel = FeelSettings.Current;
        Vector2 heading = carryHeading.sqrMagnitude > 0.01f
            ? carryHeading.normalized
            : Vector2.down; // Flee art faces down; hold near the beak when idle.
        float pad = feel.carryForward > 0.01f ? feel.carryForward : 0.14f;
        float reach = present.HoldReach() * 0.55f + pad;
        float lift = lifted ? (feel.carryLift > 0.01f ? feel.carryLift : 0.1f) : 0f;
        return new Vector3(heading.x * reach, heading.y * reach + lift, 0f);
    }

    void PlaceLostItems(GameFlow flow)
    {
        var present = PartyMember.WithRole(RoleId.Present);
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            if (!view.IsPickup)
            {
                continue;
            }

            byte flags = flow.Pieces[i].flags;
            bool carried = (flags & PieceFlags.Carried) != 0;
            bool delivered = (flags & PieceFlags.Materialized) != 0 && TaskDone(flow, view.taskId);
            bool visible = delivered ? !view.Absorbed : view.TaskRelevant;
            if (view.gameObject.activeSelf != visible)
                view.gameObject.SetActive(visible);
            if (!visible)
                continue;
            if (carried && present != null && !delivered)
            {
                view.PlaceAt(present.transform.position + CarryOffset(present), true);
            }
            else if ((flags & PieceFlags.Materialized) != 0)
            {
                var ground = view.DeliveryPosition ?? GroundPos(flow.Pieces[i], view.home);
                view.home = ground;
                bool justReleased = false;
                if (view.IsDropping)
                {
                    // Let the slide + scale finish.
                }
                else if (view.TakePendingDrop())
                {
                    justReleased = true;
                    view.DropTo(ground);
                }
                else
                {
                    view.PlaceAt(ground, false);
                }

                if (justReleased)
                {
                    if (delivered)
                    {
                        SoundPlayer.PlayCorrect();
                    }
                    else
                    {
                        view.looseDropAt = Time.unscaledTime + 0.12f;
                    }
                }
            }
            else
            {
                view.home = level.FootprintCenter(view.Definition);
                view.PlaceAt(view.home, false);
            }

            if (view.looseDropAt > 0f && Time.unscaledTime >= view.looseDropAt)
            {
                view.looseDropAt = -1f;
                if (TaskDone(flow, view.taskId))
                {
                    SoundPlayer.PlayCorrect();
                }
                else
                {
                    SoundPlayer.PlayDrop();
                }
            }
        }
    }

    static Vector3 GroundPos(PieceSync state, Vector3 fallback)
    {
        // 0,0 means "never written" for ground coords (level origin is border wall).
        if (Mathf.Approximately(state.x, 0f) && Mathf.Approximately(state.y, 0f))
        {
            return fallback;
        }

        return new Vector3(state.x, state.y, 0f);
    }

    /// <summary>Past hold-to-wind / hold-to-keep-open. Call every frame while held; release with holding=false.</summary>
    public void ServerPastHold(int pieceIndex, bool holding)
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsServer || !AllowsControl)
            return;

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
            if (state.until > 0f)
                serverPastHoldIndex = pieceIndex;
            return;
        }

        for (int i = 0; i < flow.Pieces.Count; i++)
        {
            if (i == pieceIndex)
            {
                continue;
            }

            var other = flow.Pieces[i];
            if (other.until > 0f && (other.flags & (PieceFlags.Winding | PieceFlags.Open)) != 0)
                return;
        }

        var view = interactive[pieceIndex];
        if (!IsCurrent(flow, view) || !PieceRules.CanPastWind(view.kind, state.flags))
        {
            return;
        }

        serverPastHoldIndex = pieceIndex;
        var next = state;
        byte keepWarn = (byte)(state.flags & PieceFlags.Warned);
        next.flags = (byte)((next.flags & PieceFlags.Kept) | PieceFlags.Winding | keepWarn);
        next.until = now + level.windup;
        // PieceView plays the winding transition on every client, including the host.
        flow.ServerSetPiece(pieceIndex, next);
        flow.ServerAutosave();
    }

    void RefreshScenery(GameFlow flow)
    {
        foreach (var piece in interactive)
        {
            piece.TaskRelevant = IsCurrent(flow, piece);
            piece.SetProgress(level, flow.TasksDone.Value);
            string spotWindow = piece.Definition.duringTask;
            if (string.IsNullOrEmpty(spotWindow))
                spotWindow = piece.Definition.placeTask;
            if (piece.Definition.shuffle || (piece.kind == PieceKind.PictureSpot && !string.IsNullOrEmpty(spotWindow)))
                piece.gameObject.SetActive(piece.TaskRelevant);
            if ((piece.kind == PieceKind.NpcMale || piece.kind == PieceKind.NpcFemale
                || piece.kind == PieceKind.Shard) && !string.IsNullOrEmpty(piece.needs))
            {
                bool visible = PieceRules.NeedsAllDone(piece.needs, id => TaskDone(flow, id));
                piece.gameObject.SetActive(visible && (piece.kind != PieceKind.Shard || piece.TaskRelevant));
            }
        }

        if (world == null || string.IsNullOrWhiteSpace(level.warmthTasks))
            return;

        string[] milestones = level.warmthTasks.Split(',');
        int restored = 0;
        foreach (var id in milestones)
            if (TaskDone(flow, id.Trim()))
                restored++;
        var tint = Color.Lerp(new Color(0.58f, 0.72f, 0.93f), new Color(1f, 0.94f, 0.79f),
            (float)restored / milestones.Length);
        if (world.ground != null) world.ground.color = tint;
        if (world.roads != null) world.roads.color = tint;
        if (world.collision != null) world.collision.color = tint;
    }

    static void PlayCollapseSting()
    {
        SoundPlayer.BeginFleeMusic();
    }

    void RefreshViews(GameFlow flow)
    {
        if (flow.CollapseResets.Value != seenResets)
        {
            if (seenResets >= 0)
            {
                // Retry starts the clock immediately. Skip the camera pan across the whole board.
                Stage.Ensure().Focus(level.EscapeSafeWorld(), true);
                Stage.Ensure().Shake();
                PlayCollapseSting();
            }

            seenResets = flow.CollapseResets.Value;
        }

        if (flow.CollapseStart.Value >= 0f && !collapseAnnounced)
        {
            collapseAnnounced = true;
            Stage.Ensure().Shake();
            PlayCollapseSting();
        }

        ulong tasks = flow.TasksDone.Value;
        bool playing = sceneryReady && flow.IntroClear.Value;
        if (!sceneryReady || tasks != seenTasks)
        {
            RefreshScenery(flow);
            sceneryReady = true;
            if (playing && (tasks & ~seenTasks) != 0)
            {
                SoundPlayer.PlayCorrect();
                if (AllTasks(flow))
                {
                    SoundPlayer.PlayDayClear();
                }
                else
                {
                    SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.taskDone : null,
                        CarolChaos.Range(0.82f, 0.95f), CarolChaos.Range(0.97f, 1.03f));
                }

                foreach (var piece in interactive)
                {
                    if (piece.kind == PieceKind.Shard && piece.gameObject.activeSelf)
                        Notify("Past can see it now.");
                    if (piece.kind == PieceKind.Gate && PieceRules.NeedsAllDone(piece.needs, id => TaskDone(flow, id))
                        && !PieceRules.NeedsAllDone(piece.needs, id =>
                        {
                            int index = level.TaskIndex(id);
                            return index >= 0 && (seenTasks & (1UL << index)) != 0;
                        }))
                        Notify("The way is open.");
                }
            }
            seenTasks = tasks;
        }

        var present = PartyMember.WithRole(RoleId.Present);
        int carried = FindCarried(flow);
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            byte flags = flow.Pieces[i].flags;
            if (view.kind == PieceKind.ToolTarget)
                view.TaskRelevant = carried >= 0 && PieceRules.NeedsListHas(view.needs, interactive[carried].taskId);
            if (PieceRules.IsDanger(view.kind))
            {
                // Hysteresis: appear early, stay up until Present is well past — stops
                // spawn/despawn flicker while the mark is still inside Future's view.
                float dist = present != null
                    ? view.DistanceTo(present.transform.position)
                    : float.MaxValue;
                view.DangerNearby = view.DangerNearby
                    ? dist <= DangerHide
                    : dist <= DangerReveal;
                view.FreezeRemaining = (flags & PieceFlags.Open) != 0
                    ? Mathf.Clamp01((flow.Pieces[i].until - (float)flow.ServerNow) / Mathf.Max(0.05f, level.openWindow)) : 0f;
            }
            view.ApplyFlags(flags, false);
            seen[i] = flags;
        }

        RefreshGates(flow);
        SyncFollowHeadingFromPresent();
        PlaceLostItems(flow);

        if (flow.HasFailed)
        {
            SoundPlayer.StopFleeMusic();
        }

        if (flow.Story.Value == GameFlow.StoryPhase.ActEnding && !actCurtainShown)
        {
            actCurtainShown = true;
            SoundPlayer.StopFleeMusic(fade: false);
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.ending : null);
        }
        else if (flow.Story.Value != GameFlow.StoryPhase.ActEnding)
        {
            actCurtainShown = false;
        }

        if (flow.Ended.Value && !endingShown)
        {
            endingShown = true;
            SoundPlayer.StopFleeMusic(fade: false);
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.ending : null);
        }
    }
}

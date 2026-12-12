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
    int hoveredFutureIndex = -1;
    int serverPastHoldIndex = -1;
    float serverPastHoldSeenAt = -999f;
    bool serverPastHoldNeedsRelease;
    Vector2 followHeading = Vector2.down;
    Vector2 carryHeading = Vector2.right;
    Vector2 lastPresentSample;
    bool hasPresentSample;

    public int HoveredPastIndex => hoveredPastIndex;
    public int HoveredFutureIndex => hoveredFutureIndex;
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

            if (flow.Ended.Value || flow.HasFailed)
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
            if (index >= 0)
            {
                interactive.Add(view);
                seen.Add(0);
            }
        }

        var present = PartyMember.WithRole(RoleId.Present);
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && present != null)
        {
            present.ServerPlace(level.StartWorld());
        }

        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            PartyMember.All[i].ShowForLevel();
        }

        Stage.Ensure().Focus(level.StartWorld(), true);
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

        var sceneName = SceneManager.GetActiveScene().name;
        if (flow.TryConsumeRestore(sceneName, out var save))
        {
            flow.ServerApplyRestore(save, interactive.Count);
            SeedPieceGround(flow);
            ServerFinishRestore();
            flow.ServerAutosave();
            return;
        }

        flow.ServerResetPieces(interactive.Count);
        SeedPieceGround(flow);
        // Retries skip the act intro and go straight into play.
        if (flow.ServerConsumeSkipIntro() || string.IsNullOrEmpty(level.story))
        {
            flow.IntroClear.Value = true;
        }
        else
        {
            flow.IntroClear.Value = false;
        }

        var present = PartyMember.WithRole(RoleId.Present);
        if (present != null)
        {
            present.ServerPlace(level.StartWorld());
        }

        flow.ServerAutosave();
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
        if (!flow.IntroClear.Value && string.IsNullOrEmpty(level.story))
        {
            flow.IntroClear.Value = true;
        }

        var present = PartyMember.WithRole(RoleId.Present);
        if (present == null)
        {
            return;
        }

        Vector3 safe = FindSafePresentWorld(present.transform.position);
        present.ServerPlace(safe);
        ServerSnapCompanionsTo(safe, present);
        Stage.Ensure().Focus(safe, true);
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
            if (piece.kind != PieceKind.Wall && piece.kind != PieceKind.Fence && !PieceLayout.Blocks(piece.kind))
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
        if (view == null)
        {
            return false;
        }

        bool open = (flags & PieceFlags.Open) != 0;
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
            default:
                return PieceLayout.Blocks(view.kind);
        }
    }

    void ServerSnapCompanionsTo(Vector3 presentWorld, PartyMember present)
    {
        var feel = FeelSettings.Current;
        CompanionSlots(feel, out var pastSlot, out var futureSlot);
        PartyMember.WithRole(RoleId.Past)?.ServerPlace(presentWorld + (Vector3)pastSlot);
        PartyMember.WithRole(RoleId.Future)?.ServerPlace(presentWorld + (Vector3)futureSlot);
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
        RefreshFutureAimVisuals();
        RefreshOfferHighlights(flow);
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
        bool showPastJuice = SoloPlay.LocalControls(RoleId.Past);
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

    /// <summary>Future aim. A shown ghost (Open, not yet real) under the Future pointer.</summary>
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
            bool lostGhost = view.kind == PieceKind.LostItem
                && (flags & PieceFlags.Open) != 0
                && (flags & PieceFlags.Materialized) == 0;
            bool apple = view.kind == PieceKind.FuturePick && (flags & PieceFlags.Materialized) == 0;
            if ((!lostGhost && !apple) || !FutureSitsOn(view))
            {
                continue;
            }

            float distance = Vector2.Distance(world, view.home);
            if (distance < best)
            {
                best = distance;
                hoveredFutureIndex = i;
            }
        }
    }

    void RefreshFutureAimVisuals()
    {
        bool show = SoloPlay.LocalControls(RoleId.Future);
        int aim = -1;
        if (show)
        {
            ClientTickFutureAim();
            // Pointer hover, or whatever Future can right-click now (incl. solo sit).
            aim = ResolveFutureActionIndex();
        }

        for (int i = 0; i < interactive.Count; i++)
        {
            interactive[i].SetFutureAim(show && i == aim);
        }
    }

    void ServerTick(GameFlow flow)
    {
        if (flow.Ended.Value || flow.HasFailed)
        {
            return;
        }

        var present = PartyMember.WithRole(RoleId.Present);
        var past = PartyMember.WithRole(RoleId.Past);
        var future = PartyMember.WithRole(RoleId.Future);
        if (present != null && flow.IntroClear.Value)
        {
            Vector2 moveInput = present.ConsumeInput();
            present.ServerMove(moveInput, Time.deltaTime);
            Vector3 spot = present.transform.position;
            var feel = FeelSettings.Current;
            var presentBody = present.GetComponent<Rigidbody2D>();
            Vector2 travel = presentBody != null ? presentBody.linearVelocity : Vector2.zero;
            UpdateFollowHeading(travel, moveInput, Time.deltaTime);
            UpdateCarryHeading(present, travel, moveInput, Time.deltaTime);
            float facing = present.transform.localScale.x < 0f ? -1f : 1f;
            CompanionSlots(feel, out var pastSlot, out var futureSlot);
            if (past != null)
            {
                past.ServerFollow(spot, pastSlot, facing, Time.deltaTime);
            }

            if (future != null)
            {
                Vector2 assisted = FutureFollowSlot(flow, spot, futureSlot, out float driftScale);
                future.ServerFollow(spot, assisted, facing, Time.deltaTime, driftScale);
            }

            TickWindows(flow);
            TickHazards(flow, present.transform.position);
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

        // Trails Present's walk so Past/Future stay behind; slower than the held item.
        float rate = 1f - Mathf.Exp(-6.5f * deltaTime);
        followHeading = Vector2.Lerp(followHeading, desired, rate);
        if (followHeading.sqrMagnitude > 0.0001f)
        {
            followHeading.Normalize();
        }
    }

    /// <summary>Quick orbit in front of Present. Snaps on reverse so it never hangs mid-turn.</summary>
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
        else if (present != null)
        {
            desired = new Vector2(present.transform.localScale.x < 0f ? -1f : 1f, 0f);
        }
        else
        {
            return;
        }

        // Hard reverse: snap. Anything else: catch up fast so it can't lag or stick.
        if (carryHeading.sqrMagnitude < 0.01f || Vector2.Dot(carryHeading, desired) < 0f)
        {
            carryHeading = desired;
            return;
        }

        float rate = 1f - Mathf.Exp(-22f * deltaTime);
        carryHeading = Vector2.Lerp(carryHeading, desired, rate);
        if (carryHeading.sqrMagnitude > 0.0001f)
        {
            carryHeading.Normalize();
        }
    }

    void CompanionSlots(FeelSettings feel, out Vector2 pastSlot, out Vector2 futureSlot)
    {
        // Feel.asset can deserialize missing floats as 0 — never allow that to collapse slots.
        float back = feel.companionBack > 0.05f ? feel.companionBack : 1.05f;
        float spread = feel.companionSpread > 0.05f ? feel.companionSpread : 0.78f;

        Vector2 heading = followHeading.sqrMagnitude > 0.01f ? followHeading.normalized : Vector2.down;
        Vector2 behind = -heading;
        // Left/right relative to walk direction so both stay behind Present.
        Vector2 side = new Vector2(-heading.y, heading.x);

        pastSlot = behind * back + side * spread;
        futureSlot = behind * back - side * spread;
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
                    state.flags = (byte)((state.flags & PieceFlags.Kept) | PieceFlags.Open);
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

        bool wasOpenPath = (state.flags & PieceFlags.Open) != 0
            && index < interactive.Count
            && interactive[index].kind == PieceKind.FallenPath;

        state.flags = (byte)(state.flags & PieceFlags.Kept);
        state.until = 0f;
        flow.ServerSetPiece(index, state);
        if (serverPastHoldIndex == index)
        {
            serverPastHoldIndex = -1;
        }

        // Path closed under Present → fall.
        if (wasOpenPath && !flow.HasFailed)
        {
            var present = PartyMember.WithRole(RoleId.Present);
            if (present != null
                && Vector2.Distance(present.transform.position, interactive[index].home) < FeelSettings.Current.hazardRadius)
            {
                flow.ServerFail(FailKind.Fall);
            }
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
        float radius = FeelSettings.Current.hazardRadius;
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

            if (Vector2.Distance(present, view.home) < radius)
            {
                state.flags |= PieceFlags.Triggered;
                flow.ServerSetPiece(i, state);
                // Red hazard caught Present — game over (wreck still stays for a retry reload).
                byte fail = view.kind == PieceKind.Crumble ? FailKind.Fall : FailKind.Hazard;
                flow.ServerFail(fail);
                return;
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
                if (!string.IsNullOrEmpty(level.nextScene))
                {
                    leaving = true;
                    flow.ServerLoad(level.nextScene);
                }
                else
                {
                    flow.Ended.Value = true;
                    HostRoomAutosave.Clear();
                }

                return;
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

        int carried = FindCarried(flow);
        if (carried >= 0)
        {
            var item = interactive[carried];
            var socket = Nearest(present.transform.position, view =>
                view.kind == PieceKind.ItemSocket
                && !string.IsNullOrEmpty(view.taskId)
                && view.taskId == item.taskId
                && !TaskDone(flow, view.taskId));
            if (socket != null)
            {
                ParkCarried(flow, carried, socket.home);
                CompleteTask(flow, item.taskId);
                RefreshGates(flow);
                SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.interact : null);
                return;
            }

            var assemble = Nearest(present.transform.position, view =>
                view.kind == PieceKind.Assemble
                && PieceRules.NeedsListHas(view.needs, item.taskId)
                && !TaskDone(flow, item.taskId));
            if (assemble != null)
            {
                ParkCarried(flow, carried, assemble.home);
                CompleteTask(flow, item.taskId);
                TryFinishAssemble(flow, assemble);
                RefreshGates(flow);
                SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.interact : null);
                return;
            }

            var toolTarget = Nearest(present.transform.position, view =>
                view.kind == PieceKind.ToolTarget
                && (flow.Pieces[view.interactiveIndex].flags & PieceFlags.Triggered) == 0
                && PieceRules.NeedsListHas(view.needs, item.taskId));
            if (toolTarget != null)
            {
                var state = flow.Pieces[toolTarget.interactiveIndex];
                state.flags = (byte)(state.flags | PieceFlags.Triggered);
                flow.ServerSetPiece(toolTarget.interactiveIndex, state);
                ParkCarried(flow, carried, toolTarget.home);
                CompleteTask(flow, toolTarget.taskId);
                if (!string.IsNullOrEmpty(item.taskId))
                {
                    CompleteTask(flow, item.taskId);
                }

                for (int i = 0; i < interactive.Count; i++)
                {
                    if (interactive[i].kind == PieceKind.Assemble
                        && PieceRules.NeedsListHas(interactive[i].needs, toolTarget.taskId))
                    {
                        TryFinishAssemble(flow, interactive[i]);
                    }
                }

                RefreshGates(flow);
                SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.interact : null);
                return;
            }

            if (TryUseAction(flow, present))
            {
                return;
            }

            DropCarried(flow, carried, DropPoint(present));
            return;
        }

        var pickup = Nearest(present.transform.position, view =>
        {
            if ((view.kind != PieceKind.LostItem && view.kind != PieceKind.FuturePick) || TaskDone(flow, view.taskId))
            {
                return false;
            }

            int index = view.interactiveIndex;
            if (index < 0 || index >= flow.Pieces.Count)
            {
                return false;
            }

            byte flags = flow.Pieces[index].flags;
            return (flags & PieceFlags.Materialized) != 0 && (flags & PieceFlags.Carried) == 0;
        });
        if (pickup != null)
        {
            SetCarried(flow, pickup.interactiveIndex, true);
            return;
        }

        TryUseAction(flow, present);
    }

    /// <summary>Future confirms a ghost they are standing on, while Past is showing it. The object stays real.</summary>
    public void ServerMaterialize(int pieceIndex)
    {
        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsServer || !flow.IntroClear.Value || flow.Ended.Value || level == null)
        {
            return;
        }

        if (pieceIndex < 0 || pieceIndex >= interactive.Count || pieceIndex >= flow.Pieces.Count)
        {
            return;
        }

        var view = interactive[pieceIndex];
        var state = flow.Pieces[pieceIndex];
        bool lost = view.kind == PieceKind.LostItem
            && (state.flags & PieceFlags.Open) != 0
            && (state.flags & PieceFlags.Materialized) == 0;
        bool apple = view.kind == PieceKind.FuturePick && (state.flags & PieceFlags.Materialized) == 0;
        if ((!lost && !apple) || !FutureSitsOn(view))
        {
            return;
        }

        state.flags = (byte)((state.flags & PieceFlags.Triggered) | PieceFlags.Materialized);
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
            bool lostGhost = view.kind == PieceKind.LostItem
                && (flags & PieceFlags.Open) != 0
                && (flags & PieceFlags.Materialized) == 0;
            bool apple = view.kind == PieceKind.FuturePick && (flags & PieceFlags.Materialized) == 0;
            if (!lostGhost && !apple)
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

    Vector3 DropPoint(PartyMember present)
    {
        // Same hold spot the player sees, set down (no carry lift).
        Vector3 world = present.transform.position + CarryOffset(present, lifted: false);
        world.z = 0f;
        return world;
    }

    void ParkCarried(GameFlow flow, int index, Vector3 world)
    {
        DropCarried(flow, index, world);
    }

    void DropCarried(GameFlow flow, int index, Vector3 world)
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
        interactive[index].home = world;
        interactive[index].DropTo(world);
        flow.ServerAutosave();
    }

    bool TaskDone(GameFlow flow, string taskId)
    {
        int task = level.TaskIndex(taskId);
        return task >= 0 && (flow.TasksDone.Value & (1UL << task)) != 0;
    }

    void CompleteTask(GameFlow flow, string taskId)
    {
        int task = level.TaskIndex(taskId);
        if (task < 0)
        {
            return;
        }

        flow.TasksDone.Value |= 1UL << task;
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

    bool TryUseAction(GameFlow flow, PartyMember present)
    {
        var best = Nearest(present.transform.position, view =>
        {
            if (view.fragile)
            {
                return true;
            }

            if (view.kind == PieceKind.Shard)
            {
                return !string.IsNullOrEmpty(view.taskId)
                    && !TaskDone(flow, view.taskId)
                    && PieceRules.NeedsAllDone(view.needs, id => TaskDone(flow, id));
            }

            if (!PieceRules.IsAction(view.kind) || string.IsNullOrEmpty(view.taskId))
            {
                return false;
            }

            return !TaskDone(flow, view.taskId);
        });
        if (best == null)
        {
            return false;
        }

        if (best.fragile)
        {
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.hazard : null);
            return true;
        }

        CompleteTask(flow, best.taskId);
        for (int i = 0; i < interactive.Count; i++)
        {
            if (interactive[i].kind == PieceKind.Assemble
                && PieceRules.NeedsListHas(interactive[i].needs, best.taskId))
            {
                TryFinishAssemble(flow, interactive[i]);
            }
        }

        RefreshGates(flow);
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.interact : null);
        return true;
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

        assemble.RefreshAssembleArt(true);
        if (!string.IsNullOrEmpty(assemble.taskId))
        {
            CompleteTask(flow, assemble.taskId);
        }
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

            bool taskOk = string.IsNullOrEmpty(view.taskId) || TaskDone(flow, view.taskId);
            bool needsOk = string.IsNullOrEmpty(view.needs)
                || PieceRules.NeedsAllDone(view.needs, id => TaskDone(flow, id));
            bool open = taskOk && needsOk;
            view.SetGateOpen(open);
        }

        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            if (interactive[i].kind == PieceKind.Assemble
                && (flow.Pieces[i].flags & PieceFlags.Materialized) != 0)
            {
                interactive[i].RefreshAssembleArt(true);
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
            && !flow.Ended.Value;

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
        if (view == null || flow == null || view.interactiveIndex < 0 || view.interactiveIndex >= flow.Pieces.Count)
        {
            return false;
        }

        byte flags = flow.Pieces[view.interactiveIndex].flags;
        if (carried >= 0)
        {
            var item = interactive[carried];
            if (view.kind == PieceKind.ItemSocket
                && !string.IsNullOrEmpty(view.taskId)
                && view.taskId == item.taskId
                && !TaskDone(flow, view.taskId))
            {
                return true;
            }

            if (view.kind == PieceKind.Assemble
                && PieceRules.NeedsListHas(view.needs, item.taskId)
                && !TaskDone(flow, item.taskId))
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

        if ((view.kind == PieceKind.LostItem || view.kind == PieceKind.FuturePick)
            && !TaskDone(flow, view.taskId)
            && (flags & PieceFlags.Materialized) != 0
            && (flags & PieceFlags.Carried) == 0)
        {
            return true;
        }

        if (view.fragile)
        {
            // Decoys pulse like real actions so Present still needs Future to spot the red X.
            return true;
        }

        if (view.kind == PieceKind.Shard)
        {
            return !string.IsNullOrEmpty(view.taskId)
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
        {
            return FallbackPrompt(role);
        }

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

    /// <summary>Future click target: pointer hover, or in solo the ghost/pick Future is standing on.</summary>
    public int ResolveFutureActionIndex()
    {
        if (hoveredFutureIndex >= 0)
        {
            return hoveredFutureIndex;
        }

        if (!SoloPlay.PastLatchAllowed)
        {
            return -1;
        }

        var flow = GameFlow.Instance;
        if (flow == null || !flow.IsSpawned || !built)
        {
            return -1;
        }

        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            var flags = flow.Pieces[i].flags;
            bool lostGhost = view.kind == PieceKind.LostItem
                && (flags & PieceFlags.Open) != 0
                && (flags & PieceFlags.Materialized) == 0;
            bool apple = view.kind == PieceKind.FuturePick && (flags & PieceFlags.Materialized) == 0;
            if ((lostGhost || apple) && FutureSitsOn(view))
            {
                return i;
            }
        }

        return -1;
    }

    static string FallbackPrompt(byte role)
    {
        switch (role)
        {
            // Present only gets a tip when something is in reach (see PresentPrompt).
            case RoleId.Present: return "";
            case RoleId.Past: return "Click a blocked path or a see-through object · Hold mouse or F";
            case RoleId.Future: return "Stand on the see-through object Past is holding · Right-click or Q";
            default: return "";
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
        float radius = FeelSettings.Current.interactRadius;

        for (int i = 0; i < interactive.Count; i++)
        {
            var view = interactive[i];
            if (view.DistanceTo(pos) > radius || !PresentCanOffer(flow, view, carried))
            {
                continue;
            }

            if (carried >= 0)
            {
                if (view.kind == PieceKind.ToolTarget)
                {
                    return "E · Dig here";
                }

                if (view.kind == PieceKind.ItemSocket || view.kind == PieceKind.Assemble)
                {
                    return "E · Place what you are carrying";
                }

                return "E · Put down";
            }

            if (view.kind == PieceKind.LostItem || view.kind == PieceKind.FuturePick)
            {
                return "E · Pick up";
            }

            if (view.kind == PieceKind.Shard)
            {
                return "E · Take the shard";
            }

            return "E · Use";
        }

        if (carried >= 0)
        {
            return "E · Put down (no mark nearby)";
        }

        return "";
    }

    string PastPrompt(GameFlow flow)
    {
        if (hoveredPastIndex >= 0 && hoveredPastIndex < interactive.Count && hoveredPastIndex < flow.Pieces.Count)
        {
            var view = interactive[hoveredPastIndex];
            if (view.kind == PieceKind.LostItem)
            {
                return "Keep holding · Future can restore this object while you hold";
            }

            return "Keep holding · Present can walk through while you hold";
        }

        return SoloPlay.PastLatchAllowed
            ? "Click a blocked path or see-through object · Hold mouse or F (tap F to lock on)"
            : FallbackPrompt(RoleId.Past);
    }

    string FuturePrompt(GameFlow flow)
    {
        int target = ResolveFutureActionIndex();
        if (target >= 0 && target < interactive.Count)
        {
            var view = interactive[target];
            if (view.kind == PieceKind.FuturePick)
            {
                return "Right-click or Q · Make this solid so Present can pick it up";
            }

            return "Right-click or Q · Make this solid so Present can use it";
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
            : new Vector2(present.transform.localScale.x < 0f ? -1f : 1f, 0f);
        float lift = lifted ? feel.carryLift : 0f;
        return new Vector3(heading.x * feel.carryForward, heading.y * feel.carryForward + lift, 0f);
    }

    void PlaceLostItems(GameFlow flow)
    {
        var present = PartyMember.WithRole(RoleId.Present);
        for (int i = 0; i < interactive.Count && i < flow.Pieces.Count; i++)
        {
            var view = interactive[i];
            if (view.kind != PieceKind.LostItem && view.kind != PieceKind.FuturePick)
            {
                continue;
            }

            byte flags = flow.Pieces[i].flags;
            bool carried = (flags & PieceFlags.Carried) != 0;
            bool delivered = (flags & PieceFlags.Materialized) != 0 && TaskDone(flow, view.taskId);
            if (carried && present != null)
            {
                view.PlaceAt(present.transform.position + CarryOffset(present), true);
            }
            else if (delivered)
            {
                Vector3 at = SocketHome(view.taskId, view.home);
                view.home = at;
                view.PlaceAt(at, false);
            }
            else if ((flags & PieceFlags.Materialized) != 0)
            {
                var ground = GroundPos(flow.Pieces[i], view.home);
                view.home = ground;
                if (view.IsDropping)
                {
                    // Let the slide + scale finish.
                }
                else if (view.TakePendingDrop())
                {
                    view.DropTo(ground);
                }
                else
                {
                    view.PlaceAt(ground, false);
                }
            }
            else
            {
                // Still a ghost — stay on the authored cell.
                view.PlaceAt(view.home, false);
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

    Vector3 SocketHome(string taskId, Vector3 fallback)
    {
        for (int i = 0; i < interactive.Count; i++)
        {
            var view = interactive[i];
            if (view.kind == PieceKind.ItemSocket && view.taskId == taskId)
            {
                return view.home;
            }

            if (view.kind == PieceKind.Assemble && PieceRules.NeedsListHas(view.needs, taskId))
            {
                return view.home;
            }
        }

        return fallback;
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
        next.flags = (byte)((next.flags & PieceFlags.Kept) | PieceFlags.Winding);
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
                if (task >= 0 && (gained & (1UL << task)) != 0 && interactive[i].kind != PieceKind.ItemSocket)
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

        RefreshGates(flow);
        SyncFollowHeadingFromPresent();
        PlaceLostItems(flow);

        if (flow.Ended.Value && !endingShown)
        {
            endingShown = true;
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.ending : null);
            Stage.Ensure().ShowEnding(level.displayName);
        }
    }
}

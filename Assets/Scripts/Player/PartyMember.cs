using System.Collections.Generic;
using DG.Tweening;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class PartyMember : NetworkBehaviour
{
    public static readonly List<PartyMember> All = new List<PartyMember>();

    public NetworkVariable<byte> Role = new NetworkVariable<byte>(RoleId.None);
    public NetworkVariable<ulong> ClientId = new NetworkVariable<ulong>(ulong.MaxValue);

    Rigidbody2D body;
    SpriteRenderer sprite;
    Transform visual;
    MaterialPropertyBlock shade;
    static PhysicsMaterial2D glideMaterial;
    FlightMotor motor;
    Vector2 pendingInput;
    float lastInputTime;
    Vector2 followVelocity;
    ArtCatalog catalog;
    Sprite[] roleFrames;
    int animFrame;
    float animPhase;
    float swayPhase;
    float swayWeight;
    float leanZ;
    float cachedHoldReach = 0.45f;
    Vector2 swayMoveDir = Vector2.down;
    Vector3 lastSwayPos;
    bool hasSwayPos;
    float nextFootstep;
    int pastHoldIndex = -1;
    bool pastConfirmed;
    bool waitForRelease;
    float requestedAt;
    float companionPhase;
    float companionHzA = 0.85f;
    float companionHzB = 1.7f;
    float companionSmoothMul = 1f;
    float nextSettleAt;
    Vector2 settleOffset;
    Vector2 settleTarget;
    RigidbodyInterpolation2D heldInterpolation;
    bool interpolationHeld;
    int interpolationSettleTicks;

    public static PartyMember Local
    {
        get
        {
            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                return null;
            }

            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].ClientId.Value == nm.LocalClientId)
                {
                    return All[i];
                }
            }

            return null;
        }
    }

    public static byte LocalRole
    {
        get
        {
            var local = Local;
            return local == null ? RoleId.None : local.Role.Value;
        }
    }

    public static PartyMember WithRole(byte role)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Role.Value == role)
            {
                return All[i];
            }
        }

        return null;
    }

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        EnsureVisual();
        var transformSync = GetComponent<NetworkTransform>();
        if (transformSync != null)
        {
            transformSync.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            transformSync.Interpolate = true;
            transformSync.PositionThreshold = 0.001f;
            transformSync.RotAngleThreshold = 1f;
            // Root scale must stay 1 — punches live on Visual. Syncing scale broke Present interact.
            transformSync.SyncScaleX = false;
            transformSync.SyncScaleY = false;
            transformSync.SyncScaleZ = false;
        }

        var net = GetComponent<NetworkObject>();
        if (net != null)
        {
            net.DestroyWithScene = false;
            net.ActiveSceneSynchronization = true;
        }

        if (body != null)
        {
            body.gravityScale = 0f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
    }

    void EnsureVisual()
    {
        sprite = GetComponent<SpriteRenderer>();
        if (sprite == null)
        {
            return;
        }

        // Keep physics/network on the root; continuous flight bob lives on a child so it isn't stepped.
        if (sprite.transform == transform)
        {
            var go = new GameObject("Visual");
            visual = go.transform;
            visual.SetParent(transform, false);
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;

            var moved = go.AddComponent<SpriteRenderer>();
            moved.sprite = sprite.sprite;
            moved.sharedMaterial = sprite.sharedMaterial;
            moved.color = sprite.color;
            moved.sortingLayerID = sprite.sortingLayerID;
            moved.sortingOrder = sprite.sortingOrder;
            moved.flipX = sprite.flipX;
            moved.flipY = sprite.flipY;
            Destroy(sprite);
            sprite = moved;
        }
        else
        {
            visual = sprite.transform;
        }
    }

    public override void OnNetworkSpawn()
    {
        All.Add(this);
        Role.OnValueChanged += OnRoleChanged;
        ApplyRole(Role.Value);
        ApplyBody(Role.Value);
    }

    public override void OnNetworkDespawn()
    {
        Role.OnValueChanged -= OnRoleChanged;
        All.Remove(this);
    }

    void OnRoleChanged(byte previous, byte next)
    {
        ApplyRole(next);
        ApplyBody(next);
        if (next != RoleId.None)
        {
            var feel = FeelSettings.Current;
            LocalPunch(feel.roleSelectPunch, feel.roleSelectDuration);
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.uiSelect : null, 0.7f);
        }
    }

    void ApplyBody(byte role)
    {
        if (body == null)
        {
            return;
        }

        bool present = IsServer && role == RoleId.Present;
        pendingInput = Vector2.zero;
        motor = default;
        followVelocity = Vector2.zero;
        var sync = GetComponent<NetworkTransform>();
        if (sync != null)
        {
            // The player you steer is already simulated here. Interpolating that copy
            // holds the sprite until the buffer fills, so the first step looks frozen.
            sync.Interpolate = !present;
        }

        body.bodyType = present ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
        body.linearVelocity = Vector2.zero;
        body.linearDamping = 0f;
        // A sleeping body waits until the first step to build contacts. That hitch
        // shows up after every respawn, so the steered body stays awake.
        body.sleepMode = present ? RigidbodySleepMode2D.NeverSleep : RigidbodySleepMode2D.StartAwake;
        if (present)
            body.WakeUp();
        // NetworkTransform already interpolates remote members. Followers are moved every frame.
        interpolationHeld = false;
        interpolationSettleTicks = 0;
        body.interpolation = present ? RigidbodyInterpolation2D.Interpolate : RigidbodyInterpolation2D.None;
        var circle = GetComponent<CircleCollider2D>();
        if (circle != null)
        {
            if (glideMaterial == null)
                glideMaterial = new PhysicsMaterial2D("Spirit glide") { friction = 0f, bounciness = 0f };
            circle.sharedMaterial = glideMaterial;
            circle.enabled = role == RoleId.Present;
        }
    }

    void ApplyRole(byte role)
    {
        if (sprite == null)
        {
            return;
        }

        catalog = catalog != null ? catalog : Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        roleFrames = catalog != null ? catalog.ForRoleFrames(role) : null;
        if (roleFrames == null || roleFrames.Length == 0)
        {
            roleFrames = null;
        }

        animFrame = 0;
        animPhase = 0f;
        swayPhase = Random.Range(0f, Mathf.PI * 2f);
        companionPhase = Random.Range(0f, Mathf.PI * 2f);
        companionHzA = CarolChaos.Range(0.55f, 1.05f);
        companionHzB = CarolChaos.Range(1.2f, 2.1f);
        companionSmoothMul = CarolChaos.Range(0.85f, 1.2f);
        nextSettleAt = 0f;
        settleOffset = Vector2.zero;
        settleTarget = CarolChaos.Settle(Role.Value * 17.13f + Random.value * 30f);
        swayWeight = 0f;
        leanZ = 0f;
        hasSwayPos = false;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        if (visual != null)
        {
            visual.localRotation = Quaternion.identity;
            visual.localPosition = Vector3.zero;
            visual.localScale = Vector3.one;
        }

        sprite.sprite = catalog != null ? catalog.ForRole(role) : null;
        if (catalog != null && catalog.spriteMaterial != null)
        {
            sprite.sharedMaterial = catalog.spriteMaterial;
        }

        // Real flee art keeps its palette; ghost roles stay lightly tinted.
        sprite.color = roleFrames != null && roleFrames.Length > 0
            ? Color.white
            : RoleColor(role);
        ApplySort();
        sprite.enabled = role != RoleId.None && LevelDirector.Active != null;
        ApplyAnimFrame(0);
        CacheHoldReach();
    }

    void CacheHoldReach()
    {
        float best = 0.45f;
        if (roleFrames != null)
        {
            for (int i = 0; i < roleFrames.Length; i++)
            {
                if (roleFrames[i] == null)
                {
                    continue;
                }

                var e = roleFrames[i].bounds.extents;
                best = Mathf.Max(best, e.x, e.y);
            }
        }
        else if (sprite != null && sprite.sprite != null)
        {
            var e = sprite.sprite.bounds.extents;
            best = Mathf.Max(e.x, e.y);
        }

        cachedHoldReach = Mathf.Clamp(best, 0.3f, 1.2f);
    }

    void FixedUpdate()
    {
        // A manual physics step does not refresh the interpolation history. Count real ticks.
        if (interpolationSettleTicks > 0)
            interpolationSettleTicks--;
    }

    void LateUpdate()
    {
        if (interpolationHeld && interpolationSettleTicks <= 0 && body != null)
        {
            var pose = body.position;
            body.interpolation = heldInterpolation;
            // Re-assigning the pose writes it as both the current and previous sample.
            body.position = pose;
            var shown = transform.position;
            shown.x = pose.x;
            shown.y = pose.y;
            transform.position = shown;
            Physics2D.SyncTransforms();
            interpolationHeld = false;
        }

        ApplySort();
        if (sprite == null || !sprite.enabled || Role.Value == RoleId.None)
            return;

        // Measuring a replicated position advances the sample. Share it across both animations.
        Vector2 direction = MeasureMoveDir(out float speed);
        TickWalkAnim(speed);
        TickMoveSway(direction, speed);
    }

    void TickWalkAnim(float speed)
    {
        if (roleFrames == null || roleFrames.Length <= 1)
        {
            return;
        }

        var feel = FeelSettings.Current;
        // Keep the same wing cycle through stops and turns. Idle drift stays at the hover rate.
        float hover = feel.idleAnimFps > 0.1f ? feel.idleAnimFps : 2.5f;
        float flight = feel.walkAnimFps > 0.1f ? feel.walkAnimFps : 5f;
        float fps = Mathf.Lerp(hover, flight, Mathf.InverseLerp(0.35f, feel.moveSpeed, speed));
        animPhase += Time.deltaTime * fps;
        int next = Mathf.FloorToInt(animPhase) % roleFrames.Length;
        if (next < 0)
        {
            next += roleFrames.Length;
        }

        if (next != animFrame)
        {
            animFrame = next;
            ApplyAnimFrame(animFrame);
        }
    }

    void TickMoveSway(Vector2 move, float speed)
    {
        if (visual == null)
        {
            return;
        }

        // Don't fight interact / wind-up punches on the visual.
        if (DOTween.IsTweening(visual))
        {
            return;
        }

        var feel = FeelSettings.Current;
        if (move.sqrMagnitude > 0.01f)
        {
            swayMoveDir = move;
        }

        float target = Mathf.Clamp01(speed / Mathf.Max(0.2f, feel.swayFullSpeed));
        swayWeight = Mathf.MoveTowards(swayWeight, target, Time.deltaTime * 5f);

        float facing = visual.localScale.x < 0f ? -1f : 1f;
        // The server already turned toward the input. Clients infer facing from replicated motion.
        if (!IsServer && Mathf.Abs(swayMoveDir.x) > 0.08f)
        {
            facing = swayMoveDir.x < 0f ? -1f : 1f;
        }

        // Continuous hover — this is what makes flight feel smooth between wing frames.
        float hz = Mathf.Max(0.4f, feel.swayHz > 0.1f ? feel.swayHz : 1.6f);
        swayPhase += Time.deltaTime * hz * Mathf.PI * 2f * Mathf.Lerp(0.7f, 1.15f, Mathf.Max(0.25f, swayWeight));
        float wave = Mathf.Sin(swayPhase);
        float floatAmp = feel.swayBob * Mathf.Lerp(1f, 2f, swayWeight);
        float floatY = wave * floatAmp;
        float driftX = -swayMoveDir.x * 0.04f * swayWeight;

        float leanTarget = 0f;
        if (swayWeight > 0.02f)
        {
            leanTarget = (-swayMoveDir.x * feel.swayTilt + swayMoveDir.y * feel.swayTilt * 0.4f) * swayWeight;
            leanTarget += wave * feel.swayTilt * 0.15f * swayWeight;
        }

        leanZ = Mathf.LerpAngle(leanZ, leanTarget, 1f - Mathf.Exp(-10f * Time.deltaTime));

        visual.localPosition = new Vector3(driftX, floatY, 0f);
        visual.localRotation = Quaternion.Euler(0f, 0f, leanZ);
        visual.localScale = new Vector3(facing, 1f, 1f);
    }

    Vector2 MeasureMoveDir(out float speed)
    {
        if (IsServer && Role.Value == RoleId.Present && body != null)
        {
            Vector2 v = body.linearVelocity;
            speed = v.magnitude;
            return speed > 0.05f ? v.normalized : Vector2.zero;
        }

        if (IsServer && Role.Value != RoleId.Present)
        {
            speed = followVelocity.magnitude;
            return speed > 0.05f ? followVelocity.normalized : Vector2.zero;
        }

        Vector3 pos = transform.position;
        if (!hasSwayPos)
        {
            lastSwayPos = pos;
            hasSwayPos = true;
            speed = 0f;
            return Vector2.zero;
        }

        Vector2 delta = (Vector2)(pos - lastSwayPos);
        lastSwayPos = pos;
        if (delta.sqrMagnitude > 4f)
        {
            speed = 0f;
            return Vector2.zero;
        }
        speed = delta.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
        return speed > 0.05f ? delta.normalized : Vector2.zero;
    }

    void ApplyAnimFrame(int index)
    {
        if (sprite == null || roleFrames == null || roleFrames.Length == 0)
        {
            return;
        }

        index = Mathf.Clamp(index, 0, roleFrames.Length - 1);
        var frame = roleFrames[index];
        if (frame != null)
        {
            sprite.sprite = frame;
        }
    }

    void ApplySort()
    {
        if (sprite == null)
        {
            return;
        }

        // Feet, not the body center: the sprite hangs below its pivot, and that
        // lower tile is the one the spirit is coming from.
        sprite.sortingOrder = WorldDepth.ForSpirit(SortRow, Role.Value);
        if (shade == null)
        {
            shade = new MaterialPropertyBlock();
        }

        sprite.GetPropertyBlock(shade);
        shade.SetFloat("_Life", Role.Value == RoleId.Present ? 1f : 0f);
        sprite.SetPropertyBlock(shade);
    }

    public int SortRow
    {
        get
        {
            // Idle bounds. Walk frames change the transparent edge and would pop the row.
            float drop = 0f;
            if (roleFrames != null && roleFrames.Length > 0 && roleFrames[0] != null)
            {
                drop = roleFrames[0].bounds.min.y;
            }
            else if (sprite != null && sprite.sprite != null)
            {
                drop = sprite.sprite.bounds.min.y;
            }

            return Mathf.FloorToInt(transform.position.y + drop);
        }
    }

    public static Color RoleColor(byte role)
    {
        switch (role)
        {
            case RoleId.Past: return RoleId.Accent(RoleId.Past);
            case RoleId.Future: return RoleId.Accent(RoleId.Future);
            case RoleId.Timekeeper: return RoleId.Accent(RoleId.Timekeeper);
            default: return RoleId.Accent(RoleId.Present);
        }
    }

    void Update()
    {
        if (!IsSpawned || ClientId.Value != NetworkManager.LocalClientId)
        {
            return;
        }

        if (Stage.IsPaused && SoloPlay.Active)
            return;

        var keyboard = Keyboard.current;
        if (Role.Value != RoleId.None && LevelDirector.AllowsControl && !Stage.IsPaused)
        {
            TryLocalMapPing();
        }

        if (keyboard == null || Role.Value == RoleId.None || !LevelDirector.AllowsControl || Stage.IsPaused)
        {
            if (Role.Value == RoleId.Present)
                SubmitInputRpc(Vector2.zero);
            if (pastHoldIndex >= 0)
                EndPastHold();
            waitForRelease = false;
            return;
        }

        var feel = FeelSettings.Current;

        if (Role.Value == RoleId.Present)
        {
            Vector2 move = Vector2.zero;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
            SubmitInputRpc(move.sqrMagnitude > 1f ? move.normalized : move);

            if (keyboard.eKey.wasPressedThisFrame)
            {
                LevelDirector.Active?.NoteLocalInteraction();
                InteractRpc();
                LocalPunch(feel.interactPunch, feel.interactDuration);
            }

            TickFootsteps(feel, move);
        }
        else if (Role.Value == RoleId.Past)
        {
            var director = LevelDirector.Active;
            var stage = Stage.Ensure();
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool mouseHeld = Mouse.current != null && Mouse.current.leftButton.isPressed && !overUi;
            bool keyHeld = keyboard.fKey.isPressed;
            if (director == null)
                return;

            if (pastHoldIndex >= 0)
            {
                bool valid = director.TryGetPieceAbility(pastHoldIndex, GameFlow.Instance, out var view, out byte flags, out _);
                bool busy = valid && (flags & (PieceFlags.Winding | PieceFlags.Open)) != 0;
                // Wait for acknowledgement before interpreting idle as a completed hold.
                if (!valid || !view.TaskRelevant || (!busy && (pastConfirmed ||
                    !PieceRules.CanPastWind(view.kind, flags) || Time.unscaledTime - requestedAt > 1f)))
                {
                    EndPastHold(cancelled: false);
                    waitForRelease = mouseHeld || keyHeld;
                }
                else if (busy)
                    pastConfirmed = true;
            }

            if (!keyHeld && !mouseHeld)
                waitForRelease = false;
            director.ClientTickPastAim(pastHoldIndex);
            if (waitForRelease)
                return;

            bool aimed = pastHoldIndex >= 0 || stage.PointerOverPastPane();
            bool wantHold = aimed && (mouseHeld || keyHeld);
            if (!wantHold)
            {
                if (pastHoldIndex >= 0)
                    EndPastHold(cancelled: true);
                return;
            }

            if (pastHoldIndex < 0)
            {
                // Same aim-and-hold as beams: wind while the button is down, then keep holding.
                int pick = director.HoveredPastIndex;
                if (pick >= 0)
                {
                    pastHoldIndex = pick;
                    requestedAt = Time.unscaledTime;
                    LocalPunch(feel.windupPressPunch, feel.windupPressDuration);
                }
            }

            if (pastHoldIndex >= 0)
                PastHoldRpc(pastHoldIndex, true);
        }
        else if (Role.Value == RoleId.Future)
        {
            TryMaterialize(keyboard);
        }
    }

    static int lastMaterializeFrame = -1;

    void TryMaterialize(Keyboard keyboard)
    {
        if (Role.Value != RoleId.Future || Time.frameCount == lastMaterializeFrame)
        {
            return;
        }

        var mouse = Mouse.current;
        var stage = Stage.Ensure();
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool onPane = !SoloPlay.SplitActive || stage.PointerOverFuturePane();
        bool leftClick = mouse != null && mouse.leftButton.wasPressedThisFrame && !overUi && onPane;
        bool key = keyboard != null && keyboard.qKey.wasPressedThisFrame;
        if (!leftClick && !key)
        {
            return;
        }

        var director = LevelDirector.Active;
        if (director == null)
        {
            return;
        }

        // Under Future's feet, from any pane. The cursor does not have to be on Future's view.
        int index = director.ResolveFutureActionIndex();
        if (index < 0 || !director.IsFutureRestoreTarget(index))
        {
            return;
        }

        lastMaterializeFrame = Time.frameCount;
        MaterializeRpc(index);
    }

    static int lastLocalPingFrame = -1;

    void TryLocalMapPing()
    {
        if (Time.frameCount == lastLocalPingFrame)
        {
            return;
        }

        var mouse = Mouse.current;
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool right = mouse != null && mouse.rightButton.wasPressedThisFrame && !overUi;
        if (!right)
        {
            return;
        }

        var stage = Stage.Ensure();
        if (!stage.TryLocalPing(out var world, out byte role))
        {
            return;
        }

        if (role == RoleId.None)
            role = Role.Value;

        lastLocalPingFrame = Time.frameCount;
        // Show + hear it this frame (3D at the mark). Server echo updates danger / remotes.
        var at = new Vector2(world.x, world.y);
        stage.SetPlayerPing(role, at, RoleId.PingColor(role), false);
        SoundPlayer.PlayPingAt(world, fromLocalPress: true);
        PingRpc(at, role);
    }

    void EndPastHold(bool cancelled = true)
    {
        if (cancelled && pastHoldIndex >= 0)
        {
            var director = LevelDirector.Active;
            var flow = GameFlow.Instance;
            bool open = false;
            float wound = 0f;
            if (director != null && director.level != null)
            {
                float windup = Mathf.Max(0.05f, director.level.windup);
                if (flow != null && director.TryGetPieceAbility(pastHoldIndex, flow, out _, out byte flags, out float until))
                {
                    open = (flags & PieceFlags.Open) != 0;
                    if ((flags & PieceFlags.Winding) != 0)
                    {
                        float left = Mathf.Max(0f, until - (float)flow.ServerNow);
                        wound = Mathf.Clamp(windup - left, 0f, windup);
                    }
                }

                if (!open)
                {
                    float held = Time.unscaledTime - requestedAt;
                    wound = Mathf.Clamp(Mathf.Max(wound, held), 0f, windup);
                }
            }

            if (open)
            {
                SoundPlayer.PlayRewindDrop();
            }
            else if (wound >= 0.08f)
            {
                SoundPlayer.PlayClockUnwind(wound);
            }
        }

        PastHoldRpc(-1, false);
        pastHoldIndex = -1;
        pastConfirmed = false;
    }

    void TickFootsteps(FeelSettings feel, Vector2 move)
    {
        if (move.sqrMagnitude < 0.2f || sprite == null || !sprite.enabled)
        {
            return;
        }

        if (Time.time < nextFootstep)
        {
            return;
        }

        nextFootstep = Time.time + Mathf.Max(0.08f, feel.footstepInterval);
        SoundPlayer.PlayFootstep(feel.footstepVolume);
    }

    void LocalPunch(float strength, float duration)
    {
        if (visual == null)
        {
            return;
        }

        float facing = FacingX;
        visual.DOKill(false);
        transform.DOKill(false);
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        visual.localRotation = Quaternion.identity;
        visual.localScale = new Vector3(facing, 1f, 1f);
        visual.DOPunchScale(new Vector3(0f, strength, 0f), duration, 6, 0.55f).SetLink(visual.gameObject);
    }

    /// <summary>Present's reaction when a hazard lands on them (squash, flash, camera already shakes).</summary>
    public void PlayHazardHit()
    {
        if (Role.Value != RoleId.Present || visual == null || sprite == null)
        {
            return;
        }

        var feel = FeelSettings.Current;
        float punch = Mathf.Max(0.14f, feel.hazardPunch);
        float duration = Mathf.Max(0.2f, feel.hazardDuration);
        float facing = FacingX;

        visual.DOKill(false);
        transform.DOKill(false);
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        visual.localRotation = Quaternion.identity;
        visual.localPosition = Vector3.zero;
        visual.localScale = new Vector3(facing, 1f, 1f);

        visual.DOPunchScale(new Vector3(punch * 1.7f, -punch * 1.25f, 0f), duration, 10, 0.72f)
            .SetLink(visual.gameObject);
        visual.DOShakeRotation(duration * 1.2f, new Vector3(0f, 0f, 24f), 14, 90f, false, ShakeRandomnessMode.Harmonic)
            .SetLink(visual.gameObject);
        visual.DOPunchPosition(new Vector3(0f, -0.22f, 0f), duration, 8, 0.55f)
            .SetLink(visual.gameObject);

        Color restore = roleFrames != null && roleFrames.Length > 0
            ? Color.white
            : RoleColor(Role.Value);
        sprite.DOKill();
        sprite.color = new Color(1f, 0.3f, 0.28f, 1f);
        sprite.DOColor(restore, duration * 1.45f).SetEase(Ease.OutQuad).SetLink(gameObject);
    }

    public void ShowForLevel()
    {
        if (sprite != null)
        {
            sprite.enabled = Role.Value != RoleId.None;
        }
    }

    public void ServerStop()
    {
        motor = default;
        pendingInput = Vector2.zero;
        if (body != null && body.linearVelocity.sqrMagnitude > 0f)
            body.linearVelocity = Vector2.zero;
    }

    public void ServerMove(bool escaping)
    {
        if (!IsServer || body == null || Role.Value != RoleId.Present)
        {
            return;
        }

        var feel = FeelSettings.Current;
        Vector2 input = ConsumeInput();
        if (input.sqrMagnitude > 0.0001f && body.IsSleeping())
            body.WakeUp();
        body.linearVelocity = motor.Step(body.linearVelocity, input, escaping, Time.fixedDeltaTime, feel);

        // Face the stick first so swaps (and the held item) don't wait on lagged velocity.
        if (visual != null)
        {
            float faceX = 0f;
            if (Mathf.Abs(input.x) > 0.01f)
            {
                faceX = input.x;
            }
            else if (Mathf.Abs(body.linearVelocity.x) > feel.faceFlipSpeed)
            {
                faceX = body.linearVelocity.x;
            }

            if (Mathf.Abs(faceX) > 0.01f)
            {
                Face(faceX);
            }
        }

        // Soft bounds: keep Present inside the level even if walls failed to spawn.
        var level = LevelDirector.Active != null ? LevelDirector.Active.level : null;
        if (level != null && level.width > 0 && level.height > 0)
        {
            var p = body.position;
            float pad = 0.4f;
            float nx = Mathf.Clamp(p.x, pad, level.width - pad);
            float ny = Mathf.Clamp(p.y, pad, level.height - pad);
            if (!Mathf.Approximately(nx, p.x) || !Mathf.Approximately(ny, p.y))
            {
                body.position = new Vector2(nx, ny);
                if (nx != p.x)
                {
                    body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                }

                if (ny != p.y)
                {
                    body.linearVelocity = new Vector2(body.linearVelocity.x, 0f);
                }
            }
        }
    }

    public void ServerPlace(Vector3 world)
    {
        if (!IsServer)
        {
            return;
        }

        world.z = 0f;
        ServerStop();
        followVelocity = Vector2.zero;
        if (body != null)
        {
            // Smoothing stays off until two real physics ticks have stored this pose.
            // Turning it on earlier keeps the pre-teleport sample, and standing still
            // never replaces that sample, so the first step always stutters.
            if (body.interpolation != RigidbodyInterpolation2D.None || interpolationHeld)
            {
                if (!interpolationHeld)
                    heldInterpolation = body.interpolation;
                body.interpolation = RigidbodyInterpolation2D.None;
                interpolationHeld = true;
                interpolationSettleTicks = 2;
            }

            body.position = world;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            if (body.bodyType == RigidbodyType2D.Dynamic)
            {
                body.sleepMode = RigidbodySleepMode2D.NeverSleep;
                body.WakeUp();
            }
        }

        transform.position = world;
        Physics2D.SyncTransforms();
        var sync = GetComponent<NetworkTransform>();
        if (sync != null && IsSpawned)
            sync.Teleport(world, Quaternion.identity, Vector3.one);
    }

    public bool HasDynamicBody => body != null && body.bodyType == RigidbodyType2D.Dynamic;

    public Vector2 PhysicsPosition => body != null ? body.position : (Vector2)transform.position;

    public void WarmupSweep()
    {
        if (!HasDynamicBody)
            return;

        // A resting step never casts. A short sweep pays for the first movement
        // check while Present is still hidden.
        body.sleepMode = RigidbodySleepMode2D.NeverSleep;
        body.WakeUp();
        body.linearVelocity = new Vector2(1.5f, 0.25f);
    }

    /// <summary>Put Present back on the pose a warmup step may have nudged.</summary>
    public void PinPhysics(Vector2 position)
    {
        if (body == null)
            return;

        if ((body.position - position).sqrMagnitude > 0.00000025f)
        {
            body.position = position;
            var pose = transform.position;
            pose.x = position.x;
            pose.y = position.y;
            transform.position = pose;
            Physics2D.SyncTransforms();
        }

        if (body.linearVelocity.sqrMagnitude > 0f)
            body.linearVelocity = Vector2.zero;
        if (Mathf.Abs(body.angularVelocity) > 0.0001f)
            body.angularVelocity = 0f;
    }

    /// <summary>Stable half-size from role frames (not the flapping frame, which jitters follow slots).</summary>
    public float HoldReach()
    {
        return cachedHoldReach > 0.05f ? cachedHoldReach : 0.45f;
    }

    /// <summary>Visual facing (+1 right, -1 left). Root scale stays 1 for networking.</summary>
    public float FacingX
    {
        get
        {
            if (visual != null && Mathf.Abs(visual.localScale.x) > 0.01f)
            {
                return visual.localScale.x < 0f ? -1f : 1f;
            }

            return transform.localScale.x < 0f ? -1f : 1f;
        }
    }

    /// <summary>
    /// Trail toward a world point (usually a delayed spot on Present's path).
    /// Wander only while Present is nearly still so chase stays readable.
    /// </summary>
    public void ServerFollow(Vector3 desiredWorld, float presentSpeed, float facing, float deltaTime, float driftScale = 1f)
    {
        if (!IsServer || Role.Value == RoleId.Present)
        {
            return;
        }

        var feel = FeelSettings.Current;
        TickCompanionSettle(feel, deltaTime, presentSpeed);

        Vector2 desired = (Vector2)desiredWorld;
        float still = 1f - Mathf.Clamp01(presentSpeed / 1.4f);
        float amp = (feel.companionDrift > 0.02f ? feel.companionDrift : 0.22f)
            * Mathf.Clamp01(driftScale)
            * still
            * 0.85f;
        if (amp > 0.01f)
        {
            Vector2 drift = CarolChaos.Wander(Time.time, companionPhase, amp);
            drift.x *= companionHzA / 0.85f;
            drift.y *= companionHzB / 1.7f;
            desired += settleOffset * (still * driftScale) + drift;
        }

        Vector2 current = body != null ? body.position : (Vector2)transform.position;
        float gap = Vector2.Distance(current, desired);
        float snap = feel.companionSnap > 0.5f ? feel.companionSnap : 2.2f;
        if (gap > snap)
        {
            ServerPlace(desired);
            Face(facing);
            return;
        }

        // Far = catch up; near = soft settle. Feels like jogging behind, not magnet-locked.
        float baseSmooth = feel.companionSmooth > 0.02f ? feel.companionSmooth : 0.11f;
        float smooth = Mathf.Lerp(1.15f, 0.7f, Mathf.Clamp01(gap / 1.4f)) * baseSmooth;
        smooth = Mathf.Max(0.04f, smooth * companionSmoothMul);
        float maxSpeed = feel.moveSpeed * Mathf.Lerp(1.25f, 1.7f, Mathf.Clamp01(gap / 1.8f));
        Vector2 next = Vector2.SmoothDamp(current, desired, ref followVelocity, smooth, maxSpeed, deltaTime);
        var world = new Vector3(next.x, next.y, 0f);
        transform.position = world;
        if (body != null)
        {
            body.position = next;
            body.linearVelocity = Vector2.zero;
        }

        // Face where they're actually going, not Present's flip.
        if (followVelocity.sqrMagnitude > 0.2f)
        {
            Face(followVelocity.x);
        }
        else if (Mathf.Abs(desired.x - current.x) > 0.08f)
        {
            Face(desired.x - current.x);
        }
        else
        {
            Face(facing);
        }
    }

    void TickCompanionSettle(FeelSettings feel, float deltaTime, float presentSpeed)
    {
        // Only fidget with settle while Present is idle / slow.
        if (presentSpeed > 0.55f)
        {
            settleTarget = Vector2.zero;
            settleOffset = Vector2.MoveTowards(settleOffset, Vector2.zero, deltaTime * 1.2f);
            return;
        }

        float every = feel.companionSettleEvery > 0.4f ? feel.companionSettleEvery : 2.8f;
        float radius = feel.companionSettleRadius > 0.05f ? feel.companionSettleRadius : 0.22f;
        if (Time.time >= nextSettleAt)
        {
            nextSettleAt = Time.time + CarolChaos.Range(every * 0.7f, every * 1.5f);
            settleTarget = Random.insideUnitCircle * radius * CarolChaos.Amount;
        }

        settleOffset = Vector2.MoveTowards(settleOffset, settleTarget, deltaTime * 0.4f);
    }

    void Face(float facing)
    {
        if (visual == null || Mathf.Abs(facing) < 0.01f)
        {
            return;
        }

        var scale = visual.localScale;
        scale.x = facing < 0f ? -1f : 1f;
        visual.localScale = scale;
    }

    [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
    void SubmitInputRpc(Vector2 input, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != ClientId.Value || Role.Value != RoleId.Present)
        {
            return;
        }

        pendingInput = Vector2.ClampMagnitude(input, 1f);
        lastInputTime = Time.unscaledTime;
    }

    public Vector2 ConsumeInput()
    {
        return Time.unscaledTime - lastInputTime <= 0.3f ? pendingInput : Vector2.zero;
    }

    [Rpc(SendTo.Server)]
    void InteractRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != ClientId.Value || Role.Value != RoleId.Present)
        {
            return;
        }

        LevelDirector.Active?.ServerInteract();
    }

    [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
    void PastHoldRpc(int pieceIndex, bool holding, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != ClientId.Value || Role.Value != RoleId.Past)
        {
            return;
        }

        LevelDirector.Active?.ServerPastHold(pieceIndex, holding);
    }

    [Rpc(SendTo.Server)]
    void MaterializeRpc(int pieceIndex, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != ClientId.Value || Role.Value != RoleId.Future)
        {
            return;
        }

        LevelDirector.Active?.ServerMaterialize(pieceIndex);
    }

    [Rpc(SendTo.Server)]
    void PingRpc(Vector2 world, byte role, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != ClientId.Value || Role.Value == RoleId.None)
        {
            return;
        }

        if (role == RoleId.None)
        {
            role = Role.Value;
        }

        GameFlow.Instance?.ServerPing(rpcParams.Receive.SenderClientId, world, role);
    }
}

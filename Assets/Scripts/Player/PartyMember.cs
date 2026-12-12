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
    MaterialPropertyBlock shade;
    Vector2 pendingInput;
    Vector2 followVelocity;
    ArtCatalog catalog;
    float nextFootstep;
    int pastHoldIndex = -1;
    bool pastHoldWasDown;
    bool soloPastLatched;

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
        sprite = GetComponent<SpriteRenderer>();
        var transformSync = GetComponent<NetworkTransform>();
        if (transformSync != null)
        {
            transformSync.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            transformSync.Interpolate = true;
            transformSync.PositionThreshold = 0.001f;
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
            transform.DOKill();
            transform.localScale = Vector3.one;
            transform.DOPunchScale(Vector3.one * feel.roleSelectPunch, feel.roleSelectDuration, 6, 0.6f).SetLink(gameObject);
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
        body.bodyType = present ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
        body.linearVelocity = Vector2.zero;
        body.linearDamping = 0f;
        body.interpolation = present ? RigidbodyInterpolation2D.Interpolate : RigidbodyInterpolation2D.None;
        var circle = GetComponent<CircleCollider2D>();
        if (circle != null)
        {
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
        sprite.sprite = SpriteFactory.Resolve(catalog != null ? catalog.ForRole(role) : null, RoleColor(role));
        if (catalog != null && catalog.spriteMaterial != null)
        {
            sprite.sharedMaterial = catalog.spriteMaterial;
        }

        sprite.color = RoleColor(role);
        ApplySort();
        sprite.enabled = role != RoleId.None && LevelDirector.Active != null;
    }

    void LateUpdate()
    {
        ApplySort();
    }

    void ApplySort()
    {
        if (sprite == null)
        {
            return;
        }

        sprite.sortingOrder = Role.Value == RoleId.Present ? 22 : 18;
        if (shade == null)
        {
            shade = new MaterialPropertyBlock();
        }

        sprite.GetPropertyBlock(shade);
        shade.SetFloat("_Life", Role.Value == RoleId.Present ? 1f : 0f);
        sprite.SetPropertyBlock(shade);
    }

    public static Color RoleColor(byte role)
    {
        switch (role)
        {
            case RoleId.Past: return new Color(0.55f, 0.75f, 1f, 0.55f);
            case RoleId.Future: return new Color(0.78f, 0.55f, 1f, 0.55f);
            default: return new Color(1f, 0.82f, 0.35f, 1f);
        }
    }

    void Update()
    {
        if (!IsSpawned || ClientId.Value != NetworkManager.LocalClientId)
        {
            return;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null || Role.Value == RoleId.None || !LevelDirector.AllowsControl)
        {
            SubmitInputRpc(Vector2.zero);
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
                LocalPunch(feel.interactPunch, feel.interactDuration);
                InteractRpc();
            }

            TickFootsteps(feel, move);
        }
        else if (Role.Value == RoleId.Past)
        {
            var director = LevelDirector.Active;
            var stage = Stage.Ensure();
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool mouseHeld = Mouse.current != null && Mouse.current.leftButton.isPressed && !overUi;
            bool mouseDown = mouseHeld && (pastHoldIndex >= 0 || stage.PointerOverPastPane());
            bool keyHeld = keyboard.fKey.isPressed;
            bool latchOk = SoloPlay.PastLatchAllowed;
            bool fToggle = latchOk && keyboard.fKey.wasPressedThisFrame;

            // Solo / Timekeeper: tap F to latch Past so the mouse is free for Future.
            if (fToggle)
            {
                if (soloPastLatched)
                {
                    soloPastLatched = false;
                }
                else
                {
                    int aim = pastHoldIndex >= 0
                        ? pastHoldIndex
                        : (director != null ? director.HoveredPastIndex : -1);
                    if (aim >= 0)
                    {
                        pastHoldIndex = aim;
                        soloPastLatched = true;
                        LocalPunch(feel.windupPressPunch, feel.windupPressDuration);
                    }
                }
            }

            // On the F toggle frame, ignore held F so unlatch sticks immediately.
            bool wantHold = mouseDown || (!fToggle && keyHeld) || soloPastLatched;
            director?.ClientTickPastAim(wantHold ? pastHoldIndex : -1);

            if (wantHold)
            {
                if (pastHoldIndex < 0 && director != null && director.HoveredPastIndex >= 0)
                {
                    pastHoldIndex = director.HoveredPastIndex;
                    if (!pastHoldWasDown)
                    {
                        LocalPunch(feel.windupPressPunch, feel.windupPressDuration);
                    }
                }

                if (pastHoldIndex >= 0)
                {
                    PastHoldRpc(pastHoldIndex, true);
                }
            }
            else if (pastHoldWasDown || soloPastLatched)
            {
                PastHoldRpc(-1, false);
                pastHoldIndex = -1;
                soloPastLatched = false;
            }
            else
            {
                pastHoldIndex = -1;
            }

            pastHoldWasDown = wantHold;
        }
        else if (Role.Value == RoleId.Future)
        {
            var director = LevelDirector.Active;
            director?.ClientTickFutureAim();
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            var mouse = Mouse.current;
            bool rightClick = mouse != null && mouse.rightButton.wasPressedThisFrame && !overUi;
            bool click = keyboard.qKey.wasPressedThisFrame || rightClick;
            if (click && director != null)
            {
                int index = director.ResolveFutureActionIndex();
                if (index >= 0)
                {
                    MaterializeRpc(index);
                }
            }
        }
    }

    void TickFootsteps(FeelSettings feel, Vector2 move)
    {
        var bank = SoundPlayer.Bank;
        if (bank == null || bank.footstep == null || move.sqrMagnitude < 0.2f || sprite == null || !sprite.enabled)
        {
            return;
        }

        if (Time.time < nextFootstep)
        {
            return;
        }

        nextFootstep = Time.time + Mathf.Max(0.08f, feel.footstepInterval);
        SoundPlayer.Play(bank.footstep, feel.footstepVolume, Random.Range(0.92f, 1.08f));
    }

    void LocalPunch(float strength, float duration)
    {
        float facing = transform.localScale.x < 0f ? -1f : 1f;
        transform.DOKill(false);
        transform.localScale = new Vector3(facing, 1f, 1f);
        transform.DOPunchScale(new Vector3(0f, strength, 0f), duration, 6, 0.55f).SetLink(gameObject);
    }

    public void ShowForLevel()
    {
        if (sprite != null)
        {
            sprite.enabled = Role.Value != RoleId.None;
        }
    }

    public void ServerMove(Vector2 input, float deltaTime)
    {
        if (!IsServer || body == null || Role.Value != RoleId.Present)
        {
            return;
        }

        var feel = FeelSettings.Current;
        Vector2 target = input * feel.moveSpeed;
        float rate = input.sqrMagnitude > 0.01f ? feel.acceleration : feel.deceleration;
        body.linearVelocity = Vector2.MoveTowards(body.linearVelocity, target, rate * deltaTime);

        // Face the stick first so swaps (and the held item) don't wait on lagged velocity.
        if (sprite != null)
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
                var scale = transform.localScale;
                scale.x = faceX < 0f ? -1f : 1f;
                transform.localScale = scale;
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
        followVelocity = Vector2.zero;
        transform.position = world;
        if (body != null)
        {
            body.position = world;
            body.linearVelocity = Vector2.zero;
        }
    }

    public void ServerFollow(Vector3 anchor, Vector2 slot, float facing, float deltaTime, float driftScale = 1f)
    {
        if (!IsServer || Role.Value == RoleId.Present)
        {
            return;
        }

        var feel = FeelSettings.Current;
        float phase = Role.Value == RoleId.Past ? 0.6f : 2.3f;
        float t = Time.time;
        float amp = feel.companionDrift * Mathf.Clamp01(driftScale);
        var drift = new Vector2(
            (Mathf.Sin(t * 0.85f + phase) * 0.65f + Mathf.Sin(t * 1.7f + phase * 2f) * 0.35f) * amp,
            (Mathf.Cos(t * 0.62f + phase) * 0.55f + Mathf.Sin(t * 1.3f + phase) * 0.25f) * amp);
        Vector2 desired = (Vector2)anchor + slot + drift;

        Vector2 current = body != null ? body.position : (Vector2)transform.position;
        if (Vector2.Distance(current, desired) > feel.companionSnap)
        {
            ServerPlace(desired);
            Face(facing);
            return;
        }

        float smooth = Mathf.Max(0.02f, feel.companionSmooth);
        Vector2 next = Vector2.SmoothDamp(current, desired, ref followVelocity, smooth, feel.moveSpeed * 1.25f, deltaTime);
        var world = new Vector3(next.x, next.y, 0f);
        transform.position = world;
        if (body != null)
        {
            body.position = next;
            body.linearVelocity = Vector2.zero;
        }

        float move = followVelocity.x;
        Face(Mathf.Abs(move) > 0.45f ? Mathf.Sign(move) : facing);
    }

    void Face(float facing)
    {
        if (sprite == null || Mathf.Abs(facing) < 0.01f)
        {
            return;
        }

        var scale = transform.localScale;
        scale.x = facing < 0f ? -Mathf.Abs(scale.x) : Mathf.Abs(scale.x);
        transform.localScale = scale;
    }

    [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
    void SubmitInputRpc(Vector2 input, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != ClientId.Value || Role.Value != RoleId.Present)
        {
            return;
        }

        pendingInput = input;
    }

    public Vector2 ConsumeInput()
    {
        return pendingInput;
    }

    [Rpc(SendTo.Server)]
    void InteractRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != ClientId.Value)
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
}

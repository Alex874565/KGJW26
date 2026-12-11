using DG.Tweening;
using UnityEngine;

public class PieceView : MonoBehaviour
{
    public PieceKind kind;
    public int interactiveIndex = -1;
    public string taskId;
    public Vector3 home;

    Transform visual;
    SpriteRenderer sprite;
    BoxCollider2D box;
    MaterialPropertyBlock block;
    byte lastFlags;
    bool pastHover;
    bool pastWindable;

    public void Setup(PlacedPiece piece, int interactive, ArtCatalog catalog)
    {
        kind = piece.kind;
        interactiveIndex = interactive;
        taskId = piece.taskId;
        home = transform.position;

        var visualGo = new GameObject("Visual");
        visual = visualGo.transform;
        visual.SetParent(transform, false);
        visual.localPosition = Vector3.zero;
        visual.localScale = Vector3.one;

        sprite = visualGo.AddComponent<SpriteRenderer>();
        block = new MaterialPropertyBlock();
        sprite.sprite = SpriteFactory.Resolve(catalog != null ? catalog.ForKind(kind) : null, Color.white);
        var mat = catalog != null ? catalog.spriteMaterial : null;
        if (mat == null)
        {
            mat = Resources.Load<Material>("Carol/SpriteColor");
        }

        if (mat == null)
        {
            var shader = Shader.Find("Carol/SpriteColor");
            if (shader != null)
            {
                mat = new Material(shader) { name = "SpriteColor Runtime" };
            }
        }

        if (mat != null)
        {
            sprite.sharedMaterial = mat;
        }

        sprite.sortingOrder = kind == PieceKind.Floor ? 0 : kind == PieceKind.Wall ? 2 : 5;
        box = gameObject.AddComponent<BoxCollider2D>();
        box.size = Vector2.one * 0.92f;
        ApplyFlags(0, true);
    }

    public void SetPastAim(bool windable, bool hovered)
    {
        if (pastWindable == windable && pastHover == hovered)
        {
            return;
        }

        pastWindable = windable;
        pastHover = hovered;
        RefreshLook(lastFlags);
    }

    public void ApplyFlags(byte flags, bool force)
    {
        if (!force && flags == lastFlags)
        {
            RefreshLook(flags);
            return;
        }

        bool wasOpen = (lastFlags & PieceFlags.Open) != 0;
        bool isOpen = (flags & PieceFlags.Open) != 0;
        bool becameTriggered = (flags & PieceFlags.Triggered) != 0 && (lastFlags & PieceFlags.Triggered) == 0;
        bool startedWind = (flags & PieceFlags.Winding) != 0 && (lastFlags & PieceFlags.Winding) == 0;
        lastFlags = flags;

        var feel = FeelSettings.Current;
        if (isOpen && !wasOpen)
        {
            transform.DOKill();
            Vector3 aside = home + (kind == PieceKind.FallenPath
                ? new Vector3(0f, feel.pathOpenLift, 0f)
                : new Vector3(feel.openSlideX, feel.openSlideY, 0f));
            transform.DOMove(aside, feel.openDuration).SetEase(Ease.OutBack).SetLink(gameObject);
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.pathOpen : null, 0.8f);
        }
        else if (!isOpen && wasOpen)
        {
            transform.DOKill();
            transform.DOMove(home, feel.closeDuration).SetEase(Ease.InQuad).SetLink(gameObject);
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.pathClose : null, 0.7f);
        }

        if (becameTriggered)
        {
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.hazard : null);
        }

        if (startedWind)
        {
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.windup : null, 0.55f);
        }

        if (visual != null)
        {
            visual.DOKill();
            visual.localPosition = Vector3.zero;
            visual.localScale = Vector3.one;
            visual.localRotation = Quaternion.identity;
        }

        RefreshLook(flags);
    }

    public void MarkTaskDone()
    {
        SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.taskDone : null);
    }

    void RefreshLook(byte flags)
    {
        if (sprite == null)
        {
            return;
        }

        bool triggered = (flags & PieceFlags.Triggered) != 0;
        bool open = (flags & PieceFlags.Open) != 0;
        bool solo = SoloPlay.Active;
        bool future = !solo && PartyMember.LocalRole == RoleId.Future;
        bool danger = PieceRules.IsDanger(kind) && !triggered;
        float gray = future && !danger ? 1f : 0f;
        float highlight = solo ? (danger ? 1f : 0f) : (future && danger ? 1f : 0f);
        float futureOnly = kind == PieceKind.FutureFall && !triggered ? 1f : 0f;

        float pastSelect = 0f;
        if (pastWindable && (flags & (PieceFlags.Winding | PieceFlags.Open)) == 0)
        {
            pastSelect = pastHover ? 1f : 0.65f;
        }

        float shinePhase = interactiveIndex * 0.371f + home.x * 0.173f + home.y * 0.251f;
        sprite.GetPropertyBlock(block);
        block.SetFloat("_Gray", gray);
        block.SetFloat("_Highlight", highlight);
        block.SetFloat("_FutureOnly", futureOnly);
        block.SetFloat("_UseCamFuture", solo ? 1f : 0f);
        block.SetFloat("_PastSelect", pastSelect);
        block.SetFloat("_PastShinePhase", shinePhase);
        sprite.SetPropertyBlock(block);
        if (triggered && (kind == PieceKind.FutureFall || kind == PieceKind.Crumble))
        {
            sprite.color = Tint(true);
        }
        else
        {
            sprite.color = Color.white;
        }

        if (kind == PieceKind.FutureFall && !triggered && !future && !solo)
        {
            var c = sprite.color;
            c.a = 0f;
            sprite.color = c;
        }

        if (box != null)
        {
            bool solid = kind == PieceKind.Wall || kind == PieceKind.House;
            if (kind == PieceKind.FallenObstacle) solid = !open;
            if (kind == PieceKind.FallenPath) solid = !open;
            if (kind == PieceKind.FutureFall) solid = triggered && !open;
            if (kind == PieceKind.Crumble) solid = triggered && !open;
            box.enabled = solid || PieceRules.IsDanger(kind) || PieceRules.IsAction(kind) || kind == PieceKind.Entrance;
            box.isTrigger = !solid;
        }
    }

    Color Tint(bool triggered)
    {
        switch (kind)
        {
            case PieceKind.Wall: return new Color(0.22f, 0.18f, 0.2f);
            case PieceKind.Floor: return new Color(0.28f, 0.36f, 0.3f);
            case PieceKind.FallenObstacle: return new Color(0.55f, 0.36f, 0.22f);
            case PieceKind.FallenPath: return new Color(0.12f, 0.14f, 0.18f);
            case PieceKind.FutureFall: return triggered ? new Color(0.55f, 0.36f, 0.22f) : new Color(1f, 0.35f, 0.2f);
            case PieceKind.Crumble: return triggered ? new Color(0.12f, 0.14f, 0.18f) : new Color(0.28f, 0.36f, 0.3f);
            case PieceKind.Entrance: return new Color(0.95f, 0.82f, 0.35f);
            case PieceKind.Tree: return new Color(0.25f, 0.6f, 0.32f);
            case PieceKind.House: return new Color(0.55f, 0.4f, 0.28f);
            case PieceKind.Door: return new Color(0.45f, 0.28f, 0.18f);
            default: return Color.white;
        }
    }

    void OnDestroy()
    {
        transform.DOKill();
        if (visual != null)
        {
            visual.DOKill();
        }
    }
}

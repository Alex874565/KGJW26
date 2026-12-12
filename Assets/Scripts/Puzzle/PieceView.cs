using DG.Tweening;
using UnityEngine;

public class PieceView : MonoBehaviour
{
    public PieceKind kind;
    public PieceKind look;
    public PieceKind doneLook;
    public int interactiveIndex = -1;
    public string taskId;
    public string needs;
    public string futureHint;
    public bool fragile;
    public Vector3 home;

    Transform visual;
    SpriteRenderer sprite;
    SpriteRenderer pastMark;
    SpriteRenderer futureMark;
    BoxCollider2D box;
    int spanX = 1;
    int spanY = 1;
    float drawScale = 1f;
    MaterialPropertyBlock block;
    byte lastFlags;
    bool pastHover;
    bool pastWindable;
    bool futureHover;
    bool offerHighlight;
    bool gateOpen;
    bool dropAnimating;
    bool pendingDrop;
    ArtCatalog catalog;

    public bool IsDropping => dropAnimating;

    public bool TakePendingDrop()
    {
        if (!pendingDrop)
        {
            return false;
        }

        pendingDrop = false;
        return true;
    }

    public void Setup(PlacedPiece piece, int interactive, ArtCatalog catalog)
    {
        kind = piece.kind;
        look = piece.look;
        doneLook = piece.doneLook;
        interactiveIndex = interactive;
        taskId = piece.taskId;
        needs = piece.needs;
        futureHint = piece.futureHint;
        fragile = piece.fragile;
        this.catalog = catalog;
        spanX = Mathf.Max(1, piece.UsedSpanX());
        spanY = Mathf.Max(1, piece.UsedSpanY());
        PieceKind art = ShownArt();
        drawScale = PieceLayout.DrawScale(art);
        home = transform.position;

        var visualGo = new GameObject("Visual");
        visual = visualGo.transform;
        visual.SetParent(transform, false);
        visual.localPosition = Vector3.zero;

        sprite = visualGo.AddComponent<SpriteRenderer>();
        block = new MaterialPropertyBlock();
        sprite.sprite = ArtSprite(catalog, art);
        visual.localScale = FitArtScale(sprite.sprite, art, spanX, spanY);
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

        sprite.sortingOrder = SortingOrder(kind);
        box = gameObject.AddComponent<BoxCollider2D>();
        box.size = Vector2.one * 0.92f;
        EnsureMarks();
        ApplyFlags(0, true);
    }

    void EnsureMarks()
    {
        bool wantsPast = kind == PieceKind.FallenObstacle
            || kind == PieceKind.FallenPath
            || kind == PieceKind.LostItem;
        // X marks danger only — not ghosts / picks Future has to stand on.
        bool wantsFuture = kind == PieceKind.FutureFall
            || kind == PieceKind.Crumble
            || fragile;

        if (wantsPast && pastMark == null)
        {
            pastMark = MakeMark("PastMark", SpriteFactory.PastClock(catalog), pastOnly: true);
        }

        if (wantsFuture && futureMark == null)
        {
            futureMark = MakeMark("FutureMark", SpriteFactory.FutureCross(catalog), pastOnly: false);
        }
    }

    SpriteRenderer MakeMark(string name, Sprite art, bool pastOnly)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = MarkLocalPos(pastOnly);
        go.transform.localScale = Vector3.one * (pastOnly ? PastClockScale() : FutureCrossScale());
        var mark = go.AddComponent<SpriteRenderer>();
        mark.sprite = art;
        mark.sortingOrder = 35;
        if (sprite != null && sprite.sharedMaterial != null)
        {
            mark.sharedMaterial = sprite.sharedMaterial;
        }

        var role = go.AddComponent<SoloRoleOnly>();
        role.pastOnly = pastOnly;
        role.futureOnly = !pastOnly;
        mark.enabled = false;
        return mark;
    }

    bool PastClockOverlaps => spanX > 1 || spanY > 1 || drawScale >= 0.85f;

    float ObjectSpan()
    {
        return Mathf.Min(
            Mathf.Max(0.25f, spanX * drawScale),
            Mathf.Max(0.25f, spanY * drawScale));
    }

    float PastClockScale()
    {
        float cell = ObjectSpan();
        if (PastClockOverlaps)
        {
            // Big mark sitting on the body.
            return Mathf.Clamp(cell * 0.72f, 0.55f, 1.05f);
        }

        // Small cue floating above smaller props.
        return Mathf.Clamp(cell * 0.38f, 0.18f, 0.32f);
    }

    float FutureCrossScale()
    {
        return Mathf.Clamp(ObjectSpan() * 0.85f, 0.7f, 1.15f);
    }

    /// <summary>
    /// Past: big overlapping on large props; small above small ones.
    /// Future X stays centered on the cell.
    /// </summary>
    Vector3 MarkLocalPos(bool pastClock)
    {
        if (!pastClock)
        {
            return Vector3.zero;
        }

        float visualH = Mathf.Max(0.2f, spanY * drawScale);
        if (PastClockOverlaps)
        {
            return Vector3.zero;
        }

        float clearance = PastClockScale() * 0.5f + 0.08f;
        return new Vector3(0f, visualH * 0.5f + clearance, 0f);
    }

    public bool IsGateOpen => gateOpen;

    public void SetGateOpen(bool open)
    {
        if (gateOpen == open)
        {
            return;
        }

        gateOpen = open;
        transform.DOKill();
        Vector3 target = open ? home + new Vector3(0.95f, 0.15f, 0f) : home;
        transform.DOMove(target, 0.35f).SetEase(Ease.OutQuad).SetLink(gameObject);
        RefreshLook(lastFlags);
    }

    public bool CoversWorldCell(int cellX, int cellY)
    {
        float minX = home.x - spanX * 0.5f;
        float minY = home.y - spanY * 0.5f;
        float maxX = home.x + spanX * 0.5f;
        float maxY = home.y + spanY * 0.5f;
        float cx = cellX + 0.5f;
        float cy = cellY + 0.5f;
        return cx >= minX && cx < maxX && cy >= minY && cy < maxY;
    }

    public void RefreshAssembleArt(bool complete)
    {
        if (sprite == null || catalog == null)
        {
            return;
        }

        PieceKind art = complete && doneLook != PieceKind.Floor ? doneLook : ShownArt();
        sprite.sprite = ArtSprite(catalog, art);
        visual.localScale = FitArtScale(sprite.sprite, art, spanX, spanY);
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

    public void SetFutureAim(bool hovered)
    {
        if (futureHover == hovered)
        {
            return;
        }

        futureHover = hovered;
        RefreshLook(lastFlags);
    }

    /// <summary>Soft “you can use this” pulse. Same look for every valid target — does not mark the puzzle answer.</summary>
    public void SetOfferHighlight(bool on)
    {
        if (offerHighlight == on)
        {
            return;
        }

        offerHighlight = on;
        RefreshLook(lastFlags);
    }

    /// <summary>Park a lost item on Present, on its socket, or back on its cell.</summary>
    public void PlaceAt(Vector3 world, bool riding)
    {
        if (dropAnimating && !riding)
        {
            return;
        }

        transform.DOKill();
        dropAnimating = false;
        world.z = 0f;
        transform.position = world;
        ResetVisualScale();
        if (sprite != null)
        {
            sprite.sortingOrder = riding ? 23 : SortingOrder(kind);
        }
    }

    /// <summary>Slide + scale punch from the current carry pose onto the ground or a socket.</summary>
    public void DropTo(Vector3 world)
    {
        world.z = 0f;
        home = world;
        pendingDrop = false;
        dropAnimating = true;
        transform.DOKill();
        if (visual != null)
        {
            visual.DOKill();
        }

        if (sprite != null)
        {
            sprite.sortingOrder = SortingOrder(kind);
        }

        var feel = FeelSettings.Current;
        float duration = Mathf.Max(0.08f, feel.dropSlideDuration);
        Vector3 rest = RestVisualScale();

        var move = transform.DOMove(world, duration).SetEase(Ease.OutCubic).SetLink(gameObject);
        if (visual != null)
        {
            visual.localScale = rest;
            var seq = DOTween.Sequence().SetLink(visual.gameObject);
            seq.Append(visual.DOScale(rest * feel.dropScalePop, duration * 0.35f).SetEase(Ease.OutQuad));
            seq.Append(visual.DOScale(rest * feel.dropScaleLand, duration * 0.35f).SetEase(Ease.InQuad));
            seq.Append(visual.DOScale(rest, duration * 0.3f).SetEase(Ease.OutBack));
            seq.OnComplete(() =>
            {
                dropAnimating = false;
                ResetVisualScale();
                transform.position = world;
            });
        }
        else
        {
            move.OnComplete(() =>
            {
                dropAnimating = false;
                transform.position = world;
            });
        }
    }

    Vector3 RestVisualScale()
    {
        PieceKind art = ShownArt();
        return FitArtScale(sprite != null ? sprite.sprite : null, art, spanX, spanY);
    }

    void ResetVisualScale()
    {
        if (visual == null)
        {
            return;
        }

        visual.DOKill();
        visual.localPosition = Vector3.zero;
        visual.localScale = RestVisualScale();
        visual.localRotation = Quaternion.identity;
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
        bool becameReal = (flags & PieceFlags.Materialized) != 0 && (lastFlags & PieceFlags.Materialized) == 0;
        bool becameCarried = (flags & PieceFlags.Carried) != 0 && (lastFlags & PieceFlags.Carried) == 0;
        bool releasedCarry = (lastFlags & PieceFlags.Carried) != 0 && (flags & PieceFlags.Carried) == 0;
        if (releasedCarry && (flags & PieceFlags.Materialized) != 0 && !dropAnimating)
        {
            pendingDrop = true;
        }

        lastFlags = flags;

        var feel = FeelSettings.Current;
        bool shifts = kind != PieceKind.LostItem;
        if (isOpen && !wasOpen)
        {
            if (shifts)
            {
                transform.DOKill();
                Vector3 aside = home + (kind == PieceKind.FallenPath
                    ? new Vector3(0f, feel.pathOpenLift, 0f)
                    : new Vector3(feel.openSlideX, feel.openSlideY, 0f));
                transform.DOMove(aside, feel.openDuration).SetEase(Ease.OutBack).SetLink(gameObject);
            }

            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.pathOpen : null, 0.8f);
        }
        else if (!isOpen && wasOpen && !becameReal)
        {
            if (shifts)
            {
                transform.DOKill();
                transform.DOMove(home, feel.closeDuration).SetEase(Ease.InQuad).SetLink(gameObject);
                SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.pathClose : null, 0.7f);
            }
            else
            {
                SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.pathClose : null, 0.45f);
            }
        }

        if (becameTriggered)
        {
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.hazard : null);
        }

        if (startedWind)
        {
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.windup : null, 0.55f);
        }

        if (becameReal)
        {
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.interact : null, 0.9f);
            if (visual != null)
            {
                visual.DOPunchScale(Vector3.one * feel.taskDonePunch, feel.taskDoneDuration, 6, 0.6f).SetLink(visual.gameObject);
            }
        }
        else if (becameCarried)
        {
            SoundPlayer.Play(SoundPlayer.Bank != null ? SoundPlayer.Bank.interact : null, 0.7f);
        }

        if (visual != null && !becameReal)
        {
            visual.DOKill();
            visual.localPosition = Vector3.zero;
            PieceKind art = ShownArt();
            visual.localScale = FitArtScale(sprite != null ? sprite.sprite : null, art, spanX, spanY);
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
        bool materialized = (flags & PieceFlags.Materialized) != 0;
        bool split = SoloPlay.SplitActive;
        bool future = !split && SoloPlay.LocalControls(RoleId.Future);
        bool past = !split && SoloPlay.LocalControls(RoleId.Past);
        bool danger = (PieceRules.IsDanger(kind) && !triggered) || (fragile && future);
        bool lost = kind == PieceKind.LostItem || kind == PieceKind.FuturePick;
        bool ghost = lost && !materialized && kind == PieceKind.LostItem;
        bool pickWait = kind == PieceKind.FuturePick && !materialized;
        // Clock / X marks carry danger — materialize uses FutureSelect (light blue), not red.
        float gray = future && !danger && !fragile ? 1f : 0f;
        float highlight = 0f;
        bool canFutureClick = futureHover && ((ghost && open) || pickWait);
        float futureSelect = canFutureClick ? 1f : 0f;

        // FutureFall and a not-yet-real Future pick stay on the Future camera only.
        float futureOnly = (kind == PieceKind.FutureFall && !triggered) || pickWait ? 1f : 0f;

        float echoGate = 0f;
        if (ghost)
        {
            echoGate = open ? 2f : 1f;
        }

        // Clock is the Past cue — keep only a faint warm rim on hover/busy.
        float pastSelect = 0f;
        bool pastBusy = (flags & (PieceFlags.Winding | PieceFlags.Open)) != 0;
        if (pastWindable && !pastBusy)
        {
            pastSelect = pastHover ? 0.22f : 0.08f;
        }
        else if (pastBusy && (kind == PieceKind.FallenObstacle || kind == PieceKind.FallenPath || kind == PieceKind.LostItem))
        {
            pastSelect = 0.14f;
        }

        float offer = offerHighlight ? 1f : 0f;
        float shinePhase = interactiveIndex * 0.371f + home.x * 0.173f + home.y * 0.251f;
        bool carried = (flags & PieceFlags.Carried) != 0;
        // Present draws at 22 — lift usable targets above so standing on them still reads.
        if (carried)
        {
            sprite.sortingOrder = 23;
        }
        else if (offerHighlight || canFutureClick)
        {
            sprite.sortingOrder = 26;
        }
        else
        {
            sprite.sortingOrder = SortingOrder(kind);
        }

        sprite.GetPropertyBlock(block);
        block.SetFloat("_Gray", gray);
        block.SetFloat("_Highlight", highlight);
        block.SetFloat("_FutureOnly", futureOnly);
        block.SetFloat("_UseCamFuture", 1f);
        block.SetFloat("_PastSelect", pastSelect);
        block.SetFloat("_FutureSelect", futureSelect);
        block.SetFloat("_PastShinePhase", shinePhase);
        block.SetFloat("_EchoGate", echoGate);
        block.SetFloat("_Offer", offer);
        block.SetFloat("_Life", ghost ? 0.9f : 0f);
        sprite.SetPropertyBlock(block);
        RefreshMarks(
            flags,
            triggered,
            open,
            materialized,
            SoloPlay.LocalControls(RoleId.Past),
            SoloPlay.LocalControls(RoleId.Future),
            ghost);
        if (ghost)
        {
            // Translucent, but still readable for Past aiming lost items.
            float ghostAlpha = open ? (canFutureClick ? 0.78f : 0.55f) : 0.42f;
            var ghostColor = canFutureClick
                ? new Color(0.82f, 0.94f, 1f, ghostAlpha)
                : new Color(0.72f, 0.86f, 1f, ghostAlpha);
            bool seeGhost = SoloPlay.LocalControls(RoleId.Past)
                || (open && SoloPlay.LocalControls(RoleId.Future));
            if (!seeGhost)
            {
                ghostColor.a = 0f;
            }

            sprite.color = ghostColor;
        }
        else if (pickWait && canFutureClick)
        {
            sprite.color = new Color(0.85f, 0.95f, 1f, 1f);
        }
        else if (triggered && (kind == PieceKind.FutureFall || kind == PieceKind.Crumble))
        {
            sprite.color = Tint(true);
        }
        else
        {
            sprite.color = Color.white;
        }

        // Walls are Collision / invisible blockers — not a drawn prop in SPRITES.md.
        // Only show a sprite if Art Catalog has one assigned.
        if (kind == PieceKind.Wall)
        {
            bool hasWallArt = catalog != null && catalog.wall != null;
            sprite.enabled = hasWallArt;
            if (!hasWallArt)
            {
                sprite.color = Color.clear;
            }
        }
        else
        {
            sprite.enabled = true;
        }

        bool seeFuture = SoloPlay.LocalControls(RoleId.Future);
        if (kind == PieceKind.FutureFall && !triggered && !seeFuture)
        {
            var c = sprite.color;
            c.a = 0f;
            sprite.color = c;
        }

        if (kind == PieceKind.ToolTarget && triggered)
        {
            var c = sprite.color;
            c.a = 0f;
            sprite.color = c;
        }

        if (box != null)
        {
            bool solid = kind == PieceKind.Wall || kind == PieceKind.House || PieceLayout.Blocks(kind);
            if (kind == PieceKind.FallenObstacle) solid = !open;
            if (kind == PieceKind.FallenPath) solid = !open;
            if (kind == PieceKind.FutureFall) solid = triggered && !open;
            if (kind == PieceKind.Crumble) solid = triggered && !open;
            if (kind == PieceKind.ToolTarget) solid = !triggered;
            if (kind == PieceKind.Gate) solid = !gateOpen;
            if (kind == PieceKind.Assemble && materialized) solid = PieceLayout.Blocks(doneLook != PieceKind.Floor ? doneLook : look);
            float fit = 0.92f;
            if (drawScale < 1f && !solid)
            {
                fit *= drawScale;
            }

            box.size = new Vector2(spanX * fit, spanY * fit);
            box.enabled = solid || PieceRules.IsDanger(kind) || PieceRules.IsAction(kind) || kind == PieceKind.Entrance
                || kind == PieceKind.Assemble || kind == PieceKind.ToolTarget || kind == PieceKind.Shard
                || kind == PieceKind.FuturePick || kind == PieceKind.LostItem || kind == PieceKind.ItemSocket;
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

    void RefreshMarks(
        byte flags,
        bool triggered,
        bool open,
        bool materialized,
        bool past,
        bool future,
        bool ghost)
    {
        EnsureMarks();
        bool pastBusy = (flags & (PieceFlags.Winding | PieceFlags.Open)) != 0;
        bool showPast = pastMark != null
            && past
            && (pastWindable || pastBusy || (ghost && !materialized));
        if (pastMark != null)
        {
            var role = pastMark.GetComponent<SoloRoleOnly>();
            if (role != null)
            {
                role.active = showPast;
            }

            pastMark.enabled = showPast;
            if (showPast)
            {
                pastMark.transform.localPosition = MarkLocalPos(pastClock: true);
                float baseScale = PastClockScale();
                float pulse = baseScale * (pastHover || pastBusy ? 1.08f : 1f);
                pulse += Mathf.Sin(Time.time * 2.2f + home.x) * baseScale * 0.03f;
                pastMark.transform.localScale = Vector3.one * pulse;
                float a = PastClockOverlaps
                    ? (pastHover || pastBusy ? 1f : 0.94f)
                    : (pastHover || pastBusy ? 0.92f : 0.8f);
                pastMark.color = new Color(1f, 0.9f, 0.72f, a);
                ClearMarkBlock(pastMark);
            }
        }

        bool pickWait = kind == PieceKind.FuturePick && !materialized;
        bool dangerMark = ((PieceRules.IsDanger(kind) && !triggered) || fragile) && !pickWait;
        bool showFuture = futureMark != null
            && future
            && (dangerMark || (ghost && open) || pickWait);
        if (futureMark != null)
        {
            var role = futureMark.GetComponent<SoloRoleOnly>();
            if (role != null)
            {
                role.active = showFuture;
            }

            futureMark.enabled = showFuture;
            if (showFuture)
            {
                futureMark.transform.localPosition = MarkLocalPos(pastClock: false);
                float pulse = FutureCrossScale() * (futureHover ? 1.12f : 1f);
                pulse += Mathf.Sin(Time.time * 2.4f + home.y) * 0.03f;
                futureMark.transform.localScale = Vector3.one * pulse;
                float a = futureHover ? 1f : 0.92f;
                futureMark.color = new Color(0.95f, 0.28f, 0.22f, a);
                ClearMarkBlock(futureMark);
            }
        }
    }

    void ClearMarkBlock(SpriteRenderer mark)
    {
        mark.GetPropertyBlock(block);
        block.SetFloat("_Gray", 0f);
        block.SetFloat("_Highlight", 0f);
        block.SetFloat("_FutureOnly", 0f);
        block.SetFloat("_UseCamFuture", 1f);
        block.SetFloat("_PastSelect", 0f);
        block.SetFloat("_FutureSelect", 0f);
        block.SetFloat("_EchoGate", 0f);
        block.SetFloat("_Offer", 0f);
        block.SetFloat("_Life", 1f);
        mark.SetPropertyBlock(block);
    }

    /// <summary>
    /// Placeholders are ~1×1 and get stretched to the span. Authored art that is already
    /// larger than one cell is uniformly fit inside the span so aspect stays correct.
    /// </summary>
    static Vector3 FitArtScale(Sprite artSprite, PieceKind art, int spanX, int spanY)
    {
        var placeholder = PieceLayout.VisualScale(art, spanX, spanY);
        if (artSprite == null)
        {
            return placeholder;
        }

        var size = artSprite.bounds.size;
        if (size.x <= 1.05f && size.y <= 1.05f)
        {
            return placeholder;
        }

        float draw = PieceLayout.DrawScale(art);
        float targetW = spanX * draw;
        float targetH = spanY * draw;
        float u = Mathf.Min(
            targetW / Mathf.Max(0.01f, size.x),
            targetH / Mathf.Max(0.01f, size.y));
        return new Vector3(u, u, 1f);
    }

    static Sprite ArtSprite(ArtCatalog source, PieceKind art)
    {
        var assigned = source != null ? source.ForKind(art) : null;
        if (assigned != null)
        {
            return assigned;
        }

        // No WALL placeholder — walls without catalog art stay collision-only.
        if (art == PieceKind.Wall)
        {
            return null;
        }

        if (art == PieceKind.FutureFall)
        {
            return SpriteFactory.VisionFall();
        }

        return SpriteFactory.Placeholder(art);
    }

    PieceKind ShownArt()
    {
        if (kind == PieceKind.LostItem || kind == PieceKind.FuturePick)
        {
            return PieceRules.LostLook(look);
        }

        if (kind == PieceKind.ItemSocket || kind == PieceKind.Assemble || kind == PieceKind.ToolTarget
            || kind == PieceKind.Gate || kind == PieceKind.Shard)
        {
            if (look != PieceKind.Floor)
            {
                return PieceRules.SocketLook(look);
            }
        }

        return kind;
    }

    static int SortingOrder(PieceKind kind)
    {
        if (kind == PieceKind.Floor || kind == PieceKind.ItemSocket)
        {
            return kind == PieceKind.ItemSocket ? 3 : 0;
        }

        if (kind == PieceKind.Wall || kind == PieceKind.House)
        {
            return 2;
        }

        if (kind == PieceKind.Fence)
        {
            // Above ground/road tilemaps so corridor blockers stay readable.
            return 8;
        }

        if (kind == PieceKind.LostItem || kind == PieceKind.FuturePick)
        {
            // Above floor props so dropped carryables stay readable.
            return 16;
        }

        if (kind == PieceKind.NpcMale || kind == PieceKind.NpcFemale)
        {
            return 12;
        }

        if (PieceLayout.Blocks(kind))
        {
            return 4;
        }

        return 5;
    }

    public float DistanceTo(Vector2 point)
    {
        Vector2 center = transform.position;
        if (spanX <= 1 && spanY <= 1)
        {
            return Vector2.Distance(point, center);
        }

        float dx = Mathf.Max(Mathf.Abs(point.x - center.x) - spanX * 0.5f, 0f);
        float dy = Mathf.Max(Mathf.Abs(point.y - center.y) - spanY * 0.5f, 0f);
        return Mathf.Sqrt(dx * dx + dy * dy);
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

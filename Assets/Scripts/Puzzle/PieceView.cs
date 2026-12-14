using DG.Tweening;
using UnityEngine;

public class PieceView : MonoBehaviour
{
    public PieceKind kind;
    public PieceKind look;
    public PieceKind doneLook;
    public int interactiveIndex = -1;
    public string taskId;
    public string clueLabel;
    public string needs;
    public string futureHint;
    public bool TaskRelevant { get; set; }
    public bool DangerNearby { get; set; }
    public float FreezeRemaining { get; set; }
    public bool fragile;
    public Vector3 home;
    public PlacedPiece Definition { get; private set; }
    public bool IsPickup => Definition.IsPickup;
    public bool Absorbed { get; private set; }
    public Vector3? DeliveryPosition { get; private set; }
    public const float SpentAlpha = 0.78f;

    Transform visual;
    Transform passageSlide;
    SpriteRenderer sprite;
    SpriteRenderer pastMark;
    SpriteRenderer futureMark;
    SpriteRenderer spawnMark;
    BoxCollider2D box;
    int spanX = 1;
    int spanY = 1;
    Vector2 artSize = Vector2.one;
    Vector3 artOffset;
    Vector3 restScale = Vector3.one;
    bool showingCompleteArt;
    bool spent;
    bool progressReady;
    float spentAt;
    bool replaced;
    bool buried;
    float deliveryScale = 1f;
    bool showingHazardRubble;
    MaterialPropertyBlock block;
    byte lastFlags;
    bool pastHover;
    bool pastWindable;
    bool futureHover;
    bool offerHighlight;
    bool gateOpen;
    bool dropAnimating;
    bool pendingDrop;
    bool inHand;
    public float looseDropAt = -1f;
    ArtCatalog catalog;

    public bool IsDropping => dropAnimating;

    public bool OverlapsFutureCard(Camera camera, Rect screenRect)
    {
        if (!TaskRelevant || spent || inHand || !isActiveAndEnabled || sprite == null
            || !sprite.enabled || sprite.sprite == null || sprite.color.a <= 0f)
            return false;

        // Solo renders Past's ghosts in the same scene. Only a reveal makes one visible to Future.
        if (PieceRules.IsEcho(kind) && (lastFlags & (PieceFlags.Open | PieceFlags.Materialized)) == 0)
            return false;
        // Check all candidates alike, including decoys. A fade must never identify the solution.
        if (!IsPickup && kind != PieceKind.Shard && kind != PieceKind.ToolTarget
            && kind != PieceKind.Speaker && !PieceRules.IsDanger(kind) && !Definition.shuffle)
            return false;

        var bounds = sprite.bounds;
        var min = camera.WorldToScreenPoint(bounds.min);
        var max = camera.WorldToScreenPoint(bounds.max);
        return max.z > 0f && screenRect.Overlaps(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
    }

    public bool OverlapsDrop(Vector2 center, PieceView item)
    {
        // Server placement must be independent of which spirit the host controls.
        if (Definition.IsDropSpot && Definition.PlaceObjectId == item.taskId)
            return false;
        if (Definition.IsPlate || Absorbed || replaced || gateOpen || (IsPickup && (lastFlags & PieceFlags.Materialized) == 0)
            || (kind == PieceKind.ToolTarget && (lastFlags & PieceFlags.Triggered) != 0))
            return false;
        Vector2 delta = center + (Vector2)item.artOffset - (Vector2)(home + artOffset);
        Vector2 half = (artSize * deliveryScale + item.artSize) * 0.5f;
        return Mathf.Abs(delta.x) < half.x + 0.04f && Mathf.Abs(delta.y) < half.y + 0.04f;
    }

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
        Definition = piece;
        kind = piece.kind;
        look = piece.look;
        doneLook = piece.doneLook;
        interactiveIndex = interactive;
        taskId = piece.taskId;
        clueLabel = piece.LegacyMemory ? "" : piece.label;
        needs = piece.needs;
        futureHint = piece.futureHint;
        fragile = piece.fragile;
        this.catalog = catalog;
        spanX = Mathf.Max(1, piece.UsedSpanX());
        spanY = Mathf.Max(1, piece.UsedSpanY());
        home = transform.position;

        // Slide only the artwork. A returning collider would sweep through adjacent tiles.
        if (kind == PieceKind.FallenObstacle || kind == PieceKind.FallenPath || PieceRules.IsDanger(kind))
        {
            passageSlide = new GameObject("PassageSlide").transform;
            passageSlide.SetParent(transform, false);
        }
        var visualGo = new GameObject("Visual");
        visual = visualGo.transform;
        visual.SetParent(passageSlide != null ? passageSlide : transform, false);
        visual.localPosition = Vector3.zero;

        sprite = visualGo.AddComponent<SpriteRenderer>();
        block = new MaterialPropertyBlock();
        SetArt(false);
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

        ApplyPropChaos();
        box = gameObject.AddComponent<BoxCollider2D>();
        box.size = Vector2.one * 0.92f;
        EnsureMarks();
        ApplyFlags(0, true);
        ApplyDepth();
    }

    void LateUpdate()
    {
        // Linked passages can close again. Keep collision at the doorway while the art slides.
        if (box != null && box.enabled && Definition.HasLink && kind == PieceKind.Gate)
        {
            Vector2 offset = home - transform.position;
            if (box.offset != offset)
                box.offset = offset;
        }
        ApplyDepth();
    }

    void ApplyPropChaos()
    {
        if (visual == null || sprite == null)
        {
            return;
        }

        // Hazards / gates stay aligned to the grid; scenic props get life.
        if (Definition.IsPlate || PieceRules.IsDanger(kind)
            || kind == PieceKind.Assemble || kind == PieceKind.ItemSocket
            || PieceLayout.IsTree(kind) || kind == PieceKind.SolidProp || IsPickup
            || kind == PieceKind.FallenObstacle
            || kind == PieceKind.FallenPath
            || kind == PieceKind.Wall
            || kind == PieceKind.Library
            || kind == PieceKind.Entrance
            || kind == PieceKind.Floor)
        {
            return;
        }

        float weight = FeelSettings.Current.propChaos * CarolChaos.Amount;
        if (weight < 0.05f)
        {
            return;
        }

        float rot = CarolChaos.Range(-7f, 7f) * weight;
        float scale = 1f + CarolChaos.Range(-0.05f, 0.07f) * weight;
        visual.localRotation = Quaternion.Euler(0f, 0f, rot);
        restScale *= scale;
        visual.localScale = restScale;
        sprite.color = CarolChaos.Tint(sprite.color, 0.015f * weight, 0.05f * weight);
    }

    static Sprite drawnClock;

    Sprite PastClockArt()
    {
        var assigned = catalog != null ? catalog.pastMark : null;
        if (assigned != null && assigned.name.IndexOf("exclamation", System.StringComparison.OrdinalIgnoreCase) < 0)
        {
            return assigned;
        }

        if (drawnClock == null)
        {
            drawnClock = MakeDrawnClock();
        }

        return drawnClock;
    }

    static Sprite MakeDrawnClock()
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        var rim = new Color32(92, 58, 28, 255);
        var hand = new Color32(48, 28, 14, 255);
        var face = new Color32(245, 224, 186, 220);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int dx = x - 16;
                int dy = y - 16;
                int r2 = dx * dx + dy * dy;
                if (r2 <= 121 && r2 >= 81)
                {
                    pixels[y * size + x] = rim;
                }
                else if (r2 < 81)
                {
                    pixels[y * size + x] = face;
                }
            }
        }

        DrawClockLine(pixels, size, 16, 16, 16, 8, hand);
        DrawClockLine(pixels, size, 16, 16, 22, 13, hand);
        texture.SetPixels32(pixels);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        sprite.name = "past-clock";
        return sprite;
    }

    static void DrawClockLine(Color32[] pixels, int size, int x0, int y0, int x1, int y1, Color32 color)
    {
        int dx = Mathf.Abs(x1 - x0);
        int dy = Mathf.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;
        while (true)
        {
            if ((uint)x0 < (uint)size && (uint)y0 < (uint)size)
            {
                pixels[y0 * size + x0] = color;
            }

            if (x0 == x1 && y0 == y1)
            {
                break;
            }

            int e2 = err * 2;
            if (e2 > -dy)
            {
                err -= dy;
                x0 += sx;
            }

            if (e2 < dx)
            {
                err += dx;
                y0 += sy;
            }
        }
    }

    static Sprite noUseMark;

    static Sprite NoUseMark()
    {
        if (noUseMark != null)
            return noUseMark;

        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        var red = new Color32(255, 54, 46, 255);
        var outline = new Color32(75, 12, 24, 255);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x - 15.5f, dy = y - 15.5f;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            float slash = Mathf.Abs(dx + dy) * 0.7071f;
            if (radius <= 14f && (radius >= 10f || slash <= 2f))
                pixels[y * size + x] = red;
            else if (radius <= 15f && (radius >= 9f || slash <= 3f))
                pixels[y * size + x] = outline;
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        noUseMark = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        noUseMark.name = "future-do-not-use";
        return noUseMark;
    }

    void EnsureMarks()
    {
        bool wantsPast = kind == PieceKind.FallenObstacle
            || PieceRules.IsDanger(kind)
            || kind == PieceKind.FallenPath || kind == PieceKind.Speaker
            || PieceRules.IsEcho(kind);
        bool hazard = PieceRules.IsDanger(kind);
        bool wantsFuture = hazard || Definition.shuffle || fragile || WrongChoice;

        if (wantsPast && pastMark == null)
        {
            var clock = PastClockArt();
            if (clock != null)
            {
                pastMark = MakeMark("PastMark", clock, pastOnly: true);
            }
        }

        if (wantsFuture && futureMark == null)
        {
            var warning = !hazard ? NoUseMark() : catalog != null ? catalog.candyCross : null;
            if (warning != null)
                futureMark = MakeMark("FutureMark", warning, pastOnly: false);
        }

        if ((kind == PieceKind.FuturePick || PieceRules.IsEcho(kind)) && spawnMark == null
            && catalog != null && catalog.futureMark != null)
        {
            spawnMark = MakeMark("SpawnMark", catalog.futureMark, pastOnly: false);
        }
    }

    SpriteRenderer MakeMark(string name, Sprite art, bool pastOnly)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = MarkLocalPos(pastOnly);
        go.transform.localScale = Vector3.one * (pastOnly ? PastClockScale() : FutureMarkScale());
        var mark = go.AddComponent<SpriteRenderer>();
        mark.sprite = art;
        mark.sortingOrder = 0;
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

    // Fragile is a private warning. An intact decoy can still fail a delivery by task ID.
    bool WrongChoice => kind == PieceKind.Speaker && string.IsNullOrEmpty(Definition.taskId);

    // Crates and gates take the clock on the drawing. Ghosts take it just above.
    bool ClockSitsOnObject => kind == PieceKind.FallenObstacle || kind == PieceKind.FallenPath
        || kind == PieceKind.Speaker;

    float ObjectSpan() => Mathf.Max(0.25f, Mathf.Min(artSize.x, artSize.y));

    float PastClockScale()
    {
        float cell = ObjectSpan();
        if (ClockSitsOnObject)
        {
            return Mathf.Clamp(cell * 0.72f, 0.62f, 1.05f);
        }

        return Mathf.Clamp(Mathf.Max(0.5f, cell * 0.62f), 0.48f, 0.72f);
    }

    float FutureMarkScale()
    {
        return Mathf.Clamp(ObjectSpan() * 0.85f, 0.7f, 1.15f);
    }

    /// <summary>
    /// Past: big overlapping on large props; small above small ones.
    /// Future warnings stay centered on the object.
    /// </summary>
    Vector3 MarkLocalPos(bool pastClock)
    {
        if (!pastClock || ClockSitsOnObject)
            return artOffset;

        float clearance = PastClockScale() * 0.22f + 0.02f;
        return artOffset + Vector3.up * (artSize.y * 0.5f + clearance);
    }

    public float AimDistance(Vector2 world, bool past)
    {
        float distance = DistanceTo(world);
        if (past && pastMark != null)
            distance = Mathf.Min(distance, Vector2.Distance(world, pastMark.transform.position));
        else if (futureMark != null)
            distance = Mathf.Min(distance, Vector2.Distance(world, futureMark.transform.position));
        return distance;
    }

    public bool IsGateOpen => gateOpen;

    public void SetGateOpen(bool open, bool slideLeft)
    {
        if (gateOpen == open)
        {
            return;
        }

        gateOpen = open;
        transform.DOKill();
        Vector3 target = open ? home + new Vector3(slideLeft ? -0.95f : 0.95f, 0.15f, 0f) : home;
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

    public void SetProgress(LevelDefinition level, ulong done)
    {
        bool wasSpent = spent;
        spent = level.IsSpent(Definition, done);
        if (spent && !wasSpent)
            spentAt = progressReady ? Time.time : -1f;
        progressReady = true;
        replaced = spent && LevelDefinition.ReplaceSocket(Definition);
        if (kind == PieceKind.Assemble)
        {
            bool underSnow = level.IsBuried(Definition, done);
            if (underSnow != buried || spent != showingCompleteArt)
            {
                buried = underSnow;
                SetArt(spent);
            }
        }

        if (!IsPickup)
            return;

        Absorbed = false;
        DeliveryPosition = null;
        deliveryScale = 1f;
        if (!spent)
            return;
        Absorbed = !TryDelivery(level, done, Definition, artSize, catalog, out var position, out deliveryScale);
        DeliveryPosition = position;
    }

    // A null position keeps tools at their saved drop point. Integrated parts have no loose sprite.
    public static bool TryDelivery(LevelDefinition level, ulong done, PlacedPiece item, Vector2 size,
        ArtCatalog catalog, out Vector3? position, out float scale)
    {
        position = null;
        scale = 1f;
        // A ground place keeps the chair where Present put it down.
        if (level != null && level.HasGroundPlacement(item.taskId))
            return true;
        var target = level.DeliveryTarget(item.taskId);
        if (target == null)
            return true;
        if (target.kind == PieceKind.Gate)
            return false;
        if (target.kind == PieceKind.Assemble && level.IsSpent(target, done))
        {
            bool keepAccessories = target.look == PieceKind.Tree
                || target.look == PieceKind.Table
                || (target.look == PieceKind.SnowmanBroken && catalog != null
                    && catalog.snowmanBuilt == null);
            if (!keepAccessories)
                return false;
        }
        position = level.FootprintCenter(target);
        if (LevelDefinition.ReplaceSocket(target))
            return true;
        ResolveArt(target, catalog, false, false, out var targetSize);
        var pose = DeliveryPose.Fit(item, size, target, targetSize, catalog != null && catalog.snowmanBroken != null);
        position += (Vector3)pose.offset;
        scale = pose.scale;
        return true;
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
        if (riding)
        {
            ApplyCarryScale();
        }
        else
        {
            ResetVisualScale();
        }

        inHand = riding;
    }

    void ApplyCarryScale()
    {
        if (visual == null)
        {
            return;
        }

        visual.DOKill();
        float scale = FeelSettings.Current.carryScale;
        if (scale < 0.35f)
        {
            scale = 0.62f;
        }

        // Keep small items readable in hand and oversized art clear of the player's face.
        float side = Mathf.Max(artSize.x, artSize.y);
        if (side > 0f)
            scale = Mathf.Min(1f, Mathf.Clamp(side * scale, 0.45f, 0.85f) / side);
        visual.localPosition = Vector3.zero;
        visual.localRotation = Quaternion.identity;
        visual.localScale = restScale * scale;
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

        inHand = false;

        var feel = FeelSettings.Current;
        float duration = Mathf.Max(0.08f, feel.dropSlideDuration);
        Vector3 rest = restScale * deliveryScale;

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

    void ResetVisualScale()
    {
        if (visual == null)
        {
            return;
        }

        visual.DOKill();
        visual.localPosition = artOffset;
        visual.localScale = restScale * deliveryScale;
        visual.localRotation = Quaternion.identity;
    }

    public void ApplyFlags(byte flags, bool force)
    {
        if (!force && flags == lastFlags)
        {
            RefreshLook(flags);
            return;
        }

        byte previousFlags = lastFlags;
        bool wasOpen = PieceRules.PassageOpen(kind, previousFlags);
        bool isOpen = PieceRules.PassageOpen(kind, flags);
        bool becameTriggered = (flags & PieceFlags.Triggered) != 0 && (lastFlags & PieceFlags.Triggered) == 0;
        bool startedWind = (flags & PieceFlags.Winding) != 0 && (lastFlags & PieceFlags.Winding) == 0;
        bool becameReal = !Definition.HasLink && (flags & PieceFlags.Materialized) != 0 && (lastFlags & PieceFlags.Materialized) == 0;
        bool becameCarried = (flags & PieceFlags.Carried) != 0 && (lastFlags & PieceFlags.Carried) == 0;
        bool releasedCarry = (lastFlags & PieceFlags.Carried) != 0 && (flags & PieceFlags.Carried) == 0;
        if (releasedCarry && (flags & PieceFlags.Materialized) != 0 && !dropAnimating)
        {
            pendingDrop = true;
        }

        lastFlags = flags;

        if (Definition.IsPlate)
        {
            bool pressed = (flags & PieceFlags.PlatePressed) != 0;
            SetArt(pressed);
            if (!force && becameTriggered)
                SoundPlayer.PlayPlate();
            RefreshLook(flags);
            return;
        }

        var feel = FeelSettings.Current;
        bool shifts = PieceRules.IsPassage(kind, flags) || PieceRules.IsPassage(kind, previousFlags);
        if (isOpen && !wasOpen)
        {
            if (shifts)
            {
                passageSlide.DOKill();
                bool lift = kind == PieceKind.FallenPath || kind == PieceKind.Crumble;
                Vector3 aside = lift ? new Vector3(0f, feel.pathOpenLift, 0f)
                    : new Vector3(feel.openSlideX, feel.openSlideY, 0f);
                passageSlide.DOLocalMove(aside, feel.openDuration).SetEase(Ease.OutBack).SetLink(gameObject);
            }

            SoundPlayer.PlayCling(reverse: false);
        }
        else if (!isOpen && wasOpen && !becameReal)
        {
            if (shifts)
            {
                passageSlide.DOKill();
                passageSlide.DOLocalMove(Vector3.zero, feel.closeDuration).SetEase(Ease.InQuad).SetLink(gameObject);
            }

            SoundPlayer.PlayCling(reverse: true);
        }

        if (force && PieceRules.IsDanger(kind) && (flags & PieceFlags.Triggered) != 0 && !becameTriggered)
        {
            // Save / late join already triggered — don't keep the red stain as a solid wall.
            SetArt(false);
        }

        if (startedWind)
        {
            SoundPlayer.PlayWindup();
        }

        if (becameReal && !Definition.startsReal && (!Definition.shuffle || IsPickup))
        {
            SoundPlayer.PlayMaterialize();
            if (visual != null)
            {
                visual.DOPunchScale(Vector3.one * feel.taskDonePunch, feel.taskDoneDuration, 6, 0.6f).SetLink(visual.gameObject);
            }
        }
        else if (becameCarried)
        {
            SoundPlayer.PlayInteract(0.75f);
        }

        if (PieceRules.IsDanger(kind) && (flags & PieceFlags.Triggered) == 0)
        {
            hazardFading = false;
            hazardFade = 1f;
            fallAnimating = false;
        }

        bool falling = becameTriggered && PieceRules.IsDanger(kind);
        if (visual != null && !becameReal && !falling)
        {
            fallAnimating = false;
            visual.DOKill();
            visual.localPosition = artOffset;
            visual.localScale = restScale;
            visual.localRotation = Quaternion.identity;
        }

        RefreshLook(flags);
        if (falling)
            PlayHazardFall();
    }

    bool fallAnimating;
    bool hazardFading;
    float hazardFade = 1f;
    // crash.mp3 whooshes, then a thump at about 0.42s. The motion lands with the whoosh.
    const float HazardFallSeconds = 0.42f;
    const float HazardFadeSeconds = 0.32f;

    void PlayHazardFall()
    {
        SoundPlayer.PlayHazardWhoosh();
        if (visual == null)
            return;

        fallAnimating = true;
        hazardFading = false;
        hazardFade = 1f;
        visual.DOKill();
        if (sprite != null)
            sprite.enabled = true;
        Vector3 landed = artOffset;
        visual.localPosition = landed + new Vector3(0f, 2.8f, 0f);
        visual.localScale = restScale * 1.15f;
        visual.DOScale(restScale, HazardFallSeconds).SetEase(Ease.InQuad).SetLink(visual.gameObject);
        visual.DOLocalMove(landed, HazardFallSeconds).SetEase(Ease.InQuad).SetLink(visual.gameObject).OnComplete(() =>
        {
            fallAnimating = false;
            // The wreck stays. The squash, flash, and fade are only for a body caught under it.
            if (!HazardCaughtPresent())
            {
                if (visual != null)
                {
                    visual.localPosition = landed;
                    visual.localScale = restScale;
                }

                return;
            }

            visual.DOPunchScale(Vector3.one * 0.22f, 0.16f, 5, 0.6f).SetLink(visual.gameObject);
            Stage.Ensure().Shake();
            PartyMember.WithRole(RoleId.Present)?.PlayHazardHit();
            hazardFading = true;
            DOTween.To(() => hazardFade, value => hazardFade = value, 0f, HazardFadeSeconds)
                .SetTarget(visual)
                .SetLink(visual.gameObject)
                .OnComplete(() =>
                {
                    hazardFade = 0f;
                    if (sprite != null)
                        sprite.enabled = false;
                });
        });
    }

    static bool HazardCaughtPresent()
    {
        var flow = GameFlow.Instance;
        return flow != null && flow.IsSpawned && flow.HitFallStart.Value >= 0d
            && flow.ServerNow < flow.HitFallStart.Value + GameFlow.HitFallSeconds + 0.2d;
    }

    void RefreshLook(byte flags)
    {
        if (sprite == null)
        {
            return;
        }

        bool triggered = (flags & PieceFlags.Triggered) != 0;
        bool open = PieceRules.PassageOpen(kind, flags);
        bool materialized = (flags & PieceFlags.Materialized) != 0;
        bool wantRubble = PieceRules.IsDanger(kind) && triggered;
        if (wantRubble != showingHazardRubble)
        {
            showingHazardRubble = wantRubble;
            SetArt(false);
        }

        if (Definition.shuffle)
            fragile = (flags & (IsPickup ? PieceFlags.Working : PieceFlags.Materialized)) == 0;
        bool split = SoloPlay.SplitActive;
        bool future = !split && SoloPlay.LocalControls(RoleId.Future);
        bool past = !split && SoloPlay.LocalControls(RoleId.Past);
        bool danger = (DangerNearby && PieceRules.IsDanger(kind) && !triggered && !open) || (TaskRelevant && (fragile || WrongChoice) && future);
        bool ghost = !materialized && PieceRules.IsEcho(kind);
        bool pickWait = kind == PieceKind.FuturePick && !materialized;
        // Clock / X marks carry danger — materialize uses FutureSelect (light blue), not red.
        // Give the new artwork a beat in full color as it lands. Restored props start faded.
        // Parts sitting on an assembly stay solid.
        var board = LevelDirector.Active != null ? LevelDirector.Active.level : null;
        float fade = spent && !SitsOnAssembly(board, Definition) && !LevelDefinition.IsLit(Definition, spent)
            ? Mathf.SmoothStep(0f, 1f, (Time.time - spentAt - 0.15f) / 0.35f) : 0f;
        bool canFutureClick = futureHover && PieceRules.CanRestore(Definition, flags);
        float futureSelect = canFutureClick ? 1f : 0f;

        // Until triggered, both kinds of danger look like ordinary floor to the other roles.
        // While Past is holding one, keep it up as a grey ghost instead of removing it.
        bool hiddenDanger = PieceRules.IsDanger(kind) && !triggered;
        bool heldHazard = hiddenDanger && (flags & (PieceFlags.Winding | PieceFlags.Open)) != 0;
        float highlight = hiddenDanger && !heldHazard ? 1f : 0f;
        bool futureVisionOnly = (hiddenDanger && !heldHazard) || pickWait;
        float futureOnly = futureVisionOnly ? 1f : 0f;
        float gray = heldHazard ? 1f : (future && !danger ? 1f : 0.72f * fade);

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
        else if (pastBusy)
        {
            pastSelect = 0.14f;
        }

        bool powered = kind == PieceKind.Speaker && open;
        float offer = (offerHighlight || powered) && !spent ? 1f : 0f;
        float shinePhase = interactiveIndex * 0.371f + home.x * 0.173f + home.y * 0.251f;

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
        block.SetFloat("_Mute", hiddenDanger && open ? 1f : 0f);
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
        else if (heldHazard)
        {
            sprite.color = new Color(0.72f, 0.72f, 0.74f, open ? 0.38f : 0.55f);
        }
        else
        {
            sprite.color = RestColor(Definition, catalog, spent, fade);
        }

        // Walls are Collision / invisible blockers — not a drawn prop in SPRITES.md.
        // Only show a sprite if Art Catalog has one assigned.
        bool localSeesFutureVision = SoloPlay.SplitActive || SoloPlay.LocalControls(RoleId.Future);
        bool pingedDanger = hiddenDanger && (flags & (PieceFlags.Warned | PieceFlags.Winding | PieceFlags.Open)) != 0;
        if (kind == PieceKind.Wall)
        {
            bool hasWallArt = catalog != null && catalog.wall != null;
            sprite.enabled = hasWallArt;
            if (!hasWallArt)
            {
                sprite.color = Color.clear;
            }
        }
        else if (!heldHazard && futureVisionOnly && (!localSeesFutureVision || (hiddenDanger && !pingedDanger && (!DangerNearby || open))))
        {
            // Hard hide on Present/Past clients — alpha-only left a soft red stain visible.
            sprite.enabled = false;
            sprite.color = Color.clear;
        }
        else
        {
            sprite.enabled = true;
        }

        if (Definition.IsPlate)
        {
            bool pressed = (flags & PieceFlags.PlatePressed) != 0;
            sprite.color = pressed ? new Color(0.72f, 0.58f, 0.42f, 1f) : Color.white;
        }

        // A remembered chair is a floor ghost for Past only. Present drops the real chair on this cell.
        if (kind == PieceKind.PictureSpot && look == PieceKind.Chair)
        {
            var gate = sprite.GetComponent<SoloRoleOnly>();
            if (gate == null)
                gate = sprite.gameObject.AddComponent<SoloRoleOnly>();
            gate.pastOnly = true;
            gate.futureOnly = false;
            gate.presentOnly = false;
            gate.pastAndFuture = false;
            gate.hideFromPresent = false;
            gate.active = true;
            if (!SoloPlay.SplitActive)
                sprite.enabled = SoloPlay.LocalControls(RoleId.Past)
                    && !SoloPlay.LocalControls(RoleId.Present)
                    && !SoloPlay.LocalControls(RoleId.Future);
            if (sprite.enabled)
                sprite.color = new Color(0.95f, 0.86f, 0.62f, 0.48f);
        }

        if (hazardFading)
        {
            var faded = sprite.color;
            faded.a = hazardFade;
            sprite.color = faded;
            sprite.enabled = hazardFade > 0.02f;
        }

        if (replaced || (kind == PieceKind.ToolTarget && triggered))
        {
            sprite.enabled = false;
            sprite.color = Color.clear;
        }

        if (box != null)
        {
            bool solid;
            if (Definition.collision == 2)
            {
                solid = false;
            }
            else if (Definition.collision == 1)
            {
                solid = true;
            }
            else
            {
                solid = kind == PieceKind.Wall || kind == PieceKind.House || PieceLayout.Blocks(kind)
                    || Definition.SolidFurniture;
                if (kind == PieceKind.FallenObstacle) solid = !open;
                if (kind == PieceKind.FallenPath) solid = !open;
                if (kind == PieceKind.FutureFall) solid = triggered && !open;
                if (kind == PieceKind.Crumble) solid = triggered && !open;
                if (kind == PieceKind.ToolTarget) solid = !triggered;
                if (kind == PieceKind.Gate) solid = !gateOpen;
                if (kind == PieceKind.Assemble) solid = AssemblyBlocks(materialized);
            }
            // A tall sprite can rise over the row above without blocking it.
            var footprint = new Vector2(spanX, spanY);
            Vector2 size = (solid ? footprint : Vector2.Min(footprint, artSize)) * 0.92f;
            if (box.size != size)
                box.size = size;
            // Before it falls, a hazard is only a distance check. Afterward it is a wreck.
            bool dangerArmed = PieceRules.IsDanger(kind) && !triggered;
            bool ghostPickup = (kind == PieceKind.LostItem || kind == PieceKind.FuturePick) && !materialized;
            bool trigger = PieceRules.IsAction(kind)
                || kind == PieceKind.Entrance
                || kind == PieceKind.Assemble
                || kind == PieceKind.ToolTarget
                || kind == PieceKind.Shard
                || kind == PieceKind.FuturePick
                || kind == PieceKind.LostItem
                || kind == PieceKind.ItemSocket
                || (PieceRules.IsDanger(kind) && triggered);
            bool on = !dangerArmed && !ghostPickup && (solid || (!spent && trigger));
            if (box.enabled != on)
                box.enabled = on;
            bool triggerBox = !solid;
            if (box.isTrigger != triggerBox)
                box.isTrigger = triggerBox;
        }
    }

    public bool AssemblyBlocks(bool complete)
    {
        return Definition.SolidFurniture || PieceLayout.Blocks(complete && doneLook != PieceKind.Floor ? doneLook : look);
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
            case PieceKind.TreeSnowy: return new Color(0.55f, 0.72f, 0.7f);
            case PieceKind.TreeApple: return new Color(0.35f, 0.55f, 0.28f);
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
            && TaskRelevant && (pastWindable || pastBusy || (ghost && !materialized));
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
                float a = ClockSitsOnObject
                    ? (pastHover || pastBusy ? 0.92f : 0.78f)
                    : (pastHover || pastBusy ? 0.9f : 0.74f);
                pastMark.color = new Color(1f, 1f, 1f, a);
                ClearMarkBlock(pastMark);
            }
        }

        // A pinged danger stays visible to Future and Past. Present never sees that mark.
        bool hazard = PieceRules.IsDanger(kind) && !triggered;
        bool pinged = hazard && ((flags & PieceFlags.Warned) != 0 || pastBusy);
        bool safe = pinged && open;
        bool split = SoloPlay.SplitActive;
        bool localFuture = split || SoloPlay.LocalControls(RoleId.Future);
        bool localPast = split || SoloPlay.LocalControls(RoleId.Past);
        bool futureSees = localFuture && (hazard && (DangerNearby || pinged) || (TaskRelevant && (fragile || WrongChoice)));
        bool pastSees = pinged && localPast;
        bool showFuture = futureSees || pastSees;
        if (futureMark != null)
        {
            var role = futureMark.GetComponent<SoloRoleOnly>();
            role.pastAndFuture = split && pastSees && futureSees;
            role.pastOnly = split && pastSees && !futureSees;
            role.futureOnly = split && futureSees && !pastSees;
            role.hideFromPresent = false;
            role.active = showFuture;
            futureMark.enabled = showFuture;
            if (showFuture)
            {
                Vector3 markPos = MarkLocalPos(pastClock: false);
                futureMark.transform.localPosition = markPos;
                float pulse = FutureMarkScale() * (safe ? 1f : (pinged || futureHover ? 1.15f : 1f));
                pulse += Mathf.Sin(Time.time * (pinged && !safe ? 7f : 2.4f) + home.y) * (safe ? 0.015f : 0.04f);
                if (!hazard && fragile && sprite.sprite != null)
                {
                    Vector3 size = Vector3.Scale(sprite.localBounds.size, visual.localScale);
                    Bounds markBounds = futureMark.localBounds;
                    pulse = 0.9f * Mathf.Min(Mathf.Abs(size.x) / markBounds.size.x, Mathf.Abs(size.y) / markBounds.size.y);
                    futureMark.transform.localPosition = transform.InverseTransformPoint(sprite.bounds.center) - markBounds.center * pulse;
                }
                futureMark.transform.localScale = Vector3.one * pulse;
                float opacity = hazard ? (safe || futureHover || pinged ? 0.78f : 0.62f) : 0.92f;
                if (!hazard && fragile)
                    opacity = 0.45f;
                futureMark.color = new Color(1f, 1f, 1f, opacity);
                ClearMarkBlock(futureMark, safe);
            }
        }

        bool wrongObject = fragile || WrongChoice;
        bool canSpawn = spawnMark != null && !wrongObject && localFuture && TaskRelevant
            && PieceRules.CanRestore(Definition, flags);
        if (spawnMark != null)
        {
            var role = spawnMark.GetComponent<SoloRoleOnly>();
            if (role != null)
            {
                role.futureOnly = true;
                role.active = canSpawn;
            }

            spawnMark.enabled = canSpawn;
            if (canSpawn)
            {
                float scale = Mathf.Clamp(ObjectSpan() * 0.55f, 0.42f, 0.7f);
                float bob = Mathf.Sin(Time.time * 2.4f + home.y) * 0.03f;
                spawnMark.transform.localPosition = artOffset + Vector3.up * (artSize.y * 0.5f + scale * 0.65f);
                spawnMark.transform.localScale = Vector3.one * (scale * (futureHover ? 1.12f : 1f) + bob);
                var cream = RoleId.Accent(RoleId.Future);
                cream.a = futureHover ? 1f : 0.95f;
                spawnMark.color = cream;
                ClearMarkBlock(spawnMark);
            }
        }
    }

    void ClearMarkBlock(SpriteRenderer mark, bool mute = false)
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
        block.SetFloat("_Mute", mute ? 1f : 0f);
        mark.SetPropertyBlock(block);
    }

    public static bool SitsOnAssembly(LevelDefinition level, PlacedPiece piece)
    {
        if (level == null || piece == null || !piece.IsPickup || string.IsNullOrEmpty(piece.taskId))
        {
            return false;
        }

        if (level.HasGroundPlacement(piece.taskId))
            return true;
        var target = level.DeliveryTarget(piece.taskId);
        return target != null && target.kind == PieceKind.Assemble;
    }

    public static Color RestColor(PlacedPiece piece, ArtCatalog catalog, bool complete, float fade)
    {
        if (LevelDefinition.IsLit(piece, complete))
        {
            if (piece.look != PieceKind.Tree && catalog != null && catalog.fireplaceLit == null)
                return new Color(1f, 0.73f, 0.43f);
            return Color.white;
        }
        return new Color(1f, 1f, 1f, Mathf.Lerp(1f, SpentAlpha, fade));
    }

    static Sprite dangerCircle;

    static Sprite DangerCircle()
    {
        if (dangerCircle != null)
            return dangerCircle;

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                float ring = Mathf.SmoothStep(0.28f, 0.58f, d) * (1f - Mathf.SmoothStep(0.72f, 0.98f, d));
                float core = (1f - Mathf.SmoothStep(0.05f, 0.62f, d)) * 0.42f;
                byte alpha = (byte)(Mathf.Clamp01(ring * 0.95f + core) * 230f);
                pixels[y * size + x] = new Color32(255, 64, 42, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        dangerCircle = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        dangerCircle.name = "danger-circle";
        return dangerCircle;
    }

    public static Sprite ResolveArt(PlacedPiece piece, ArtCatalog catalog, bool complete, bool wreck,
        out Vector2 size, bool buried = false)
    {
        if (piece.IsPlate)
        {
            size = new Vector2(piece.UsedSpanX(), piece.UsedSpanY()) * piece.VisualScale;
            if (catalog != null && catalog.pressurePlate != null)
                return catalog.pressurePlate;
            return PressurePlateArt.Get(complete);
        }

        // Shards keep an ornament look for studio brushes, but draw the day color from task id.
        if (piece.kind == PieceKind.Shard && catalog != null)
        {
            Sprite shard = catalog.ForShard(piece.taskId);
            if (shard != null)
            {
                size = PieceLayout.ArtSize(PieceKind.Shard, shard, piece.UsedSpanX(), piece.UsedSpanY(),
                    piece.VisualScale);
                return shard;
            }
        }

        var art = complete && piece.doneLook != PieceKind.Floor
            ? piece.doneLook : PieceLayout.ArtKind(piece.kind, piece.look);
        if (buried)
            art = PieceKind.SnowMound;
        if (wreck)
            art = piece.kind == PieceKind.Crumble ? PieceKind.FallenPath : PieceKind.FallenObstacle;
        Sprite assigned = catalog != null ? catalog.ForKind(art) : null;
        if (art == PieceKind.FutureFall && assigned == null)
            assigned = DangerCircle();
        if (complete && art == PieceKind.Tree && catalog != null && catalog.treeLit != null)
            assigned = catalog.treeLit;

        size = PieceLayout.ArtSize(art, assigned, piece.UsedSpanX(), piece.UsedSpanY(), piece.VisualScale);
        return assigned;
    }

    void SetArt(bool complete)
    {
        showingCompleteArt = complete;
        bool wreck = PieceRules.IsDanger(kind) && (lastFlags & PieceFlags.Triggered) != 0;
        sprite.sprite = ResolveArt(Definition, catalog, complete, wreck, out artSize, buried);
        if (sprite.sprite == null)
            return;

        artOffset = Vector3.up * PieceLayout.ArtLift(artSize, spanY);
        var units = sprite.sprite.rect.size / sprite.sprite.pixelsPerUnit;
        restScale = new Vector3(artSize.x / units.x, artSize.y / units.y, 1f);
        visual.localPosition = artOffset;
        visual.localScale = restScale;
    }

    /// <summary>
    /// fence.png: wide rails for an east-west run, a matching post for north-south,
    /// and the taller post where the fence turns a corner.
    /// </summary>
    public void ApplyFenceFacing(bool left, bool right, bool up, bool down)
    {
        if (kind != PieceKind.Fence || catalog == null || sprite == null)
        {
            return;
        }

        bool horizontal = left || right;
        bool vertical = up || down;
        Sprite pick = catalog.fence;
        if (horizontal && vertical)
        {
            pick = catalog.fenceCorner != null ? catalog.fenceCorner : pick;
        }
        else if (vertical)
        {
            pick = catalog.fenceNorthSouth != null ? catalog.fenceNorthSouth : pick;
        }

        if (pick == null)
        {
            return;
        }

        sprite.sprite = pick;
        artSize = PieceLayout.ArtSize(PieceKind.Fence, pick, spanX, spanY, Definition.VisualScale);
        artOffset = Vector3.up * PieceLayout.ArtLift(artSize, spanY);
        var units = pick.rect.size / pick.pixelsPerUnit;
        restScale = new Vector3(
            units.x > 0.001f ? artSize.x / units.x : 1f,
            units.y > 0.001f ? artSize.y / units.y : 1f,
            1f);
        if (visual != null)
        {
            visual.localPosition = artOffset;
            visual.localScale = restScale;
        }
    }

    void ApplyDepth()
    {
        if (sprite == null)
        {
            return;
        }

        // Flat ground stays with the tilemaps. Everything else grows up from its south tile.
        if (Definition.IsPlate || kind == PieceKind.Floor)
        {
            sprite.sortingOrder = Definition.IsPlate ? 8 : 0;
            SetMarkOrder(1);
            return;
        }

        if (Held())
        {
            var present = PartyMember.WithRole(RoleId.Present);
            int handRow = present != null
                ? present.SortRow
                : Mathf.FloorToInt(transform.position.y);
            int carried = WorldDepth.ForCarried(handRow);
            sprite.sortingOrder = carried;
            SetMarkOrder(carried + 1);
            return;
        }

        float south = transform.position.y - spanY * 0.5f;
        float west = transform.position.x - spanX * 0.5f;
        int row = Mathf.FloorToInt(south + 0.001f);
        int column = Mathf.FloorToInt(west + 0.001f);
        bool pickup = kind == PieceKind.LostItem || kind == PieceKind.FuturePick;
        if (pickup && spent && SupportRow(out int supportRow))
        {
            int order = WorldDepth.OnTopOfRow(supportRow);
            sprite.sortingOrder = order;
            SetMarkOrder(order + 1);
            return;
        }

        sprite.sortingOrder = WorldDepth.ForProp(row, column, pickup);
        SetMarkOrder(WorldDepth.ForMark(row, column, pickup));
    }

    bool SupportRow(out int row)
    {
        row = 0;
        if (string.IsNullOrEmpty(taskId))
            return false;
        var level = LevelDirector.Active != null ? LevelDirector.Active.level : null;
        if (level == null)
            return false;
        var target = level.DeliveryTarget(taskId);
        if (target == null || LevelDefinition.ReplaceSocket(target))
            return false;
        if (target.kind != PieceKind.Assemble && target.kind != PieceKind.ItemSocket)
            return false;
        row = target.y;
        return true;
    }

    bool Held()
    {
        return inHand || (lastFlags & PieceFlags.Carried) != 0;
    }

    void SetMarkOrder(int order)
    {
        if (pastMark != null)
        {
            pastMark.sortingOrder = order;
        }

        if (futureMark != null)
        {
            futureMark.sortingOrder = order;
        }

        if (spawnMark != null)
        {
            spawnMark.sortingOrder = order;
        }
    }

    public float DistanceTo(Vector2 point)
    {
        // Measure from the nearest occupied cell center, with the same reach on every footprint.
        Vector2 center = transform.position;
        float dx = Mathf.Max(Mathf.Abs(point.x - center.x) - (spanX - 1) * 0.5f, 0f);
        float dy = Mathf.Max(Mathf.Abs(point.y - center.y) - (spanY - 1) * 0.5f, 0f);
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

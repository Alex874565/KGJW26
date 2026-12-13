using UnityEngine;

[CreateAssetMenu(menuName = "Carol/Feel Settings", fileName = "Feel")]
public class FeelSettings : ScriptableObject
{
    const string ResourcePath = "Carol/Feel";

    static FeelSettings cached;

    public static FeelSettings Current
    {
        get
        {
            if (cached == null)
            {
                cached = Resources.Load<FeelSettings>(ResourcePath);
            }

            return cached != null ? cached : CreateInstance<FeelSettings>();
        }
    }

    [Header("Present movement")]
    [Tooltip("Tiles per second across open ground and during flees.")]
    public float moveSpeed = 4.8f;
    [Tooltip("Fraction of top speed for short moves. Sustained flight eases up to full speed.")]
    [Range(0.5f, 1f)] public float shortMovePace = 0.83f;
    [Tooltip("Travel this many tiles before accelerating into a long crossing.")]
    [Min(0.1f)] public float shortMoveTiles = 2f;
    [Tooltip("How fast Present reaches top speed.")]
    public float acceleration = 56f;
    [Tooltip("How fast Present stops when you release.")]
    public float deceleration = 80f;
    [Tooltip("Acceleration when changing direction sharply.")]
    public float turnAcceleration = 108f;
    [Tooltip("Flip facing once |vx| is above this.")]
    public float faceFlipSpeed = 0.18f;
    [Tooltip("Clearance past Present's sprite edge for a carried item.")]
    public float carryForward = 0.14f;
    [Tooltip("Extra lift so a carried item reads as held, not dragged.")]
    public float carryLift = 0.1f;
    [Tooltip("How large a carried item draws relative to its ground size.")]
    [Range(0.35f, 1f)]
    public float carryScale = 0.62f;
    [Tooltip("Seconds between footstep sounds while walking.")]
    public float footstepInterval = 0.32f;
    [Range(0f, 1f)]
    public float footstepVolume = 0.35f;
    [Tooltip("Wing flap frames per second at full speed.")]
    public float walkAnimFps = 5f;
    [Tooltip("Idle flap rate. Keep low so standing birds stay readable.")]
    public float idleAnimFps = 2.5f;
    [Tooltip("Speed that counts as a full walk sway.")]
    public float swayFullSpeed = 2.2f;
    [Tooltip("How fast the sway phase advances while moving.")]
    public float swayHz = 1.6f;
    [Tooltip("Max tilt in degrees while walking.")]
    public float swayTilt = 5f;
    [Tooltip("Idle hover height in tiles. Doubles during flight.")]
    public float swayBob = 0.03f;
    [Tooltip("Horizontal squash paired with the bob.")]
    public float swaySquash = 0.02f;

    [Header("Follower spacing")]
    public Vector2 pastOffset = new Vector2(-0.95f, -0.5f);
    public Vector2 futureOffset = new Vector2(0.95f, -0.5f);
    [Tooltip("Extra distance behind Present's sprite edge for Past/Future.")]
    public float companionBack = 0.42f;
    [Tooltip("Extra side distance past Present's sprite edge.")]
    public float companionSpread = 0.28f;
    [Tooltip("Base SmoothDamp time for ghost trail follow. Higher = floatier catch-up.")]
    public float companionSmooth = 0.095f;
    [Tooltip("Unused — companions always trail behind Present's walk heading.")]
    [Range(0f, 1f)]
    public float companionTrail = 1f;
    [Tooltip("Unused — companions keep a fixed behind/side offset.")]
    [Range(0f, 1f)]
    public float companionTowardPlayer = 0f;
    [Tooltip("How far they wander around their spot.")]
    public float companionDrift = 0.14f;
    [Tooltip("How often companions pick a new settle nudge (seconds).")]
    public float companionSettleEvery = 2.4f;
    [Tooltip("Max extra settle offset beyond the follow slot.")]
    public float companionSettleRadius = 0.14f;
    [Tooltip("A gap this large is a teleport, so they snap instead of walking across.")]
    public float companionSnap = 1.6f;

    [Header("Life / randomness")]
    [Tooltip("0 = rigid, 1 = lots of soft variance on ghosts, props, VFX, audio.")]
    [Range(0f, 1f)]
    public float chaos = 0.6f;
    [Tooltip("Prop color / scale / rotation jitter at spawn.")]
    public float propChaos = 0.7f;

    [Header("Interaction ranges")]
    [Tooltip("Present can use actions within this distance.")]
    public float interactRadius = 1.25f;
    [Tooltip("How close the Past cursor must be to a wreck cell to aim it.")]
    public float pastAimRadius = 0.72f;
    [Tooltip("Hazard triggers when Present is this close.")]
    public float hazardRadius = 0.48f;
    [Tooltip("Future sees a hazard when Present gets this close (tiles).")]
    public float dangerRevealRadius = 9.5f;
    [Tooltip("Hazard stays visible until Present is this far. Keep larger than reveal so marks don't flicker while still on Future's screen.")]
    public float dangerHideRadius = 14f;
    [Tooltip("Future must be this close to a shown ghost to make it real.")]
    public float futureSitRadius = 0.72f;
    [Tooltip("Only this far out does Future get a tiny settle help. Keep it tight so players still aim.")]
    public float futureAssistRadius = 0.95f;
    [Tooltip("How hard the settle help pulls (0-1). Keep low so it stays invisible.")]
    [Range(0f, 1f)]
    public float futureAssistStrength = 0.5f;
    [Tooltip("Entrance reach during the collapse.")]
    public float entranceRadius = 0.55f;

    [Header("Camera")]
    [Tooltip("SmoothDamp time. Lower = snappier follow.")]
    public float cameraFollowTime = 0.095f;
    [Tooltip("How many tiles Present's camera looks ahead at cruising speed outside flees.")]
    [Range(0f, 1f)] public float cameraLookAhead = 0.6f;
    public float cameraShakeSeconds = 0.32f;
    public float cameraShakeStrength = 0.16f;
    [Tooltip("Flee camera push, pullback, look-ahead and tremor. Zero keeps normal framing.")]
    [Range(0f, 1f)] public float escapeCameraMotion = 1f;

    [Header("Piece motion (visual only)")]
    public float openDuration = 0.24f;
    public float closeDuration = 0.16f;
    public float openSlideX = 0.78f;
    public float openSlideY = 0.12f;
    public float pathOpenLift = 0.18f;
    [Tooltip("How long a dropped carryable slides to the ground.")]
    public float dropSlideDuration = 0.28f;
    [Tooltip("Peak scale punch while the item leaves the hands.")]
    public float dropScalePop = 1.18f;
    [Tooltip("Squash at the end of the drop.")]
    public float dropScaleLand = 0.88f;

    [Header("Juice punches (visual only)")]
    public float roleSelectPunch = 0.25f;
    public float roleSelectDuration = 0.35f;
    public float interactPunch = 0.18f;
    public float interactDuration = 0.22f;
    public float windupPressPunch = 0.14f;
    public float windupPressDuration = 0.28f;
    public float windupPiecePunch = 0.12f;
    public float hazardPunch = 0.22f;
    public float hazardDuration = 0.28f;
    public float taskDonePunch = 0.28f;
    public float taskDoneDuration = 0.4f;

    [Header("Ping (Future)")]
    public float pingPopScale = 1.35f;
    public float pingPopDuration = 0.18f;
    public float pingHold = 0.85f;
    public float pingShrinkDuration = 0.32f;

    [Header("Play text (story / titles)")]
    [Tooltip("Characters revealed per second during story intros.")]
    public float typeCharsPerSecond = 60f;
    [Tooltip("Fade-and-rise duration for titles and labels.")]
    public float titleRiseSeconds = 0.55f;
    [Tooltip("Curtain open duration for story cards.")]
    public float curtainSeconds = 0.7f;
}

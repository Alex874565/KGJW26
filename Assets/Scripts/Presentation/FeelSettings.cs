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
    [Tooltip("Top speed while holding a direction.")]
    public float moveSpeed = 5.4f;
    [Tooltip("How fast Present reaches top speed.")]
    public float acceleration = 42f;
    [Tooltip("How fast Present stops when you release.")]
    public float deceleration = 52f;
    [Tooltip("Flip facing once |vx| is above this.")]
    public float faceFlipSpeed = 0.18f;
    [Tooltip("How far in front of Present a carried item sits.")]
    public float carryForward = 0.58f;
    [Tooltip("Extra lift so a carried item reads as held, not dragged.")]
    public float carryLift = 0.28f;
    [Tooltip("Seconds between footstep sounds while walking.")]
    public float footstepInterval = 0.32f;
    [Range(0f, 1f)]
    public float footstepVolume = 0.35f;

    [Header("Follower spacing")]
    public Vector2 pastOffset = new Vector2(-0.95f, -0.5f);
    public Vector2 futureOffset = new Vector2(0.95f, -0.5f);
    [Tooltip("How far behind Present the ghosts tend to walk.")]
    public float companionBack = 1.05f;
    [Tooltip("How far Past (left) and Future (right) stand apart.")]
    public float companionSpread = 0.78f;
    [Tooltip("SmoothDamp time. Higher = floatier catch-up.")]
    public float companionSmooth = 0.14f;
    [Tooltip("Unused — companions always trail behind Present's walk heading.")]
    [Range(0f, 1f)]
    public float companionTrail = 1f;
    [Tooltip("Unused — companions keep a fixed behind/side offset.")]
    [Range(0f, 1f)]
    public float companionTowardPlayer = 0f;
    [Tooltip("How far they wander around their spot.")]
    public float companionDrift = 0.15f;
    [Tooltip("A gap this large is a teleport, so they snap instead of walking across.")]
    public float companionSnap = 1.6f;

    [Header("Interaction ranges")]
    [Tooltip("Present can use actions within this distance.")]
    public float interactRadius = 1.05f;
    [Tooltip("How close the Past cursor must be to a wreck cell to aim it.")]
    public float pastAimRadius = 0.72f;
    [Tooltip("Hazard triggers when Present is this close.")]
    public float hazardRadius = 0.48f;
    [Tooltip("Future must be this close to a shown ghost to make it real.")]
    public float futureSitRadius = 0.62f;
    [Tooltip("Only this far out does Future get a tiny settle help. Keep it tight so players still aim.")]
    public float futureAssistRadius = 0.7f;
    [Tooltip("How hard the settle help pulls (0-1). Keep low so it stays invisible.")]
    [Range(0f, 1f)]
    public float futureAssistStrength = 0.28f;
    [Tooltip("Entrance reach during the collapse.")]
    public float entranceRadius = 0.55f;

    [Header("Camera")]
    [Tooltip("SmoothDamp time. Lower = snappier follow.")]
    public float cameraFollowTime = 0.12f;
    public float cameraShakeSeconds = 0.32f;
    public float cameraShakeStrength = 0.16f;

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
    public float typeCharsPerSecond = 38f;
    [Tooltip("Fade-and-rise duration for titles and labels.")]
    public float titleRiseSeconds = 0.55f;
    [Tooltip("Curtain open duration for story cards.")]
    public float curtainSeconds = 0.7f;
}

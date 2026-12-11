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
    [Tooltip("Seconds between footstep sounds while walking.")]
    public float footstepInterval = 0.32f;
    [Range(0f, 1f)]
    public float footstepVolume = 0.35f;

    [Header("Follower spacing")]
    public Vector2 pastOffset = new Vector2(-0.62f, -0.42f);
    public Vector2 futureOffset = new Vector2(0.62f, -0.42f);

    [Header("Interaction ranges")]
    [Tooltip("Present can use actions within this distance.")]
    public float interactRadius = 1.05f;
    [Tooltip("How close the Past cursor must be to a wreck cell to aim it.")]
    public float pastAimRadius = 0.72f;
    [Tooltip("Hazard triggers when Present is this close.")]
    public float hazardRadius = 0.48f;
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

using UnityEngine;

public class StageMenuTag : MonoBehaviour
{
    public enum Kind
    {
        Story,
        StoryTitle,
        StoryBody,
        StoryRoles,
        StoryContinue,
        StorySkip,
        StoryWait,
        StorySkipHint,
        // Keep RolePast…HitLine stable — StageMenus.prefab stores these as ints.
        RolePast,
        RolePresent,
        RoleFuture,
        Ending,
        EndingText,
        Pause,
        PauseTitle,
        PauseTip,
        PauseResume,
        PauseHelp,
        PauseLeave,
        PauseClose,
        Help,
        HelpTitle,
        HelpContent,
        HelpBack,
        HelpClose,
        GameOver,
        GameOverTitle,
        GameOverRetry,
        GameOverLeave,
        HitWash,
        HitLine,
        // Appended after shipping tags so old prefab kind values stay valid.
        StorySpeaker,
        StoryDialoguePlate,
        StoryEnterHint,
        StoryHoldMeter,
        PauseSettings
    }

    public Kind kind;
}

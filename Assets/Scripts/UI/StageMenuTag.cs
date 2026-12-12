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
        HitLine
    }

    public Kind kind;
}

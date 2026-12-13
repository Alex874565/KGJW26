using UnityEditor;
using UnityEngine;

/// <summary>
/// Drops clips from Assets/Audio into the Carol sound bank.
/// Tools / Christmas / Wire Sounds
/// </summary>
[InitializeOnLoad]
public static class SoundWiring
{
    const string BankPath = "Assets/Resources/Carol/SoundBank.asset";

    static SoundWiring()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            Wire(log: false);
        };
    }

    [MenuItem("Tools/Christmas/Wire Sounds")]
    public static void WireMenu()
    {
        Wire(log: true);
    }

    public static void Wire(bool log)
    {
        var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
        if (bank == null)
        {
            return;
        }

        bank.windups = new[]
        {
            Load("Assets/Audio/SFX/windup1.mp3"),
            Load("Assets/Audio/SFX/windup2.mp3"),
            Load("Assets/Audio/SFX/windup3.mp3")
        };
        bank.windup = bank.windups[0];
        bank.clockTick = Load("Assets/Audio/SFX/clocktick.mp3");
        bank.pathOpen = Load("Assets/Audio/SFX/cling1.mp3");
        bank.clingAlt = Load("Assets/Audio/SFX/cling2.mp3");
        bank.interact = Load("Assets/Audio/SFX/interact.mp3");
        bank.drop = Load("Assets/Audio/SFX/drop.mp3");
        bank.plate = Load("Assets/Audio/SFX/plate.mp3");
        bank.correct = Load("Assets/Audio/SFX/correct.mp3");
        bank.wrong = Load("Assets/Audio/SFX/wrong.mp3");
        bank.materialize = Load("Assets/Audio/SFX/materialize.mp3");
        bank.ping = Load("Assets/Audio/SFX/ping.mp3");
        bank.taskDone = Load("Assets/Audio/SFX/task_complete.wav");
        bank.hazard = Load("Assets/Audio/SFX/crash.mp3");
        var chord = Load("Assets/Audio/SFX/chord.mp3");
        bank.uiPlay = chord;
        bank.dayClear = chord;
        bank.uiSelect = Load("Assets/Audio/Music/button_click.mp3");
        bank.uiClickAlt = Load("Assets/Audio/Music/buttonsfxplaceholder.mp3");
        bank.menuMusic = Load("Assets/Audio/Music/menu.flac");
        if (bank.menuMusic == null)
        {
            bank.menuMusic = Load("Assets/Audio/Music/menuplaceholder.mp3");
        }

        bank.joyMusic = Load("Assets/Audio/Music/joy_cozy.flac");
        var generosity = Load("Assets/Audio/Music/generosity.flac");
        bank.joyMusicDay2 = generosity;
        bank.joyMusicDay3 = generosity; // Day 3 keeps generosity until its own track lands.
        bank.endMusic = Load("Assets/Audio/Music/end.flac");
        bank.fleeLoop = Load("Assets/Audio/Music/flee_loop.flac");
        bank.collapse = Load("Assets/Audio/Music/flee.flac");
        bank.papers = new[]
        {
            Load("Assets/Audio/SFX/paper1.mp3"),
            Load("Assets/Audio/SFX/paper2.mp3"),
            Load("Assets/Audio/SFX/paper3.mp3")
        };
        bank.story = bank.papers[0];
        bank.footsteps = new[]
        {
            Load("Assets/Audio/SFX/flutter1.mp3"),
            Load("Assets/Audio/SFX/flutter2.mp3"),
            Load("Assets/Audio/SFX/flutter3.mp3"),
            Load("Assets/Audio/SFX/flutter4.mp3")
        };
        bank.footstep = bank.footsteps[0];

        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        if (log)
        {
            Debug.Log("Sounds wired into SoundBank.");
        }
    }

    static AudioClip Load(string path)
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
}

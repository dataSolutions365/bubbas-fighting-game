using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

/// Bubba > Stage Screenshots: plays the game and saves a wide and a tall picture of every arena
/// (computer vs computer) to game/Recordings/stages. From the command line:
///   Unity -batchmode -projectPath game -executeMethod StageShots.FromCommandLine [-stagesOut <folder>]
public static class StageShots
{
    [MenuItem("Bubba/Stage Screenshots")]
    public static void Take() => Take(Path.GetFullPath("Recordings/stages"));

    public static void FromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/stages");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-stagesOut") folder = args[i + 1];
        Take(folder);
    }

    private static void Take(string folder)
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        // An environment variable survives the domain reload on entering play mode.
        Environment.SetEnvironmentVariable("BUBBA_STAGE_SHOTS", folder);
        EditorApplication.isPlaying = true;
    }

    /// Frame time in every arena, then a recorded warrior fight with its sound, to game/Recordings/feel
    /// (see GorillaArenaFeelCheck.cs).  Unity -batchmode -projectPath game -executeMethod StageShots.FeelFromCommandLine [-feelOut <folder>]
    public static void FeelFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/feel");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-feelOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_FEEL", folder);
        EditorApplication.isPlaying = true;
    }

    /// The new fighters use their Q, G and V specials on the gorilla: frame strips and a log of anything wrong,
    /// to game/Recordings/specials (see GorillaArenaSpecialsCheck.cs).
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.SpecialsFromCommandLine [-specialsOut <folder>]
    public static void SpecialsFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/specials");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-specialsOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_SPECIALS", folder);
        EditorApplication.isPlaying = true;
    }

    /// Close-ups of Jacke Nelson's mouth: shut, his RoarMutant roar and the victory roar after Canopy Crash
    /// (see GorillaArenaJawShots.cs).  Unity -batchmode -projectPath game -executeMethod StageShots.JawFromCommandLine -jawOut <folder>
    public static void JawFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/jaw");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-jawOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_JAWSHOTS", folder);
        EditorApplication.isPlaying = true;
    }

    /// A review clip for the special meter fixes (see GorillaArenaMeterClip.cs): frames and captions.
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.MeterClipFromCommandLine -meterOut <folder>
    public static void MeterClipFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/meter");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-meterOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_METER_CLIP", folder);
        EditorUtility.audioMasterMute = true; // silent from the first frame: the recording runs on Preston's PC
        EditorApplication.isPlaying = true;
    }

    /// A review clip for jump attacks and Metal Zinc's robot specials (see GorillaArenaZincClip.cs): frames and captions.
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.ZincClipFromCommandLine -zincOut <folder>
    public static void ZincClipFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/zinc");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-zincOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_ZINC_CLIP", folder);
        EditorUtility.audioMasterMute = true; // silent from the first frame: the recording runs on Preston's PC
        EditorApplication.isPlaying = true;
    }

    /// LEARN MOVES: plays every fighter's moves through the learn screen's demo and logs which landed.
    ///   Unity -projectPath game -executeMethod StageShots.LearnClipFromCommandLine -learnOut <folder> [-learnOnly dino,icequeen] [-learnFoes megaton,hedgehog]
    public static void LearnClipFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/learn-moves");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-learnOut") folder = args[i + 1];
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-learnOnly") Environment.SetEnvironmentVariable("BUBBA_LEARN_ONLY", args[i + 1]);
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-learnFoes") Environment.SetEnvironmentVariable("BUBBA_LEARN_FOES", args[i + 1]);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_LEARN_CLIP", folder);
        EditorUtility.audioMasterMute = true;
        EditorApplication.isPlaying = true;
    }

    /// A LIGHTS OUT filmed like the intro: 1920x1080, every frame at 30 fps, film look, on its own set.
    ///   Unity -projectPath game -executeMethod StageShots.FinisherFilmFromCommandLine -filmOut <folder> -filmOnly icequeen -filmFoe megaton [-filmSet FrozenPalace] [-filmSuper]
    /// Writes frames/f00000.jpg and film.txt (the frames where the finisher starts and ends) for ffmpeg.
    public static void FinisherFilmFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/finisher-film");
        string set = "FrozenPalace";
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-filmOut") folder = args[i + 1];
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-filmOnly") Environment.SetEnvironmentVariable("BUBBA_LEARN_ONLY", args[i + 1]);
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-filmFoe") Environment.SetEnvironmentVariable("BUBBA_LEARN_FOES", args[i + 1]);
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-filmSet") set = args[i + 1];
        Environment.SetEnvironmentVariable("BUBBA_FILM_SUPER", Array.IndexOf(args, "-filmSuper") >= 0 ? "1" : null);
        Environment.SetEnvironmentVariable("BUBBA_LEARN_ARENA", set);
        Environment.SetEnvironmentVariable("BUBBA_FILM", "1");
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_LEARN_CLIP", folder);
        EditorUtility.audioMasterMute = true;
        EditorApplication.isPlaying = true;
    }

    /// A review clip of every fighter's own two specials (see GorillaArenaOwnSpecialsClip.cs): frames, captions, specials.txt.
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.OwnSpecialsClipFromCommandLine -ownOut <folder>
    public static void OwnSpecialsClipFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/own-specials");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ownOut") folder = args[i + 1];
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ownOnly") Environment.SetEnvironmentVariable("BUBBA_OWN_ONLY", args[i + 1]);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_OWN_CLIP", folder);
        EditorUtility.audioMasterMute = true;
        EditorApplication.isPlaying = true;
    }

    /// Every super against a guard 6 m away that fires back, plus Fire King's and Ice Queen's G up close
    /// (see GorillaArenaSureSuperClip.cs): frames, captions and supers.txt.
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.SureSuperClipFromCommandLine -sureOut <folder> [-sureOnly fireking,dino]
    public static void SureSuperClipFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/sure-super");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-sureOut") folder = args[i + 1];
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-sureOnly") Environment.SetEnvironmentVariable("BUBBA_SURE_ONLY", args[i + 1]);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_SURE_SUPER", folder);
        EditorUtility.audioMasterMute = true;
        EditorApplication.isPlaying = true;
    }

    /// A review clip of Megaton's rework (see GorillaArenaMegatonClip.cs): frames and captions.
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.MegatonClipFromCommandLine -megatonOut <folder>
    public static void MegatonClipFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/megaton");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-megatonOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_MEGATON_CLIP", folder);
        EditorUtility.audioMasterMute = true;
        EditorApplication.isPlaying = true;
    }

    /// No endless combos: every fighter mashes attacks at a rival that never hits back (see GorillaArenaComboCheck.cs).
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.ComboCheckFromCommandLine -comboOut <folder>
    public static void ComboCheckFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/combo");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-comboOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_COMBO_CHECK", folder);
        EditorUtility.audioMasterMute = true;
        EditorApplication.isPlaying = true;
    }

    /// Online play: does the same fight, from the same buttons, come out the same every time (see GorillaArenaOnlineCheck.cs)?
    /// Run it twice with different -onlineStalls and compare the two ticks.txt files: they must be identical.
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.OnlineCheckFromCommandLine -onlineOut <folder> [-onlineSeed 7] [-onlineStalls 1] [-onlinePicks gorilla,megaton] [-onlineTicks 5400]
    public static void OnlineCheckFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/online");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-onlineOut") folder = args[i + 1];
            if (args[i] == "-onlineSeed") Environment.SetEnvironmentVariable("BUBBA_ONLINE_SEED", args[i + 1]);
            if (args[i] == "-onlineStalls") Environment.SetEnvironmentVariable("BUBBA_ONLINE_STALLS", args[i + 1]);
            if (args[i] == "-onlinePicks") Environment.SetEnvironmentVariable("BUBBA_ONLINE_PICKS", args[i + 1]);
            if (args[i] == "-onlineTicks") Environment.SetEnvironmentVariable("BUBBA_ONLINE_TICKS", args[i + 1]);
        }
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_ONLINE_CHECK", folder);
        EditorUtility.audioMasterMute = true;
        EditorApplication.isPlaying = true;
    }

    /// Why a Dizzy Dash sometimes doesn't make them dizzy (see GorillaArenaDizzyProbe.cs).
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.DizzyProbeFromCommandLine -dizzyOut <folder>
    public static void DizzyProbeFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/dizzy");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-dizzyOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_DIZZY_PROBE", folder);
        EditorUtility.audioMasterMute = true;
        EditorApplication.isPlaying = true;
    }

    /// The Street Fight arena up close: two stills and 9 seconds of frames (see GorillaArenaAlleyShots.cs).
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.AlleyFromCommandLine [-alleyOut <folder>]
    public static void AlleyFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/alley");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-alleyOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_ALLEY", folder);
        EditorApplication.isPlaying = true;
    }

    /// The Rooftop arena, painted picture against the 3D city: stills, camera sweeps and a fight clip.
    ///   Unity -batchmode -projectPath game -executeMethod StageShots.RooftopFromCommandLine [-rooftopOut <folder>] [-arena Street]
    public static void RooftopFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/rooftop");
        var args = Environment.GetCommandLineArgs();
        string arena = "Rooftop";
        for (int i = 0; i < args.Length - 1; i++) { if (args[i] == "-rooftopOut") folder = args[i + 1]; if (args[i] == "-arena") arena = args[i + 1]; }
        Environment.SetEnvironmentVariable("BUBBA_ARENA3D", arena);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_ROOFTOP", folder);
        EditorApplication.isPlaying = true;
    }

    /// Best of three, the announcer and the QUIT button, recorded with the HUD showing (see GorillaArenaRoundsClip.cs).
    /// Run it WITHOUT -batchmode: the HUD is drawn by the Game view, which batch mode doesn't have.
    ///   Unity -projectPath game -executeMethod StageShots.RoundsClipFromCommandLine -roundsOut <folder>
    public static void RoundsClipFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/rounds");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-roundsOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_ROUNDS_CLIP", folder);
        EditorUtility.audioMasterMute = true;
        EditorApplication.isPlaying = true;
    }

    /// Pictures of the VERSUS screen for every fighter (see GorillaArenaVersusShots.cs).
    /// Run it WITHOUT -batchmode: the screen is drawn by the Game view, which batch mode doesn't have.
    ///   Unity -projectPath game -executeMethod StageShots.VersusShotsFromCommandLine -versusOut <folder>
    public static void VersusShotsFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/versus");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-versusOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        Environment.SetEnvironmentVariable("BUBBA_VERSUS_SHOTS", folder);
        EditorUtility.audioMasterMute = true;
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_STAGE_SHOTS", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_FEEL", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_SPECIALS", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_JAWSHOTS", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_METER_CLIP", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_MEGATON_CLIP", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_DIZZY_PROBE", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_COMBO_CHECK", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_ALLEY", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_ROOFTOP", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_ROUNDS_CLIP", null);
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_VERSUS_SHOTS", null);
        };
    }
}

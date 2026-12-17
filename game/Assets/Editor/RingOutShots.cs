using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

/// Films the raised Boxing Ring (see GorillaArenaRingOutShots.cs), to game/Recordings/ringout.
///   Unity -batchmode -projectPath game -executeMethod RingOutShots.FromCommandLine [-ringOut <folder>]
/// Set BUBBA_RING_ONLY=1,3 to film only some of the scenes.
public static class RingOutShots
{
    public static void FromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/ringout");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ringOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        // An environment variable survives the domain reload on entering play mode.
        Environment.SetEnvironmentVariable("BUBBA_RING_SHOTS", folder);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_RING_SHOTS", null);
        };
    }
}

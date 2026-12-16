using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

/// Films every kind of grab up close (see GorillaArenaGrabShots.cs), to game/Recordings/grabs.
///   Unity -batchmode -projectPath game -executeMethod GrabShots.FromCommandLine [-grabsOut <folder>]
/// Set BUBBA_GRAB_ONLY=1,5 to film only some of them.
public static class GrabShots
{
    public static void FromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/grabs");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-grabsOut") folder = args[i + 1];
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/Scenes/GorillaArena.unity");
        // An environment variable survives the domain reload on entering play mode.
        Environment.SetEnvironmentVariable("BUBBA_GRAB_SHOTS", folder);
        EditorUtility.audioMasterMute = true; UnityEngine.AudioListener.volume = 0f; // silent on the speakers
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_GRAB_SHOTS", null);
        };
    }
}

using System;
using System.IO;
using Bubba.Intro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// The intro film:
///   Bubba > Make Intro Scene      (re)creates Assets/Scenes/Intro.unity, one object with IntroCinematic on it.
///   Bubba > Record Intro Frames   plays it and saves every frame (1920x1080 JPG) and the soundtrack (intro.wav)
///                                 to game/Recordings/intro. tools/intro/encode.py turns them into an MP4.
/// From the command line (batch mode):
///   Unity -batchmode -projectPath game -executeMethod IntroTools.RecordFromCommandLine [-introOut <folder>]
public static class IntroTools
{
    private const string ScenePath = "Assets/Scenes/Intro.unity";

    [MenuItem("Bubba/Make Intro Scene")]
    public static void MakeScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var go = new GameObject("Intro");
        go.AddComponent<IntroCinematic>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Debug.Log("Saved " + ScenePath);
    }

    [MenuItem("Bubba/Record Intro Frames")]
    public static void Record() => Record(Path.GetFullPath("Recordings/intro"));

    public static void RecordFromCommandLine()
    {
        string folder = Path.GetFullPath("Recordings/intro");
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-introOut") folder = args[i + 1];
        if (!File.Exists(ScenePath)) MakeScene();
        Record(folder);
    }

    private static void Record(string folder)
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        if (!File.Exists(ScenePath)) MakeScene();
        EditorSceneManager.OpenScene(ScenePath);
        // An environment variable survives the domain reload on entering play mode.
        Environment.SetEnvironmentVariable("BUBBA_INTRO_RECORD", folder);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.ExitingPlayMode) Environment.SetEnvironmentVariable("BUBBA_INTRO_RECORD", null);
        };
    }
}

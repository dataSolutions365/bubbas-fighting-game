using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Bubba.EditorTools
{
    /// Import settings for the 3D gorillas in Resources, so they work the
    /// moment Unity sees the files: animated (Generic rig), the hammer
    /// keeps its own colours, and the normal map marked as a normal map.
    public class GorillaImportSettings : AssetPostprocessor
    {
        // every fighter folder in Resources (the Rodin fighters too: FireKing, ChromeSea, Megaton, PhantomMask, ...)
        private static readonly string[] Folders = { "ArmoredGorilla", "Hedgehog", "Dino", "Warrior",
            "FireKing", "ChromeSea", "Megaton", "PhantomMask", "JackeNelson2", "SpeedZinc2", "Intaragias2", "IceQueen" };

        private bool IsGorilla => System.Array.Exists(Folders, f => assetPath.Contains("/Resources/" + f + "/"));

        private void OnPreprocessModel()
        {
            if (!IsGorilla) return;
            var m = (ModelImporter)assetImporter;
            m.animationType = ModelImporterAnimationType.Generic;
            m.isReadable = true; // GorillaBody reads the skin to keep feet on the floor
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.importAnimation = true;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            m.importCameras = false;
            m.importLights = false;
        }

        private void OnPreprocessTexture()
        {
            if (!IsGorilla) return;
            var t = (TextureImporter)assetImporter;
            t.maxTextureSize = 2048;
            if (assetPath.EndsWith("_Normal.png")) t.textureType = TextureImporterType.NormalMap;
        }

        /// Makes Assets/Scenes/GorillaArena.unity (one object with the GorillaArena component).
        [MenuItem("Bubba/Create Gorilla Arena Scene")]
        public static void CreateArenaScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("Gorilla Arena").AddComponent<Bubba.Gorilla.GorillaArena>();
            System.IO.Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/GorillaArena.unity");
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == "Assets/Scenes/GorillaArena.unity");
            scenes.Insert(0, new EditorBuildSettingsScene("Assets/Scenes/GorillaArena.unity", true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }
    }
}

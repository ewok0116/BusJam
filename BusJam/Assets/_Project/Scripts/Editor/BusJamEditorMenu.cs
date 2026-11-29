using System.IO;
using BusJam.Game.LevelEditor;
using BusJam.Game.Persistence;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BusJam.EditorTools
{
    /// <summary>Convenience menu items. Project setup lives in <see cref="BusJamProjectSetup"/>.</summary>
    public static class BusJamEditorMenu
    {
        private const string SceneFolder = "Assets/_Project/Scenes";
        private const string GameScenePath = SceneFolder + "/" + LevelEditorBridge.GameScene + ".unity";
        private const string EditorScenePath = SceneFolder + "/" + LevelEditorBridge.EditorScene + ".unity";

        [MenuItem("Bus Jam/Open Game Scene", priority = 20)]
        public static void OpenGame() => OpenScene(GameScenePath);

        [MenuItem("Bus Jam/Open Level Editor Scene", priority = 21)]
        public static void OpenLevelEditor() => OpenScene(EditorScenePath);

        [MenuItem("Bus Jam/Reset Save Data", priority = 40)]
        public static void ResetSave()
        {
            SaveSystem.DeleteAll();
            Debug.Log("[BusJam] Save data cleared. The game starts again from level 1.");
        }

        private static void OpenScene(string path)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[BusJam] {path} not found. Run Bus Jam > Setup Project first.");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
    }
}

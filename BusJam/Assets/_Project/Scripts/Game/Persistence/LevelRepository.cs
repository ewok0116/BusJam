using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BusJam.Core.Data;
using UnityEngine;

namespace BusJam.Game.Persistence
{
    /// <summary>
    /// Loads and saves level JSON files.
    ///  - In the Unity Editor: reads/writes Assets/_Project/Resources/Levels directly, so levels
    ///    created in the Level Editor scene become part of the project (and of git).
    ///  - In a build: reads the shipped Resources/Levels, plus any levels saved on device
    ///    (persistentDataPath/Levels) which override shipped files with the same name.
    /// </summary>
    public sealed class LevelRepository
    {
        private const string ResourcesFolder = "Levels";
        private const string FilePrefix = "level_";

        private readonly List<LevelData> _levels = new List<LevelData>();

        public int Count => _levels.Count;

        public LevelData Get(int index) => _levels[index];

        public static string EditorFolder => Path.Combine(Application.dataPath, "_Project", "Resources", ResourcesFolder);
        private static string DeviceFolder => Path.Combine(Application.persistentDataPath, ResourcesFolder);

        public void Load()
        {
            _levels.Clear();
            var byName = new SortedDictionary<string, string>(StringComparer.Ordinal);

#if UNITY_EDITOR
            if (Directory.Exists(EditorFolder))
            {
                foreach (var file in Directory.GetFiles(EditorFolder, "*.json"))
                    byName[Path.GetFileNameWithoutExtension(file)] = File.ReadAllText(file);
            }
#else
            foreach (var asset in Resources.LoadAll<TextAsset>(ResourcesFolder))
                byName[asset.name] = asset.text;

            if (Directory.Exists(DeviceFolder))
            {
                foreach (var file in Directory.GetFiles(DeviceFolder, "*.json"))
                    byName[Path.GetFileNameWithoutExtension(file)] = File.ReadAllText(file);
            }
#endif

            foreach (var json in byName.Values)
            {
                try
                {
                    var level = JsonUtility.FromJson<LevelData>(json);
                    if (level == null) continue;
                    level.Normalize();
                    _levels.Add(level);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[BusJam] Could not parse level file: {e.Message}");
                }
            }

            if (_levels.Count == 0) Debug.LogWarning("[BusJam] No levels found in Resources/Levels.");
        }

        /// <summary>Overwrites the level at <paramref name="index"/>, or appends when index == Count.</summary>
        public void Save(int index, LevelData level)
        {
            if (index < 0 || index > _levels.Count) throw new ArgumentOutOfRangeException(nameof(index));

            var copy = level.Clone();
            if (index == _levels.Count) _levels.Add(copy);
            else _levels[index] = copy;

            WriteFile(index, copy);
        }

        public int Add(LevelData level)
        {
            int index = _levels.Count;
            Save(index, level);
            return index;
        }

        private static void WriteFile(int index, LevelData level)
        {
#if UNITY_EDITOR
            string folder = EditorFolder;
#else
            string folder = DeviceFolder;
#endif
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"{FilePrefix}{index + 1:00}.json");
            File.WriteAllText(path, JsonUtility.ToJson(level, true));

#if UNITY_EDITOR
            UnityEditor.AssetDatabase.Refresh();
#endif
            Debug.Log($"[BusJam] Saved level {index + 1} to {path}");
        }

        public IEnumerable<string> Summaries() => _levels.Select((l, i) => $"Level {i + 1} ({l.width}x{l.height}, {l.buses.Length} buses)");
    }
}

using System;
using System.Collections.Generic;
using BusJam.Core.Model;
using UnityEngine;

namespace BusJam.Game.Persistence
{
    [Serializable]
    public sealed class SaveData
    {
        public int levelIndex;

        // In-level progress (for "continue where you left off").
        public bool hasProgress;
        public int progressLevelIndex;
        public float remainingTime;
        public List<int> movesX = new List<int>();
        public List<int> movesY = new List<int>();
    }

    /// <summary>
    /// Persists the current level and, while a level is in progress, the list of moves made
    /// plus the remaining time. On restart the moves are replayed (see GameSession.Replay),
    /// which restores the exact board state from a few bytes of data.
    /// </summary>
    public sealed class SaveSystem
    {
        private const string Key = "busjam.save.v1";

        public SaveData Data { get; private set; }

        public SaveSystem() => Load();

        public bool HasProgressFor(int levelIndex) => Data.hasProgress && Data.progressLevelIndex == levelIndex;

        public List<GridPos> GetMoves()
        {
            var moves = new List<GridPos>();
            int count = Math.Min(Data.movesX.Count, Data.movesY.Count);
            for (int i = 0; i < count; i++) moves.Add(new GridPos(Data.movesX[i], Data.movesY[i]));
            return moves;
        }

        public void SaveProgress(int levelIndex, IReadOnlyList<GridPos> moves, float remainingTime)
        {
            Data.hasProgress = true;
            Data.progressLevelIndex = levelIndex;
            Data.remainingTime = remainingTime;
            Data.movesX.Clear();
            Data.movesY.Clear();
            foreach (var m in moves)
            {
                Data.movesX.Add(m.X);
                Data.movesY.Add(m.Y);
            }
            Write();
        }

        public void ClearProgress()
        {
            Data.hasProgress = false;
            Data.movesX.Clear();
            Data.movesY.Clear();
            Write();
        }

        public void CompleteLevel(int levelIndex)
        {
            Data.levelIndex = levelIndex + 1;
            ClearProgress();
        }

        /// <summary>Jumps to a level (debug / testing). Clears in-level progress.</summary>
        public void SetLevel(int levelIndex)
        {
            Data.levelIndex = System.Math.Max(0, levelIndex);
            ClearProgress();
        }

        public static void DeleteAll()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }

        private void Load()
        {
            string json = PlayerPrefs.GetString(Key, string.Empty);
            Data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<SaveData>(json);
            Data ??= new SaveData();
            Data.movesX ??= new List<int>();
            Data.movesY ??= new List<int>();
        }

        private void Write()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }
    }
}

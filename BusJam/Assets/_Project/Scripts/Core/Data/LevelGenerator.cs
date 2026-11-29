using System;
using System.Collections.Generic;
using BusJam.Core.Model;

namespace BusJam.Core.Data
{
    /// <summary>
    /// Produces random levels that pass validation and are proven solvable by
    /// <see cref="LevelSolver"/>. Used by the level editor's "Generate" button.
    /// Seeded, so the same settings always produce the same level.
    /// </summary>
    public static class LevelGenerator
    {
        public sealed class Settings
        {
            public int Width = 6;
            public int Height = 6;
            public int Obstacles = 3;
            public float FillRatio = 0.8f;
            public float TimeLimit = 60f;
            public int Seed = 1;
            public int MaxAttempts = 60;
            public IReadOnlyList<char> Colors = new[] { 'R', 'B', 'G', 'Y' };
        }

        public static LevelData Generate(Settings s)
        {
            for (int attempt = 0; attempt < s.MaxAttempts; attempt++)
            {
                var level = TryBuild(s, new Random(s.Seed * 7919 + attempt));
                if (level == null) continue;
                if (!LevelValidator.Validate(level).IsValid) continue;
                if (LevelSolver.Solve(level, WaitingArea.DefaultCapacity, 60000).Solvable) return level;
            }

            return null;
        }

        private static LevelData TryBuild(Settings s, Random rng)
        {
            var level = LevelData.CreateEmpty(s.Width, s.Height, s.TimeLimit);
            var free = new List<GridPos>();
            for (int y = 0; y < s.Height; y++)
            for (int x = 0; x < s.Width; x++)
                free.Add(new GridPos(x, y));

            Shuffle(free, rng);

            // Obstacles never on the top row so the exit stays open.
            int placedObstacles = 0;
            for (int i = free.Count - 1; i >= 0 && placedObstacles < s.Obstacles; i--)
            {
                if (free[i].Y == 0) continue;
                level.SetCell(free[i].X, free[i].Y, LevelData.ObstacleCell);
                free.RemoveAt(i);
                placedObstacles++;
            }

            int colorCount = Math.Max(1, s.Colors.Count);
            int passengerSlots = (int)(free.Count * s.FillRatio);
            int busesPerColor = passengerSlots / (colorCount * Bus.Capacity);
            if (busesPerColor < 1) return null;

            var busColors = new List<char>();
            int cursor = 0;
            foreach (char color in s.Colors)
            {
                for (int b = 0; b < busesPerColor; b++)
                {
                    busColors.Add(color);
                    for (int k = 0; k < Bus.Capacity; k++)
                    {
                        var p = free[cursor++];
                        level.SetCell(p.X, p.Y, color);
                    }
                }
            }

            Shuffle(busColors, rng);
            level.buses = new string(busColors.ToArray());
            return level;
        }

        private static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}

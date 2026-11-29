using System;
using System.Collections.Generic;
using System.Text;

namespace BusJam.Core.Data
{
    /// <summary>
    /// Data-driven level definition, serialized as JSON (JsonUtility friendly: public fields).
    ///
    /// rows[0] is the top row, next to the exit. Characters:
    ///   '.' empty cell, '#' obstacle, any other character = passenger of that color code.
    /// buses: bus colors in arrival order, e.g. "RRBG".
    ///
    /// Text rows keep level files human-readable and produce clean git diffs.
    /// </summary>
    [Serializable]
    public sealed class LevelData
    {
        public const char EmptyCell = '.';
        public const char ObstacleCell = '#';

        public int width = 5;
        public int height = 5;
        public float timeLimit = 60f;
        public string[] rows = Array.Empty<string>();
        public string buses = string.Empty;

        public static LevelData CreateEmpty(int width, int height, float timeLimit = 60f)
        {
            var level = new LevelData { width = width, height = height, timeLimit = timeLimit, buses = string.Empty };
            level.rows = new string[height];
            for (int y = 0; y < height; y++) level.rows[y] = new string(EmptyCell, width);
            return level;
        }

        public static bool IsPassenger(char c) => c != EmptyCell && c != ObstacleCell;

        public char GetCell(int x, int y)
        {
            if (rows == null || y < 0 || y >= rows.Length) return EmptyCell;
            var row = rows[y];
            return row != null && x >= 0 && x < row.Length ? row[x] : EmptyCell;
        }

        public void SetCell(int x, int y, char value)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) return;
            Normalize();
            var chars = rows[y].ToCharArray();
            chars[x] = value;
            rows[y] = new string(chars);
        }

        /// <summary>Resizes the grid, keeping existing content anchored to the top-left.</summary>
        public void Resize(int newWidth, int newHeight)
        {
            newWidth = Math.Max(1, newWidth);
            newHeight = Math.Max(1, newHeight);

            var newRows = new string[newHeight];
            for (int y = 0; y < newHeight; y++)
            {
                var sb = new StringBuilder(newWidth);
                for (int x = 0; x < newWidth; x++) sb.Append(GetCell(x, y));
                newRows[y] = sb.ToString();
            }

            width = newWidth;
            height = newHeight;
            rows = newRows;
        }

        /// <summary>Makes sure rows match width/height (pads with empty cells).</summary>
        public void Normalize()
        {
            if (rows != null && rows.Length == height)
            {
                bool ok = true;
                foreach (var r in rows)
                {
                    if (r == null || r.Length != width) { ok = false; break; }
                }
                if (ok) return;
            }

            Resize(width, height);
        }

        public Dictionary<char, int> CountPassengersByColor()
        {
            var counts = new Dictionary<char, int>();
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                char c = GetCell(x, y);
                if (!IsPassenger(c)) continue;
                counts.TryGetValue(c, out int n);
                counts[c] = n + 1;
            }

            return counts;
        }

        public LevelData Clone()
        {
            return new LevelData
            {
                width = width,
                height = height,
                timeLimit = timeLimit,
                rows = rows != null ? (string[])rows.Clone() : Array.Empty<string>(),
                buses = buses ?? string.Empty
            };
        }
    }
}

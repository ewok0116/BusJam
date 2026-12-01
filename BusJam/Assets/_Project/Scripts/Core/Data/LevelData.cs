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
    /// buses: bus colors in arrival order, e.g. "RRBG". Lower case = reserved bus ("rB" = reserved red, blue).
    /// modifiers (optional, same size as rows): special passenger traits per cell,
    ///   '.' none, '?' secret, 'R' reserved, '1'-'9' ice (moves needed). See PassengerTraits.
    ///
    /// Text rows keep level files human-readable and produce clean git diffs.
    /// Levels without "modifiers" stay valid (all passengers regular).
    /// </summary>
    [Serializable]
    public sealed class LevelData
    {
        public const char EmptyCell = '.';
        public const char ObstacleCell = '#';
        public const char NoModifier = '.';

        public int width = 5;
        public int height = 5;
        public float timeLimit = 60f;
        public string[] rows = Array.Empty<string>();
        public string[] modifiers = Array.Empty<string>();
        public string buses = string.Empty;

        public static LevelData CreateEmpty(int width, int height, float timeLimit = 60f)
        {
            var level = new LevelData { width = width, height = height, timeLimit = timeLimit, buses = string.Empty };
            level.rows = new string[height];
            level.modifiers = new string[height];
            for (int y = 0; y < height; y++)
            {
                level.rows[y] = new string(EmptyCell, width);
                level.modifiers[y] = new string(NoModifier, width);
            }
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
            if (!IsPassenger(value)) SetModifier(x, y, NoModifier); // traits only live on passengers
        }

        public char GetModifier(int x, int y)
        {
            if (modifiers == null || y < 0 || y >= modifiers.Length) return NoModifier;
            var row = modifiers[y];
            return row != null && x >= 0 && x < row.Length ? row[x] : NoModifier;
        }

        public void SetModifier(int x, int y, char value)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) return;
            Normalize();
            var chars = modifiers[y].ToCharArray();
            chars[x] = value;
            modifiers[y] = new string(chars);
        }

        public bool HasModifiers()
        {
            if (modifiers == null) return false;
            foreach (var row in modifiers)
                if (row != null && row.Trim(NoModifier).Length > 0) return true;
            return false;
        }

        /// <summary>Resizes the grid, keeping existing content anchored to the top-left.</summary>
        public void Resize(int newWidth, int newHeight)
        {
            newWidth = Math.Max(1, newWidth);
            newHeight = Math.Max(1, newHeight);

            var newRows = new string[newHeight];
            var newModifiers = new string[newHeight];
            for (int y = 0; y < newHeight; y++)
            {
                var sb = new StringBuilder(newWidth);
                var mb = new StringBuilder(newWidth);
                for (int x = 0; x < newWidth; x++)
                {
                    sb.Append(GetCell(x, y));
                    mb.Append(GetModifier(x, y));
                }
                newRows[y] = sb.ToString();
                newModifiers[y] = mb.ToString();
            }

            width = newWidth;
            height = newHeight;
            rows = newRows;
            modifiers = newModifiers;
        }

        /// <summary>Makes sure rows and modifiers match width/height (pads with empty cells).</summary>
        public void Normalize()
        {
            if (Fits(rows) && Fits(modifiers)) return;
            Resize(width, height);
        }

        private bool Fits(string[] layer)
        {
            if (layer == null || layer.Length != height) return false;
            foreach (var r in layer)
                if (r == null || r.Length != width) return false;
            return true;
        }

        /// <summary>
        /// Passengers per bus key: "R" regular red, "r" red with the reserved trait.
        /// Each colour must fill its buses; each tagged passenger needs one kept seat on a tagged bus.
        /// </summary>
        public Dictionary<char, int> CountPassengersByBusKey()
        {
            var counts = new Dictionary<char, int>();
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                char c = GetCell(x, y);
                if (!IsPassenger(c)) continue;
                var trait = BusJam.Core.Model.PassengerTraits.ResolveOrNone(GetModifier(x, y));
                char key = BusJam.Core.Model.BusTags.Encode(c, trait.BusTag);
                counts.TryGetValue(key, out int n);
                counts[key] = n + 1;
            }
            return counts;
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
                modifiers = modifiers != null ? (string[])modifiers.Clone() : Array.Empty<string>(),
                buses = buses ?? string.Empty
            };
        }
    }
}

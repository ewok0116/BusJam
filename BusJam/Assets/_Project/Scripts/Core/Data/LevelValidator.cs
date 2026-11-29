using System.Collections.Generic;
using BusJam.Core.Model;

namespace BusJam.Core.Data
{
    public sealed class ValidationResult
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public bool IsValid => Errors.Count == 0;
    }

    /// <summary>
    /// Fast structural checks for a level (used by the level editor before saving):
    ///  - every color has exactly (buses of that color x 3) passengers
    ///  - no passenger is walled in by obstacles (BFS that ignores passengers)
    /// If every passenger has an obstacle-free route, the board can never deadlock:
    /// the passenger closest to the exit on any route can always leave.
    /// </summary>
    public static class LevelValidator
    {
        public static ValidationResult Validate(LevelData level, PassengerTypeCatalog catalog = null)
        {
            var result = new ValidationResult();

            if (level == null)
            {
                result.Errors.Add("Level is null.");
                return result;
            }

            if (level.width <= 0 || level.height <= 0) result.Errors.Add("Grid size must be positive.");
            if (level.timeLimit <= 0f) result.Errors.Add("Time limit must be greater than 0.");
            if (string.IsNullOrEmpty(level.buses)) result.Errors.Add("Level needs at least one bus.");
            if (level.rows == null || level.rows.Length != level.height) result.Errors.Add("Row count does not match height.");
            if (!result.IsValid) return result;

            for (int y = 0; y < level.height; y++)
            {
                if (level.rows[y] == null || level.rows[y].Length != level.width)
                    result.Errors.Add($"Row {y} length does not match width.");
            }
            if (!result.IsValid) return result;

            var passengers = level.CountPassengersByColor();
            var busCounts = new Dictionary<char, int>();
            foreach (char c in level.buses)
            {
                busCounts.TryGetValue(c, out int n);
                busCounts[c] = n + 1;
            }

            if (catalog != null)
            {
                foreach (var c in passengers.Keys)
                    if (!catalog.Contains(c)) result.Errors.Add($"Unknown passenger color '{c}'.");
                foreach (var c in busCounts.Keys)
                    if (!catalog.Contains(c)) result.Errors.Add($"Unknown bus color '{c}'.");
            }

            var allColors = new HashSet<char>(passengers.Keys);
            allColors.UnionWith(busCounts.Keys);
            foreach (char c in allColors)
            {
                passengers.TryGetValue(c, out int p);
                busCounts.TryGetValue(c, out int b);
                if (p != b * Bus.Capacity)
                    result.Errors.Add($"Color '{c}': {p} passengers but {b} bus(es) need {b * Bus.Capacity}.");
            }

            CheckObstacleReachability(level, result);

            if (level.timeLimit < 10f) result.Warnings.Add("Time limit under 10 seconds may be unfair.");
            return result;
        }

        private static void CheckObstacleReachability(LevelData level, ValidationResult result)
        {
            var reachable = new bool[level.width, level.height];
            var queue = new Queue<GridPos>();

            for (int x = 0; x < level.width; x++)
            {
                if (level.GetCell(x, 0) == LevelData.ObstacleCell) continue;
                reachable[x, 0] = true;
                queue.Enqueue(new GridPos(x, 0));
            }

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                foreach (var dir in GridPos.Directions)
                {
                    var n = cur + dir;
                    if (n.X < 0 || n.Y < 0 || n.X >= level.width || n.Y >= level.height) continue;
                    if (reachable[n.X, n.Y] || level.GetCell(n.X, n.Y) == LevelData.ObstacleCell) continue;
                    reachable[n.X, n.Y] = true;
                    queue.Enqueue(n);
                }
            }

            for (int y = 0; y < level.height; y++)
            for (int x = 0; x < level.width; x++)
            {
                if (LevelData.IsPassenger(level.GetCell(x, y)) && !reachable[x, y])
                    result.Errors.Add($"Passenger at ({x},{y}) is walled in by obstacles.");
            }
        }
    }
}

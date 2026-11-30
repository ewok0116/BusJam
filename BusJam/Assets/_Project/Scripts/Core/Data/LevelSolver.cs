using System.Collections.Generic;
using System.Text;
using BusJam.Core.Model;

namespace BusJam.Core.Data
{
    /// <summary>
    /// Checks whether a level can be won (editor tool, not used at runtime).
    ///
    /// Depth-first search with an explicit stack (no recursion, no stack overflow) and
    /// memoization of visited states in a HashSet. A state is: which passengers are still
    /// on the grid + current bus index + seats taken + waiting passengers per color.
    /// Slot positions in the waiting area do not affect the outcome, so only counts are kept,
    /// which collapses many equivalent states.
    ///
    /// Moves that match the current bus are explored first, which finds a solution fast
    /// on most levels. Worst case is exponential, so the search is capped.
    ///
    /// Traits: a passenger's "match key" is its colour plus the bus tag its trait needs (so reserved
    /// passengers only match reserved buses). Ice is derived from the number of moves made, which
    /// equals the number of passengers already removed, so it adds no extra state. Secret passengers
    /// change only what the player sees, not the rules, so the solver ignores them.
    /// </summary>
    public static class LevelSolver
    {
        public sealed class Result
        {
            public bool Solvable;
            public bool HitStateLimit;
            public int ExploredStates;
            public List<GridPos> Moves = new List<GridPos>();
        }

        private sealed class Node
        {
            public bool[] Present;
            public int BusIndex;
            public int Seated;
            public int[] Waiting;
            public int WaitingTotal;
            public Node Parent;
            public int MoveCell = -1;
        }

        public static Result Solve(LevelData level, int waitingCapacity = WaitingArea.DefaultCapacity, int maxStates = 250000)
        {
            var result = new Result();
            level.Normalize();

            int w = level.width, h = level.height, n = w * h;
            var obstacle = new bool[n];
            var colorIndexOfCell = new int[n];
            var iceOfCell = new int[n];
            int totalPassengers = 0;
            var colorToIndex = new Dictionary<char, int>();

            int ColorIndex(char c)
            {
                if (!colorToIndex.TryGetValue(c, out int i))
                {
                    i = colorToIndex.Count;
                    colorToIndex[c] = i;
                }
                return i;
            }

            var start = new Node { Present = new bool[n] };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                char c = level.GetCell(x, y);
                obstacle[i] = c == LevelData.ObstacleCell;
                if (LevelData.IsPassenger(c))
                {
                    var trait = PassengerTraits.ResolveOrNone(level.GetModifier(x, y));
                    start.Present[i] = true;
                    colorIndexOfCell[i] = ColorIndex(BusTags.Encode(c, trait.BusTag));
                    iceOfCell[i] = trait.FrozenMovesLeft(0);
                    totalPassengers++;
                }
            }

            var buses = new int[level.buses.Length];
            for (int i = 0; i < buses.Length; i++) buses[i] = ColorIndex(level.buses[i]);
            start.Waiting = new int[colorToIndex.Count];

            if (buses.Length == 0) return result;

            var visited = new HashSet<string>();
            var stack = new Stack<Node>();
            var reach = new bool[n];
            var queue = new Queue<int>();
            var candidates = new List<int>();

            stack.Push(start);
            visited.Add(Key(start));

            while (stack.Count > 0)
            {
                var node = stack.Pop();
                result.ExploredStates++;
                if (result.ExploredStates > maxStates)
                {
                    result.HitStateLimit = true;
                    return result;
                }

                ComputeReachable(node.Present, obstacle, w, h, reach, queue);
                CollectExitable(node.Present, reach, w, h, candidates);

                int movesMade = totalPassengers - CountPresent(node.Present);
                candidates.RemoveAll(cell => iceOfCell[cell] > movesMade);

                // Push mismatching moves first so matching ones are popped (explored) first.
                int currentColor = buses[node.BusIndex];
                candidates.Sort((a, b) =>
                {
                    bool am = colorIndexOfCell[a] == currentColor;
                    bool bm = colorIndexOfCell[b] == currentColor;
                    return am == bm ? 0 : (am ? 1 : -1);
                });

                foreach (int cell in candidates)
                {
                    var child = Apply(node, cell, colorIndexOfCell[cell], buses, waitingCapacity, out bool won, out bool dead);
                    if (dead) continue;
                    if (won)
                    {
                        result.Solvable = true;
                        BuildPath(child, w, result.Moves);
                        return result;
                    }

                    if (visited.Add(Key(child))) stack.Push(child);
                }
            }

            return result;
        }

        private static Node Apply(Node from, int cell, int color, int[] buses, int capacity, out bool won, out bool dead)
        {
            won = false;
            dead = false;

            var node = new Node
            {
                Present = (bool[])from.Present.Clone(),
                BusIndex = from.BusIndex,
                Seated = from.Seated,
                Waiting = (int[])from.Waiting.Clone(),
                WaitingTotal = from.WaitingTotal,
                Parent = from,
                MoveCell = cell
            };
            node.Present[cell] = false;

            if (buses[node.BusIndex] == color && node.Seated < Bus.Capacity)
            {
                node.Seated++;
            }
            else
            {
                node.Waiting[color]++;
                node.WaitingTotal++;
            }

            // Same cascade as GameSession.ResolveFullBuses.
            while (node.Seated >= Bus.Capacity)
            {
                node.BusIndex++;
                node.Seated = 0;
                if (node.BusIndex >= buses.Length)
                {
                    won = true;
                    return node;
                }

                int next = buses[node.BusIndex];
                int take = System.Math.Min(node.Waiting[next], Bus.Capacity);
                node.Waiting[next] -= take;
                node.WaitingTotal -= take;
                node.Seated = take;
            }

            if (node.WaitingTotal >= capacity) dead = true;
            return node;
        }

        private static void ComputeReachable(bool[] present, bool[] obstacle, int w, int h, bool[] reach, Queue<int> queue)
        {
            System.Array.Clear(reach, 0, reach.Length);
            queue.Clear();
            for (int x = 0; x < w; x++)
            {
                if (obstacle[x] || present[x]) continue;
                reach[x] = true;
                queue.Enqueue(x);
            }

            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int cx = i % w, cy = i / w;
                TryVisit(cx + 1, cy);
                TryVisit(cx - 1, cy);
                TryVisit(cx, cy + 1);
                TryVisit(cx, cy - 1);
            }

            void TryVisit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                int j = y * w + x;
                if (reach[j] || obstacle[j] || present[j]) return;
                reach[j] = true;
                queue.Enqueue(j);
            }
        }

        private static void CollectExitable(bool[] present, bool[] reach, int w, int h, List<int> output)
        {
            output.Clear();
            for (int i = 0; i < present.Length; i++)
            {
                if (!present[i]) continue;
                int x = i % w, y = i / w;
                if (y == 0
                    || (x + 1 < w && reach[i + 1])
                    || (x - 1 >= 0 && reach[i - 1])
                    || (y + 1 < h && reach[i + w])
                    || (y - 1 >= 0 && reach[i - w]))
                {
                    output.Add(i);
                }
            }
        }

        private static int CountPresent(bool[] present)
        {
            int count = 0;
            foreach (bool p in present) if (p) count++;
            return count;
        }

        private static string Key(Node node)
        {
            var sb = new StringBuilder(node.Present.Length + 16);
            foreach (bool p in node.Present) sb.Append(p ? '1' : '0');
            sb.Append('|').Append(node.BusIndex).Append('|').Append(node.Seated).Append('|');
            foreach (int c in node.Waiting) sb.Append(c).Append(',');
            return sb.ToString();
        }

        private static void BuildPath(Node node, int width, List<GridPos> moves)
        {
            moves.Clear();
            for (var cur = node; cur != null && cur.MoveCell >= 0; cur = cur.Parent)
            {
                moves.Add(new GridPos(cur.MoveCell % width, cur.MoveCell / width));
            }
            moves.Reverse();
        }
    }
}

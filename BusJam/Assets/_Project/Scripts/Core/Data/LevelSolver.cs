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
    /// Traits and bus kinds: a passenger's "match key" is its colour plus the bus tag its trait asks for.
    /// Who may sit where is decided by the bus kind (<see cref="IBusKind.CanSeat"/>), the same rule
    /// GameSession uses, so the solver never re-implements bus rules. Ice is derived from the number of moves made, which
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
            public BusSeats Seats;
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

            int busCount = level.buses.Length;
            foreach (char code in level.buses)
            {
                BusTags.Parse(code, out char color, out _);
                ColorIndex(color);
                ColorIndex(code);
            }

            // Colour and tag of every match key, then the keys each bus may take passengers from.
            var keyColor = new char[colorToIndex.Count];
            var keyTag = new char[colorToIndex.Count];
            foreach (var pair in colorToIndex)
            {
                BusTags.Parse(pair.Key, out keyColor[pair.Value], out keyTag[pair.Value]);
            }

            var buses = new BusSpec[busCount];
            for (int i = 0; i < busCount; i++)
            {
                var kind = BusKinds.FromCode(level.buses[i], out char color);
                var keys = new List<int>();
                for (int k = 0; k < keyColor.Length; k++) if (keyColor[k] == color) keys.Add(k);
                buses[i] = new BusSpec { Color = color, Kind = kind, Keys = keys.ToArray() };
            }
            start.Waiting = new int[colorToIndex.Count];

            if (busCount == 0) return result;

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
                var current = buses[node.BusIndex];
                var seats = node.Seats;
                candidates.Sort((a, b) =>
                {
                    bool am = current.CanSeat(seats, colorIndexOfCell[a], keyColor, keyTag);
                    bool bm = current.CanSeat(seats, colorIndexOfCell[b], keyColor, keyTag);
                    return am == bm ? 0 : (am ? 1 : -1);
                });

                foreach (int cell in candidates)
                {
                    var child = Apply(node, cell, colorIndexOfCell[cell], buses, keyColor, keyTag, waitingCapacity, out bool won, out bool dead);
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

        private struct BusSpec
        {
            public char Color;
            public IBusKind Kind;
            public int[] Keys;   // match keys of this bus's colour (regular and tagged)

            public bool CanSeat(BusSeats seats, int key, char[] keyColor, char[] keyTag) =>
                keyColor[key] == Color && Kind.CanSeat(seats, keyTag[key]);
        }

        private static Node Apply(Node from, int cell, int key, BusSpec[] buses, char[] keyColor, char[] keyTag,
            int capacity, out bool won, out bool dead)
        {
            won = false;
            dead = false;

            var node = new Node
            {
                Present = (bool[])from.Present.Clone(),
                BusIndex = from.BusIndex,
                Seats = from.Seats,
                Waiting = (int[])from.Waiting.Clone(),
                WaitingTotal = from.WaitingTotal,
                Parent = from,
                MoveCell = cell
            };
            node.Present[cell] = false;

            var bus = buses[node.BusIndex];
            if (bus.CanSeat(node.Seats, key, keyColor, keyTag))
            {
                node.Seats = bus.Kind.Seat(node.Seats, keyTag[key]);
            }
            else
            {
                node.Waiting[key]++;
                node.WaitingTotal++;
            }

            // Same cascade as GameSession.ResolveFullBuses: a full bus leaves, the next one takes every
            // waiting passenger its kind can seat. Counts per key are enough because each key has its own seats.
            while (node.Seats.IsFull)
            {
                node.BusIndex++;
                node.Seats = default;
                if (node.BusIndex >= buses.Length)
                {
                    won = true;
                    return node;
                }

                var next = buses[node.BusIndex];
                bool seated = true;
                while (seated && !node.Seats.IsFull)
                {
                    seated = false;
                    foreach (int k in next.Keys)
                    {
                        if (node.Waiting[k] == 0 || !next.Kind.CanSeat(node.Seats, keyTag[k])) continue;
                        node.Seats = next.Kind.Seat(node.Seats, keyTag[k]);
                        node.Waiting[k]--;
                        node.WaitingTotal--;
                        seated = true;
                        if (node.Seats.IsFull) break;
                    }
                }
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
            sb.Append('|').Append(node.BusIndex).Append('|').Append(node.Seats.Regular).Append('/').Append(node.Seats.Kept).Append('|');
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

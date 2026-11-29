using System.Collections.Generic;
using BusJam.Core.Model;

namespace BusJam.Core.Logic
{
    /// <summary>
    /// Finds which passengers can reach the exit (top row) and the route they take.
    ///
    /// Algorithm: multi-source BFS that starts from every empty cell of the top row and
    /// floods the empty cells. Result is a reachability + parent + distance table, so
    /// "can this passenger exit?" becomes an O(1) lookup and the walking route is read
    /// from the parent table.
    ///
    /// Optimization (Dirty Flag): the table is only rebuilt when the grid changed since
    /// the last query, not every frame or every tap.
    /// </summary>
    public sealed class PathFinder
    {
        private readonly GridModel _grid;
        private readonly bool[,] _reachable;
        private readonly int[,] _distance;
        private readonly GridPos[,] _parent;
        private readonly Queue<GridPos> _queue = new Queue<GridPos>();
        private bool _dirty = true;

        /// <summary>How many times the BFS actually ran (lets tests verify the dirty flag).</summary>
        public int RecalculationCount { get; private set; }

        public PathFinder(GridModel grid)
        {
            _grid = grid;
            _reachable = new bool[grid.Width, grid.Height];
            _distance = new int[grid.Width, grid.Height];
            _parent = new GridPos[grid.Width, grid.Height];
            _grid.Changed += MarkDirty;
        }

        public void MarkDirty() => _dirty = true;

        /// <summary>True if the passenger at <paramref name="cell"/> has a free path to the exit.</summary>
        public bool CanExit(GridPos cell)
        {
            if (!_grid.InBounds(cell)) return false;
            if (cell.Y == 0) return true; // already on the exit row

            EnsureUpToDate();
            return TryGetBestNeighbour(cell, out _);
        }

        /// <summary>
        /// Fills <paramref name="path"/> with the cells from <paramref name="from"/> (inclusive)
        /// to the top-row cell where the passenger leaves the grid (inclusive).
        /// </summary>
        public bool TryGetExitPath(GridPos from, List<GridPos> path)
        {
            path.Clear();
            if (!_grid.InBounds(from)) return false;

            path.Add(from);
            if (from.Y == 0) return true;

            EnsureUpToDate();
            if (!TryGetBestNeighbour(from, out var current)) return false;

            while (true)
            {
                path.Add(current);
                var parent = _parent[current.X, current.Y];
                if (parent == current) return true; // reached a BFS source (top row)
                current = parent;
            }
        }

        private bool TryGetBestNeighbour(GridPos cell, out GridPos best)
        {
            best = default;
            int bestDistance = int.MaxValue;

            foreach (var dir in GridPos.Directions)
            {
                var n = cell + dir;
                if (!_grid.InBounds(n) || !_reachable[n.X, n.Y]) continue;

                int d = _distance[n.X, n.Y];
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = n;
                }
            }

            return bestDistance != int.MaxValue;
        }

        private void EnsureUpToDate()
        {
            if (!_dirty) return;
            Recalculate();
            _dirty = false;
        }

        private void Recalculate()
        {
            RecalculationCount++;
            System.Array.Clear(_reachable, 0, _reachable.Length);
            _queue.Clear();

            for (int x = 0; x < _grid.Width; x++)
            {
                var source = new GridPos(x, 0);
                if (!_grid.IsWalkable(source)) continue;

                Visit(source, source, 0);
            }

            while (_queue.Count > 0)
            {
                var current = _queue.Dequeue();
                int nextDistance = _distance[current.X, current.Y] + 1;

                foreach (var dir in GridPos.Directions)
                {
                    var n = current + dir;
                    if (!_grid.IsWalkable(n) || _reachable[n.X, n.Y]) continue;

                    Visit(n, current, nextDistance);
                }
            }
        }

        private void Visit(GridPos cell, GridPos parent, int distance)
        {
            _reachable[cell.X, cell.Y] = true;
            _parent[cell.X, cell.Y] = parent;
            _distance[cell.X, cell.Y] = distance;
            _queue.Enqueue(cell);
        }
    }
}

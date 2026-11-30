using System;
using System.Collections.Generic;

namespace BusJam.Core.Model
{
    public enum CellKind
    {
        Empty,
        Obstacle,
        Passenger
    }

    public struct Cell
    {
        public CellKind Kind;
        public char Color;
        public int PassengerId;
        public IPassengerTrait Trait;

        public static Cell Empty => new Cell { Kind = CellKind.Empty, PassengerId = -1, Trait = NoTrait.Instance };
        public static Cell Obstacle => new Cell { Kind = CellKind.Obstacle, PassengerId = -1, Trait = NoTrait.Instance };
    }

    /// <summary>
    /// The board. A plain 2D array gives O(1) lookups by coordinate
    /// (the grid itself is the simplest form of spatial partitioning).
    /// </summary>
    public sealed class GridModel
    {
        private readonly Cell[,] _cells;

        public int Width { get; }
        public int Height { get; }
        public int PassengerCount { get; private set; }

        /// <summary>Raised whenever the walkable layout changes (used as a dirty flag source).</summary>
        public event Action Changed;

        public GridModel(int width, int height)
        {
            if (width <= 0 || height <= 0) throw new ArgumentException("Grid size must be positive.");

            Width = width;
            Height = height;
            _cells = new Cell[width, height];
            for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                _cells[x, y] = Cell.Empty;
        }

        public bool InBounds(GridPos p) => p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;

        public Cell Get(GridPos p) => _cells[p.X, p.Y];

        public bool IsWalkable(GridPos p) => InBounds(p) && _cells[p.X, p.Y].Kind == CellKind.Empty;

        public void SetObstacle(GridPos p)
        {
            Replace(p, Cell.Obstacle);
        }

        public void PlacePassenger(GridPos p, char color, int passengerId, IPassengerTrait trait = null)
        {
            Replace(p, new Cell { Kind = CellKind.Passenger, Color = color, PassengerId = passengerId, Trait = trait ?? NoTrait.Instance });
        }

        /// <summary>True if any 4-neighbour is free, or the cell is on the exit row (open side).</summary>
        public bool HasOpenNeighbour(GridPos p)
        {
            if (p.Y == 0) return true;
            foreach (var dir in GridPos.Directions)
            {
                if (IsWalkable(p + dir)) return true;
            }
            return false;
        }

        public void RemovePassenger(GridPos p)
        {
            if (_cells[p.X, p.Y].Kind != CellKind.Passenger)
                throw new InvalidOperationException($"No passenger at {p}.");

            Replace(p, Cell.Empty);
        }

        public IEnumerable<(GridPos pos, Cell cell)> AllCells()
        {
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                yield return (new GridPos(x, y), _cells[x, y]);
        }

        private void Replace(GridPos p, Cell cell)
        {
            var old = _cells[p.X, p.Y];
            if (old.Kind == CellKind.Passenger) PassengerCount--;
            if (cell.Kind == CellKind.Passenger) PassengerCount++;

            _cells[p.X, p.Y] = cell;
            Changed?.Invoke();
        }
    }
}

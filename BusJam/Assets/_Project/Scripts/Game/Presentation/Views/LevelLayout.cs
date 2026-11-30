using BusJam.Core.Model;
using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Pure layout math for one level: grid cell positions come from the board anchor and the
    /// grid size; everything else is read from the scene anchors (see <see cref="SceneLayout"/>).
    /// Walking surface is y = 0 everywhere passengers move.
    /// </summary>
    public sealed class LevelLayout
    {
        private readonly Vector3 _boardTop;
        private readonly Vector3[] _slots;

        public int Width { get; }
        public int Height { get; }
        public float CellSize { get; }
        public int WaitingSlotCount => _slots.Length;

        public Vector3 BusStop { get; }
        public Vector3 BusDoor { get; }
        public Vector3 BusDeparture { get; }
        public float BusSpacing { get; }

        public LevelLayout(int width, int height, float cellSize, SceneLayout scene)
        {
            Width = width;
            Height = height;
            CellSize = cellSize;

            _boardTop = scene.BoardAnchor.position;
            _slots = new Vector3[scene.WaitingSlots.Length];
            for (int i = 0; i < _slots.Length; i++) _slots[i] = scene.WaitingSlots[i].position;

            BusStop = scene.BusStop.position;
            BusDoor = scene.BusDoor.position;
            BusDeparture = scene.BusDeparture.position;
            BusSpacing = scene.BusSpacing;
        }

        public Vector3 CellToWorld(GridPos p) =>
            new Vector3(_boardTop.x + (p.X - (Width - 1) * 0.5f) * CellSize, 0f, _boardTop.z - (p.Y + 0.5f) * CellSize);

        public float GridTopEdge => _boardTop.z;
        public float GridBottomEdge => _boardTop.z - Height * CellSize;
        public float GridCenterZ => (GridTopEdge + GridBottomEdge) * 0.5f;
        public float GridWidth => Width * CellSize;

        public Vector3 ExitPoint(GridPos topRowCell)
        {
            var c = CellToWorld(topRowCell);
            return new Vector3(c.x, 0f, GridTopEdge + 0.4f);
        }

        public Vector3 WaitingSlot(int index) => _slots[index];

        public Vector3 BusQueueSlot(int positionInLine) => BusStop + Vector3.left * (BusSpacing * positionInLine);
    }
}

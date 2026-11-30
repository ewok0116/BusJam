using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BusJam.Core.Events;
using BusJam.Core.Logic;
using BusJam.Core.Model;
using BusJam.Game.Config;
using BusJam.Game.Presentation.Animation;
using UnityEngine;
using UnityEngine.Pool;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Presentation of the dynamic part of a level (grid, passengers, buses). Static scenery
    /// (ground, road, waiting slots) is authored in the scene. Builds visuals from a session's
    /// current state, then listens to gameplay events (Observer) and turns each into a queued
    /// animation (Event Queue). All spawned objects come from prefabs via object pools.
    /// </summary>
    public sealed class BoardView
    {
        private readonly Transform _root;
        private readonly EventBus _events;
        private readonly AnimationQueue _animations;
        private readonly GameConfig _config;
        private readonly SceneLayout _scene;

        private readonly ObjectPool<PassengerView> _passengerPool;
        private readonly ObjectPool<BusView> _busPool;
        private readonly ObjectPool<GameObject> _tilePool;
        private readonly ObjectPool<GameObject> _obstaclePool;
        private readonly ObjectPool<GameObject> _boardPiecePool;

        private readonly Dictionary<int, PassengerView> _passengers = new Dictionary<int, PassengerView>();
        private readonly Dictionary<int, BusView> _buses = new Dictionary<int, BusView>();
        private readonly List<GameObject> _tiles = new List<GameObject>();
        private readonly List<GameObject> _obstacles = new List<GameObject>();
        private readonly List<GameObject> _boardPieces = new List<GameObject>();

        private GameSession _session;
        private LevelLayout _layout;
        private bool _subscribed;
        private int _fillerId = -1;

        public BoardView(Transform root, EventBus events, AnimationQueue animations, GameConfig config, SceneLayout scene)
        {
            _root = root;
            _events = events;
            _animations = animations;
            _config = config;
            _scene = scene;

            _passengerPool = new ObjectPool<PassengerView>(
                () => Object.Instantiate(_config.passengerPrefab, _root),
                p => p.gameObject.SetActive(true),
                p =>
                {
                    p.transform.SetParent(_root, false);
                    p.gameObject.SetActive(false);
                },
                p => Object.Destroy(p.gameObject),
                collectionCheck: true, defaultCapacity: 48);

            _busPool = new ObjectPool<BusView>(
                () => Object.Instantiate(_config.busPrefab, _root),
                b => b.gameObject.SetActive(true),
                b => b.gameObject.SetActive(false),
                b => Object.Destroy(b.gameObject),
                collectionCheck: true, defaultCapacity: 16);

            _tilePool = CreateGameObjectPool(() => Object.Instantiate(_config.tilePrefab, _root), 64);
            _obstaclePool = CreateGameObjectPool(() => Object.Instantiate(_config.obstaclePrefab, _root), 16);
            _boardPiecePool = CreateGameObjectPool(CreateBoardPiece, 8);
        }

        public LevelLayout Layout => _layout;

        // ------------------------------------------------------------------ build / clear

        public void Build(GameSession session)
        {
            Clear();
            _session = session;
            _layout = new LevelLayout(session.Grid.Width, session.Grid.Height, _config.cellSize, _scene);

            BuildBoard();

            foreach (var (pos, cell) in session.Grid.AllCells())
            {
                if (cell.Kind == CellKind.Passenger)
                    SpawnPassenger(cell.PassengerId, pos, cell.Color, _layout.CellToWorld(pos), true, IsReserved(cell.Trait));
            }

            for (int i = 0; i < session.Waiting.Capacity; i++)
            {
                var p = session.Waiting.Get(i);
                if (p != null) SpawnPassenger(p.Id, default, p.Color, _layout.WaitingSlot(i), false, IsReserved(p.Trait));
            }

            BuildBuses();
            Subscribe();
            RefreshBlockedState();
        }

        public void Clear()
        {
            Unsubscribe();
            _animations.Clear();

            foreach (var bus in _buses.Values)
            {
                foreach (var seated in bus.TakeSeated()) _passengerPool.Release(seated);
                _busPool.Release(bus);
            }
            foreach (var p in _passengers.Values) _passengerPool.Release(p);
            foreach (var t in _tiles) _tilePool.Release(t);
            foreach (var o in _obstacles) _obstaclePool.Release(o);
            foreach (var b in _boardPieces) _boardPiecePool.Release(b);

            _buses.Clear();
            _passengers.Clear();
            _tiles.Clear();
            _obstacles.Clear();
            _boardPieces.Clear();
            _session = null;
        }

        /// <summary>Everything the camera should keep in view.</summary>
        public Bounds ContentBounds
        {
            get
            {
                float frame = _config.boardPadding + _config.frameThickness;
                var bounds = new Bounds(
                    new Vector3(_scene.BoardAnchor.position.x, 0f, _layout.GridCenterZ),
                    new Vector3(_layout.GridWidth + frame * 2f, 0.5f, (_layout.GridTopEdge - _layout.GridBottomEdge) + frame * 2f));

                for (int i = 0; i < _layout.WaitingSlotCount; i++)
                    bounds.Encapsulate(new Bounds(_layout.WaitingSlot(i), Vector3.one));

                if (_session?.Buses.Current != null && _buses.TryGetValue(_session.Buses.Current.Index, out var bus))
                    bounds.Encapsulate(bus.GetBounds());
                else
                    bounds.Encapsulate(new Bounds(_layout.BusStop, new Vector3(_layout.BusSpacing, 1f, 1.8f)));

                return bounds;
            }
        }

        private void BuildBoard()
        {
            float pad = _config.boardPadding;
            float rim = _config.frameThickness;
            float boardW = _layout.GridWidth + pad * 2f;
            float boardD = (_layout.GridTopEdge - _layout.GridBottomEdge) + pad * 2f;
            float centerX = _scene.BoardAnchor.position.x;
            float centerZ = _layout.GridCenterZ;

            // Plate under the grid (its surface is where obstacles stand).
            AddBoardPiece(_config.boardMaterial, new Vector3(centerX, _config.boardPlateHeight - 0.05f, centerZ), new Vector3(boardW, 0.1f, boardD));

            // Raised frame around it.
            const float frameHeight = 0.22f;
            float y = 0.05f - frameHeight * 0.5f;
            float outerW = boardW + rim * 2f;
            AddBoardPiece(_config.frameMaterial, new Vector3(centerX, y, centerZ + (boardD + rim) * 0.5f), new Vector3(outerW, frameHeight, rim));
            AddBoardPiece(_config.frameMaterial, new Vector3(centerX, y, centerZ - (boardD + rim) * 0.5f), new Vector3(outerW, frameHeight, rim));
            AddBoardPiece(_config.frameMaterial, new Vector3(centerX - (boardW + rim) * 0.5f, y, centerZ), new Vector3(rim, frameHeight, boardD));
            AddBoardPiece(_config.frameMaterial, new Vector3(centerX + (boardW + rim) * 0.5f, y, centerZ), new Vector3(rim, frameHeight, boardD));

            foreach (var (pos, cell) in _session.Grid.AllCells())
            {
                var world = _layout.CellToWorld(pos);
                if (cell.Kind == CellKind.Obstacle)
                {
                    var obstacle = _obstaclePool.Get();
                    obstacle.transform.position = new Vector3(world.x, _config.boardPlateHeight, world.z);
                    _obstacles.Add(obstacle);
                }
                else
                {
                    var tile = _tilePool.Get();
                    tile.transform.position = world;
                    _tiles.Add(tile);
                }
            }
        }

        private void BuildBuses()
        {
            var current = _session.Buses.Current;
            if (current == null) return;

            var bus = SpawnBus(current, _layout.BusQueueSlot(0));
            for (int seat = 0; seat < current.Occupied; seat++)
            {
                // Passengers that boarded before a resume: recreate them directly in their seats.
                var filler = SpawnPassenger(_fillerId--, default, current.Color, _layout.BusDoor, false, current.IsReserved, register: false);
                bus.Seat(filler, seat);
            }

            int line = 1;
            foreach (var upcoming in _session.Buses.Upcoming)
                SpawnBus(upcoming, _layout.BusQueueSlot(line++));
        }

        private void AddBoardPiece(Material material, Vector3 position, Vector3 scale)
        {
            var piece = _boardPiecePool.Get();
            piece.transform.position = position;
            piece.transform.localScale = scale;
            if (material != null) piece.GetComponent<Renderer>().sharedMaterial = material;
            _boardPieces.Add(piece);
        }

        private GameObject CreateBoardPiece()
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "BoardPiece";
            piece.transform.SetParent(_root, false);
            Object.Destroy(piece.GetComponent<Collider>());
            return piece;
        }

        private PassengerView SpawnPassenger(int id, GridPos cell, char color, Vector3 ground, bool interactable,
            bool reserved, bool register = true)
        {
            var view = _passengerPool.Get();
            view.Setup(id, cell, _config.GetColor(color), ground, interactable, reserved);
            if (register) _passengers[id] = view;
            return view;
        }

        private BusView SpawnBus(Bus model, Vector3 position)
        {
            var bus = _busPool.Get();
            bus.Setup(model.Index, _config.GetColor(model.Color), position, model.IsReserved);
            _buses[model.Index] = bus;
            return bus;
        }

        private static bool IsReserved(IPassengerTrait trait) => trait != null && trait.BusTag == BusTags.Reserved;

        private ObjectPool<GameObject> CreateGameObjectPool(System.Func<GameObject> create, int capacity)
        {
            return new ObjectPool<GameObject>(
                create,
                o => o.SetActive(true),
                o => o.SetActive(false),
                Object.Destroy,
                collectionCheck: true, defaultCapacity: capacity);
        }

        // ------------------------------------------------------------------ feedback

        public void PlayInvalidTap(PassengerView view) => view.Shake();

        /// <summary>
        /// Updates every passenger still on the grid from the rules: blocked (no free path or frozen),
        /// hidden (secret) and ice moves left. Runs after each move; the BFS table is cached (dirty flag).
        /// </summary>
        public void RefreshBlockedState()
        {
            if (_session == null) return;
            foreach (var (pos, cell) in _session.Grid.AllCells())
            {
                if (cell.Kind != CellKind.Passenger) continue;
                if (_passengers.TryGetValue(cell.PassengerId, out var view))
                    view.SetState(_session.IsHidden(pos), _session.FrozenMovesLeft(pos), !_session.CanMove(pos));
            }
        }

        // ------------------------------------------------------------------ events

        private void Subscribe()
        {
            if (_subscribed) return;
            _events.Subscribe<PassengerExitedGrid>(OnPassengerExited);
            _events.Subscribe<PassengerMovedToWaiting>(OnPassengerMovedToWaiting);
            _events.Subscribe<PassengerBoardedBus>(OnPassengerBoarded);
            _events.Subscribe<BusDeparted>(OnBusDeparted);
            _events.Subscribe<BusArrived>(OnBusArrived);
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _events.Unsubscribe<PassengerExitedGrid>(OnPassengerExited);
            _events.Unsubscribe<PassengerMovedToWaiting>(OnPassengerMovedToWaiting);
            _events.Unsubscribe<PassengerBoardedBus>(OnPassengerBoarded);
            _events.Unsubscribe<BusDeparted>(OnBusDeparted);
            _events.Unsubscribe<BusArrived>(OnBusArrived);
            _subscribed = false;
        }

        private float CurrentSpeed() => _config.walkSpeed * _animations.SpeedMultiplier;

        private void OnPassengerExited(PassengerExitedGrid e)
        {
            if (!_passengers.TryGetValue(e.PassengerId, out var view)) return;
            view.SetInteractable(false);
            view.SetBlocked(false);

            var points = new List<Vector3>();
            for (int i = 1; i < e.Path.Count; i++) points.Add(_layout.CellToWorld(e.Path[i]));
            points.Add(_layout.ExitPoint(e.Path[e.Path.Count - 1]));

            _animations.Enqueue(() => view.MoveAlong(points, CurrentSpeed));
            RefreshBlockedState();
        }

        private void OnPassengerMovedToWaiting(PassengerMovedToWaiting e)
        {
            if (!_passengers.TryGetValue(e.PassengerId, out var view)) return;
            var target = new[] { _layout.WaitingSlot(e.Slot) };
            _animations.Enqueue(() => view.MoveAlong(target, CurrentSpeed));
        }

        private void OnPassengerBoarded(PassengerBoardedBus e)
        {
            if (!_passengers.TryGetValue(e.PassengerId, out var view)) return;
            if (!_buses.TryGetValue(e.BusIndex, out var bus)) return;
            _animations.Enqueue(() => BoardRoutine(view, bus, e.Seat));
        }

        private IEnumerator BoardRoutine(PassengerView view, BusView bus, int seat)
        {
            yield return view.MoveAlong(new[] { _layout.BusDoor }, CurrentSpeed);
            bus.Seat(view, seat);
            _passengers.Remove(view.PassengerId);
        }

        private void OnBusDeparted(BusDeparted e)
        {
            if (!_buses.TryGetValue(e.BusIndex, out var bus)) return;
            _animations.Enqueue(() => DepartRoutine(bus));
        }

        private IEnumerator DepartRoutine(BusView bus)
        {
            yield return bus.DriveTo(_layout.BusDeparture, _config.busDriveTime / _animations.SpeedMultiplier);
            foreach (var seated in bus.TakeSeated()) _passengerPool.Release(seated);
            _buses.Remove(bus.BusIndex);
            _busPool.Release(bus);
        }

        private void OnBusArrived(BusArrived e) => _animations.Enqueue(ShiftBusLineRoutine);

        private IEnumerator ShiftBusLineRoutine()
        {
            var line = _buses.OrderBy(kv => kv.Key).Select(kv => kv.Value).ToList();
            var starts = line.Select(b => b.transform.position).ToList();
            float duration = _config.busShiftTime / _animations.SpeedMultiplier;

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                for (int i = 0; i < line.Count; i++)
                    line[i].transform.position = Vector3.Lerp(starts[i], _layout.BusQueueSlot(i), k);
                yield return null;
            }

            for (int i = 0; i < line.Count; i++) line[i].transform.position = _layout.BusQueueSlot(i);
        }
    }
}

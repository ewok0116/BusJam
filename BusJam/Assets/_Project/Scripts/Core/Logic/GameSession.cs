using System.Collections.Generic;
using BusJam.Core.Commands;
using BusJam.Core.Data;
using BusJam.Core.Events;
using BusJam.Core.Model;

namespace BusJam.Core.Logic
{
    public enum SessionResult
    {
        InProgress,
        Won,
        Failed
    }

    public enum FailReason
    {
        None,
        TimeUp,
        WaitingAreaFull
    }

    /// <summary>
    /// One play-through of a level: owns the model objects and applies the game rules.
    /// Pure C#, deterministic, no Unity dependency. Every rule resolves synchronously;
    /// the outcome is broadcast as events which the view plays back as animations.
    /// </summary>
    public sealed class GameSession
    {
        private readonly EventBus _events;
        private readonly List<GridPos> _pathBuffer = new List<GridPos>();
        private bool _muted;

        public LevelData Level { get; }
        public GridModel Grid { get; }
        public PathFinder PathFinder { get; }
        public BusQueue Buses { get; }
        public WaitingArea Waiting { get; }
        public LevelTimer Timer { get; }
        public CommandHistory History { get; } = new CommandHistory();

        /// <summary>Successful moves so far (drives move-based traits such as ice).</summary>
        public int MovesMade { get; private set; }

        public SessionResult Result { get; private set; } = SessionResult.InProgress;
        public FailReason FailReason { get; private set; } = FailReason.None;

        public GameSession(LevelData level, EventBus events, int waitingCapacity = WaitingArea.DefaultCapacity)
        {
            Level = level;
            _events = events ?? new EventBus();

            level.Normalize();
            Grid = new GridModel(level.width, level.height);
            PathFinder = new PathFinder(Grid);
            Buses = new BusQueue(level.buses ?? string.Empty);
            Waiting = new WaitingArea(waitingCapacity);
            Timer = new LevelTimer(level.timeLimit);

            int nextId = 0;
            for (int y = 0; y < level.height; y++)
            for (int x = 0; x < level.width; x++)
            {
                char c = level.GetCell(x, y);
                var pos = new GridPos(x, y);
                if (c == LevelData.ObstacleCell) Grid.SetObstacle(pos);
                else if (LevelData.IsPassenger(c))
                    Grid.PlacePassenger(pos, c, nextId++, PassengerTraits.ResolveOrNone(level.GetModifier(x, y)));
            }

            Timer.Ticked += remaining => Publish(new TimerTicked(remaining));
            Timer.Expired += OnTimeUp;
        }

        public bool IsPlaying => Result == SessionResult.InProgress;

        public void Tick(float deltaTime) => Timer.Tick(deltaTime);

        /// <summary>True if tapping this cell would do something.</summary>
        public bool CanMove(GridPos pos)
        {
            if (!IsPlaying || !Grid.InBounds(pos)) return false;
            var cell = Grid.Get(pos);
            return cell.Kind == CellKind.Passenger
                   && !cell.Trait.IsFrozen(MovesMade)
                   && PathFinder.CanExit(pos);
        }

        /// <summary>True while the passenger's colour should be hidden (secret passengers).</summary>
        public bool IsHidden(GridPos pos)
        {
            var cell = Grid.Get(pos);
            return cell.Kind == CellKind.Passenger && cell.Trait.IsHidden(Grid.HasOpenNeighbour(pos));
        }

        /// <summary>Moves left before a frozen (iced) passenger can be tapped; 0 if free.</summary>
        public int FrozenMovesLeft(GridPos pos)
        {
            var cell = Grid.Get(pos);
            return cell.Kind == CellKind.Passenger ? cell.Trait.FrozenMovesLeft(MovesMade) : 0;
        }

        /// <summary>Public entry point for player input. Goes through the command history.</summary>
        public bool TryMove(GridPos pos) => History.Execute(new MovePassengerCommand(this, pos));

        /// <summary>
        /// Rebuilds a saved state by replaying moves without publishing events.
        /// The view is built afterwards from the resulting state.
        /// </summary>
        public void Replay(IEnumerable<GridPos> moves, float remainingTime)
        {
            _muted = true;
            foreach (var move in moves)
            {
                if (!IsPlaying) break;
                TryMove(move);
            }
            _muted = false;

            Timer.SetRemaining(remainingTime);
        }

        /// <summary>
        /// True if the last move can be taken back: that passenger went to the waiting area and is still
        /// sitting there (once it boarded a bus, the bus may have left, so it cannot come back).
        /// </summary>
        public bool CanUndo
        {
            get
            {
                var last = History.Last;
                if (!IsPlaying || last == null || last.WaitingSlot < 0) return false;
                var waiting = Waiting.Get(last.WaitingSlot);
                return waiting != null && waiting.Id == last.PassengerId && Grid.Get(last.Target).Kind == CellKind.Empty;
            }
        }

        /// <summary>Puts the last moved passenger back on its cell (the Undo booster).</summary>
        public bool TryUndo()
        {
            if (!CanUndo) return false;
            var last = History.Last;

            Waiting.TakeAt(last.WaitingSlot);
            Grid.PlacePassenger(last.Target, last.Color, last.PassengerId, last.Trait);
            MovesMade--; // move-based traits (ice) count back too
            History.RemoveLast();

            PathFinder.TryGetExitPath(last.Target, _pathBuffer);
            Publish(new PassengerReturnedToGrid(last.PassengerId, last.WaitingSlot, last.Target, _pathBuffer.ToArray()));
            return true;
        }

        /// <summary>Applies the rules for one tap. Called by <see cref="MovePassengerCommand"/>.</summary>
        internal bool ApplyMove(MovePassengerCommand command)
        {
            var pos = command.Target;
            if (!CanMove(pos)) return false;

            MovesMade++;
            var cell = Grid.Get(pos);

            // Read the route before the grid changes (removing the passenger marks the BFS dirty).
            PathFinder.TryGetExitPath(pos, _pathBuffer);
            var path = _pathBuffer.ToArray();

            Grid.RemovePassenger(pos);
            Publish(new PassengerExitedGrid(cell.PassengerId, cell.Color, path));

            var passenger = new Passenger(cell.PassengerId, cell.Color, cell.Trait);
            command.PassengerId = passenger.Id;
            command.Color = passenger.Color;
            command.Trait = passenger.Trait;
            var bus = Buses.Current;

            if (bus != null && bus.Accepts(passenger))
            {
                Board(bus, passenger, -1);
            }
            else
            {
                int slot = Waiting.Place(passenger);
                command.WaitingSlot = slot;
                Publish(new PassengerMovedToWaiting(passenger.Id, slot));
            }

            ResolveFullBuses();
            CheckForEnd();
            return true;
        }

        private void Board(Bus bus, Passenger passenger, int fromSlot)
        {
            int seat = bus.Board(passenger);
            Publish(new PassengerBoardedBus(passenger.Id, bus.Index, seat, fromSlot));
        }

        /// <summary>
        /// Cascade: a full bus leaves, the next one arrives and immediately takes matching
        /// passengers from the waiting area, which may fill it again, and so on.
        /// Written as a loop (not recursion) so the order of events is explicit.
        /// </summary>
        private void ResolveFullBuses()
        {
            while (Buses.Current != null && Buses.Current.IsFull)
            {
                Publish(new BusDeparted(Buses.Current.Index));

                var next = Buses.Advance();
                if (next == null) break;

                Publish(new BusArrived(next.Index, next.Color));

                foreach (int slot in Waiting.SlotsMatching(next.Accepts))
                {
                    if (next.IsFull) break;
                    if (!next.Accepts(Waiting.Get(slot))) continue; // its seat type may have filled up meanwhile
                    Board(next, Waiting.TakeAt(slot), slot);
                }
            }
        }

        private void CheckForEnd()
        {
            if (Buses.IsFinished) End(SessionResult.Won, FailReason.None);
            else if (Waiting.IsFull) End(SessionResult.Failed, FailReason.WaitingAreaFull);
        }

        private void OnTimeUp()
        {
            if (IsPlaying) End(SessionResult.Failed, FailReason.TimeUp);
        }

        private void End(SessionResult result, FailReason reason)
        {
            if (!IsPlaying) return;

            Result = result;
            FailReason = reason;
            Timer.Stop();
            Publish(new LevelEnded(result, reason));
        }

        private void Publish<T>(T evt)
        {
            if (!_muted) _events.Publish(evt);
        }
    }
}

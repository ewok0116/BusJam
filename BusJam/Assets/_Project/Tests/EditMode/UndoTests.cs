using BusJam.Core.Data;
using BusJam.Core.Events;
using BusJam.Core.Logic;
using BusJam.Core.Model;
using NUnit.Framework;

namespace BusJam.Tests
{
    public class UndoTests
    {
        private static LevelData Level(string buses, params string[] rows) => new LevelData
        {
            width = rows[0].Length, height = rows.Length, timeLimit = 60, rows = rows, buses = buses
        };

        [Test]
        public void Undo_PutsWaitingPassengerBackOnItsCell()
        {
            var events = new EventBus();
            PassengerReturnedToGrid? returned = null;
            events.Subscribe<PassengerReturnedToGrid>(e => returned = e);
            var session = new GameSession(Level("RB", "BRRR..", "BB...."), events);

            session.TryMove(new GridPos(0, 0)); // blue -> waiting (red bus at the stop)
            Assert.IsTrue(session.CanUndo);
            Assert.IsTrue(session.TryUndo());

            Assert.AreEqual(0, session.Waiting.Count);
            Assert.AreEqual(CellKind.Passenger, session.Grid.Get(new GridPos(0, 0)).Kind);
            Assert.AreEqual(0, session.History.Count);
            Assert.AreEqual(0, session.MovesMade);
            Assert.IsTrue(returned.HasValue);
            Assert.AreEqual(new GridPos(0, 0), returned.Value.Cell);
            Assert.IsFalse(session.CanUndo, "Nothing left to undo.");
        }

        [Test]
        public void Undo_NotPossibleAfterBoardingABus()
        {
            var session = new GameSession(Level("R", "RRR"), new EventBus());
            session.TryMove(new GridPos(0, 0));
            Assert.IsFalse(session.CanUndo);
            Assert.IsFalse(session.TryUndo());
        }

        [Test]
        public void Undo_NotPossibleOnceTheWaitingPassengerBoarded()
        {
            // Blue waits, then the red bus fills and the blue bus takes it from the waiting area.
            var session = new GameSession(Level("RB", "BRRR..", "BB...."), new EventBus());
            session.TryMove(new GridPos(0, 0));
            session.TryMove(new GridPos(1, 0));
            session.TryMove(new GridPos(2, 0));
            session.TryMove(new GridPos(3, 0)); // red bus leaves, blue bus boards the waiting blue
            Assert.AreEqual(0, session.Waiting.Count);
            Assert.IsFalse(session.CanUndo);
        }

        [Test]
        public void SavedReplay_MatchesBoardAfterUndo()
        {
            var level = Level("RB", "BRRR..", "BB....");
            var session = new GameSession(level, new EventBus());
            session.TryMove(new GridPos(0, 0));
            session.TryUndo();
            session.TryMove(new GridPos(1, 0));

            var copy = new GameSession(level.Clone(), new EventBus());
            copy.Replay(session.History.GetMoves(), 60);
            Assert.AreEqual(session.Waiting.Count, copy.Waiting.Count);
            Assert.AreEqual(session.Buses.Current.Occupied, copy.Buses.Current.Occupied);
            Assert.AreEqual(session.Grid.PassengerCount, copy.Grid.PassengerCount);
        }
    }
}

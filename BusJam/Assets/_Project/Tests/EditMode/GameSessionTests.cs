using System.Collections.Generic;
using BusJam.Core.Data;
using BusJam.Core.Events;
using BusJam.Core.Logic;
using BusJam.Core.Model;
using NUnit.Framework;

namespace BusJam.Tests
{
    public class GameSessionTests
    {
        private static LevelData Level(string buses, float time, params string[] rows)
        {
            return new LevelData
            {
                width = rows[0].Length,
                height = rows.Length,
                timeLimit = time,
                rows = rows,
                buses = buses
            };
        }

        [Test]
        public void MatchingPassenger_BoardsCurrentBus()
        {
            var session = new GameSession(Level("R", 60, "RRR"), new EventBus());
            Assert.IsTrue(session.TryMove(new GridPos(0, 0)));
            Assert.AreEqual(1, session.Buses.Current.Occupied);
            Assert.AreEqual(0, session.Waiting.Count);
        }

        [Test]
        public void MismatchingPassenger_GoesToWaitingArea()
        {
            var session = new GameSession(Level("RB", 60, "BRRR..", "BB...."), new EventBus());
            Assert.IsTrue(session.TryMove(new GridPos(0, 0)));
            Assert.AreEqual(1, session.Waiting.Count);
            Assert.AreEqual(0, session.Buses.Current.Occupied);
        }

        [Test]
        public void BlockedPassenger_CannotMove()
        {
            var session = new GameSession(Level("RR", 60, "RRR", "RRR"), new EventBus());
            var center = new GridPos(1, 1);

            Assert.IsFalse(session.CanMove(center));
            Assert.IsFalse(session.TryMove(center));

            session.TryMove(new GridPos(1, 0)); // opens the way
            Assert.IsTrue(session.CanMove(center));
        }

        [Test]
        public void FullBus_Departs_AndNextBusTakesWaitingPassengers()
        {
            // Bus order R then B. Tap B first (waits), then fill R; B must auto-board on arrival.
            var bus = new EventBus();
            var departed = new List<int>();
            var boardedFromWaiting = 0;
            bus.Subscribe<BusDeparted>(e => departed.Add(e.BusIndex));
            bus.Subscribe<PassengerBoardedBus>(e => { if (e.FromWaitingSlot >= 0) boardedFromWaiting++; });

            var session = new GameSession(Level("RB", 60, "BRRRBB"), bus);
            session.TryMove(new GridPos(0, 0)); // B -> waiting
            session.TryMove(new GridPos(1, 0));
            session.TryMove(new GridPos(2, 0));
            session.TryMove(new GridPos(3, 0)); // R bus full -> departs, B bus arrives

            CollectionAssert.AreEqual(new[] { 0 }, departed);
            Assert.AreEqual(1, boardedFromWaiting);
            Assert.AreEqual('B', session.Buses.Current.Color);
            Assert.AreEqual(1, session.Buses.Current.Occupied);
            Assert.AreEqual(0, session.Waiting.Count);
        }

        [Test]
        public void AllBusesFilled_Wins()
        {
            var session = new GameSession(Level("R", 60, "RRR"), new EventBus());
            session.TryMove(new GridPos(0, 0));
            session.TryMove(new GridPos(1, 0));
            session.TryMove(new GridPos(2, 0));
            Assert.AreEqual(SessionResult.Won, session.Result);
        }

        [Test]
        public void WaitingAreaFull_Fails()
        {
            var session = new GameSession(Level("RB", 60, "BBBGGGRRR", ".........") , new EventBus(), waitingCapacity: 3);
            // 'G' has no bus in this test level, only used to fill the waiting area.
            session.TryMove(new GridPos(0, 0));
            session.TryMove(new GridPos(1, 0));
            session.TryMove(new GridPos(3, 0));
            Assert.AreEqual(SessionResult.Failed, session.Result);
            Assert.AreEqual(FailReason.WaitingAreaFull, session.FailReason);
        }

        [Test]
        public void TimerExpiry_Fails()
        {
            var session = new GameSession(Level("R", 5, "RRR"), new EventBus());
            session.Timer.Start();
            session.Tick(2f);
            Assert.AreEqual(SessionResult.InProgress, session.Result);
            session.Tick(3.5f);
            Assert.AreEqual(SessionResult.Failed, session.Result);
            Assert.AreEqual(FailReason.TimeUp, session.FailReason);
        }

        [Test]
        public void Replay_RebuildsSameState_WithoutPublishingEvents()
        {
            var level = Level("RB", 60, "BRRRBB");
            var original = new GameSession(level.Clone(), new EventBus());
            original.TryMove(new GridPos(0, 0));
            original.TryMove(new GridPos(1, 0));
            original.TryMove(new GridPos(2, 0));

            var bus = new EventBus();
            int published = 0;
            bus.Subscribe<PassengerExitedGrid>(_ => published++);

            var restored = new GameSession(level.Clone(), bus);
            restored.Replay(original.History.GetMoves(), 42f);

            Assert.AreEqual(0, published);
            Assert.AreEqual(original.Waiting.Count, restored.Waiting.Count);
            Assert.AreEqual(original.Buses.Current.Occupied, restored.Buses.Current.Occupied);
            Assert.AreEqual(original.Grid.PassengerCount, restored.Grid.PassengerCount);
            Assert.AreEqual(42f, restored.Timer.Remaining, 0.001f);
        }
    }
}

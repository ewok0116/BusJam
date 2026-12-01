using BusJam.Core.Data;
using BusJam.Core.Events;
using BusJam.Core.Logic;
using BusJam.Core.Model;
using NUnit.Framework;

namespace BusJam.Tests
{
    public class TraitTests
    {
        private static LevelData Level(string buses, string[] rows, string[] modifiers, float time = 60f)
        {
            return new LevelData
            {
                width = rows[0].Length,
                height = rows.Length,
                timeLimit = time,
                rows = rows,
                modifiers = modifiers,
                buses = buses
            };
        }

        [Test]
        public void ReservedPassenger_BoardsOnlyReservedBus()
        {
            // Bus order: regular red, then reserved red. The one "R" passenger must wait for the second bus.
            var session = new GameSession(Level("Rr", new[] { "RRRRRR" }, new[] { "R....." }), new EventBus());

            Assert.IsTrue(session.TryMove(new GridPos(0, 0)));            // "R" -> cannot ride the regular bus
            Assert.AreEqual(1, session.Waiting.Count);
            Assert.AreEqual(0, session.Buses.Current.Occupied);

            session.TryMove(new GridPos(1, 0));
            session.TryMove(new GridPos(2, 0));
            session.TryMove(new GridPos(3, 0));                            // regular bus full -> reserved bus arrives
            Assert.IsTrue(session.Buses.Current.Kind is ReservedBus);
            Assert.AreEqual(1, session.Buses.Current.Seats.Kept, "Waiting R passenger takes the kept seat on arrival.");
            Assert.AreEqual(0, session.Waiting.Count);

            session.TryMove(new GridPos(4, 0));                            // regular passengers fill the other two seats
            session.TryMove(new GridPos(5, 0));
            Assert.AreEqual(SessionResult.Won, session.Result);
        }

        [Test]
        public void ReservedBus_KeepsOneSeatForTheReservedPassenger()
        {
            // Reserved red first: two regular reds board, the third must wait because the last seat is kept.
            var session = new GameSession(Level("rR", new[] { "RRRRRR" }, new[] { "R....." }), new EventBus());

            session.TryMove(new GridPos(1, 0));
            session.TryMove(new GridPos(2, 0));
            Assert.AreEqual(2, session.Buses.Current.Seats.Regular);

            session.TryMove(new GridPos(3, 0));
            Assert.AreEqual(2, session.Buses.Current.Occupied, "The kept seat is not given to a regular passenger.");
            Assert.AreEqual(1, session.Waiting.Count);

            session.TryMove(new GridPos(0, 0));                            // "R" takes its seat -> bus leaves
            Assert.IsFalse(session.Buses.Current.Kind is ReservedBus);
            Assert.AreEqual(1, session.Buses.Current.Occupied, "Waiting regular passenger boards the next bus.");
        }

        [Test]
        public void ReservedBusKind_OwnsTheSeatingRule()
        {
            var kind = BusKinds.Resolve(BusTags.Reserved);
            var seats = new BusSeats();

            Assert.IsTrue(kind.CanSeat(seats, BusTags.Regular));
            Assert.IsTrue(kind.CanSeat(seats, BusTags.Reserved));

            seats = kind.Seat(seats, BusTags.Reserved);
            Assert.IsFalse(kind.CanSeat(seats, BusTags.Reserved), "Only one kept seat.");

            seats = kind.Seat(kind.Seat(seats, BusTags.Regular), BusTags.Regular);
            Assert.IsTrue(seats.IsFull);
            Assert.IsFalse(RegularBus.Instance.CanSeat(new BusSeats(), BusTags.Reserved), "Regular buses keep no seats.");
        }

        [Test]
        public void IcedPassenger_CannotMoveUntilEnoughMoves()
        {
            var session = new GameSession(Level("RR", new[] { "RRRRRR" }, new[] { "2....." }), new EventBus());
            var iced = new GridPos(0, 0);

            Assert.IsFalse(session.CanMove(iced));
            Assert.AreEqual(2, session.FrozenMovesLeft(iced));

            session.TryMove(new GridPos(1, 0));
            Assert.AreEqual(1, session.FrozenMovesLeft(iced));
            Assert.IsFalse(session.TryMove(iced));

            session.TryMove(new GridPos(2, 0));
            Assert.AreEqual(0, session.FrozenMovesLeft(iced));
            Assert.IsTrue(session.TryMove(iced));
        }

        [Test]
        public void SecretPassenger_RevealedWhenNeighbourClears()
        {
            var session = new GameSession(Level("RR", new[] { "RRR", "RRR" }, new[] { "...", ".?." }), new EventBus());
            var secret = new GridPos(1, 1);

            Assert.IsTrue(session.IsHidden(secret));
            session.TryMove(new GridPos(1, 0));                            // clears the cell above it
            Assert.IsFalse(session.IsHidden(secret));
        }

        [Test]
        public void Validator_CountsReservedSeparately()
        {
            var ok = Level("Rr", new[] { "RRRRRR" }, new[] { "R....." });
            Assert.IsTrue(LevelValidator.Validate(ok).IsValid);

            var noReservedBus = Level("RR", new[] { "RRRRRR" }, new[] { "R....." });
            Assert.IsFalse(LevelValidator.Validate(noReservedBus).IsValid, "An R passenger needs a reserved bus.");

            var tooManyReserved = Level("Rr", new[] { "RRRRRR" }, new[] { "...RRR" });
            Assert.IsFalse(LevelValidator.Validate(tooManyReserved).IsValid, "A reserved bus keeps one seat, not three.");
        }

        [Test]
        public void Validator_RejectsUnknownModifier()
        {
            var level = Level("R", new[] { "RRR" }, new[] { "X.." });
            Assert.IsFalse(LevelValidator.Validate(level).IsValid);
        }

        [Test]
        public void Solver_SolutionWithTraitsWinsInGameSession()
        {
            // 6 blue, 6 red (one of them "R") -> buses B, r, B, R. One secret, one iced (3 moves).
            var level = Level("BrBR",
                new[] { "RBRB", "BRBR", "RBRB" },
                new[] { "R...", "?.3.", "...." });

            Assert.IsTrue(LevelValidator.Validate(level).IsValid);
            var solution = LevelSolver.Solve(level);
            Assert.IsTrue(solution.Solvable);

            var session = new GameSession(level.Clone(), new EventBus());
            foreach (var move in solution.Moves) Assert.IsTrue(session.TryMove(move));
            Assert.AreEqual(SessionResult.Won, session.Result);
        }

        [Test]
        public void OldLevelsWithoutModifiers_StillWork()
        {
            var level = new LevelData { width = 3, height = 1, rows = new[] { "RRR" }, buses = "R", timeLimit = 30 };
            Assert.IsTrue(LevelValidator.Validate(level).IsValid);
            var session = new GameSession(level, new EventBus());
            session.TryMove(new GridPos(0, 0));
            session.TryMove(new GridPos(1, 0));
            session.TryMove(new GridPos(2, 0));
            Assert.AreEqual(SessionResult.Won, session.Result);
        }
    }
}

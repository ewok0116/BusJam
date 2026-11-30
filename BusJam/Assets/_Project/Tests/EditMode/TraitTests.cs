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
            // Bus order: regular red, then reserved red. The reserved passenger must wait for the second bus.
            var session = new GameSession(Level("Rr", new[] { "RRRRRR" }, new[] { "R..RR." }), new EventBus());

            Assert.IsTrue(session.TryMove(new GridPos(0, 0)));            // reserved -> cannot ride regular bus
            Assert.AreEqual(1, session.Waiting.Count);
            Assert.AreEqual(0, session.Buses.Current.Occupied);

            session.TryMove(new GridPos(1, 0));
            session.TryMove(new GridPos(2, 0));
            session.TryMove(new GridPos(5, 0));                            // regular bus full -> reserved bus arrives
            Assert.IsTrue(session.Buses.Current.IsReserved);
            Assert.AreEqual(1, session.Buses.Current.Occupied, "Waiting reserved passenger boards on arrival.");
            Assert.AreEqual(0, session.Waiting.Count);
        }

        [Test]
        public void RegularPassenger_DoesNotBoardReservedBus()
        {
            var session = new GameSession(Level("rR", new[] { "RRRRRR" }, new[] { "...RRR" }), new EventBus());
            session.TryMove(new GridPos(0, 0));
            Assert.AreEqual(0, session.Buses.Current.Occupied);
            Assert.AreEqual(1, session.Waiting.Count);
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
            var ok = Level("Rr", new[] { "RRRRRR" }, new[] { "...RRR" });
            Assert.IsTrue(LevelValidator.Validate(ok).IsValid);

            var wrong = Level("RR", new[] { "RRRRRR" }, new[] { "...RRR" });
            Assert.IsFalse(LevelValidator.Validate(wrong).IsValid, "Reserved passengers need a reserved bus.");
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
            // 6 blue, 3 regular red, 3 reserved red -> buses B, r, B, R. One secret, one iced (3 moves).
            var level = Level("BrBR",
                new[] { "RBRB", "BRBR", "RBRB" },
                new[] { "R...", "?.3R", "..R." });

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

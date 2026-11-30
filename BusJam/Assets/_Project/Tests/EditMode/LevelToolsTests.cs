using BusJam.Core.Data;
using BusJam.Core.Events;
using BusJam.Core.Logic;
using NUnit.Framework;

namespace BusJam.Tests
{
    public class LevelToolsTests
    {
        [Test]
        public void Validator_RejectsWrongPassengerCount()
        {
            var level = new LevelData { width = 3, height = 1, rows = new[] { "RR." }, buses = "R", timeLimit = 30 };
            Assert.IsFalse(LevelValidator.Validate(level).IsValid);
        }

        [Test]
        public void Validator_RejectsWalledInPassenger()
        {
            var level = new LevelData
            {
                width = 3, height = 3, timeLimit = 30, buses = "R",
                rows = new[] { "RR.", "###", ".R." }
            };
            Assert.IsFalse(LevelValidator.Validate(level).IsValid);
        }

        [Test]
        public void Validator_AcceptsValidLevel()
        {
            var level = new LevelData { width = 3, height = 1, rows = new[] { "RRR" }, buses = "R", timeLimit = 30 };
            Assert.IsTrue(LevelValidator.Validate(level).IsValid);
        }

        [Test]
        public void Solver_SolutionActuallyWinsInGameSession()
        {
            var level = new LevelData
            {
                width = 4, height = 3, timeLimit = 60, buses = "BRB",
                rows = new[] { "RBRB", "BRBB", "B..." }
            };

            var solution = LevelSolver.Solve(level);
            Assert.IsTrue(solution.Solvable);

            var session = new GameSession(level.Clone(), new EventBus());
            foreach (var move in solution.Moves) Assert.IsTrue(session.TryMove(move));
            Assert.AreEqual(SessionResult.Won, session.Result);
        }

        [Test]
        public void Generator_ProducesValidSolvableLevel()
        {
            var level = LevelGenerator.Generate(new LevelGenerator.Settings { Width = 5, Height = 5, Seed = 3 });
            Assert.IsNotNull(level);
            Assert.IsTrue(LevelValidator.Validate(level).IsValid);
            Assert.IsTrue(LevelSolver.Solve(level).Solvable);
        }
    }
}

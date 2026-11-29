using System.Collections.Generic;
using BusJam.Core.Logic;
using BusJam.Core.Model;
using NUnit.Framework;

namespace BusJam.Tests
{
    public class PathFinderTests
    {
        // Helper: rows[0] is the exit row. '.' empty, '#' obstacle, letter = passenger.
        private static GridModel Build(params string[] rows)
        {
            var grid = new GridModel(rows[0].Length, rows.Length);
            int id = 0;
            for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
            {
                char c = rows[y][x];
                if (c == '#') grid.SetObstacle(new GridPos(x, y));
                else if (c != '.') grid.PlacePassenger(new GridPos(x, y), c, id++);
            }
            return grid;
        }

        [Test]
        public void TopRowPassenger_CanAlwaysExit()
        {
            var grid = Build("RRR", "RRR");
            var finder = new PathFinder(grid);
            Assert.IsTrue(finder.CanExit(new GridPos(1, 0)));
        }

        [Test]
        public void SurroundedPassenger_CannotExit()
        {
            var grid = Build("RRR", "RRR", "...");
            var finder = new PathFinder(grid);
            Assert.IsFalse(finder.CanExit(new GridPos(1, 1)));
        }

        [Test]
        public void PassengerNextToOpenCorridor_CanExit()
        {
            var grid = Build(
                "R.R",
                "RBR",
                "RRR");
            var finder = new PathFinder(grid);
            Assert.IsTrue(finder.CanExit(new GridPos(1, 1)));
            Assert.IsFalse(finder.CanExit(new GridPos(1, 2)));
        }

        [Test]
        public void ExitPath_IsShortestAndEndsOnTopRow()
        {
            var grid = Build(
                "...",
                "#.#",
                "#.#",
                "#B#");
            var finder = new PathFinder(grid);
            var path = new List<GridPos>();

            Assert.IsTrue(finder.TryGetExitPath(new GridPos(1, 3), path));
            Assert.AreEqual(4, path.Count);
            Assert.AreEqual(new GridPos(1, 3), path[0]);
            Assert.AreEqual(0, path[path.Count - 1].Y);
        }

        [Test]
        public void DirtyFlag_RecalculatesOnlyWhenGridChanges()
        {
            var grid = Build("R.R", "RBR", "RRR");
            var finder = new PathFinder(grid);

            finder.CanExit(new GridPos(1, 1));
            finder.CanExit(new GridPos(0, 1));
            finder.CanExit(new GridPos(2, 2));
            Assert.AreEqual(1, finder.RecalculationCount, "Queries without changes must reuse the table.");

            grid.RemovePassenger(new GridPos(1, 1));
            Assert.IsTrue(finder.CanExit(new GridPos(1, 2)));
            Assert.AreEqual(2, finder.RecalculationCount);
        }
    }
}

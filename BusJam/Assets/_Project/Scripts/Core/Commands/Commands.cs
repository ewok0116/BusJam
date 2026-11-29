using System.Collections.Generic;
using BusJam.Core.Logic;
using BusJam.Core.Model;

namespace BusJam.Core.Commands
{
    /// <summary>Command pattern: a player action reified as an object.</summary>
    public interface ICommand
    {
        bool Execute();
    }

    /// <summary>"Tap the passenger at this cell."</summary>
    public sealed class MovePassengerCommand : ICommand
    {
        private readonly GameSession _session;

        public GridPos Target { get; }

        public MovePassengerCommand(GameSession session, GridPos target)
        {
            _session = session;
            Target = target;
        }

        public bool Execute() => _session.ApplyMove(Target);
    }

    /// <summary>
    /// Keeps every successfully executed move. Because the game logic is deterministic,
    /// replaying this list on a fresh session rebuilds the exact same state, which is
    /// how "continue where you left off" works without serializing the whole board.
    /// </summary>
    public sealed class CommandHistory
    {
        private readonly List<MovePassengerCommand> _executed = new List<MovePassengerCommand>();

        public int Count => _executed.Count;

        public bool Execute(MovePassengerCommand command)
        {
            if (!command.Execute()) return false;

            _executed.Add(command);
            return true;
        }

        public List<GridPos> GetMoves()
        {
            var moves = new List<GridPos>(_executed.Count);
            foreach (var command in _executed) moves.Add(command.Target);
            return moves;
        }
    }
}

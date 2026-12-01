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

    /// <summary>"Tap the passenger at this cell." Remembers enough to be undone.</summary>
    public sealed class MovePassengerCommand : ICommand
    {
        private readonly GameSession _session;

        public GridPos Target { get; }

        /// <summary>Who moved, and the waiting slot it went to (-1 if it boarded a bus). Set by the session.</summary>
        public int PassengerId { get; internal set; } = -1;
        public char Color { get; internal set; }
        public IPassengerTrait Trait { get; internal set; }
        public int WaitingSlot { get; internal set; } = -1;

        public MovePassengerCommand(GameSession session, GridPos target)
        {
            _session = session;
            Target = target;
        }

        public bool Execute() => _session.ApplyMove(this);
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

        public MovePassengerCommand Last => _executed.Count > 0 ? _executed[_executed.Count - 1] : null;

        /// <summary>Forgets the last move (after it was undone), so a saved replay matches the board.</summary>
        public void RemoveLast()
        {
            if (_executed.Count > 0) _executed.RemoveAt(_executed.Count - 1);
        }

        public List<GridPos> GetMoves()
        {
            var moves = new List<GridPos>(_executed.Count);
            foreach (var command in _executed) moves.Add(command.Target);
            return moves;
        }
    }
}

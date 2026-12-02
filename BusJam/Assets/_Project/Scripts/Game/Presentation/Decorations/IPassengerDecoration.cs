using UnityEngine;

namespace BusJam.Game.Presentation.Decorations
{
    /// <summary>What the rules say about a passenger, as far as its looks are concerned.</summary>
    public readonly struct PassengerVisualState
    {
        public readonly bool Hidden;
        public readonly int FrozenMovesLeft;
        public readonly bool Blocked;

        public PassengerVisualState(bool hidden, int frozenMovesLeft, bool blocked)
        {
            Hidden = hidden;
            FrozenMovesLeft = frozenMovesLeft;
            Blocked = blocked;
        }

        public bool Frozen => FrozenMovesLeft > 0;
    }

    /// <summary>
    /// A trait look that reacts to the passenger's state (ice block, ...). Put the script on a prefab and
    /// assign that prefab to the trait's code in GameConfig > Passenger Markers. It is spawned only on
    /// passengers with that trait and gets every state change, so a new one needs no change in
    /// PassengerView (same idea as IBooster / BoosterRegistry).
    /// </summary>
    public interface IPassengerDecoration
    {
        /// <summary>Called when spawned. <paramref name="bodyLocal"/> = body bounds in <paramref name="passenger"/>'s local space.</summary>
        void Init(Transform passenger, Bounds bodyLocal);

        /// <summary>Passenger was set up again (new level / reused): clear without animation.</summary>
        void ResetVisual();

        /// <summary>Rules changed (after every move, undo, ...).</summary>
        void Apply(in PassengerVisualState state);

        /// <summary>Body colour for this state; return <paramref name="color"/> unchanged to leave it alone.</summary>
        Color TintBody(in PassengerVisualState state, Color color);

        /// <summary>True when this decoration already shows the frozen state, so the moves-left number is not needed.</summary>
        bool ShowsFrozenState { get; }
    }
}

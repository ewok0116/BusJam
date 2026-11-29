using System.Collections.Generic;
using BusJam.Core.Model;

namespace BusJam.Core.Logic
{
    // Gameplay events published by GameSession. Logic resolves instantly; the presentation
    // layer pushes these into an animation queue and plays them back in order.

    public readonly struct PassengerExitedGrid
    {
        public readonly int PassengerId;
        public readonly char Color;
        public readonly IReadOnlyList<GridPos> Path;

        public PassengerExitedGrid(int passengerId, char color, IReadOnlyList<GridPos> path)
        {
            PassengerId = passengerId;
            Color = color;
            Path = path;
        }
    }

    public readonly struct PassengerMovedToWaiting
    {
        public readonly int PassengerId;
        public readonly int Slot;

        public PassengerMovedToWaiting(int passengerId, int slot)
        {
            PassengerId = passengerId;
            Slot = slot;
        }
    }

    public readonly struct PassengerBoardedBus
    {
        public readonly int PassengerId;
        public readonly int BusIndex;
        public readonly int Seat;

        /// <summary>-1 when the passenger came straight from the grid.</summary>
        public readonly int FromWaitingSlot;

        public PassengerBoardedBus(int passengerId, int busIndex, int seat, int fromWaitingSlot)
        {
            PassengerId = passengerId;
            BusIndex = busIndex;
            Seat = seat;
            FromWaitingSlot = fromWaitingSlot;
        }
    }

    public readonly struct BusDeparted
    {
        public readonly int BusIndex;
        public BusDeparted(int busIndex) => BusIndex = busIndex;
    }

    public readonly struct BusArrived
    {
        public readonly int BusIndex;
        public readonly char Color;

        public BusArrived(int busIndex, char color)
        {
            BusIndex = busIndex;
            Color = color;
        }
    }

    public readonly struct TimerTicked
    {
        public readonly float Remaining;
        public TimerTicked(float remaining) => Remaining = remaining;
    }

    public readonly struct LevelEnded
    {
        public readonly SessionResult Result;
        public readonly FailReason Reason;

        public LevelEnded(SessionResult result, FailReason reason)
        {
            Result = result;
            Reason = reason;
        }
    }
}

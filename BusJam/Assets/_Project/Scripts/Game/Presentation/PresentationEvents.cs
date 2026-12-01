namespace BusJam.Game.Presentation
{
    // Events published by the presentation layer when something is actually SEEN on screen.
    // GameSession's events (BusDeparted, ...) fire the moment a rule resolves, before the animation plays;
    // these fire in sync with the animation, so sounds and effects line up with what the player sees.

    /// <summary>The player tapped a passenger that cannot move.</summary>
    public readonly struct PassengerTapRejected { }

    /// <summary>A passenger sat down in a bus.</summary>
    public readonly struct PassengerSeated
    {
        public readonly int BusIndex;
        public readonly int Seat;
        public PassengerSeated(int busIndex, int seat) { BusIndex = busIndex; Seat = seat; }
    }

    /// <summary>A full bus starts driving away.</summary>
    public readonly struct BusDriveOffStarted
    {
        public readonly int BusIndex;
        public BusDriveOffStarted(int busIndex) => BusIndex = busIndex;
    }

    /// <summary>The next bus has pulled in at the stop.</summary>
    public readonly struct BusPulledIn
    {
        public readonly int BusIndex;
        public BusPulledIn(int busIndex) => BusIndex = busIndex;
    }

    /// <summary>The end screen appeared.</summary>
    public readonly struct LevelResultShown
    {
        public readonly bool Won;
        public LevelResultShown(bool won) => Won = won;
    }
}

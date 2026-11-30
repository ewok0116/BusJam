namespace BusJam.Core.Model
{
    /// <summary>A passenger that has left the grid (in the waiting area or on a bus).</summary>
    public sealed class Passenger
    {
        public int Id { get; }
        public char Color { get; }
        public IPassengerTrait Trait { get; }

        public Passenger(int id, char color, IPassengerTrait trait = null)
        {
            Id = id;
            Color = color;
            Trait = trait ?? NoTrait.Instance;
        }
    }
}

using System.Collections.Generic;

namespace BusJam.Core.Model
{
    /// <summary>Seats taken on one bus, split by who took them.</summary>
    public struct BusSeats
    {
        /// <summary>Seats taken by regular passengers.</summary>
        public int Regular;

        /// <summary>Seats taken by passengers with the bus's tag (e.g. "R" on a reserved bus).</summary>
        public int Kept;

        public int Taken => Regular + Kept;
        public bool IsFull => Taken >= Bus.Capacity;
    }

    /// <summary>
    /// A kind of bus and its seating rule (Strategy pattern, the bus-side twin of <see cref="IPassengerTrait"/>).
    /// GameSession, the level validator, the solver and the level editor all ask the kind, so a bus rule
    /// lives in exactly one class: changing how reserved buses work means editing <see cref="ReservedBus"/> only.
    /// </summary>
    public interface IBusKind
    {
        /// <summary><see cref="BusTags.Regular"/> or the tag passengers ask for (e.g. <see cref="BusTags.Reserved"/>).</summary>
        char Tag { get; }

        string DisplayName { get; }

        /// <summary>
        /// Seats kept for passengers with this bus's tag; the rest are for regular passengers.
        /// The validator and the editor use it too: a level needs exactly this many tagged passengers per bus.
        /// </summary>
        int KeptSeats { get; }

        /// <summary>Can a passenger asking for <paramref name="passengerTag"/> sit down now? (Colour is checked by the bus.)</summary>
        bool CanSeat(BusSeats seats, char passengerTag);

        /// <summary>Seats after that passenger sat down. Call only when <see cref="CanSeat"/> is true.</summary>
        BusSeats Seat(BusSeats seats, char passengerTag);
    }

    /// <summary>
    /// Default rule: <see cref="KeptSeats"/> seats are only for passengers with the bus's tag, the others only
    /// for regular passengers. Kinds override <see cref="KeptSeats"/> or the methods to change the rule.
    /// </summary>
    public abstract class BusKind : IBusKind
    {
        public abstract char Tag { get; }
        public abstract string DisplayName { get; }
        public virtual int KeptSeats => 0;

        public virtual bool CanSeat(BusSeats seats, char passengerTag)
        {
            if (seats.IsFull) return false;
            if (passengerTag == BusTags.Regular) return seats.Regular < Bus.Capacity - KeptSeats;
            return passengerTag == Tag && seats.Kept < KeptSeats;
        }

        public virtual BusSeats Seat(BusSeats seats, char passengerTag)
        {
            if (passengerTag == BusTags.Regular) seats.Regular++;
            else seats.Kept++;
            return seats;
        }
    }

    /// <summary>Normal bus: three seats for regular passengers of its colour.</summary>
    public sealed class RegularBus : BusKind
    {
        public static readonly RegularBus Instance = new RegularBus();
        public override char Tag => BusTags.Regular;
        public override string DisplayName => "Regular";
    }

    /// <summary>Reserved bus ("R"): keeps one seat for one "R" passenger; the other two are for regular passengers.</summary>
    public sealed class ReservedBus : BusKind
    {
        public override char Tag => BusTags.Reserved;
        public override string DisplayName => "Reserved";
        public override int KeptSeats => 1;
    }

    /// <summary>Registry of bus kinds by tag. Extension point: <see cref="Register"/> a new kind.</summary>
    public static class BusKinds
    {
        private static readonly Dictionary<char, IBusKind> Registry = new Dictionary<char, IBusKind>();

        static BusKinds()
        {
            Register(RegularBus.Instance);
            Register(new ReservedBus());
        }

        public static void Register(IBusKind kind) => Registry[kind.Tag] = kind;

        public static IBusKind Resolve(char tag) => Registry.TryGetValue(tag, out var kind) ? kind : RegularBus.Instance;

        /// <summary>Kind and colour for a bus character from a level file.</summary>
        public static IBusKind FromCode(char busCode, out char color)
        {
            BusTags.Parse(busCode, out color, out char tag);
            return Resolve(tag);
        }
    }

    /// <summary>
    /// How bus tags are written in level files: one character per bus, upper case = regular bus of that
    /// colour, lower case = reserved bus of that colour (e.g. "RbG": red, reserved blue, green).
    /// </summary>
    public static class BusTags
    {
        public const char Regular = '\0';
        public const char Reserved = 'R';

        public static void Parse(char busCode, out char color, out char tag)
        {
            if (char.IsLower(busCode))
            {
                color = char.ToUpperInvariant(busCode);
                tag = Reserved;
            }
            else
            {
                color = busCode;
                tag = Regular;
            }
        }

        public static char Encode(char color, char tag) => tag == Reserved ? char.ToLowerInvariant(color) : color;

        public static string Describe(char busCode)
        {
            Parse(busCode, out char color, out char tag);
            return tag == Regular ? color.ToString() : $"{BusKinds.Resolve(tag).DisplayName.ToLowerInvariant()} {color}";
        }
    }
}

using System;
using System.Collections.Generic;

namespace BusJam.Core.Model
{
    /// <summary>
    /// A special passenger behaviour (Strategy pattern). The rules in GameSession, the level
    /// validator and the solver only ask the trait questions, so adding a new mechanic means
    /// adding a new class here and registering it, not editing the rules everywhere.
    /// </summary>
    public interface IPassengerTrait
    {
        /// <summary>Character used in the level file's "modifiers" layer.</summary>
        char Code { get; }

        string DisplayName { get; }

        /// <summary>True while the player may not tap this passenger (e.g. still frozen in ice).</summary>
        bool IsFrozen(int movesMade);

        /// <summary>Moves still needed before the passenger can be tapped (for display). 0 = free.</summary>
        int FrozenMovesLeft(int movesMade);

        /// <summary>True while the passenger's colour is hidden from the player.</summary>
        bool IsHidden(bool hasOpenNeighbour);

        /// <summary>Tag the bus must carry for this passenger to board. <see cref="BusTags.Regular"/> for normal buses.</summary>
        char BusTag { get; }
    }

    /// <summary>Base class with "no special behaviour" defaults; traits override only what they change.</summary>
    public abstract class PassengerTrait : IPassengerTrait
    {
        public abstract char Code { get; }
        public abstract string DisplayName { get; }
        public virtual bool IsFrozen(int movesMade) => false;
        public virtual int FrozenMovesLeft(int movesMade) => 0;
        public virtual bool IsHidden(bool hasOpenNeighbour) => false;
        public virtual char BusTag => BusTags.Regular;
    }

    /// <summary>A regular passenger.</summary>
    public sealed class NoTrait : PassengerTrait
    {
        public static readonly NoTrait Instance = new NoTrait();
        public override char Code => PassengerTraits.None;
        public override string DisplayName => "Regular";
    }

    /// <summary>Secret passenger: colour stays hidden until a neighbouring cell is cleared.</summary>
    public sealed class SecretTrait : PassengerTrait
    {
        public override char Code => '?';
        public override string DisplayName => "Secret";
        public override bool IsHidden(bool hasOpenNeighbour) => !hasOpenNeighbour;
    }

    /// <summary>Reserved passenger: boards only buses flagged as reserved ("R").</summary>
    public sealed class ReservedTrait : PassengerTrait
    {
        public override char Code => 'R';
        public override string DisplayName => "Reserved";
        public override char BusTag => BusTags.Reserved;
    }

    /// <summary>Iced passenger: cannot be tapped until the player has made N moves.</summary>
    public sealed class IceTrait : PassengerTrait
    {
        public int Moves { get; }

        public IceTrait(int moves)
        {
            if (moves < 1 || moves > 9) throw new ArgumentOutOfRangeException(nameof(moves));
            Moves = moves;
        }

        public override char Code => (char)('0' + Moves);
        public override string DisplayName => $"Ice ({Moves})";
        public override bool IsFrozen(int movesMade) => movesMade < Moves;
        public override int FrozenMovesLeft(int movesMade) => Math.Max(0, Moves - movesMade);
    }

    /// <summary>
    /// Registry of traits by their level-file code (Type Object style lookup).
    /// Extension point: <see cref="Register"/> a new trait and use its code in levels.
    /// </summary>
    public static class PassengerTraits
    {
        public const char None = '.';

        private static readonly Dictionary<char, IPassengerTrait> Registry = new Dictionary<char, IPassengerTrait>();

        static PassengerTraits()
        {
            Register(NoTrait.Instance);
            Register(new SecretTrait());
            Register(new ReservedTrait());
            for (int moves = 1; moves <= 9; moves++) Register(new IceTrait(moves));
        }

        public static void Register(IPassengerTrait trait) => Registry[trait.Code] = trait;

        /// <summary>Trait for a code; unknown codes return null (the validator reports them).</summary>
        public static IPassengerTrait Resolve(char code) => Registry.TryGetValue(code, out var trait) ? trait : null;

        public static IPassengerTrait ResolveOrNone(char code) => Resolve(code) ?? NoTrait.Instance;

        public static bool IsKnown(char code) => Registry.ContainsKey(code);
    }

    /// <summary>
    /// Bus flags. In the level file a bus is one character: upper case = regular bus of that colour,
    /// lower case = reserved bus of that colour (e.g. "RbG": red, reserved blue, green).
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
            return tag == Reserved ? $"reserved {color}" : color.ToString();
        }
    }
}

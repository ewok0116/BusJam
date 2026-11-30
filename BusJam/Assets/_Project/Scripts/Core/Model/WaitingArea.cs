using System;
using System.Collections.Generic;

namespace BusJam.Core.Model
{
    /// <summary>
    /// Fixed-size slot array. Deliberately NOT a queue: passengers leave from any slot
    /// (whichever matches the arriving bus) and the other passengers do not shift.
    /// </summary>
    public sealed class WaitingArea
    {
        public const int DefaultCapacity = 5;

        private readonly Passenger[] _slots;

        public int Capacity => _slots.Length;
        public int Count { get; private set; }
        public bool IsFull => Count >= _slots.Length;

        public WaitingArea(int capacity = DefaultCapacity)
        {
            if (capacity <= 0) throw new ArgumentException("Capacity must be positive.");
            _slots = new Passenger[capacity];
        }

        public Passenger Get(int slot) => _slots[slot];

        /// <summary>Puts the passenger into the first free slot and returns its index.</summary>
        public int Place(Passenger passenger)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null) continue;

                _slots[i] = passenger;
                Count++;
                return i;
            }

            throw new InvalidOperationException("Waiting area is full.");
        }

        public Passenger TakeAt(int slot)
        {
            var passenger = _slots[slot] ?? throw new InvalidOperationException($"Slot {slot} is empty.");
            _slots[slot] = null;
            Count--;
            return passenger;
        }

        /// <summary>Slot indices whose passenger satisfies <paramref name="match"/>, in slot order.</summary>
        public List<int> SlotsMatching(Func<Passenger, bool> match)
        {
            var result = new List<int>();
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null && match(_slots[i])) result.Add(i);
            }

            return result;
        }

        /// <summary>Slot indices holding a passenger of the given color, in slot order.</summary>
        public List<int> SlotsWithColor(char color)
        {
            var result = new List<int>();
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null && _slots[i].Color == color) result.Add(i);
            }

            return result;
        }
    }
}

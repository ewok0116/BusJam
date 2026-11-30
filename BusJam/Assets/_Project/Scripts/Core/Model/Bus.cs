using System;
using System.Collections.Generic;

namespace BusJam.Core.Model
{
    public sealed class Bus
    {
        public const int Capacity = 3;

        public int Index { get; }
        public char Color { get; }

        /// <summary><see cref="BusTags.Regular"/> or a special tag such as <see cref="BusTags.Reserved"/>.</summary>
        public char Tag { get; }

        public int Occupied { get; private set; }
        public bool IsFull => Occupied >= Capacity;
        public bool IsReserved => Tag == BusTags.Reserved;

        public Bus(int index, char color, char tag = BusTags.Regular)
        {
            Index = index;
            Color = color;
            Tag = tag;
        }

        /// <summary>Single boarding rule: same colour and the tag the passenger's trait asks for.</summary>
        public bool Accepts(Passenger passenger) =>
            passenger.Color == Color && passenger.Trait.BusTag == Tag;

        /// <summary>Seats a passenger and returns the seat index.</summary>
        public int Board()
        {
            if (IsFull) throw new InvalidOperationException("Bus is full.");
            return Occupied++;
        }
    }

    /// <summary>
    /// Buses arrive strictly in level order and only the front bus is active: a FIFO queue.
    /// </summary>
    public sealed class BusQueue
    {
        private readonly Queue<Bus> _pending = new Queue<Bus>();

        public Bus Current { get; private set; }
        public int TotalCount { get; }
        public int DepartedCount { get; private set; }
        public bool IsFinished => Current == null;
        public IEnumerable<Bus> Upcoming => _pending;

        public BusQueue(IEnumerable<char> colors)
        {
            int index = 0;
            foreach (var code in colors)
            {
                BusTags.Parse(code, out char color, out char tag);
                _pending.Enqueue(new Bus(index++, color, tag));
            }

            TotalCount = index;
            Current = _pending.Count > 0 ? _pending.Dequeue() : null;
        }

        /// <summary>The current bus leaves; the next one (if any) pulls in.</summary>
        public Bus Advance()
        {
            if (Current == null) throw new InvalidOperationException("No bus to advance.");

            DepartedCount++;
            Current = _pending.Count > 0 ? _pending.Dequeue() : null;
            return Current;
        }
    }
}

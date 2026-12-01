using System;
using System.Collections.Generic;

namespace BusJam.Core.Model
{
    public sealed class Bus
    {
        public const int Capacity = 3;

        public int Index { get; }
        public char Color { get; }

        /// <summary>The seating rule (regular, reserved, ...). All bus-type logic lives there.</summary>
        public IBusKind Kind { get; }

        public BusSeats Seats { get; private set; }
        public int Occupied => Seats.Taken;
        public bool IsFull => Seats.IsFull;

        public Bus(int index, char color, IBusKind kind = null)
        {
            Index = index;
            Color = color;
            Kind = kind ?? RegularBus.Instance;
        }

        /// <summary>Same colour, and the bus kind has a seat for what the passenger's trait asks for.</summary>
        public bool Accepts(Passenger passenger) =>
            passenger.Color == Color && Kind.CanSeat(Seats, passenger.Trait.BusTag);

        /// <summary>Seats a passenger and returns the seat index.</summary>
        public int Board(Passenger passenger)
        {
            if (!Accepts(passenger)) throw new InvalidOperationException("This passenger cannot board this bus.");
            int seat = Seats.Taken;
            Seats = Kind.Seat(Seats, passenger.Trait.BusTag);
            return seat;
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
                var kind = BusKinds.FromCode(code, out char color);
                _pending.Enqueue(new Bus(index++, color, kind));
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

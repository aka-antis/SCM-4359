using System.Net.WebSockets;

namespace RentalCredits.Store
{
    public record Reservation(string ResourceId, long Credits, bool Released);

    public class CapacityStore
    {
        private readonly Dictionary<string, long> _remaining = new();
        private readonly Dictionary<string, Reservation> _reservations = new();

        public CapacityStore(int resourceNumber, long capacity)
        {
            _remaining[$"{resourceNumber}-R1"] = capacity;
            _remaining[$"{resourceNumber}-R2"] = capacity + 5;
            _remaining[$"{resourceNumber}-R3"] = capacity + 10;

            foreach (var (id, credits) in _remaining)
            {
                Console.WriteLine($"{id}: {credits}");
            }
        }

        public long GetRemaining(string resourceId)
        {
            if (_remaining.ContainsKey(resourceId)) { return _remaining[resourceId]; }
            else { throw new KeyNotFoundException(); }
        }

        public long Reserve(string rentalId, string resourceId, long credits)
        {
            if (credits <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(credits));
            }

            var remaining = GetRemaining(resourceId);

            if (_reservations.ContainsKey(rentalId))
            {
                throw new InvalidOperationException();
            }

            if (remaining < credits)
            {
                throw new InvalidOperationException();
            }

            var creditsLeft = remaining - credits;
            _remaining[resourceId] = creditsLeft;
            _reservations[rentalId] = new Reservation(resourceId, credits, false);
            return creditsLeft;
        }
        public long Release(string rentalId)
        {
            if (!_reservations.TryGetValue(rentalId, out var reservation))
            { 
                throw new KeyNotFoundException(); 
            }
            if (reservation.Released)
            {
                throw new InvalidOperationException();
            }
            _remaining[reservation.ResourceId] += reservation.Credits;
            _reservations[rentalId] = reservation with { Released = true };
            return _remaining[reservation.ResourceId];
        }
        public long Adjust(string rentalId, string resourceId, long credits) 
        {
            if (credits <= 0)
            {
                throw new ArgumentOutOfRangeException();
            }
            if (!_reservations.TryGetValue(rentalId, out var reservation))
            {
                throw new KeyNotFoundException();
            }
            if (reservation.Released)
            {
                throw new InvalidOperationException();
            }

            var remaining = GetRemaining(resourceId);

            var available = remaining;

            if (reservation.ResourceId == resourceId)
            {
                available += reservation.Credits;
            }
            if (available < credits)
            {
                throw new InvalidOperationException();
            }

            _remaining[reservation.ResourceId] += reservation.Credits;
            _remaining[resourceId] -= credits;
            _reservations[rentalId] = new Reservation(resourceId, credits, false);
            return _remaining[resourceId];
        }
        public void Reset(int n, long capacity)
        {
            _remaining.Clear();
            _reservations.Clear();

            _remaining[$"{n}-R1"] = capacity;
            _remaining[$"{n}-R2"] = capacity + 5;
            _remaining[$"{n}-R3"] = capacity + 10;
        }


    }

}
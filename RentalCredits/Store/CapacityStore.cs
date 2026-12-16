namespace RentalCredits.Store
{
    public record Reservation(string ResourceID, long Credits, bool Released);

    public class CapacityStore
    {
        private readonly Dictionary<string, long> _remaining = new();
        private readonly Dictionary<string, Reservation> _reservations = new();

        public CapacityStore(int n, long capacity)
        {
            _remaining[$"{n}-R1"] = capacity;
            _remaining[$"{n}-R2"] = capacity + 5;
            _remaining[$"{n}-R3"] = capacity + 10;

            foreach (var (id, credits) in _remaining)
            {
                Console.WriteLine($"{id}: {credits}");
            }
        }

        public long GetRemaining(string ResourceID)
        {
            if (_remaining.ContainsKey(ResourceID)) { return _remaining[ResourceID]; }
            else { throw new KeyNotFoundException($"Resource '{ResourceID}' was not found."); }
        }

        public long Reserve(string RentalID, string ResourceID, long Credits)
        {
            if (Credits <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(Credits), "Credits must be greater than 0.");
            }

            var remaining = GetRemaining(ResourceID);

            if (_reservations.ContainsKey(RentalID))
            {
                throw new InvalidOperationException($"Rental '{RentalID}' already exists.");
            }

            if (remaining < Credits)
            {
                throw new InvalidOperationException($"Not enough credits: requested {Credits}, available {remaining}.");
            }

            var CreditsLeft = remaining - Credits;
            _remaining[ResourceID] = CreditsLeft;
            _reservations[RentalID] = new Reservation(ResourceID, Credits, false);
            return CreditsLeft;
        }
    }
}
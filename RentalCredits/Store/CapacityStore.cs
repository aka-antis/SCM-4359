

namespace RentalCredits.Store
{
    public record Reservatoin(string ResourceID, long Credits, bool Released);
    public class CapacityStore
    {
        private readonly Dictionary<string, long> _remaining = new();
        private readonly Dictionary<string, long> _reservations = new();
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
            if ( _remaining.ContainsKey( ResourceID ) ) { return _remaining[ ResourceID ]; }
            else { throw new KeyNotFoundException($"Resource '{ResourceID}' was not found."); }
        }

    }
}
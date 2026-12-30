namespace Rebuild.Core
{
    /// <summary>The same numbers on every device and .NET version, so a seed is always the same level.</summary>
    internal sealed class Lottery
    {
        private uint state;

        public Lottery(int seed) => state = (uint)seed * 2654435761u ^ 0x9E3779B9u;

        public int Next(int limit)
        {
            if (state == 0) state = 0x6D2B79F5u;
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (int)(state % (uint)limit);
        }
    }
}

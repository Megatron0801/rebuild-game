using System;

namespace Rebuild.Core
{
    /// <summary>A non-negative amount of each material.</summary>
    public sealed class MaterialStock
    {
        private readonly int[] amounts = new int[MaterialKinds.Count];

        public event Action<MaterialKind, int> Changed;

        public int this[MaterialKind kind] => amounts[(int)kind];

        public void Add(MaterialKind kind, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (amount == 0) return;
            amounts[(int)kind] = checked(amounts[(int)kind] + amount);
            Changed?.Invoke(kind, amounts[(int)kind]);
        }

        public bool TryRemove(MaterialKind kind, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (amounts[(int)kind] < amount) return false;
            if (amount == 0) return true;
            amounts[(int)kind] -= amount;
            Changed?.Invoke(kind, amounts[(int)kind]);
            return true;
        }

        public int[] ToArray() => (int[])amounts.Clone();

        /// <summary>Loads saved amounts. Missing or negative entries become zero.</summary>
        public void Load(int[] saved)
        {
            for (int i = 0; i < amounts.Length; i++)
            {
                amounts[i] = saved != null && i < saved.Length ? Math.Max(0, saved[i]) : 0;
                Changed?.Invoke((MaterialKind)i, amounts[i]);
            }
        }
    }
}

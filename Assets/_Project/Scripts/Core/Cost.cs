using System;

namespace Rebuild.Core
{
    /// <summary>An immutable price in gold and recycled materials.</summary>
    public readonly struct Cost
    {
        public readonly int Gold;
        private readonly int wood, metal, glass, concrete;

        public Cost(int gold, int wood = 0, int metal = 0, int glass = 0, int concrete = 0)
        {
            if (gold < 0 || wood < 0 || metal < 0 || glass < 0 || concrete < 0)
                throw new ArgumentOutOfRangeException(nameof(gold), "A cost cannot be negative.");
            Gold = gold;
            this.wood = wood;
            this.metal = metal;
            this.glass = glass;
            this.concrete = concrete;
        }

        public int this[MaterialKind kind]
        {
            get
            {
                switch (kind)
                {
                    case MaterialKind.Wood: return wood;
                    case MaterialKind.Metal: return metal;
                    case MaterialKind.Glass: return glass;
                    case MaterialKind.Concrete: return concrete;
                    default: throw new ArgumentOutOfRangeException(nameof(kind));
                }
            }
        }
    }
}

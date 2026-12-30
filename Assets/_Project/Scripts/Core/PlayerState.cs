using System;

namespace Rebuild.Core
{
    /// <summary>Everything the player owns: gold, experience, scrap and recycled materials.</summary>
    public sealed class PlayerState
    {
        /// <summary>Sorted but unprocessed material from missions.</summary>
        public MaterialStock Scrap { get; } = new MaterialStock();

        /// <summary>Recycled material, used to repair buildings.</summary>
        public MaterialStock Materials { get; } = new MaterialStock();

        public int Gold { get; private set; }
        public int Experience { get; private set; }
        public int Level => LevelFor(Experience);

        public event Action<int> GoldChanged;
        public event Action<int> LevelUp;

        public void AddGold(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Gold = checked(Gold + amount);
            GoldChanged?.Invoke(Gold);
        }

        public void AddExperience(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            int before = Level;
            Experience = checked(Experience + amount);
            for (int level = before + 1; level <= Level; level++) LevelUp?.Invoke(level);
        }

        public bool CanAfford(Cost cost)
        {
            if (Gold < cost.Gold) return false;
            for (int i = 0; i < MaterialKinds.Count; i++)
            {
                var kind = (MaterialKind)i;
                if (Materials[kind] < cost[kind]) return false;
            }
            return true;
        }

        /// <summary>Pays the whole cost, or changes nothing and returns false.</summary>
        public bool TryPay(Cost cost)
        {
            if (!CanAfford(cost)) return false;
            for (int i = 0; i < MaterialKinds.Count; i++)
            {
                var kind = (MaterialKind)i;
                Materials.TryRemove(kind, cost[kind]);
            }
            Gold -= cost.Gold;
            GoldChanged?.Invoke(Gold);
            return true;
        }

        public void Load(int gold, int experience, int[] scrap, int[] materials)
        {
            Gold = Math.Max(0, gold);
            Experience = Math.Max(0, experience);
            Scrap.Load(scrap);
            Materials.Load(materials);
            GoldChanged?.Invoke(Gold);
        }

        /// <summary>Total experience needed to reach a level: 0, 100, 300, 600, 1000...</summary>
        public static int ExperienceForLevel(int level)
        {
            if (level < 1) throw new ArgumentOutOfRangeException(nameof(level));
            return 50 * level * (level - 1);
        }

        private static int LevelFor(int experience)
        {
            int level = 1;
            while (50L * (level + 1) * level <= experience) level++;
            return level;
        }
    }
}

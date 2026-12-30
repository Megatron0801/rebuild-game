using System;
using System.Collections.Generic;

namespace Rebuild.Core
{
    /// <summary>The visible stages of a building. Values are stored in saves.</summary>
    public enum BuildingStage
    {
        Ruined = 0,
        Repaired = 1,
        Active = 2,
        Modernized = 3
    }

    public sealed class Building
    {
        private readonly Cost[] upgradeCosts;

        /// <param name="upgradeCosts">The price of each step after Ruined, in order.</param>
        public Building(string id, IReadOnlyList<Cost> upgradeCosts)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A building needs an id.", nameof(id));
            if (upgradeCosts == null) throw new ArgumentNullException(nameof(upgradeCosts));
            if (upgradeCosts.Count < 1 || upgradeCosts.Count > (int)BuildingStage.Modernized)
                throw new ArgumentException("A building has 1 to 3 upgrade steps.", nameof(upgradeCosts));
            Id = id;
            this.upgradeCosts = new Cost[upgradeCosts.Count];
            for (int i = 0; i < upgradeCosts.Count; i++) this.upgradeCosts[i] = upgradeCosts[i];
        }

        public string Id { get; }
        public BuildingStage Stage { get; private set; }
        public bool IsMaxed => (int)Stage >= upgradeCosts.Length;

        public event Action<BuildingStage, BuildingStage> StageChanged;

        public Cost NextCost =>
            IsMaxed ? throw new InvalidOperationException("The building is fully upgraded.") : upgradeCosts[(int)Stage];

        public bool TryUpgrade(PlayerState player)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (IsMaxed || !player.TryPay(NextCost)) return false;
            BuildingStage before = Stage;
            Stage = before + 1;
            StageChanged?.Invoke(before, Stage);
            return true;
        }

        public void Load(int stage) =>
            Stage = (BuildingStage)Math.Max(0, Math.Min(stage, upgradeCosts.Length));
    }
}

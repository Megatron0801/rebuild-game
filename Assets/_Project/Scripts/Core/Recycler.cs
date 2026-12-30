using System;

namespace Rebuild.Core
{
    /// <summary>Turns scrap into building material, one batch at a time.</summary>
    public sealed class Recycler
    {
        public const int ScrapPerUnit = 2;

        private readonly PlayerState player;
        private readonly float secondsPerUnit;
        private float remaining;

        public Recycler(PlayerState player, float secondsPerUnit)
        {
            if (!(secondsPerUnit > 0f)) throw new ArgumentOutOfRangeException(nameof(secondsPerUnit));
            this.player = player ?? throw new ArgumentNullException(nameof(player));
            this.secondsPerUnit = secondsPerUnit;
        }

        public MaterialKind Kind { get; private set; }

        /// <summary>Units still to be produced in the current batch.</summary>
        public int UnitsLeft { get; private set; }

        public bool IsRunning => UnitsLeft > 0;

        /// <summary>Progress of the current unit, from 0 to 1.</summary>
        public float UnitProgress => IsRunning ? 1f - remaining / secondsPerUnit : 0f;

        public event Action<MaterialKind> UnitProduced;

        /// <summary>Loads all scrap of one kind. An odd piece stays in stock.</summary>
        public bool TryStart(MaterialKind kind)
        {
            if (IsRunning) return false;
            int units = player.Scrap[kind] / ScrapPerUnit;
            if (units == 0) return false;
            player.Scrap.TryRemove(kind, units * ScrapPerUnit);
            Kind = kind;
            UnitsLeft = units;
            remaining = secondsPerUnit;
            return true;
        }

        public void Tick(float deltaSeconds)
        {
            if (!IsRunning || !(deltaSeconds > 0f)) return;
            remaining -= deltaSeconds;
            while (IsRunning && remaining <= 0f)
            {
                UnitsLeft--;
                remaining += secondsPerUnit;
                player.Materials.Add(Kind, 1);
                UnitProduced?.Invoke(Kind);
            }
        }

        /// <summary>Puts the unfinished batch back as scrap, so saving mid-batch loses nothing.</summary>
        public void Cancel()
        {
            if (!IsRunning) return;
            int refund = UnitsLeft * ScrapPerUnit;
            UnitsLeft = 0;
            player.Scrap.Add(Kind, refund);
        }
    }
}

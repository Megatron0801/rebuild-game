using System;
using System.Collections.Generic;

namespace Rebuild.Core
{
    /// <summary>One part of a building, such as the walls or the roof, and what it takes to repair it.</summary>
    public sealed class RepairPart
    {
        public RepairPart(string id, Cost cost)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A part needs an id.", nameof(id));
            Id = id;
            Cost = cost;
        }

        public string Id { get; }
        public Cost Cost { get; }
        public bool Repaired { get; internal set; }
    }

    /// <summary>
    /// Repairs a building part by part, from the ground up. Material that was lost while sorting is
    /// really missing: the building stays half finished until the player brings the rest.
    /// </summary>
    public sealed class PartRepair
    {
        private readonly RepairPart[] parts;

        public PartRepair(params RepairPart[] parts)
        {
            if (parts == null || parts.Length == 0) throw new ArgumentException("A building needs parts.", nameof(parts));
            var ids = new HashSet<string>();
            foreach (RepairPart part in parts)
                if (!ids.Add(part.Id)) throw new ArgumentException($"Duplicate part '{part.Id}'.", nameof(parts));
            this.parts = (RepairPart[])parts.Clone();
        }

        public IReadOnlyList<RepairPart> Parts => parts;

        /// <summary>The next part to repair, or null when the building is finished.</summary>
        public RepairPart Next => Array.Find(parts, p => !p.Repaired);

        public bool IsComplete => Next == null;

        public int RepairedCount
        {
            get
            {
                int count = 0;
                foreach (RepairPart part in parts) if (part.Repaired) count++;
                return count;
            }
        }

        public float Progress => (float)RepairedCount / parts.Length;

        /// <summary>Pays for and repairs the next part. Changes nothing if something is missing.</summary>
        public bool TryRepairNext(PlayerState player)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            RepairPart next = Next;
            if (next == null || !player.TryPay(next.Cost)) return false;
            next.Repaired = true;
            return true;
        }

        /// <summary>How much of a material is still missing for the whole building, given what the player holds.</summary>
        public int Missing(MaterialKind kind, PlayerState player)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            int needed = 0;
            foreach (RepairPart part in parts) if (!part.Repaired) needed += part.Cost[kind];
            return Math.Max(0, needed - player.Materials[kind]);
        }

        /// <summary>Restores a saved count. Parts are always repaired in order, so a count is enough.</summary>
        public void Load(int repaired)
        {
            for (int i = 0; i < parts.Length; i++) parts[i].Repaired = i < repaired;
        }
    }
}

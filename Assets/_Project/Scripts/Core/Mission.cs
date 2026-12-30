using System;
using System.Collections.Generic;

namespace Rebuild.Core
{
    /// <summary>One piece of debris. It cannot be lifted while anything in <see cref="RestingUnder"/> is still there.</summary>
    public sealed class DebrisDefinition
    {
        public DebrisDefinition(string id, MaterialKind kind, int amount, params string[] restingUnder)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Debris needs an id.", nameof(id));
            if (amount < 1) throw new ArgumentOutOfRangeException(nameof(amount));
            Id = id;
            Kind = kind;
            Amount = amount;
            RestingUnder = restingUnder ?? Array.Empty<string>();
        }

        public string Id { get; }
        public MaterialKind Kind { get; }
        public int Amount { get; }
        public IReadOnlyList<string> RestingUnder { get; }
    }

    public sealed class MissionDefinition
    {
        public MissionDefinition(string id, IReadOnlyList<DebrisDefinition> debris,
            float parSeconds, int maxWaste, int goldReward, int experienceReward)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A mission needs an id.", nameof(id));
            if (debris == null || debris.Count == 0)
                throw new ArgumentException("A mission needs debris.", nameof(debris));
            if (goldReward < 0 || experienceReward < 0) throw new ArgumentOutOfRangeException(nameof(goldReward));
            Id = id;
            Debris = debris;
            ParSeconds = parSeconds;
            MaxWaste = maxWaste;
            GoldReward = goldReward;
            ExperienceReward = experienceReward;
        }

        public string Id { get; }
        public IReadOnlyList<DebrisDefinition> Debris { get; }

        /// <summary>Finish within this time for a star.</summary>
        public float ParSeconds { get; }

        /// <summary>Lose no more scrap than this for a star.</summary>
        public int MaxWaste { get; }

        public int GoldReward { get; }
        public int ExperienceReward { get; }
    }

    public enum SortOutcome
    {
        /// <summary>Unknown, already cleared, or still pinned by another piece.</summary>
        Rejected,
        Correct,
        /// <summary>Wrong container: half of the scrap, rounded up, is lost.</summary>
        Mixed
    }

    /// <summary>A mission being played. Clearing every piece always wins; stars only grade how well.</summary>
    public sealed class MissionSession
    {
        private readonly Dictionary<string, DebrisDefinition> remaining = new Dictionary<string, DebrisDefinition>();
        private readonly MaterialStock collected = new MaterialStock();
        private bool rewarded;

        public MissionSession(MissionDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            foreach (DebrisDefinition piece in definition.Debris)
            {
                if (remaining.ContainsKey(piece.Id))
                    throw new ArgumentException($"Duplicate debris id '{piece.Id}'.", nameof(definition));
                remaining.Add(piece.Id, piece);
            }
            RequireSolvable();
        }

        public MissionDefinition Definition { get; }
        public float ElapsedSeconds { get; private set; }
        public int Waste { get; private set; }
        public int RemainingCount => remaining.Count;
        public bool IsComplete => remaining.Count == 0;
        public float Progress => 1f - (float)remaining.Count / Definition.Debris.Count;

        public int Stars
        {
            get
            {
                if (!IsComplete) return 0;
                int stars = 1;
                if (ElapsedSeconds <= Definition.ParSeconds) stars++;
                if (Waste <= Definition.MaxWaste) stars++;
                return stars;
            }
        }

        public int Collected(MaterialKind kind) => collected[kind];

        public void Tick(float deltaSeconds)
        {
            if (!IsComplete && deltaSeconds > 0f) ElapsedSeconds += deltaSeconds;
        }

        public bool CanLift(string debrisId)
        {
            if (debrisId == null || !remaining.TryGetValue(debrisId, out DebrisDefinition piece)) return false;
            return IsFree(piece, remaining);
        }

        public SortOutcome Sort(string debrisId, MaterialKind container)
        {
            if (!CanLift(debrisId)) return SortOutcome.Rejected;
            DebrisDefinition piece = remaining[debrisId];
            remaining.Remove(debrisId);
            if (piece.Kind == container)
            {
                collected.Add(piece.Kind, piece.Amount);
                return SortOutcome.Correct;
            }
            int lost = (piece.Amount + 1) / 2;
            Waste += lost;
            collected.Add(piece.Kind, piece.Amount - lost);
            return SortOutcome.Mixed;
        }

        /// <summary>Gives the scrap, gold and experience to the player, once.</summary>
        public bool TryClaimRewards(PlayerState player)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (!IsComplete || rewarded) return false;
            rewarded = true;
            for (int i = 0; i < MaterialKinds.Count; i++)
                player.Scrap.Add((MaterialKind)i, collected[(MaterialKind)i]);
            player.AddGold(Definition.GoldReward);
            player.AddExperience(Definition.ExperienceReward);
            return true;
        }

        private static bool IsFree(DebrisDefinition piece, Dictionary<string, DebrisDefinition> present)
        {
            foreach (string above in piece.RestingUnder)
                if (present.ContainsKey(above)) return false;
            return true;
        }

        /// <summary>Level data mistakes must fail at load, not leave a player stuck.</summary>
        private void RequireSolvable()
        {
            foreach (DebrisDefinition piece in Definition.Debris)
                foreach (string above in piece.RestingUnder)
                    if (!remaining.ContainsKey(above))
                        throw new ArgumentException($"'{piece.Id}' rests under unknown debris '{above}'.");

            var left = new Dictionary<string, DebrisDefinition>(remaining);
            while (left.Count > 0)
            {
                var free = new List<string>();
                foreach (DebrisDefinition piece in left.Values)
                    if (IsFree(piece, left)) free.Add(piece.Id);
                if (free.Count == 0)
                    throw new ArgumentException($"Mission '{Definition.Id}' has debris pinned in a cycle.");
                foreach (string id in free) left.Remove(id);
            }
        }
    }
}

using System;
using System.Collections.Generic;

namespace Rebuild.Core
{
    /// <summary>What the player does at a site. Values are stored in data files, so never renumber them.</summary>
    public enum WorkKind
    {
        Clearing = 0,
        Demolition = 1,
        Water = 2,
        Power = 3,
        /// <summary>Loading the truck: every piece has to fit on the bed.</summary>
        Loading = 4,
        /// <summary>Sliding wrecks in a narrow yard until the truck can drive out.</summary>
        Yard = 5
    }

    /// <summary>A ruined place in the city.</summary>
    public sealed class CitySite
    {
        public CitySite(string id, WorkKind work, params string[] opensAfter)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A site needs an id.", nameof(id));
            Id = id;
            Work = work;
            OpensAfter = opensAfter ?? Array.Empty<string>();
        }

        public string Id { get; }
        public WorkKind Work { get; }
        public IReadOnlyList<string> OpensAfter { get; }
    }

    /// <summary>Which places are restored and which the player can choose next.</summary>
    public sealed class City
    {
        private readonly Dictionary<string, CitySite> sites = new Dictionary<string, CitySite>();
        private readonly HashSet<string> restored = new HashSet<string>();
        private readonly List<CitySite> order = new List<CitySite>();

        public City(IEnumerable<CitySite> plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            foreach (CitySite site in plan)
            {
                if (sites.ContainsKey(site.Id)) throw new ArgumentException($"Duplicate site '{site.Id}'.", nameof(plan));
                sites.Add(site.Id, site);
                order.Add(site);
            }
            if (order.Count == 0) throw new ArgumentException("A city needs sites.", nameof(plan));
            RequireReachable();
        }

        public IReadOnlyList<CitySite> Sites => order;
        public int RestoredCount => restored.Count;
        public float Progress => (float)restored.Count / order.Count;

        public event Action<CitySite> Restored;

        public bool IsRestored(string id) => restored.Contains(id);

        public bool IsOpen(string id)
        {
            if (id == null || !sites.TryGetValue(id, out CitySite site) || restored.Contains(id)) return false;
            foreach (string before in site.OpensAfter) if (!restored.Contains(before)) return false;
            return true;
        }

        public bool Restore(string id)
        {
            if (!IsOpen(id)) return false;
            restored.Add(id);
            Restored?.Invoke(sites[id]);
            return true;
        }

        public List<string> Save() => new List<string>(restored);

        /// <summary>Unknown ids, from a newer or damaged save, are ignored.</summary>
        public void Load(IEnumerable<string> saved)
        {
            restored.Clear();
            if (saved == null) return;
            foreach (string id in saved) if (id != null && sites.ContainsKey(id)) restored.Add(id);
        }

        private void RequireReachable()
        {
            var done = new HashSet<string>();
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (CitySite site in order)
                {
                    if (done.Contains(site.Id)) continue;
                    bool open = true;
                    foreach (string before in site.OpensAfter) open &= done.Contains(before);
                    if (open) grew = done.Add(site.Id);
                }
            }
            foreach (CitySite site in order)
                if (!done.Contains(site.Id)) throw new ArgumentException($"Site '{site.Id}' can never open.");
        }
    }
}

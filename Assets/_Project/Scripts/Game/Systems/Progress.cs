using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The player's one running game. Every scene works on the same object, and it is saved as a whole.</summary>
    public sealed class Progress
    {
        private static Progress current;

        private readonly SaveStore store;
        private readonly Dictionary<string, int> stars = new Dictionary<string, int>();
        private readonly Dictionary<string, int> repairs = new Dictionary<string, int>();
        private readonly HashSet<string> seen = new HashSet<string>();

        private Progress()
        {
            store = Store();
            City = new City(Resources.Load<CityPlan>("CityPlan").Sites());
            SaveData data = store.Load();
            if (data == null) return;
            data.Restore(Player, Enumerable.Empty<Building>());
            City.Load(data.restored);
            foreach (MissionSave mission in data.missions ?? new List<MissionSave>()) stars[mission.id] = mission.bestStars;
            foreach (RepairSave repair in data.repairs ?? new List<RepairSave>()) repairs[repair.id] = repair.parts;
            seen.UnionWith(data.seen ?? new List<string>());
        }

        /// <summary>Tests point this at a temporary folder, so they never touch real progress.</summary>
        public static string Folder { get; set; }

        public static Progress Current => current ??= new Progress();

        public static bool Exists => current != null || Store().Load() != null;

        public PlayerState Player { get; } = new PlayerState();
        public City City { get; }

        // The static outlives play mode when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Forget() => current = null;

        /// <summary>Starts over. The old save is set aside, not deleted.</summary>
        public static void StartNew()
        {
            Store().SetAside();
            current = null;
        }

        public int Stars(string mission) => stars.TryGetValue(mission, out int best) ? best : 0;

        public void KeepStars(string mission, int count) => stars[mission] = Mathf.Max(count, Stars(mission));

        /// <summary>How many parts of a building are repaired.</summary>
        public int Repaired(string site) => repairs.TryGetValue(site, out int parts) ? parts : 0;

        public void KeepRepaired(string site, int parts) => repairs[site] = parts;

        public bool Seen(string what) => seen.Contains(what);

        public void MarkSeen(string what) => seen.Add(what);

        /// <param name="recycler">A batch in work is saved as the scrap it came from.</param>
        public void Save(Recycler recycler = null)
        {
            SaveData data = SaveData.Capture(Player, recycler, Enumerable.Empty<Building>(), stars.Select(s => new MissionSave { id = s.Key, bestStars = s.Value }));
            data.restored = City.Save();
            data.repairs = repairs.Select(r => new RepairSave { id = r.Key, parts = r.Value }).ToList();
            data.seen = seen.ToList();
            store.TrySave(data);
        }

        private static SaveStore Store()
        {
            string folder = Folder ?? Path.Combine(Application.persistentDataPath, "street");
            Directory.CreateDirectory(folder);
            return new SaveStore(folder);
        }
    }
}

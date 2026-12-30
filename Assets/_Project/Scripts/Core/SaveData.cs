using System;
using System.Collections.Generic;

namespace Rebuild.Core
{
    /// <summary>The save file contents. Public fields, so Unity's JsonUtility can read and write it.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public int gold;
        public int experience;
        public int[] scrap = new int[MaterialKinds.Count];
        public int[] materials = new int[MaterialKinds.Count];
        public List<BuildingSave> buildings = new List<BuildingSave>();
        public List<MissionSave> missions = new List<MissionSave>();
        /// <summary>Since version 2: places of the city that are finished.</summary>
        public List<string> restored = new List<string>();
        /// <summary>Since version 2: buildings that are being repaired part by part.</summary>
        public List<RepairSave> repairs = new List<RepairSave>();
        /// <summary>Since version 2: scenes and lessons that need not be shown again.</summary>
        public List<string> seen = new List<string>();

        public static SaveData Capture(PlayerState player, Recycler recycler,
            IEnumerable<Building> buildings, IEnumerable<MissionSave> missions)
        {
            var data = new SaveData
            {
                gold = player.Gold,
                experience = player.Experience,
                scrap = player.Scrap.ToArray(),
                materials = player.Materials.ToArray()
            };
            // An unfinished batch is saved as the scrap it came from.
            if (recycler != null && recycler.IsRunning)
                data.scrap[(int)recycler.Kind] += recycler.UnitsLeft * Recycler.ScrapPerUnit;
            foreach (Building building in buildings)
                data.buildings.Add(new BuildingSave { id = building.Id, stage = (int)building.Stage });
            data.missions.AddRange(missions);
            return data;
        }

        /// <summary>Restores state. Buildings absent from the save keep their starting stage.</summary>
        public void Restore(PlayerState player, IEnumerable<Building> targets)
        {
            if (version > CurrentVersion)
                throw new NotSupportedException($"Save version {version} is newer than this game supports.");
            Upgrade();
            player.Load(gold, experience, scrap, materials);
            foreach (Building target in targets)
            {
                BuildingSave saved = buildings?.Find(b => b.id == target.Id);
                if (saved != null) target.Load(saved.stage);
            }
        }

        /// <summary>Brings an older save up to date. The first version knew the bakery as a building of its own.</summary>
        private void Upgrade()
        {
            restored = restored ?? new List<string>();
            if (version < 2 && buildings != null && buildings.Exists(b => b.id == "gv_bakery" && b.stage > 0) && !restored.Contains("bakery")) restored.Add("bakery");
            version = CurrentVersion;
        }
    }

    [Serializable]
    public sealed class RepairSave
    {
        public string id;
        public int parts;
    }

    [Serializable]
    public sealed class BuildingSave
    {
        public string id;
        public int stage;
    }

    [Serializable]
    public sealed class MissionSave
    {
        public string id;
        public int bestStars;
    }
}

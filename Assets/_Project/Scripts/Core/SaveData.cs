using System;
using System.Collections.Generic;

namespace Rebuild.Core
{
    /// <summary>The save file contents. Public fields, so Unity's JsonUtility can read and write it.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public int gold;
        public int experience;
        public int[] scrap = new int[MaterialKinds.Count];
        public int[] materials = new int[MaterialKinds.Count];
        public List<BuildingSave> buildings = new List<BuildingSave>();
        public List<MissionSave> missions = new List<MissionSave>();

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
            player.Load(gold, experience, scrap, materials);
            foreach (Building target in targets)
            {
                BuildingSave saved = buildings?.Find(b => b.id == target.Id);
                if (saved != null) target.Load(saved.stage);
            }
        }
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

using System;
using System.Collections.Generic;
using System.Linq;

namespace Rebuild.Core
{
    /// <summary>One job at a place: what is played, how hard, and the words around it.</summary>
    public sealed class Stage
    {
        internal Stage(string id, string place, WorkKind work, int difficulty, int number, string[] words)
        {
            Id = id;
            Place = place;
            Work = work;
            Difficulty = difficulty;
            Number = number;
            TitleTr = words[0];
            TitleEn = words[1];
            Speaker = words[2];
            LineTr = words[3];
            LineEn = words[4];
        }

        public string Id { get; }
        public string Place { get; }
        public WorkKind Work { get; }

        /// <summary>From 1, a first lesson, to 6.</summary>
        public int Difficulty { get; }

        /// <summary>Which level of its kind and difficulty this is, from 0, so that no level comes twice.</summary>
        public int Number { get; }

        public string TitleTr { get; }
        public string TitleEn { get; }
        public string Speaker { get; }
        public string LineTr { get; }
        public string LineEn { get; }
    }

    /// <summary>
    /// The story of a city: every place takes several different jobs. The next place opens when half the
    /// jobs of the places before it are done, so there is nearly always a choice.
    /// </summary>
    public sealed class Campaign
    {
        public const int MaxLine = 80;

        private readonly List<Stage> stages = new List<Stage>();
        private readonly Dictionary<string, List<Stage>> byPlace = new Dictionary<string, List<Stage>>();
        private readonly Dictionary<string, CitySite> sites = new Dictionary<string, CitySite>();
        private readonly Dictionary<string, int> stars = new Dictionary<string, int>();

        public Campaign(string text, IEnumerable<CitySite> plan)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            foreach (CitySite site in plan)
            {
                sites.Add(site.Id, site);
                byPlace.Add(site.Id, new List<Stage>());
            }
            var counts = new Dictionary<(WorkKind, int), int>();
            var ids = new HashSet<string>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] cells = line.Split('|');
                if (cells.Length != 9) throw new FormatException($"Job line '{line}' needs nine cells.");
                if (!ids.Add(cells[0])) throw new FormatException($"Two jobs are called '{cells[0]}'.");
                if (!byPlace.TryGetValue(cells[1], out List<Stage> here)) throw new FormatException($"Job '{cells[0]}' is at the unknown place '{cells[1]}'.");
                if (!Enum.TryParse(cells[2], out WorkKind work) || !Enum.IsDefined(typeof(WorkKind), work)) throw new FormatException($"Job '{cells[0]}' has the unknown work '{cells[2]}'.");
                if (!int.TryParse(cells[3], out int difficulty) || difficulty < 1 || difficulty > 6) throw new FormatException($"Job '{cells[0]}' needs a difficulty from 1 to 6.");
                counts.TryGetValue((work, difficulty), out int number);
                counts[(work, difficulty)] = number + 1;
                var stage = new Stage(cells[0], cells[1], work, difficulty, number, cells.Skip(4).ToArray());
                stages.Add(stage);
                here.Add(stage);
            }
            foreach (KeyValuePair<string, List<Stage>> pair in byPlace)
                if (pair.Value.Count == 0) throw new FormatException($"The place '{pair.Key}' has no jobs.");
        }

        public IReadOnlyList<Stage> Stages => stages;
        public IReadOnlyList<Stage> At(string place) => byPlace[place];
        public int StarsOf(string stage) => stars.TryGetValue(stage, out int found) ? found : 0;
        public int TotalStars => stars.Values.Sum();
        public int DoneAt(string place) => byPlace[place].Count(s => StarsOf(s.Id) > 0);
        public bool IsRestored(string place) => DoneAt(place) == byPlace[place].Count;

        /// <summary>How much of a place stands, from 0 to 1.</summary>
        public float Fraction(string place) => (float)DoneAt(place) / byPlace[place].Count;

        /// <summary>How much of the city is done, from 0 to 1.</summary>
        public float Progress => (float)stages.Count(s => StarsOf(s.Id) > 0) / stages.Count;

        /// <summary>True while a place can be worked on. A finished place is no longer open.</summary>
        public bool IsOpen(string place) => !IsRestored(place) && IsReachable(place);

        /// <summary>The next job at a place, or null when it is closed or whole.</summary>
        public Stage Next(string place) => IsOpen(place) ? byPlace[place].First(s => StarsOf(s.Id) == 0) : null;

        /// <summary>Records a finished job and keeps the best result. Returns true the first time.</summary>
        public bool Finish(string stage, int won)
        {
            Stage found = stages.Find(s => s.Id == stage) ?? throw new ArgumentException($"Unknown job '{stage}'.", nameof(stage));
            if (won < 1 || won > 3) throw new ArgumentOutOfRangeException(nameof(won));
            bool first = StarsOf(stage) == 0;
            if (first && Next(found.Place) != found) return false;
            stars[stage] = Math.Max(won, StarsOf(stage));
            return first;
        }

        public List<MissionSave> Save() => stages.Where(s => StarsOf(s.Id) > 0).Select(s => new MissionSave { id = s.Id, bestStars = StarsOf(s.Id) }).ToList();

        /// <param name="wholePlaces">Places that an older save already counts as restored.</param>
        public void Load(IEnumerable<MissionSave> saved, IEnumerable<string> wholePlaces = null)
        {
            stars.Clear();
            foreach (string place in wholePlaces ?? Enumerable.Empty<string>())
                if (place != null && byPlace.TryGetValue(place, out List<Stage> all)) foreach (Stage stage in all) stars[stage.Id] = 1;
            foreach (MissionSave save in saved ?? Enumerable.Empty<MissionSave>())
                if (save != null && save.bestStars > 0 && stages.Exists(s => s.Id == save.id)) stars[save.id] = Math.Min(3, Math.Max(save.bestStars, StarsOf(save.id)));
        }

        private bool IsReachable(string place) => sites[place].OpensAfter.All(before => DoneAt(before) * 2 >= byPlace[before].Count);
    }
}

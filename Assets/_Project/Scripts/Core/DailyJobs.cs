using System;
using System.Collections.Generic;
using System.Linq;

namespace Rebuild.Core
{
    /// <summary>A small job that a townsperson asks for today.</summary>
    public sealed class DailyJob
    {
        internal DailyJob(string id, string place, WorkKind work, int difficulty, int number, int gold)
        {
            Id = id;
            Place = place;
            Work = work;
            Difficulty = difficulty;
            Number = number;
            Gold = gold;
        }

        public string Id { get; }
        public string Place { get; }
        public WorkKind Work { get; }
        public int Difficulty { get; }
        public int Number { get; }
        public int Gold { get; }
    }

    /// <summary>
    /// Three jobs a day: an easy one, one at the player's own level and a hard one, each of a different
    /// kind. The date alone decides them, so they need no server, and a missed day costs nothing.
    /// </summary>
    public static class DailyJobs
    {
        public const int PerDay = 3;

        private static readonly WorkKind[] Kinds = { WorkKind.Clearing, WorkKind.Demolition, WorkKind.Water, WorkKind.Power, WorkKind.Loading, WorkKind.Yard };

        /// <param name="day">Days since the first of January 2026.</param>
        /// <param name="level">The highest difficulty the player has finished, 1 to 6.</param>
        /// <param name="places">Restored places, whose people ask for help.</param>
        public static List<DailyJob> For(int day, int level, IReadOnlyList<string> places)
        {
            if (level < 1 || level > 6) throw new ArgumentOutOfRangeException(nameof(level));
            var jobs = new List<DailyJob>();
            if (day < 0 || places == null || places.Count == 0) return jobs;
            var random = new Lottery(day + 77);
            List<WorkKind> kinds = Kinds.ToList();
            for (int i = 0; i < PerDay; i++)
            {
                int pick = random.Next(kinds.Count);
                WorkKind work = kinds[pick];
                kinds.RemoveAt(pick);
                int difficulty = Math.Max(1, Math.Min(6, level - 1 + i));
                jobs.Add(new DailyJob($"day{day}_{i}", places[random.Next(places.Count)], work, difficulty, Levels.FirstDaily + day * PerDay + i, 40 + difficulty * 20));
            }
            return jobs;
        }

        public static int Day(DateTime date) => (int)(date.Date - new DateTime(2026, 1, 1)).TotalDays;
    }
}

using System;

namespace Rebuild.Core
{
    /// <summary>Turns a difficulty and a number into a level, for the story and for the daily jobs alike.</summary>
    public static class Levels
    {
        private const int YardsPerDifficulty = 14, DemolitionsPerDifficulty = 12;

        /// <summary>Daily levels start here, away from the levels of the story.</summary>
        public const int FirstDaily = 1000;

        public static NetworkPuzzle Network(WorkKind work, int difficulty, int number)
        {
            if (work != WorkKind.Water && work != WorkKind.Power) throw new ArgumentOutOfRangeException(nameof(work));
            int d = Check(difficulty);
            int width = new[] { 3, 4, 5, 5, 6, 6 }[d], height = new[] { 4, 4, 5, 6, 6, 7 }[d];
            int targets = new[] { 1, 2, 2, 3, 3, 4 }[d], locked = work == WorkKind.Power ? d : d / 2;
            return NetworkPuzzle.Generate(Seed(work, difficulty, number), width, height, targets, locked, new[] { 0, 2, 4, 6, 8, 10 }[d]);
        }

        public static LoadingPuzzle Loading(int difficulty, int number)
        {
            int d = Check(difficulty);
            int width = new[] { 3, 4, 4, 5, 5, 6 }[d], height = new[] { 3, 3, 4, 4, 5, 5 }[d];
            int items = new[] { 3, 4, 5, 6, 7, 8 }[d], spare = new[] { 1, 1, 1, 1, 1, 0 }[d];
            return LoadingPuzzle.Generate(Seed(WorkKind.Loading, difficulty, number), width, height, items, spare);
        }

        public static YardPuzzle Yard(LevelBook book, int difficulty, int number) =>
            book.Yard(Check(difficulty) * YardsPerDifficulty + Within(number, YardsPerDifficulty));

        public static (DemolitionPlan plan, int best) Demolition(LevelBook book, int difficulty, int number) =>
            book.Demolition(Check(difficulty) * DemolitionsPerDifficulty + Within(number, DemolitionsPerDifficulty));

        /// <summary>The size of a clearing job. The scene lays the pile out from the seed.</summary>
        public static (int seed, int pieces, int pinned, int fragile) Clearing(int difficulty, int number)
        {
            int d = Check(difficulty);
            return (Seed(WorkKind.Clearing, difficulty, number), 8 + d * 2, 1 + d, d < 1 ? 0 : 1 + d / 2);
        }

        private static int Check(int difficulty) => difficulty >= 1 && difficulty <= 6 ? difficulty - 1 : throw new ArgumentOutOfRangeException(nameof(difficulty));

        private static int Within(int number, int count) => number >= 0 ? number % count : throw new ArgumentOutOfRangeException(nameof(number));

        private static int Seed(WorkKind work, int difficulty, int number) => ((int)work * 7 + difficulty) * 100003 + number * 31 + 17;
    }
}

// Makes the level book: random yards and buildings, solved, sorted from easy to hard, no two alike.
//   dotnet run -c Release --project tools/LevelMaker -- Assets/_Project/Data/levels.txt
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Rebuild.Core;

internal static class Program
{
    private const int PerYardLevel = 14, PerDemolitionLevel = 12;

    private static void Main(string[] args)
    {
        Task<List<string>> yards = Task.Run(Yards), demolitions = Task.Run(Demolitions);
        var lines = new List<string> { "# Made by tools/LevelMaker. kind|number|difficulty|best|swings|rows" };
        lines.AddRange(yards.Result);
        lines.AddRange(demolitions.Result);
        File.WriteAllText(args[0], string.Join("\n", lines) + "\n");
        Console.WriteLine($"{yards.Result.Count} yards, {demolitions.Result.Count} demolitions");
    }

    private static List<string> Yards()
    {
        // Fewest moves: 3-4, 5-6, ... 17 and more.
        var steps = new[] { (3, 4), (5, 6), (7, 8), (9, 10), (11, 13), (14, 40) };
        var found = steps.Select(_ => new List<(int best, string rows)>()).ToArray();
        var random = new Random(20261231);
        var seen = new HashSet<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (found.Any(f => f.Count < PerYardLevel) && clock.Elapsed.TotalSeconds < 45)
        {
            string[] rows = RandomYard(random);
            if (rows == null || !seen.Add(string.Join("/", rows))) continue;
            int best = new YardPuzzle("try", 0, rows).Solve(40000);
            int step = Array.FindIndex(steps, s => best >= s.Item1 && best <= s.Item2);
            if (step >= 0 && found[step].Count < PerYardLevel) found[step].Add((best, string.Join("/", rows)));
        }
        return found.SelectMany((f, step) => f.OrderBy(l => l.best).Select(l => (step, l))).Select((l, i) => $"yard|{i}|{l.step + 1}|{l.l.best}|0|{l.l.rows}").ToList();
    }

    private static string[] RandomYard(Random random)
    {
        const int size = 6;
        var cells = new char[size, size];
        for (int x = 0; x < size; x++) for (int y = 0; y < size; y++) cells[x, y] = '.';
        int start = random.Next(2);
        cells[start, 2] = cells[start + 1, 2] = 'A';
        if (random.Next(3) == 0)
        {
            int wx = random.Next(size), wy = random.Next(size);
            if (wy != 2) cells[wx, wy] = '#';
        }
        int want = 7 + random.Next(6), made = 0;
        for (int attempt = 0; attempt < 80 && made < want; attempt++)
        {
            bool across = random.Next(5) < 2;
            int length = random.Next(3) == 0 ? 3 : 2, x = random.Next(across ? size - length + 1 : size), y = random.Next(across ? size : size - length + 1);
            if (across && y == 2) continue;
            if (Enumerable.Range(0, length).Any(i => cells[across ? x + i : x, across ? y : y + i] != '.')) continue;
            for (int i = 0; i < length; i++) cells[across ? x + i : x, across ? y : y + i] = (char)('B' + made);
            made++;
        }
        return Enumerable.Range(0, size).Select(y => new string(Enumerable.Range(0, size).Select(x => cells[x, y]).ToArray())).ToArray();
    }

    private static List<string> Demolitions()
    {
        // Width, height, fewest swings, how many blocks must be kept.
        var steps = new[] { (3, 4, 2, 0), (4, 4, 3, 1), (4, 5, 4, 1), (4, 5, 5, 1), (5, 5, 5, 2), (5, 5, 6, 2) };
        List<(int best, string rows)>[] found = steps.AsParallel().AsOrdered().WithDegreeOfParallelism(3).Select((level, step) => Buildings(step, level)).ToArray();
        return found.SelectMany((f, step) => f.OrderBy(l => l.best).Select(l => (step, l))).Select((l, i) => $"demolition|{i}|{l.step + 1}|{l.l.best}|{l.l.best + 2}|{l.l.rows}").ToList();
    }

    private static List<(int best, string rows)> Buildings(int step, (int width, int height, int fewest, int kept) level)
    {
        var random = new Random(70 + step);
        var found = new List<(int best, string rows)>();
        var seen = new HashSet<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (found.Count < PerDemolitionLevel && clock.Elapsed.TotalSeconds < 22)
        {
            string[] rows = RandomBuilding(random, level.width, level.height, step, level.kept);
            string text = string.Join("/", rows);
            if (!seen.Add(text) || text.Count(c => c == 'P') != level.kept) continue;
            DemolitionPlan plan;
            try { plan = new DemolitionPlan("try", 9, rows); _ = new DemolitionSession(plan); }
            catch (ArgumentException) { continue; }
            int best = DemolitionSession.Solve(plan);
            // Only buildings where hitting the foot again and again is not the answer.
            if (best < level.fewest || best > level.fewest + 1 || step > 0 && Math.Min(Greedy(plan, true), Greedy(plan, false)) <= best) continue;
            found.Add((best, text));
        }
        Console.WriteLine($"demolition step {step + 1}: {found.Count} of {seen.Count} tried, {clock.Elapsed.TotalSeconds:0} s");
        return found;
    }

    /// <summary>What a player does who only hits the foot from one side.</summary>
    private static int Greedy(DemolitionPlan plan, bool fromLeft)
    {
        var session = new DemolitionSession(plan);
        for (int i = 0; i < 9 && !session.IsComplete && !session.Failed; i++)
            for (int row = 0; row < plan.Height; row++)
                if (session.Swing(row, fromLeft).Hit) break;
        return session.IsComplete ? session.SwingsUsed : 99;
    }

    private static string[] RandomBuilding(Random random, int width, int height, int step, int kept)
    {
        var rows = new char[height][];
        for (int y = 0; y < height; y++)
        {
            rows[y] = new char[width];
            for (int x = 0; x < width; x++)
            {
                bool foot = y == height - 1;
                int roll = random.Next(100);
                rows[y][x] = roll < (foot ? 30 : 13) ? '.' : roll < (foot ? 62 : 30 + step * 3) ? 'S' : 'w';
            }
        }
        for (int i = 0; i < kept; i++) rows[height - 1 - i][random.Next(2) * (width - 1)] = 'P';
        return rows.Select(r => new string(r)).ToArray();
    }
}

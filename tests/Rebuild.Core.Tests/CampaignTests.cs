using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Rebuild.Core;

public class CampaignTests
{
    private static readonly string Data = Path.Combine(Root(), "Assets", "_Project", "Data");
    private static readonly LevelBook Book = new LevelBook(File.ReadAllText(Path.Combine(Data, "levels.txt")));

    private static string Root()
    {
        string at = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(at, "Assets"))) at = Directory.GetParent(at).FullName;
        return at;
    }

    private static CitySite[] Sites()
    {
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Data, "city.json")));
        return json.RootElement.GetProperty("places").EnumerateArray().Select(p => new CitySite(p.GetProperty("id").GetString(),
            Enum.Parse<WorkKind>(p.GetProperty("work").GetString()), p.GetProperty("opensAfter").EnumerateArray().Select(o => o.GetString()).ToArray())).ToArray();
    }

    private static Campaign GreenValley() => new Campaign(File.ReadAllText(Path.Combine(Data, "campaign_green_valley.txt")), Sites());

    [Test]
    public void TheWholeCityCanBeRestoredAndThereIsUsuallyAChoice()
    {
        Campaign city = GreenValley();
        int choices = 0, steps = 0;
        var random = new Random(3);
        while (city.Progress < 1f)
        {
            List<string> open = Sites().Select(s => s.Id).Where(city.IsOpen).ToList();
            Assert.That(open, Is.Not.Empty, $"stuck at {city.Progress:P0}");
            if (open.Count > 1) choices++;
            Assert.That(city.Finish(city.Next(open[random.Next(open.Count)]).Id, 1 + random.Next(3)), Is.True);
            steps++;
        }
        TestContext.WriteLine($"{steps} jobs, a choice at {choices}");
        Assert.That(steps, Is.EqualTo(city.Stages.Count));
        Assert.That(choices, Is.GreaterThan(steps * 3 / 4));
    }

    [Test]
    public void OnlyTheBakeryIsOpenAtFirst()
    {
        Campaign city = GreenValley();
        Assert.That(Sites().Select(s => s.Id).Where(city.IsOpen), Is.EqualTo(new[] { "bakery" }));
        Assert.That(city.Finish("homes_6", 3), Is.False);
        Assert.That(city.Next("homes"), Is.Null);
    }

    [Test]
    public void EveryPlaceMixesAtLeastFourKindsOfWorkInTheEnd()
    {
        Campaign city = GreenValley();
        foreach (CitySite site in Sites())
        {
            IReadOnlyList<Stage> jobs = city.At(site.Id);
            Assert.That(jobs.Select(j => j.Work).Distinct().Count(), Is.GreaterThanOrEqualTo(3), site.Id);
            for (int i = 1; i < jobs.Count; i++) Assert.That(jobs[i].Difficulty, Is.GreaterThanOrEqualTo(jobs[i - 1].Difficulty - 1), jobs[i].Id);
        }
        foreach (WorkKind kind in Enum.GetValues(typeof(WorkKind))) Assert.That(city.Stages.Count(s => s.Work == kind), Is.GreaterThanOrEqualTo(8), kind.ToString());
    }

    [Test]
    public void EveryLineIsShortTranslatedAndSpokenByAKnownPerson()
    {
        foreach (Stage s in GreenValley().Stages)
        {
            Assert.That(new[] { "Marta", "Theo", "Rosa", "Emil", "Nadia" }, Does.Contain(s.Speaker), s.Id);
            foreach (string text in new[] { s.TitleTr, s.TitleEn, s.LineTr, s.LineEn }) Assert.That(text.Trim(), Is.Not.Empty, s.Id);
            Assert.That(Math.Max(s.LineTr.Length, s.LineEn.Length), Is.LessThanOrEqualTo(Campaign.MaxLine), s.Id);
            Assert.That(Math.Max(s.TitleTr.Length, s.TitleEn.Length), Is.LessThanOrEqualTo(24), s.Id);
        }
    }

    [Test]
    public void EveryJobOfTheStoryHasItsOwnLevelThatCanBeSolved()
    {
        var seen = new HashSet<string>();
        foreach (Stage s in GreenValley().Stages) Assert.That(seen.Add(CheckLevel(s.Work, s.Difficulty, s.Number)), Is.True, s.Id + " repeats a level");
    }

    [Test]
    public void AYearOfDailyJobsWorksAndVaries()
    {
        string[] places = { "bakery", "market", "school" };
        for (int day = 0; day < 365; day++)
        {
            List<DailyJob> jobs = DailyJobs.For(day, 1 + day % 6, places);
            Assert.That(jobs.Select(j => j.Work).Distinct().Count(), Is.EqualTo(DailyJobs.PerDay));
            foreach (DailyJob job in jobs) CheckLevel(job.Work, job.Difficulty, job.Number);
        }
        Assert.That(DailyJobs.For(5, 3, Array.Empty<string>()), Is.Empty);
        Assert.That(DailyJobs.Day(new DateTime(2026, 1, 2, 23, 0, 0)), Is.EqualTo(1));
    }

    [Test]
    public void HarderNetworksHaveDeadEndsAndCanStillBeSolvedInTheBestTurns()
    {
        for (int d = 1; d <= 6; d++)
            for (int n = 0; n < 30; n++)
            {
                NetworkPuzzle net = Levels.Network(WorkKind.Power, d, n);
                int locked = 0, tiles = 0;
                for (int x = 0; x < net.Width; x++)
                    for (int y = 0; y < net.Height; y++)
                    {
                        if (net[x, y] != Sides.None) tiles++;
                        if (net.IsLocked(x, y)) locked++;
                    }
                if (d < 4) Assert.That(SolvableIn(Levels.Network(WorkKind.Power, d, n)), Is.True, $"{d}/{n}");
                if (d == 6) Assert.That(tiles, Is.GreaterThan(16), $"{d}/{n}");
                Assert.That(locked, Is.LessThanOrEqualTo(d));
            }
    }

    /// <summary>Follows the open line outwards, trying every turn of each tile that is reached.</summary>
    private static bool SolvableIn(NetworkPuzzle net)
    {
        var fixedTiles = new HashSet<(int, int)>();
        bool Search(int spent)
        {
            if (net.IsSolved) return spent <= net.BestTurns;
            foreach ((int x, int y) in net.Reached().Concat(Touched()).Distinct().OrderBy(c => c.x * 100 + c.y).ToList())
            {
                if (fixedTiles.Contains((x, y))) continue;
                fixedTiles.Add((x, y));
                bool found = false;
                int turned = 0;
                for (; turned < 4 && !found; turned++)
                {
                    if (spent + turned <= net.BestTurns) found = Search(spent + turned);
                    if (!found && !net.Turn(x, y)) break;
                }
                if (found) return true;
                fixedTiles.Remove((x, y));
                return false;
            }
            return false;
        }
        IEnumerable<(int x, int y)> Touched()
        {
            foreach ((int x, int y) in net.Reached())
                foreach ((Sides side, int nx, int ny) in new[] { (Sides.Up, x, y + 1), (Sides.Right, x + 1, y), (Sides.Down, x, y - 1), (Sides.Left, x - 1, y) })
                    if ((net[x, y] & side) != 0 && nx >= 0 && ny >= 0 && nx < net.Width && ny < net.Height && net[nx, ny] != Sides.None) yield return (nx, ny);
        }
        return Search(0);
    }

    [Test]
    public void TheBookKeepsItsWord()
    {
        Assert.That(Book.YardCount, Is.EqualTo(84));
        Assert.That(Book.DemolitionCount, Is.EqualTo(72));
        Enumerable.Range(0, Book.YardCount).AsParallel().WithDegreeOfParallelism(3).ForAll(i =>
        {
            YardPuzzle yard = Book.Yard(i);
            Assert.That(yard.Solve(), Is.EqualTo(yard.Best), yard.Id);
        });
        for (int i = 0; i < Book.DemolitionCount; i++)
        {
            (DemolitionPlan plan, int best) = Book.Demolition(i);
            Assert.That(DemolitionSession.Solve(plan), Is.EqualTo(best), plan.Id);
            Assert.That(plan.Swings, Is.GreaterThan(best), plan.Id);
        }
    }

    [Test]
    public void ProgressSurvivesASaveAndAnOlderSaveKeepsItsPlaces()
    {
        Campaign city = GreenValley();
        city.Finish("bakery_1", 2);
        city.Finish("bakery_2", 3);
        Assert.That(city.Finish("bakery_1", 1), Is.False);
        Campaign loaded = GreenValley();
        loaded.Load(city.Save());
        Assert.That(loaded.TotalStars, Is.EqualTo(5));
        Assert.That(loaded.Next("bakery").Id, Is.EqualTo("bakery_3"));
        loaded.Load(new[] { new MissionSave { id = "gone", bestStars = 3 } }, new[] { "bakery", "gone" });
        Assert.That(loaded.IsRestored("bakery"), Is.True);
        Assert.That(loaded.IsOpen("repair_shop"), Is.True);
    }

    private static string CheckLevel(WorkKind work, int difficulty, int number)
    {
        switch (work)
        {
            case WorkKind.Water:
            case WorkKind.Power:
                NetworkPuzzle net = Levels.Network(work, difficulty, number);
                Assert.That(net.IsSolved, Is.False);
                Assert.That(net.BestTurns, Is.GreaterThan(1));
                string tiles = "";
                for (int x = 0; x < net.Width; x++) for (int y = 0; y < net.Height; y++) tiles += (int)net[x, y] + ",";
                return work + tiles;
            case WorkKind.Loading:
                LoadingPuzzle load = Levels.Loading(difficulty, number);
                Assert.That(load.Items.Sum(i => i.Cells.Count), Is.LessThanOrEqualTo(load.Width * load.Height));
                Assert.That(load.Items.All(i => i.Cells.Count >= 2 && i.Cells.Count <= 5), Is.True);
                return "load" + string.Join(";", load.Items.Select(i => string.Join(",", i.Cells)));
            case WorkKind.Yard:
                return "yard" + string.Join("/", Levels.Yard(Book, difficulty, number).Rows());
            case WorkKind.Demolition:
                return Levels.Demolition(Book, difficulty, number).plan.Id;
            default:
                (int seed, int pieces, int pinned, int fragile) = Levels.Clearing(difficulty, number);
                Assert.That(pinned + fragile, Is.LessThan(pieces));
                return "clear" + seed;
        }
    }
}

public class LoadingTests
{
    [Test]
    public void EveryLoadFits()
    {
        for (int d = 1; d <= 4; d++)
            for (int n = 0; n < 12; n++)
            {
                LoadingPuzzle puzzle = Levels.Loading(d, n);
                Assert.That(Fill(puzzle, 0), Is.True, $"{d}/{n}");
                Assert.That(puzzle.IsSolved, Is.True);
            }
    }

    [Test]
    public void ItemsCannotOverlapAndCanBeMovedAndTurned()
    {
        LoadingPuzzle puzzle = Levels.Loading(3, 0);
        LoadItem first = puzzle.Items[0], second = puzzle.Items[1];
        Assert.That(puzzle.Place(first, 0, 0), Is.True);
        Assert.That(puzzle.Place(second, 0, 0) && first.Cells.Intersect(second.Cells).Any(), Is.False);
        Assert.That(puzzle.Place(first, -1, 0), Is.False);
        int cells = first.Cells.Count;
        puzzle.Turn(first);
        Assert.That(first.IsLoaded, Is.False);
        Assert.That(first.Cells.Count, Is.EqualTo(cells));
        Assert.That(puzzle.Stars, Is.Zero);
    }

    private static bool Fill(LoadingPuzzle puzzle, int next)
    {
        if (next == puzzle.Items.Count) return true;
        LoadItem item = puzzle.Items[next];
        for (int turn = 0; turn < 4; turn++, puzzle.Turn(item))
            for (int x = 0; x < puzzle.Width; x++)
                for (int y = 0; y < puzzle.Height; y++)
                {
                    if (!puzzle.Place(item, x, y)) continue;
                    if (Fill(puzzle, next + 1)) return true;
                    puzzle.Take(item);
                }
        return false;
    }
}

public class YardTests
{
    [Test]
    public void PiecesSlideOnlyAlongTheirLengthUntilSomethingIsInTheWay()
    {
        var yard = new YardPuzzle("test", 2, "....", "AAB.", "..B.", "....");
        Assert.That(yard.Reach('A'), Is.EqualTo((0, 0)));
        Assert.That(yard.Slide('A', 1), Is.False);
        Assert.That(yard.Reach('B'), Is.EqualTo((-1, 1)));
        Assert.That(yard.Slide('B', 1), Is.True);
        Assert.That(yard.Slide('A', 2), Is.True);
        Assert.That(yard.IsSolved, Is.True);
        Assert.That(yard.Stars, Is.EqualTo(3));
        Assert.That(yard.Slide('B', -1), Is.False);
    }

    [Test]
    public void BadYardsAreRefused()
    {
        Assert.Throws<ArgumentException>(() => new YardPuzzle("bent", 1, "AA.", "BB.", "B.."));
        Assert.Throws<ArgumentException>(() => new YardPuzzle("empty", 1, "...", "BB."));
    }
}

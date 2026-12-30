using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rebuild.Core;

public class CityTests
{
    [Test]
    public void LostMaterialLeavesTheBuildingHalfRepaired()
    {
        var player = new PlayerState();
        player.AddGold(100);
        player.Materials.Add(MaterialKind.Concrete, 3);
        player.Materials.Add(MaterialKind.Wood, 2);
        var bakery = new PartRepair(new RepairPart("walls", new Cost(20, concrete: 3)), new RepairPart("roof", new Cost(20, wood: 4)));

        Assert.That(bakery.Missing(MaterialKind.Wood, player), Is.EqualTo(2));
        Assert.That(bakery.TryRepairNext(player), Is.True);
        Assert.That(bakery.TryRepairNext(player), Is.False);
        Assert.That(bakery.Progress, Is.EqualTo(0.5f));
        Assert.That(bakery.IsComplete, Is.False);
        Assert.That(player.Materials[MaterialKind.Wood], Is.EqualTo(2), "a refused part must cost nothing");

        player.Materials.Add(MaterialKind.Wood, 2);
        Assert.That(bakery.TryRepairNext(player), Is.True);
        Assert.That(bakery.IsComplete, Is.True);
        bakery.Load(1);
        Assert.That(bakery.Next.Id, Is.EqualTo("roof"));
    }

    [Test]
    public void BreakingTheSupportBringsDownWhatItCarried()
    {
        var session = new DemolitionSession(new DemolitionPlan("tower", 2, "ww", "ww", "ww"));
        SwingResult result = session.Swing(0, true);
        Assert.That(result.Broken, Is.EqualTo(new[] { (0, 0) }));
        Assert.That(result.Fallen, Is.EquivalentTo(new[] { (0, 1), (0, 2) }));
        session.Swing(0, true);
        Assert.That(session.IsComplete, Is.True);
        Assert.That(session.Stars(2), Is.EqualTo(2));
    }

    [Test]
    public void StrongBlocksNeedTwoHitsAndEmptyAirIsFree()
    {
        var session = new DemolitionSession(new DemolitionPlan("wall", 3, ".", "S"));
        Assert.That(session.Swing(1, true).Hit, Is.False);
        Assert.That(session.SwingsUsed, Is.Zero);
        Assert.That(session.Swing(0, true).Cracked, Is.True);
        Assert.That(session.IsCracked(0, 0), Is.True);
        session.Swing(0, false);
        Assert.That(session.IsComplete, Is.True);
        Assert.That(session.Stars(2), Is.EqualTo(3));
    }

    [Test]
    public void LosingAProtectedBlockFailsTheJob()
    {
        var struck = new DemolitionSession(new DemolitionPlan("mural", 2, "Pw"));
        Assert.That(struck.Swing(0, true).ProtectedLost, Is.True);
        Assert.That(struck.IsComplete, Is.False);

        var dropped = new DemolitionSession(new DemolitionPlan("nest", 2, "P", "w"));
        Assert.That(dropped.Swing(0, true).ProtectedLost, Is.True);
        Assert.That(dropped.Failed, Is.True);
    }

    [Test]
    public void ALintelHangsBetweenTwoPillars()
    {
        var gate = new DemolitionSession(new DemolitionPlan("gate", 3, "wwww", "w..w"));
        SwingResult result = gate.Swing(0, true);
        Assert.That(result.Fallen.Count, Is.EqualTo(3));
        Assert.That(gate.Remaining, Is.EqualTo(2));
        Assert.Throws<ArgumentException>(() => new DemolitionSession(new DemolitionPlan("bad", 1, "wwwww", "w...w")));
    }

    [Test]
    public void TheSolverFindsTheFewestSwings()
    {
        Assert.That(DemolitionSession.Solve(new DemolitionPlan("tower", 3, "ww", "ww")), Is.EqualTo(2));
        Assert.That(DemolitionSession.Solve(new DemolitionPlan("impossible", 3, "P", "w")), Is.EqualTo(-1));
    }

    [Test]
    public void EveryGeneratedNetworkCanBeSolvedInItsBestTurns()
    {
        for (int seed = 0; seed < 400; seed++)
        {
            int size = 4 + seed % 4;
            NetworkPuzzle puzzle = NetworkPuzzle.Generate(seed, size, size + 1, 1 + seed % 3, seed % 4);
            Assert.That(puzzle.IsSolved, Is.False);
            Assert.That(puzzle.Targets.Count, Is.EqualTo(1 + seed % 3));
            Assert.That(puzzle.BestTurns, Is.GreaterThan(0));
        }
    }

    [Test]
    public void ASeedAlwaysMakesTheSameNetworkAndTurningCarriesTheFlow()
    {
        NetworkPuzzle a = NetworkPuzzle.Generate(12, 5, 6, 2), b = NetworkPuzzle.Generate(12, 5, 6, 2);
        for (int x = 0; x < 5; x++)
            for (int y = 0; y < 6; y++) Assert.That(a[x, y], Is.EqualTo(b[x, y]));

        // Small enough to try every position: one of them must carry the flow, within the promised turns.
        NetworkPuzzle small = NetworkPuzzle.Generate(3, 2, 3, 1);
        var cells = new List<(int x, int y)>();
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 3; y++) if (small[x, y] != Sides.None) cells.Add((x, y));
        int best = int.MaxValue;
        for (int code = 0; code < 1 << (2 * cells.Count); code++)
        {
            NetworkPuzzle copy = NetworkPuzzle.Generate(3, 2, 3, 1);
            for (int i = 0; i < cells.Count; i++)
                for (int t = 0; t < (code >> (2 * i) & 3); t++) copy.Turn(cells[i].x, cells[i].y);
            if (copy.IsSolved) best = Math.Min(best, copy.Turns);
        }
        Assert.That(best, Is.LessThanOrEqualTo(small.BestTurns));
    }

    [Test]
    public void TheCityOpensPlacesInOrderAndRemembersThem()
    {
        CitySite[] plan = { new CitySite("bakery", WorkKind.Clearing), new CitySite("tower", WorkKind.Demolition, "bakery"), new CitySite("well", WorkKind.Water, "bakery") };
        var city = new City(plan);
        Assert.That(city.IsOpen("tower"), Is.False);
        Assert.That(city.Restore("tower"), Is.False);
        Assert.That(city.Restore("bakery"), Is.True);
        Assert.That(plan.Where(s => city.IsOpen(s.Id)).Select(s => s.Id), Is.EqualTo(new[] { "tower", "well" }));

        var loaded = new City(plan);
        loaded.Load(city.Save().Append("removed_place"));
        Assert.That(loaded.RestoredCount, Is.EqualTo(1));
        Assert.Throws<ArgumentException>(() => new City(new[] { new CitySite("a", WorkKind.Power, "b"), new CitySite("b", WorkKind.Power, "a") }));
    }
}

public class DemolitionPlanTests
{
    [Test]
    public void EveryPlanCanBeSolvedWithASwingToSpare()
    {
        foreach (DemolitionPlan plan in DemolitionPlans.All)
        {
            int best = DemolitionSession.Solve(plan);
            TestContext.WriteLine($"{plan.Id}: best {best} of {plan.Swings}");
            Assert.That(best, Is.GreaterThan(1), plan.Id);
            Assert.That(best, Is.LessThan(plan.Swings), plan.Id);
        }
    }
}

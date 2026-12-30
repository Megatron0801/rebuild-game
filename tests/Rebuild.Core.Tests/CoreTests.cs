using System;
using System.Collections.Generic;
using System.Text.Json;
using NUnit.Framework;
using Rebuild.Core;

public class CoreTests
{
    private static MissionDefinition Mission(params DebrisDefinition[] debris) =>
        new MissionDefinition("m1", debris, 60f, 0, 500, 120);

    private static MissionSession TwoPieces() => new MissionSession(Mission(
        new DebrisDefinition("beam", MaterialKind.Wood, 4),
        new DebrisDefinition("slab", MaterialKind.Concrete, 5, "beam")));

    [Test]
    public void PinnedDebrisCannotBeLiftedUntilThePieceAboveIsGone()
    {
        MissionSession session = TwoPieces();
        Assert.That(session.CanLift("slab"), Is.False);
        Assert.That(session.Sort("slab", MaterialKind.Concrete), Is.EqualTo(SortOutcome.Rejected));
        Assert.That(session.Sort("beam", MaterialKind.Wood), Is.EqualTo(SortOutcome.Correct));
        Assert.That(session.CanLift("slab"), Is.True);
        Assert.That(session.Progress, Is.EqualTo(0.5f));
    }

    [Test]
    public void PerfectRunEarnsThreeStars()
    {
        MissionSession session = TwoPieces();
        session.Tick(60f);
        session.Sort("beam", MaterialKind.Wood);
        Assert.That(session.Stars, Is.Zero);
        session.Sort("slab", MaterialKind.Concrete);
        Assert.That(session.Stars, Is.EqualTo(3));
    }

    [Test]
    public void SlowAndWastefulRunStillWins()
    {
        MissionSession session = TwoPieces();
        session.Tick(61f);
        session.Sort("beam", MaterialKind.Wood);
        Assert.That(session.Sort("slab", MaterialKind.Glass), Is.EqualTo(SortOutcome.Mixed));
        Assert.That(session.Waste, Is.EqualTo(3));
        Assert.That(session.Collected(MaterialKind.Concrete), Is.EqualTo(2));
        Assert.That(session.IsComplete, Is.True);
        Assert.That(session.Stars, Is.EqualTo(1));
    }

    [Test]
    public void RewardsAreGivenOnlyOnceAndOnlyAfterCompletion()
    {
        var player = new PlayerState();
        MissionSession session = TwoPieces();
        Assert.That(session.TryClaimRewards(player), Is.False);
        session.Sort("beam", MaterialKind.Wood);
        session.Sort("slab", MaterialKind.Concrete);
        Assert.That(session.TryClaimRewards(player), Is.True);
        Assert.That(session.TryClaimRewards(player), Is.False);
        Assert.That(player.Gold, Is.EqualTo(500));
        Assert.That(player.Scrap[MaterialKind.Wood], Is.EqualTo(4));
        Assert.That(player.Level, Is.EqualTo(2));
    }

    [Test]
    public void UnsolvableLevelsAreRejectedAtLoad()
    {
        Assert.Throws<ArgumentException>(() => new MissionSession(Mission(
            new DebrisDefinition("a", MaterialKind.Wood, 1, "b"),
            new DebrisDefinition("b", MaterialKind.Wood, 1, "a"))));
        Assert.Throws<ArgumentException>(() => new MissionSession(Mission(
            new DebrisDefinition("a", MaterialKind.Wood, 1, "missing"))));
        Assert.Throws<ArgumentException>(() => new MissionSession(Mission(
            new DebrisDefinition("a", MaterialKind.Wood, 1),
            new DebrisDefinition("a", MaterialKind.Metal, 1))));
    }

    [Test]
    public void RecyclerKeepsOddScrapAndCatchesUpOnLongFrames()
    {
        var player = new PlayerState();
        player.Scrap.Add(MaterialKind.Metal, 7);
        var recycler = new Recycler(player, 2f);
        Assert.That(recycler.TryStart(MaterialKind.Metal), Is.True);
        Assert.That(recycler.TryStart(MaterialKind.Metal), Is.False);
        Assert.That(player.Scrap[MaterialKind.Metal], Is.EqualTo(1));
        recycler.Tick(1f);
        Assert.That(recycler.UnitProgress, Is.EqualTo(0.5f));
        recycler.Tick(3f);
        Assert.That(player.Materials[MaterialKind.Metal], Is.EqualTo(2));
        recycler.Tick(100f);
        Assert.That(player.Materials[MaterialKind.Metal], Is.EqualTo(3));
        Assert.That(recycler.IsRunning, Is.False);
    }

    [Test]
    public void CancellingTheRecyclerReturnsUnfinishedScrap()
    {
        var player = new PlayerState();
        player.Scrap.Add(MaterialKind.Glass, 6);
        var recycler = new Recycler(player, 1f);
        recycler.TryStart(MaterialKind.Glass);
        recycler.Tick(1f);
        recycler.Cancel();
        Assert.That(player.Materials[MaterialKind.Glass], Is.EqualTo(1));
        Assert.That(player.Scrap[MaterialKind.Glass], Is.EqualTo(4));
    }

    [Test]
    public void FailedPaymentTakesNothing()
    {
        var player = new PlayerState();
        player.AddGold(100);
        player.Materials.Add(MaterialKind.Wood, 5);
        Assert.That(player.TryPay(new Cost(50, wood: 5, metal: 1)), Is.False);
        Assert.That(player.Gold, Is.EqualTo(100));
        Assert.That(player.Materials[MaterialKind.Wood], Is.EqualTo(5));
    }

    [Test]
    public void BuildingUpgradesStepByStepAndStopsAtTheLastStage()
    {
        var player = new PlayerState();
        player.AddGold(30);
        var house = new Building("house", new[] { new Cost(10), new Cost(20) });
        var stages = new List<BuildingStage>();
        house.StageChanged += (_, after) => stages.Add(after);
        Assert.That(house.TryUpgrade(player), Is.True);
        Assert.That(house.TryUpgrade(player), Is.True);
        Assert.That(house.TryUpgrade(player), Is.False);
        Assert.That(stages, Is.EqualTo(new[] { BuildingStage.Repaired, BuildingStage.Active }));
        Assert.That(player.Gold, Is.Zero);
    }

    [TestCase(0, 1)]
    [TestCase(99, 1)]
    [TestCase(100, 2)]
    [TestCase(299, 2)]
    [TestCase(300, 3)]
    [TestCase(int.MaxValue, 6554)]
    public void LevelFollowsExperience(int experience, int level)
    {
        var player = new PlayerState();
        player.AddExperience(experience);
        Assert.That(player.Level, Is.EqualTo(level));
    }

    [Test]
    public void SaveRoundTripKeepsProgressAndAnUnfinishedBatch()
    {
        var player = new PlayerState();
        player.AddGold(40);
        player.AddExperience(150);
        player.Scrap.Add(MaterialKind.Wood, 6);
        var recycler = new Recycler(player, 1f);
        recycler.TryStart(MaterialKind.Wood);
        recycler.Tick(1f);
        var house = new Building("house", new[] { new Cost(10) });
        house.TryUpgrade(player);

        SaveData saved = SaveData.Capture(player, recycler, new[] { house },
            new[] { new MissionSave { id = "m1", bestStars = 2 } });
        var options = new JsonSerializerOptions { IncludeFields = true };
        SaveData loaded = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(saved, options), options);

        var player2 = new PlayerState();
        var house2 = new Building("house", new[] { new Cost(10) });
        loaded.Restore(player2, new[] { house2 });
        Assert.That(player2.Gold, Is.EqualTo(30));
        Assert.That(player2.Level, Is.EqualTo(2));
        Assert.That(player2.Scrap[MaterialKind.Wood], Is.EqualTo(4));
        Assert.That(player2.Materials[MaterialKind.Wood], Is.EqualTo(1));
        Assert.That(house2.Stage, Is.EqualTo(BuildingStage.Repaired));
        Assert.That(loaded.missions[0].bestStars, Is.EqualTo(2));
    }

    [Test]
    public void DamagedSaveValuesAreClampedAndNewerSavesRefused()
    {
        var player = new PlayerState();
        var house = new Building("house", new[] { new Cost(10) });
        var data = new SaveData { gold = -5, scrap = null, materials = new[] { -1, 3 } };
        data.buildings.Add(new BuildingSave { id = "house", stage = 99 });
        data.Restore(player, new[] { house });
        Assert.That(player.Gold, Is.Zero);
        Assert.That(player.Materials[MaterialKind.Metal], Is.EqualTo(3));
        Assert.That(house.Stage, Is.EqualTo(BuildingStage.Repaired));
        Assert.Throws<NotSupportedException>(() =>
            new SaveData { version = SaveData.CurrentVersion + 1 }.Restore(player, new[] { house }));
    }
}

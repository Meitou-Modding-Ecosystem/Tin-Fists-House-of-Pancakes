using HouseOfPancakes.Cooking;
using HouseOfPancakes.Recipes;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace HouseOfPancakes.Tests;

public sealed class CookingExperienceTests
{
    static readonly XpService Xp = new(GameConstants.Default, BodyOptions.Default);

    static Errand Stop(bool cooking = true) =>
        new(0, new Queue<Leg>([new Leg(default, DishValue.CookHours, (_, _) => true, cooking)]));

    sealed class Filter : IExperienceFilter
    {
        public List<ExperienceGain> Gains { get; } = [];

        public float Gain(World world, in ExperienceGain gain)
        {
            Gains.Add(gain);
            return gain.Amount * 2;
        }
    }

    [Fact]
    public void Cooking_earns_filterable_work_at_the_stove_rate_as_the_dish_progresses()
    {
        using var world = new DiningRig().World;
        var filter = new Filter();
        world.AddSystem(filter);
        var race = new RaceData();
        race.StatMultipliers[(int)StatsEnumerated.Cooking] = 1.2f;
        var stats = new CharacterStats();
        var cook = new CharacterCold { Stats = stats, Race = race };
        var who = world.Characters.Spawn(new CharacterHot { Health = 100 }, cook, 0);
        var errand = Stop();
        errand.Begin(0);
        double half = DishValue.CookHours / 2;
        errand.Train(half, cook, Xp);

        var gain = Assert.Single(filter.Gains);
        Assert.Equal(who, gain.Character);
        Assert.Equal(StatsEnumerated.Cooking, gain.Skill);
        Assert.Equal(ExperienceSource.Work, gain.Source);
        var expected = new CharacterStats();
        void HalfDish() => Xp.Continuous(expected, race, StatsEnumerated.Cooking, (float)(half * World.SecondsPerGameHour),
            0.5f * 2, ExperienceSource.Work);
        HalfDish();
        Assert.Equal(expected.Stored(StatsEnumerated.Cooking), stats.Stored(StatsEnumerated.Cooking), 5);

        errand.Train(half, cook, Xp);
        errand.Train(half / 2, cook, Xp);
        errand.Train(1, cook, Xp);
        HalfDish();
        Assert.Equal(2, filter.Gains.Count);
        Assert.Equal(expected.Stored(StatsEnumerated.Cooking), stats.Stored(StatsEnumerated.Cooking), 5);
    }

    [Fact]
    public void Walking_handling_and_time_away_from_the_stove_earn_nothing()
    {
        var stats = new CharacterStats();
        var race = new RaceData();
        var cook = new CharacterCold { Stats = stats, Race = race };
        var handling = Stop(false);
        handling.Begin(0);
        handling.Train(1, cook, Xp);
        var errand = Stop();
        errand.Train(1, cook, Xp);
        Assert.Equal(new CharacterStats().Stored(StatsEnumerated.Cooking), stats.Stored(StatsEnumerated.Cooking));

        errand.Begin(1);
        double half = DishValue.CookHours / 2;
        errand.Train(1 + half, null, Xp);
        errand.Train(1 + DishValue.CookHours, cook, Xp);
        var expected = Xp.Continuous(new CharacterStats(), race, StatsEnumerated.Cooking,
            (float)(half * World.SecondsPerGameHour), 0.5f, ExperienceSource.Work);
        Assert.Equal(expected, stats.Stored(StatsEnumerated.Cooking), 5);
    }
}

using HouseOfPancakes.Cooking;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Guests;

/// <summary>
/// A player character at a squad meal.
/// </summary>
public sealed class Diner
{
    /// <summary>
    /// Who it is.
    /// </summary>
    public LastingId Who { get; init; }

    /// <summary>
    /// The dining table's site id.
    /// </summary>
    public string Table { get; init; } = "";

    /// <summary>
    /// The chair it sits on; null for a floor seat.
    /// </summary>
    public string? Chair { get; set; }

    /// <summary>
    /// Its floor seat round the table, when it has no chair.
    /// </summary>
    public int Spot { get; set; }

    /// <summary>
    /// The tick it finishes its dish; -1 until it sits down.
    /// </summary>
    public long EatenAt { get; set; } = -1;

    /// <summary>
    /// Whether it sits at the table now (not saved: seen again after a load).
    /// </summary>
    public bool Sitting { get; set; }
}

/// <summary>
/// Squad meals (docs/house-of-pancakes.md "Squad meals"): the player's characters sent to a dining table by its Eat here button sit at its chairs
/// (on the floor when there are too few) and each eats a dish, its own or one in the base's serving tables or stoves that no guest is waiting
/// for. No bill.
/// The meal goal (task type 5305) holds them from the walk to the last bite: other mods read the meal by that row.
/// </summary>
public sealed class Meals(Dining dining, Func<string, string> nameOf, RngPurpose purpose = default) : IModGoal
{
    #region State

    /// <summary>
    /// The meal goal's task type, also the row its walks and sitting run on (README "Numbers").
    /// </summary>
    public static readonly TaskType Row = (TaskType)Ids.MealGoalType;

    /// <summary>
    /// The diners, by lasting id.
    /// </summary>
    readonly Dictionary<ulong, Diner> _diners = [];

    /// <summary>
    /// The diners by character id, for the chooser's asks (made at each step and each new meal).
    /// </summary>
    Dictionary<CharacterId, Diner> _present = [];

    /// <summary>
    /// The salt of a diner's eating time.
    /// </summary>
    const ulong EatSalt = 0x5E47_EA75;

    /// <summary>
    /// The diners.
    /// </summary>
    public IReadOnlyCollection<Diner> Diners => _diners.Values;

    /// <summary>
    /// The tables a meal holds.
    /// </summary>
    public IEnumerable<string> Tables => _diners.Values.Select(d => d.Table).Distinct(StringComparer.Ordinal);

    /// <summary>
    /// The chairs diners hold.
    /// </summary>
    public IEnumerable<string> Chairs => _diners.Values.Select(d => d.Chair).OfType<string>();

    /// <summary>
    /// Puts back a diner read from a save.
    /// </summary>
    public void Restore(Diner diner) => _diners[diner.Who.Value] = diner;

    /// <summary>
    /// The diner who is this character; null for none.
    /// </summary>
    public Diner? DinerOf(CharacterId id) => _present.GetValueOrDefault(id);

    #endregion

    #region Starting a meal

    /// <summary>
    /// The Eat here button: of <paramref name="ids"/>, the table owner's living characters not already at a meal or a guest sit down at the table,
    /// as many as it has seats free and dishes to eat. The player is told when nobody was selected, guests hold the table, or dishes ran short.
    /// </summary>
    public void Ask(World world, string tableId, IReadOnlyList<CharacterId> ids)
    {
        if (world.Buildings.Find(tableId) is not { } table || !Seating.IsTable(world, table)) return;
        if (ids.Count == 0)
        {
            Played.Post(world, table.Owner, "Select your people first, then press Eat here.");
            return;
        }

        if (dining.Parties.Any(p => p.Table == table.Id))
        {
            Played.Post(world, table.Owner, "Guests are eating at that table.");
            return;
        }

        var seated = Join(world, table, ids, out int hungry);
        GiveChairs(world, table, seated);
        GiveSpots(world, table, seated);
        Present(world);
        if (hungry == 0) return;

        Played.Post(world, table.Owner, hungry == 1 ? "There is no dish for one of them." : $"There are no dishes for {hungry} of them.");
    }

    /// <summary>
    /// Makes diners of the characters that may sit at the table: each needs a free seat and a dish of its own or a spare one.
    /// </summary>
    List<Diner> Join(World world, BuildSite table, IReadOnlyList<CharacterId> ids, out int hungry)
    {
        hungry = 0;
        int free = Seating.SeatsOf(table.Record) - _diners.Values.Count(d => d.Table == table.Id);
        int spare = Spare(world, table).Count();
        var seated = new List<Diner>();
        foreach (var id in ids)
        {
            if (seated.Count >= free) break;
            if (!world.Characters.TryResolveNext(id, out int slot) || !MayDine(world, slot, id, table.Owner)) continue;

            var cold = world.Characters.Cold(slot)!;
            if (OwnDish(cold) is null && spare-- <= 0)
            {
                hungry++;
                continue;
            }

            var diner = new Diner { Who = world.LastingIds.GetOrGive(id), Table = table.Id };
            _diners[diner.Who.Value] = diner;
            seated.Add(diner);
        }

        return seated;
    }

    /// <summary>
    /// Whether a character may sit down to a meal at a table of <paramref name="owner"/>'s: one of that faction's, alive, not at a meal already and
    /// not a guest.
    /// </summary>
    bool MayDine(World world, int slot, CharacterId id, int owner)
    {
        if (world.Characters.Cold(slot) is not { } cold || cold.Faction != owner || !world.Characters.Next[slot].Alive) return false;

        return !_present.ContainsKey(id) && dining.GuestOf(id) is null;
    }

    /// <summary>
    /// Gives each new diner a free chair of the table, one no guest or diner holds and the game would seat it on.
    /// </summary>
    void GiveChairs(World world, BuildSite table, IReadOnlyList<Diner> diners)
    {
        var held = dining.Guests.Where(g => g.Phase != GuestPhase.Done).Select(g => g.Chair).OfType<string>().Concat(Chairs)
            .ToHashSet(StringComparer.Ordinal);
        var free = new Queue<BuildSite>(Guests.Chairs.Round(world, table).Where(c => !held.Contains(c.Id)));
        foreach (var diner in diners)
        {
            while (diner.Chair is null && free.TryDequeue(out var chair))
            {
                if (CanSit(world, diner, chair.Id)) diner.Chair = chair.Id;
            }
        }
    }

    /// <summary>
    /// Whether the game would seat a diner on a chair now.
    /// </summary>
    static bool CanSit(World world, Diner diner, string chair)
    {
        var who = world.LastingIds.Find(diner.Who);
        if (Guests.Chairs.Production(world) is not { } production || !world.Characters.TryResolveNext(who, out int slot)) return true;

        return production.CanSit(world, slot, chair) == SeatAnswer.Seated;
    }

    /// <summary>
    /// Gives each new diner without a chair a floor seat no other diner at the table has, those clear of the chairs first.
    /// </summary>
    void GiveSpots(World world, BuildSite table, IReadOnlyList<Diner> diners)
    {
        var taken = _diners.Values.Where(d => d.Table == table.Id && d.Chair is null && !diners.Contains(d)).Select(d => d.Spot).ToHashSet();
        var chairs = _diners.Values.Where(d => d.Table == table.Id).Select(d => d.Chair is null ? null : world.Buildings.Find(d.Chair))
            .OfType<BuildSite>().Select(c => c.Position).ToList();
        var spots = new Queue<int>(Enumerable.Range(0, Math.Max(Seating.SeatsOf(table.Record), 1))
            .Where(spot => !taken.Contains(spot))
            .OrderBy(spot => chairs.Any(at => Base.Flat(dining.Seats.SeatAt(world, table, spot), at) <= Guests.Chairs.Clear))
            .ThenBy(spot => spot));
        foreach (var diner in diners.Where(d => d.Chair is null)) diner.Spot = spots.TryDequeue(out int spot) ? spot : 0;
    }

    #endregion

    #region Stepping

    /// <summary>
    /// Each diner sits down once at its seat, eats for 10 to 30 seconds and gets up fed; one whose table or self is gone leaves the meal.
    /// </summary>
    public void Step(World world)
    {
        Present(world);
        foreach (var diner in _diners.Values.OrderBy(d => d.Who.Value).ToList())
        {
            var who = world.LastingIds.Find(diner.Who);
            if (!world.Characters.TryResolveNext(who, out int slot) || !world.Characters.Next[slot].Alive)
            {
                Leave(world, diner);
                continue;
            }

            if (world.Buildings.Find(diner.Table) is not { } table || !Seating.IsTable(world, table))
            {
                Leave(world, diner);
                continue;
            }

            if (diner.EatenAt >= 0 && world.Tick >= diner.EatenAt) Eat(world, slot, diner, table);
            else KeepSeated(world, slot, diner, table);
        }

        Present(world);
    }

    /// <summary>
    /// A diner sits once the game has put it on its chair, or once it stands at its floor seat; the first time, its meal starts.
    /// </summary>
    void KeepSeated(World world, int slot, Diner diner, BuildSite table)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        if (diner.Chair is { } chair)
        {
            bool onIt = hot.Task == (byte)CharacterTask.Operate && world.Characters.Cold(slot)?.OperateSite == chair;
            diner.Sitting = onIt && world.Buildings.Find(chair) is { } site && Base.Flat(hot.Position, site.Position) <= Dining.OnChair;
        }
        else if (!diner.Sitting && ModGoals.Holds(world, slot, Row) && hot.Task != (byte)CharacterTask.GoTo
            && Base.Flat(hot.Position, dining.Seats.SeatAt(world, table, diner.Spot)) <= Dining.Reach)
        {
            Sit(world, slot, diner, table);
        }

        if (diner.Sitting && diner.EatenAt < 0) diner.EatenAt = world.Tick + Delay(world, diner);
    }

    /// <summary>
    /// Sits a diner on its floor seat, facing the table, resting on the meal's row.
    /// </summary>
    void Sit(World world, int slot, Diner diner, BuildSite table)
    {
        var seat = dining.Seats.SeatAt(world, table, diner.Spot);
        ref var hot = ref world.Characters.Next[slot];
        hot.Position = seat;
        hot.Yaw = Seating.FacingTable(table, seat);
        diner.Sitting = TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Rest, Row, TaskSource.Goal)) == StartResult.Started;
    }

    /// <summary>
    /// The diner eats its dish (its own, else a spare one from the serving tables): the dish is used up and feeds what it holds, then the meal
    /// ends. With no dish left anywhere it gets up hungry and the player is told.
    /// </summary>
    void Eat(World world, int slot, Diner diner, BuildSite table)
    {
        var cold = world.Characters.Cold(slot)!;
        var meal = MealOf(world, cold, table);
        if (meal.Dish is null)
        {
            Played.Post(world, cold.Faction, $"{cold.Name} found no dish to eat.");
            Leave(world, diner);
            return;
        }

        string name = Dishes.KeyOf(meal.Dish) is { } key ? nameOf(key) : meal.Dish.ShownName();
        Feed(cold, meal.Dish);
        meal.Store.RemoveOne(meal.Dish);
        world.Floaters?.Enqueue(Floater.Text(world.Characters.IdOf(slot), world.Characters.Next[slot].Position, $"Ate {name}"));
        Leave(world, diner);
    }

    /// <summary>
    /// Feeds what a dish holds (its charges are its nutrition, a hundredth of a hunger point each, as the game's bites count them), up to a full
    /// stomach.
    /// </summary>
    static void Feed(CharacterCold cold, ItemInstance dish)
    {
        if (cold.Medical is not { } medical) return;

        float room = MedicalState.MaxHunger - medical.Hunger - medical.Fed;
        medical.Feed(Math.Min(dish.Charges * 0.01f, room));
    }

    /// <summary>
    /// The diner leaves the meal: its goal ends, and it gets up.
    /// </summary>
    void Leave(World world, Diner diner)
    {
        _diners.Remove(diner.Who.Value);
        var who = world.LastingIds.Find(diner.Who);
        if (world.Characters.TryResolveNext(who, out int slot) && ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);
    }

    /// <summary>
    /// The diners by character id.
    /// </summary>
    void Present(World world)
    {
        var present = new Dictionary<CharacterId, Diner>();
        foreach (var diner in _diners.Values)
        {
            var who = world.LastingIds.Find(diner.Who);
            if (!who.IsNone) present[who] = diner;
        }

        _present = present;
    }

    /// <summary>
    /// A wait of <see cref="Dining.FewestSeconds"/> to <see cref="Dining.MostSeconds"/> in ticks, rolled for a diner.
    /// </summary>
    long Delay(World world, Diner diner)
    {
        float roll = Rng.Float(Rng.Hash(world.Seed, diner.Who.Value, purpose, EatSalt ^ (ulong)world.Tick));
        float seconds = Dining.FewestSeconds + roll * (Dining.MostSeconds - Dining.FewestSeconds);
        return (long)Math.Ceiling(seconds / world.TickSeconds);
    }

    #endregion

    #region Dishes

    /// <summary>
    /// The recipe key of the dish a seated diner eats, as <see cref="Eat"/> would pick it now; null before it sits, or with no dish to eat.
    /// </summary>
    public string? DishKeyOf(World world, Diner diner)
    {
        if (!diner.Sitting || diner.EatenAt < 0 || world.Buildings.Find(diner.Table) is not { } table) return null;
        if (!world.Characters.TryResolveNext(world.LastingIds.Find(diner.Who), out int slot) || world.Characters.Cold(slot) is not { } cold)
            return null;

        return MealOf(world, cold, table).Dish is { } dish ? Dishes.KeyOf(dish) : null;
    }

    /// <summary>
    /// The dish a diner eats and the store it comes from: its own, else the first spare one of the table's base; no dish when there is none.
    /// </summary>
    (Inventory Store, ItemInstance? Dish) MealOf(World world, CharacterCold cold, BuildSite table) =>
        OwnDish(cold) is { } own ? (cold.Inventory!, own) : Spare(world, table).Select(m => (m.Store, (ItemInstance?)m.Dish)).FirstOrDefault();

    /// <summary>
    /// The first dish a character carries; null for none.
    /// </summary>
    static ItemInstance? OwnDish(CharacterCold cold) => cold.Inventory?.Items.FirstOrDefault(Dishes.IsDish);

    /// <summary>
    /// The dishes in the table's base's serving tables, then its stoves, that no guest is waiting for, nearest first: of each recipe, those past
    /// the number ordered.
    /// </summary>
    IEnumerable<(Inventory Store, ItemInstance Dish)> Spare(World world, BuildSite table)
    {
        var wanted = dining.Wanted(table.Owner).ToDictionary(w => w.Key, w => w.Count, StringComparer.Ordinal);
        var servers = Base.PiecesOf(world, table)
            .Where(p => Base.HoldsDishes(p.Record))
            .OrderBy(p => !Base.IsServingTable(p.Record))
            .ThenBy(p => Base.Flat(p.Position, table.Position))
            .ThenBy(p => p.Id, StringComparer.Ordinal);
        foreach (var site in servers)
        {
            if (Goods.StoreOf(world, site) is not { } store) continue;

            foreach (var dish in store.Items.Where(Dishes.IsDish).ToList())
            {
                string key = Dishes.KeyOf(dish) ?? "";
                if (wanted.TryGetValue(key, out int count) && count > 0) wanted[key] = count - 1;
                else yield return (store, dish);
            }
        }
    }

    #endregion

    #region Goal

    /// <inheritdoc />
    float IModGoal.Desire(in ModGoalAsk ask) => _present.ContainsKey(ask.Id) ? Dining.Want : 0;

    /// <summary>
    /// Walks the diner to its seat: the game seats it on its chair, or it walks to its floor seat (sitting there when it is close).
    /// </summary>
    bool IModGoal.Start(World world, in ModGoalStart ask)
    {
        if (!_present.TryGetValue(ask.Id, out var diner) || world.Buildings.Find(diner.Table) is not { } table) return false;
        if (diner.Chair is { } chair && Guests.Chairs.Production(world)?.SitOn(world, ask.Slot, chair, Row, TaskSource.Goal) == SeatAnswer.Seated)
            return true;

        diner.Chair = null;
        var seat = dining.Seats.SeatAt(world, table, diner.Spot);
        if (Base.Flat(world.Characters.Next[ask.Slot].Position, seat) > Dining.Reach)
            return TaskStart.Walk(world, ask.Slot, seat, SpeedMode.Walk, Row, TaskSource.Goal) == StartResult.Started;

        Sit(world, ask.Slot, diner, table);
        return diner.Sitting;
    }

    /// <summary>
    /// An order, a fight or anything else that takes the diner ends its meal.
    /// </summary>
    void IModGoal.End(World world, int slot, CharacterId id, TaskType type, ModGoalEnd why)
    {
        if (_present.Remove(id, out var diner)) _diners.Remove(diner.Who.Value);
    }

    #endregion

    #region Save

    /// <summary>
    /// Writes the diners.
    /// </summary>
    public void Write(BinaryWriter writer)
    {
        writer.Write(_diners.Count);
        foreach (var diner in _diners.Values.OrderBy(d => d.Who.Value))
        {
            writer.Write(diner.Who.Value);
            writer.Write(diner.Table);
            writer.Write(diner.Chair ?? "");
            writer.Write(diner.Spot);
            writer.Write(diner.EatenAt);
        }
    }

    /// <summary>
    /// Reads the diners.
    /// </summary>
    public void Read(BinaryReader reader)
    {
        _diners.Clear();
        _present = [];
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            var diner = new Diner { Who = new LastingId(reader.ReadUInt64()), Table = reader.ReadString() };
            string chair = reader.ReadString();
            diner.Chair = chair.Length > 0 ? chair : null;
            diner.Spot = reader.ReadInt32();
            diner.EatenAt = reader.ReadInt64();
            Restore(diner);
        }
    }

    /// <summary>
    /// Adds the diners to the state hash.
    /// </summary>
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_diners.Count);
        foreach (var diner in _diners.Values.OrderBy(d => d.Who.Value)) hasher.Add(diner.EatenAt);
    }

    #endregion
}

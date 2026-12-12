using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// Reading and moving items between characters and the base's stores.
/// </summary>
public static class Goods
{
    /// <summary>
    /// How many units of a record an inventory holds (0 for none).
    /// </summary>
    public static int Count(Inventory? inventory, string record) =>
        inventory?.Items.Where(i => i.Record == record).Sum(i => i.Quantity) ?? 0;

    /// <summary>
    /// Moves up to <paramref name="most"/> units of a record from one inventory to another, one at a time; how many moved.
    /// </summary>
    public static int Move(World world, Inventory from, Inventory to, string record, int most)
    {
        int moved = 0;
        while (moved < most && Take(from, record))
        {
            if (Make(world, record) is not { } unit || !to.Add(unit))
            {
                if (Make(world, record) is { } back) from.Add(back);
                break;
            }

            moved++;
        }

        return moved;
    }

    /// <summary>
    /// Removes one unit of a record; false when there is none.
    /// </summary>
    public static bool Take(Inventory inventory, string record) =>
        inventory.Items.Find(i => i.Record == record) is { } item && inventory.RemoveOne(item);

    /// <summary>
    /// A new unit of a record from the world's item factory.
    /// </summary>
    public static ItemInstance? Make(World world, string record) =>
        world.Systems.OfType<ProductionSystem>().FirstOrDefault()?.Items.Create(record);

    /// <summary>
    /// A built piece's storage, or null.
    /// </summary>
    public static Inventory? StoreOf(World world, BuildSite site) => world.Machines.Find(site.Id)?.Storage;

    /// <summary>
    /// The inventory a character carries.
    /// </summary>
    public static Inventory? Carried(World world, int slot) =>
        slot >= 0 && slot < world.Characters.HighWater ? world.Characters.Cold(slot)?.Inventory : null;
}

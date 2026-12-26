namespace Core.Server;

internal sealed record Goods(string Name, int Price, int Weight, int Food = 0, int Drink = 0);
internal sealed record Item(string Type, Guid Serial, long Owner);
internal static class Catalog
{
    public static readonly Dictionary<string, Goods> Items = new()
    {
        ["water"] = new("Water", 200, 500, 0, 35),
        ["bread"] = new("Bread", 300, 300, 30),
        ["meal"] = new("Lunch box", 700, 900, 55, 15),
        ["tool"] = new("Bypass tool", 0, 800),
        ["loot"] = new("Sealed payout", 0, 500),
        ["kit"] = new("Repair kit", 2000, 3500)
    };
    public static Goods Get(string key) => Items.TryGetValue(key, out var g) ? g : throw new Refused("Unknown item.");
}

internal sealed partial class Profile
{
    public GroundItem? Drop { get; set; }
    public Dictionary<int, Item> Bag { get; set; } = new();
    public Dictionary<int, Item> Stash { get; set; } = new();
    public int Weight => Bag.Values.Sum(x => Catalog.Get(x.Type).Weight);
    public void Add(Item item)
    {
        Gameplay.Require(Weight + Catalog.Get(item.Type).Weight <= 10000 && Bag.Count < 12, "Bag full.");
        Bag.Add(Enumerable.Range(1, 12).First(i => !Bag.ContainsKey(i)), item);
    }
}

internal sealed partial class Gameplay
{
    internal Task<Profile> Inventory(long id, Guid request, string menu, string key)
    {
        var parts = key.Split(':');
        Require(parts.Length == 2, "Invalid item.");
        if (menu == "shop" && parts[0] == "buy")
        {
            var goods = Catalog.Get(parts[1]);
            Require(goods.Price > 0, "Not for sale.");
            return Change(id, request, key, 0, (p, _) =>
            {
                p.Cash -= goods.Price;
                p.Add(new Item(parts[1], request, id));
            });
        }
        Require(int.TryParse(parts[1], out var slot) && slot is >= 1 and <= 40, "Invalid slot.");
        return Move(id, request, menu, parts[0], slot);
    }

    private async Task<Profile> Move(long id, Guid request, string menu, string op, int slot)
    {
        var preview = await Read(id);
        var source = op == "take" ? preview.Stash : preview.Bag;
        if (!source.TryGetValue(slot, out var item)) throw new Refused("Slot empty.");
        var goods = Catalog.Get(item.Type);
        var kind = op == "use" ? "use:" + item.Type : op;
        return await Change(id, request, kind, 0, (p, _) =>
        {
            var bag = op == "take" ? p.Stash : p.Bag;
            Require(bag.Remove(slot, out var actual) && actual == item, "Inventory changed.");
            switch (op)
            {
                case "use" when menu == "bag" && (goods.Food + goods.Drink) > 0: break;
                case "store" when menu == "stash":
                    Require(p.Stash.Count < 40, "Storage full.");
                    p.Stash.Add(Enumerable.Range(1, 40).First(i => !p.Stash.ContainsKey(i)), item);
                    break;
                case "take" when menu == "stash": p.Add(item); break;
                default: throw new Refused("Cannot use this item here.");
            }
        });
    }
}




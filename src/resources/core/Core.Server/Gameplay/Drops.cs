using System.Numerics;
using MySqlConnector;
using System.Text.Json;

namespace Core.Server;

internal sealed record GroundItem(Item Item, float X, float Y, float Z, DateTime Until)
{
    internal bool Near(Vector3 point) => Until > DateTime.UtcNow && Vector3.DistanceSquared(point, new(X, Y, Z)) <= 9;
}

internal sealed partial class Gameplay
{
    internal async Task<List<(long Owner, GroundItem Drop)>> Nearby(Vector3 point)
    {
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        await using var cmd = new MySqlCommand("""
            SELECT account_id,JSON_EXTRACT(state_json,'$.Drop') FROM gameplay
            WHERE JSON_TYPE(JSON_EXTRACT(state_json,'$.Drop'))='OBJECT'
              AND ABS(JSON_VALUE(state_json,'$.Drop.X')-@x)<=3
              AND ABS(JSON_VALUE(state_json,'$.Drop.Y')-@y)<=3 LIMIT 40
            """, db);
        cmd.Parameters.AddWithValue("@x", point.X);
        cmd.Parameters.AddWithValue("@y", point.Y);
        await using var rows = await cmd.ExecuteReaderAsync();
        var list = new List<(long, GroundItem)>();
        while (await rows.ReadAsync())
        {
            var drop = JsonSerializer.Deserialize<GroundItem>(rows.GetString(1));
            if (drop?.Near(point) == true) list.Add((rows.GetInt64(0), drop));
        }
        return list;
    }

    internal Task<Profile> Put(long id, Guid ticket, int slot, Vector3 point) =>
        Change(id, ticket, "drop", 0, (p, _) =>
        {
            Require(p.Drop == null || p.Drop.Until <= DateTime.UtcNow, "Pick up your existing drop first.");
            if (!p.Bag.Remove(slot, out var item)) throw new Refused("Empty slot.");
            p.Drop = new(item, point.X, point.Y, point.Z, DateTime.UtcNow.AddMinutes(10));
        });

    internal Task<Profile> Pickup(long id, Guid ticket, long owner, Vector3 point, Guid serial) =>
        Change(id, ticket, "pickup", owner == id ? 0 : owner, (p, other) =>
        {
            var source = other ?? p;
            var drop = source.Drop;
            Require(drop != null && drop.Near(point) && drop.Item.Serial == serial, "Drop unavailable.");
            p.Add(drop!.Item);
            source.Drop = null;
        });
}

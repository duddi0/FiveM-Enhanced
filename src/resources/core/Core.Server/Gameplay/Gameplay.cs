using MySqlConnector;
using System.Text.Json;

namespace Core.Server;

internal sealed partial class Profile
{
    public long Cash { get; set; } = 5000;
    public long Bank { get; set; } = 25000;
}

internal sealed class Refused(string message) : Exception(message);
internal sealed partial class Gameplay(string connection)
{
    internal static event Action<long, Profile>? Committed;

    internal static void Require(bool ok, string message)
    {
        if (!ok) throw new Refused(message);
    }

    private static async Task<Profile> Lock(MySqlConnection db, MySqlTransaction tx, long id)
    {
        await using var query = new MySqlCommand("""
            INSERT INTO gameplay(account_id,state_json)
            SELECT account_id,'{}' FROM characters WHERE account_id=@id AND deleted_at IS NULL
            ON DUPLICATE KEY UPDATE state_json=state_json;
            SELECT state_json FROM gameplay WHERE account_id=@id FOR UPDATE
            """, db, tx);
        query.Parameters.AddWithValue("@id", id);
        var data = await query.ExecuteScalarAsync() as string;
        return data == null ? throw new Refused("Character unavailable.") : JsonSerializer.Deserialize<Profile>(data)!;
    }

    internal async Task<Profile> Read(long id)
    {
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        await using var tx = await db.BeginTransactionAsync();
        var profile = await Lock(db, tx, id);
        await tx.CommitAsync();
        return profile;
    }

    internal async Task<Profile> Change(long id, Guid request, string kind, long other, Action<Profile, Profile?> apply)
    {
        Require(request != Guid.Empty && other >= 0 && id != other, "Invalid request or recipient.");
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        await using var tx = await db.BeginTransactionAsync();
        var profiles = new SortedDictionary<long, Profile>();
        foreach (var key in new[] { id, other }.Where(x => x > 0).Order())
            profiles[key] = await Lock(db, tx, key);
        var before = profiles.ToDictionary(k => k.Key, k => (k.Value.Cash, k.Value.Bank));
        apply(profiles[id], profiles.GetValueOrDefault(other));
        if (kind == "robbery")
        {
            await using var site = new MySqlCommand("""
                UPDATE robbery_sites SET available_at=UTC_TIMESTAMP()+INTERVAL 20 MINUTE
                WHERE site='shop' AND available_at<=UTC_TIMESTAMP()
                """, db, tx);
            Require(await site.ExecuteNonQueryAsync() == 1, "Safe is empty.");
        }
        if (profiles[id].Contribution > 0)
        {
            await using var fund = new MySqlCommand("""
                INSERT INTO society_funds(job,balance) VALUES(@job,@amount)
                ON DUPLICATE KEY UPDATE balance=balance+VALUES(balance)
                """, db, tx);
            fund.Parameters.AddWithValue("@job", profiles[id].Job);
            fund.Parameters.AddWithValue("@amount", profiles[id].Contribution);
            await fund.ExecuteNonQueryAsync();
        }
        foreach (var (key, p) in profiles)
        {
            Require(p.Cash >= 0 && p.Bank >= 0, "Insufficient funds.");
            await using var cmd = new MySqlCommand("""
                INSERT INTO gameplay_events(account_id,request_id,kind,counterpart,cash_delta,bank_delta,cash_after,bank_after)
                VALUES(@id,@request,@kind,@other,@cash-@oldCash,@bank-@oldBank,@cash,@bank);
                UPDATE gameplay SET state_json=@data WHERE account_id=@id
                """, db, tx);
            cmd.Parameters.AddWithValue("@id", key);
            cmd.Parameters.AddWithValue("@request", request.ToString("N"));
            cmd.Parameters.AddWithValue("@kind", kind);
            cmd.Parameters.AddWithValue("@other", key == id ? other : id);
            cmd.Parameters.AddWithValue("@cash", p.Cash);
            cmd.Parameters.AddWithValue("@bank", p.Bank);
            cmd.Parameters.AddWithValue("@oldCash", before[key].Cash);
            cmd.Parameters.AddWithValue("@oldBank", before[key].Bank);
            cmd.Parameters.AddWithValue("@data", JsonSerializer.Serialize(p));
            try { await cmd.ExecuteNonQueryAsync(); }
            catch (MySqlException ex) when (ex.Number == 1062) { throw new Refused("Already processed."); }
        }
        if (kind.StartsWith("use:", StringComparison.Ordinal))
        {
            var food = Catalog.Get(kind[4..]);
            await using var consume = new MySqlCommand("""
                UPDATE player_needs SET hunger=LEAST(100,hunger+@food),thirst=LEAST(100,thirst+@drink)
                WHERE account_id=@id
                """, db, tx);
            consume.Parameters.AddWithValue("@id", id);
            consume.Parameters.AddWithValue("@food", food.Food);
            consume.Parameters.AddWithValue("@drink", food.Drink);
            Require(await consume.ExecuteNonQueryAsync() == 1, "Status loading. Retry shortly.");
        }
        await tx.CommitAsync();
        foreach (var (key, profile) in profiles)
            Committed?.Invoke(key, profile);
        return profiles[id];
    }

    internal Task<Profile> Money(long id, Guid request, string kind, long amount, long target)
    {
        Require(amount is > 0 and <= 100000000 && (kind == "transfer" ? target > 0 : target == 0), "Invalid amount or recipient.");
        return Change(id, request, kind, target, (p, recipient) =>
        {
            checked
            {
                switch (kind)
                {
                    case "deposit": p.Cash -= amount; p.Bank += amount; break;
                    case "withdraw": p.Bank -= amount; p.Cash += amount; break;
                    case "transfer": p.Bank -= amount; recipient!.Bank += amount; break;
                    default: throw new Refused("Invalid transaction.");
                }
            }
        });
    }

    internal async Task<string[]> History(long id)
    {
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        await using var cmd = new MySqlCommand("""
            SELECT kind,bank_delta,cash_delta FROM gameplay_events WHERE account_id=@id
            AND (bank_delta<>0 OR cash_delta<>0) ORDER BY occurred_at DESC LIMIT 6
            """, db);
        cmd.Parameters.AddWithValue("@id", id);
        using var rows = await cmd.ExecuteReaderAsync();
        var lines = new List<string>();
        while (await rows.ReadAsync())
            lines.Add($"{rows.GetString(0)}   Bank {rows.GetInt64(1) / 100m:+0.00;-0.00;0}   Cash {rows.GetInt64(2) / 100m:+0.00;-0.00;0}");
        return lines.ToArray();
    }
}






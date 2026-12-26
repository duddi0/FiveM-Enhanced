using MySqlConnector;

namespace Core.Server;

internal sealed record Needs(int Hunger, int Thirst)
{
    internal static async Task<Needs> Change(string connection, long id, int food, int drink)
    {
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        await using var tx = await db.BeginTransactionAsync();
        await using var cmd = new MySqlCommand("""
            INSERT INTO player_needs(account_id) VALUES(@id)
            ON DUPLICATE KEY UPDATE hunger=LEAST(100,GREATEST(0,hunger+@food)),
                thirst=LEAST(100,GREATEST(0,thirst+@drink))
            """, db, tx);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@food", food);
        cmd.Parameters.AddWithValue("@drink", drink);
        await cmd.ExecuteNonQueryAsync();
        await using var query = new MySqlCommand("SELECT hunger,thirst FROM player_needs WHERE account_id=@id", db, tx);
        query.Parameters.AddWithValue("@id", id);
        Needs result;
        await using (var reader = await query.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync()) throw new InvalidOperationException();
            result = new(reader.GetInt32(0), reader.GetInt32(1));
        }
        await tx.CommitAsync();
        return result;
    }
}

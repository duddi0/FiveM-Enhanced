using System.Globalization;
using System.Security.Cryptography;
using MySqlConnector;
using Core.Shared;
using System.Text.Json;

namespace Core.Server;

internal sealed record Identity(long Id, bool Registered, string? Name, bool Female, int[]? Look, float[]? Position, string Role);

internal sealed class LoginStore(string connection)
{
    private const int Iterations = 600_000;

    public async Task<Identity> Read(string license)
    {
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        await using var cmd = new MySqlCommand("""
            SELECT a.id, l.account_id IS NOT NULL, CONCAT(c.first_name,' ',c.last_name),
                   JSON_UNQUOTE(JSON_EXTRACT(c.appearance,'$.model')), JSON_EXTRACT(c.appearance,'$.look'),
                   c.position, COALESCE(s.staff_role,'user')
            FROM accounts a LEFT JOIN account_logins l ON l.account_id=a.id
            LEFT JOIN characters c ON c.account_id=a.id AND c.deleted_at IS NULL
            LEFT JOIN staff_roles s ON s.account_id=a.id
            WHERE a.license=@license
            """, db);
        cmd.Parameters.AddWithValue("@license", license);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) throw new InvalidOperationException();
        return new(r.GetInt64(0), r.GetBoolean(1), r.IsDBNull(2) ? null : r.GetString(2),
            !r.IsDBNull(3) && r.GetString(3) == "female", ReadArray<int>(4), ReadArray<float>(5), r.GetString(6));

        T[]? ReadArray<T>(int column)
        {
            try { return r.IsDBNull(column) ? null : JsonSerializer.Deserialize<T[]>(r.GetString(column)); }
            catch (JsonException) { return null; }
        }
    }

    public async Task<bool> Save(long account, int[]? look, float[]? position)
    {
        if (look != null ? !CharacterData.Valid(look) || position != null : !CharacterData.Safe(position)) return false;
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        var sql = look != null
            ? "UPDATE characters SET appearance=JSON_SET(appearance,'$.look',JSON_EXTRACT(@data,'$')) WHERE account_id=@id AND deleted_at IS NULL"
            : "UPDATE characters SET `position`=@data WHERE account_id=@id AND deleted_at IS NULL";
        await using var cmd = new MySqlCommand(sql, db);
        cmd.Parameters.AddWithValue("@id", account);
        cmd.Parameters.AddWithValue("@data", look != null ? JsonSerializer.Serialize(look) : JsonSerializer.Serialize(position));
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    private static byte[] Hash(string password, byte[] salt, int rounds) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, rounds, HashAlgorithmName.SHA256, 32);

    internal static async Task VerifyPasswordSupport()
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var digest = await Task.Run(() => Hash("runtime self-test", salt, Iterations));
        var check = await Task.Run(() => Hash("runtime self-test", salt, Iterations));
        if (!CryptographicOperations.FixedTimeEquals(digest, check)) throw new CryptographicException();
    }

    public async Task<bool> Authenticate(Identity account, string username, string password, string confirmation)
    {
        if (username.Length is < 3 or > 24 || !username.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
            || password.Length is < 12 or > 128 || string.IsNullOrWhiteSpace(password)) return false;
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        if (!account.Registered)
        {
            if (password != confirmation) return false;
            var salt = RandomNumberGenerator.GetBytes(16);
            var hash = await Task.Run(() => Hash(password, salt, Iterations));
            await using var insert = new MySqlCommand("""
                INSERT INTO account_logins(account_id,username,salt,password_hash,iterations)
                VALUES(@id,@user,@salt,@hash,@rounds)
                """, db);
            insert.Parameters.AddWithValue("@id", account.Id);
            insert.Parameters.AddWithValue("@user", username);
            insert.Parameters.AddWithValue("@salt", salt);
            insert.Parameters.AddWithValue("@hash", hash);
            insert.Parameters.AddWithValue("@rounds", Iterations);
            try { return await insert.ExecuteNonQueryAsync() == 1; }
            catch (MySqlException ex) when (ex.Number == 1062) { return false; }
        }

        await using var tx = await db.BeginTransactionAsync();
        await using var query = new MySqlCommand("""
            SELECT username,salt,password_hash,iterations FROM account_logins
            WHERE account_id=@id AND (locked_until IS NULL OR locked_until<=UTC_TIMESTAMP()) FOR UPDATE
            """, db, tx);
        query.Parameters.AddWithValue("@id", account.Id);
        bool valid;
        await using (var r = await query.ExecuteReaderAsync())
        {
            if (!await r.ReadAsync()) return false;
            var salt = (byte[])r[1];
            var rounds = r.GetInt32(3);
            var hash = await Task.Run(() => Hash(password, salt, rounds));
            valid = CryptographicOperations.FixedTimeEquals(hash, (byte[])r[2])
                && username.Equals(r.GetString(0), StringComparison.OrdinalIgnoreCase);
        }
        await using var save = new MySqlCommand("""
            UPDATE account_logins SET
              locked_until=IF(NOT @valid AND failures>=4, UTC_TIMESTAMP()+INTERVAL 5 MINUTE, NULL),
              failures=IF(@valid OR failures>=4,0,failures+1) WHERE account_id=@id
            """, db, tx);
        save.Parameters.AddWithValue("@id", account.Id);
        save.Parameters.AddWithValue("@valid", valid);
        await save.ExecuteNonQueryAsync();
        await tx.CommitAsync();
        return valid;
    }

    public async Task<bool> Create(long id, string first, string last, string birth, string model)
    {
        static bool Name(string s) => s.Length is >= 2 and <= 24 && char.IsLetter(s[0])
            && char.IsLetter(s[^1]) && s.All(c => char.IsLetter(c) || c is '-' or '\'');
        if (!Name(first) || !Name(last) || model is not ("male" or "female")
            || !DateTime.TryParseExact(birth, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob)
            || dob.Year < 1900 || dob > DateTime.UtcNow.Date) return false;
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        await using var cmd = new MySqlCommand("""
            INSERT INTO characters(account_id,slot,first_name,last_name,dob,appearance)
            SELECT account_id,1,@first,@last,@dob,JSON_OBJECT('model',@model)
            FROM account_logins WHERE account_id=@id
            """, db);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@first", first);
        cmd.Parameters.AddWithValue("@last", last);
        cmd.Parameters.AddWithValue("@dob", dob);
        cmd.Parameters.AddWithValue("@model", model);
        try { return await cmd.ExecuteNonQueryAsync() == 1; }
        catch (MySqlException ex) when (ex.Number == 1062) { return false; }
    }
}




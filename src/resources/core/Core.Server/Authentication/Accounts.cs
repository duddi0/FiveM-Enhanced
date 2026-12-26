using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.FuncRef;
using CitizenFX.FiveM.Shared.Serialization;
using MySqlConnector;
using System.Text;

namespace Core.Server;

public sealed partial class Accounts : IScript
{
    private string? _connection;
    private bool _whitelist;

    public void Initialize()
    {
        if (Native.GetConvar("rp_dev_reload", "0") == "1")
        {
            var resource = Native.GetCurrentResourceName();
            var stamp = Native.LoadResourceFile(resource, "reload.stamp");
            API.SetInterval(() =>
            {
                var next = Native.LoadResourceFile(resource, "reload.stamp");
                if (string.IsNullOrEmpty(next) || next == stamp || Active.Busy || API.Players.Count > 0) return;
                stamp = next;
                Native.ExecuteCommand("restart core");
            }, 500);
        }
        _enabled = Native.GetConvar("rp_accounts", "0") == "1";
        if (!_enabled) return;
        _whitelist = Native.GetConvar("rp_whitelist", "0") == "1";
        try
        {
            var encoded = Native.GetConvar("rp_db_b64", "");
            if (encoded.Length == 0) throw new FormatException();
            var config = new MySqlConnectionStringBuilder(Encoding.UTF8.GetString(Convert.FromBase64String(encoded)))
            {
                ConnectionTimeout = 5, DefaultCommandTimeout = 5
            };
            _connection = config.ConnectionString;
            _ = VerifyDatabaseAsync(_connection);
            Gameplay.Committed += PublishWallet;
            API.SetInterval(SamplePositions, 3000);
            API.SetInterval(Interactions, 250);
            API.SetInterval(BurnFuel, 30000);
            API.SetInterval(Weather, 10000);
        }
        catch (Exception ex)
        {
            API.Log.Error($"[core] Invalid database configuration ({ex.GetType().Name}). Connections blocked.");
        }
    }

    private bool _enabled;

    private static async Task VerifyDatabaseAsync(string connection)
    {
        try
        {
            await using var db = new MySqlConnection(connection);
            await db.OpenAsync();
            await using var query = new MySqlCommand("""
                SELECT a.id, a.whitelisted, b.expires_at, b.revoked_at, l.username, l.locked_until, c.appearance
                FROM accounts a LEFT JOIN bans b ON b.account_id = a.id
                LEFT JOIN account_logins l ON l.account_id = a.id
                LEFT JOIN characters c ON c.account_id = a.id LIMIT 0
                """, db);
            await query.ExecuteNonQueryAsync();
            API.Log.Info("[core] MariaDB account tables ready.");
            await using var ready = new MySqlCommand("""
                SELECT g.state_json,n.hunger,n.thirst,l.request_id,s.balance,r.available_at
                FROM gameplay g,player_needs n,gameplay_events l,society_funds s,robbery_sites r LIMIT 0
                """,db);
            await ready.ExecuteNonQueryAsync();
            var sample = System.Text.Json.JsonSerializer.Serialize(new Profile());
            if (System.Text.Json.JsonSerializer.Deserialize<Profile>(sample)?.Bank != 25000)
                throw new InvalidOperationException();
            API.Log.Info("[core] Gameplay tables and profile serialization ready.");
            await LoginStore.VerifyPasswordSupport();
            API.Log.Info("[core] Password hashing ready.");
        }
        catch (Exception ex)
        {
            API.Log.Error($"[core] Login readiness failed ({ex.GetType().Name}, {ex.InnerException?.GetType().Name}).");
        }
    }

    [OnEvent("playerConnecting")]
    private async void CheckAccount([FromSource] Player? player, string name,
        FunctionReference setKickReason, Dictionary<string, FunctionReference> deferrals)
    {
        if (!_enabled) return;
        var done = deferrals["done"];
        deferrals["defer"].CallVoid(Array.Empty<object>());
        Sessions.Entry? entry = null;
        var result = "Account service unavailable. Please retry.";
        try
        {
            var license = player is null ? null : Native.GetPlayerIdentifierByType(player.StrHandle, "license");
            await API.Delay(1);
            if (string.IsNullOrEmpty(license))
                result = "Missing player license.";
            else if (_connection != null)
            {
                entry = Active.Reserve(license, player!.StrHandle);
                result = entry == null ? "This account is already connecting or online." :
                    await AdmitAsync(_connection, license, name, _whitelist).WaitAsync(TimeSpan.FromSeconds(15));
                if (result == "ok") entry!.Admitted = true;
            }
        }
        catch (Exception ex)
        {
            API.Log.Error($"[core] Account check failed ({ex.GetType().Name}).");
        }
        try
        {
            await API.Delay(1);
            if (entry != null && result != "ok") Active.Release(entry);
            done.CallVoid(result == "ok" ? Array.Empty<object>() : new object[] { result });
        }
        catch (Exception ex)
        {
            if (entry != null) Active.Release(entry);
            API.Log.Error($"[core] Connection completion failed ({ex.GetType().Name}).");
        }
    }
    internal static async Task<string> AdmitAsync(string connection, string license, string name, bool whitelist)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { return await CheckOnceAsync(connection, license, name, whitelist); }
            catch (MySqlException ex) when (ex.Number == 1213 && attempt < 3)
            {
                await Task.Delay(Random.Shared.Next(10, 60));
            }
        }
    }

    private static async Task<string> CheckOnceAsync(string connection, string license, string name, bool whitelist)
    {
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        // Commit registration separately so duplicate-key locks cannot deadlock a reconnect update.
        await using var register = new MySqlCommand("""
            INSERT INTO accounts(license, display_name) VALUES (@license, @name)
            """, db);
        register.Parameters.AddWithValue("@license", license);
        register.Parameters.AddWithValue("@name", name);
        try
        {
            await register.ExecuteNonQueryAsync();
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            // Reconnect. Only the name and last_seen are writable by the server.
            await using var update = new MySqlCommand("""
                UPDATE accounts SET display_name = @name, last_seen = CURRENT_TIMESTAMP
                WHERE license = @license
                """, db);
            update.Parameters.AddWithValue("@license", license);
            update.Parameters.AddWithValue("@name", name);
            await update.ExecuteNonQueryAsync();
        }

        await using var check = new MySqlCommand("""
            SELECT CASE
                WHEN EXISTS (SELECT 1 FROM bans WHERE account_id = a.id AND revoked_at IS NULL
                    AND (expires_at IS NULL OR expires_at > CURRENT_TIMESTAMP)) THEN 'Account banned.'
                WHEN @whitelist AND NOT a.whitelisted THEN 'Account awaiting whitelist approval.'
                ELSE 'ok' END
            FROM accounts a WHERE a.license = @license
            """, db);
        check.Parameters.AddWithValue("@license", license);
        check.Parameters.AddWithValue("@whitelist", whitelist);
        var result = (string)(await check.ExecuteScalarAsync() ?? throw new InvalidOperationException());

        return result;
    }
}


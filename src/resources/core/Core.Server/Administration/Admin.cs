using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using MySqlConnector;

namespace Core.Server;

public sealed partial class Accounts
{
    [OnCommand("players")]
    private void Players([FromSource] Player? p) => RunAdmin(p, "players", "");

    [OnCommand("kick")]
    private void Kick([FromSource] Player? p, [FromRawCommand] string raw) => RunAdmin(p, "kick", raw);

    [OnCommand("ban")]
    private void Ban([FromSource] Player? p, [FromRawCommand] string raw) => RunAdmin(p, "ban", raw);

    [OnCommand("unban")]
    private void Unban([FromSource] Player? p, [FromRawCommand] string raw) => RunAdmin(p, "unban", raw);

    internal static bool Permitted(bool console, bool authenticated, bool allowed) =>
        console || (authenticated && allowed);

    private async void RunAdmin(Player? p, string action, string raw)
    {
        var actor = p == null ? null : Active.Find(p.Handle);
        void Reply(string text)
        {
            if (p == null) API.Log.Info(text);
            else if (actor == Active.Find(p.Handle)) API.EmitClient(p.Handle, "core:admin:feedback", text);
        }
        try
        {
            if (!Permitted(p == null, actor != null, p != null && Allowed(p, action)))
            {
                Reply("Permission denied.");
                return;
            }
            if (action == "players")
            {
                var list = Active.Online();
                Reply(list.Length == 0 ? "No players online." : string.Join(" | ", list.Select(e =>
                    $"ID {e.Handle} • {e.Account!.Name} • account {e.Account.Id}")));
                return;
            }
            var parts = raw.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length != 3 || !int.TryParse(parts[1], out var key) || key <= 0 || parts[2].Length > 255)
            {
                Reply($"Usage: /{action} {(action == "unban" ? "accountId" : "serverId")} reason");
                return;
            }
            var target = action == "unban" ? null : Active.Find(key);
            if (action != "unban" && target == null) { Reply("Player offline."); return; }
            if (p != null && target != null && (target == actor || Protected(target)))
            {
                Reply("Protected target.");
                return;
            }
            var id = target?.Account?.Id ?? key;
            if (!await Moderate(_connection!, actor?.Account?.Id, action, id, parts[2]))
            {
                Reply("No active ban.");
                return;
            }
            if (target != null && Active.Find(key) == target)
                Native.DropPlayer(key.ToString(), action == "ban" ? "Account banned." : "Removed by staff.");
            Reply($"{action} recorded for account {id}.");
        }
        catch (Exception ex) { API.Log.Error($"[core] Admin action failed ({ex.GetType().Name})."); }
    }

    internal static async Task<bool> Moderate(string connection, long? actor, string action, long target, string reason)
    {
        await using var db = new MySqlConnection(connection);
        await db.OpenAsync();
        await using var tx = await db.BeginTransactionAsync();
        var sql = action switch
        {
            "ban" => "INSERT INTO bans(account_id,reason) VALUES(@target,@reason)",
            "unban" => "UPDATE bans SET revoked_at=NOW() WHERE account_id=@target AND revoked_at IS NULL AND (expires_at IS NULL OR expires_at>NOW())",
            "setrole" when reason is "admin" or "mod" or "user" => "INSERT INTO staff_roles(account_id,staff_role) VALUES(@target,@reason) ON DUPLICATE KEY UPDATE staff_role=VALUES(staff_role)",
            "kick" or "warn" or "freeze" or "heal" or "revive" or "tp" or "tpm" or "bring" or "spectate" or "noclip" => null,
            _ => throw new ArgumentException(nameof(action))
        };
        if (sql != null)
        {
            await using var cmd = new MySqlCommand(sql, db, tx);
            cmd.Parameters.AddWithValue("@target", target);
            cmd.Parameters.AddWithValue("@reason", reason);
            if (await cmd.ExecuteNonQueryAsync() == 0) return false;
        }
        await using var log = new MySqlCommand("""
            INSERT INTO admin_actions(actor,action_name,target,reason) VALUES(@actor,@action,@target,@reason)
            """, db, tx);
        log.Parameters.AddWithValue("@actor", actor);
        log.Parameters.AddWithValue("@action", action);
        log.Parameters.AddWithValue("@target", target);
        log.Parameters.AddWithValue("@reason", reason);
        await log.ExecuteNonQueryAsync();
        await tx.CommitAsync();
        return true;
    }
}




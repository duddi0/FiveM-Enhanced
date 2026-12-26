using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using System.Text.Json;

namespace Core.Server;

public sealed partial class Accounts
{
    internal static bool RoleAllows(string? role, string action) => action switch
    {
        "players" or "kick" or "warn" or "freeze" or "spectate" => role is "admin" or "mod",
        "ban" or "unban" or "say" or "tpm" or "tp" or "bring" or "heal" or "revive" or "noclip" => role == "admin",
        _ => false
    };

    internal static bool Allowed(Player p, string action) =>
        Active.Find(p.Handle)?.Account is {} account &&
        (RoleAllows(account.Role,action) || Native.IsPlayerAceAllowed(p.StrHandle,"core.admin."+action));

    private static bool Protected(Sessions.Entry entry) => entry.Account?.Role == "admin" ||
        Native.IsPlayerAceAllowed(entry.Handle!.Value.ToString(),"core.admin.protected");

    [OnCommand("tpm")]
    private void Tpm([FromSource] Player? p) => Tool(p,"tpm","tpm");

    [OnCommand("tp")]
    private void Tp([FromSource] Player? p,[FromRawCommand] string raw) => Tool(p,"tp",raw);
    [OnCommand("bring")]
    private void Bring([FromSource] Player? p,[FromRawCommand] string raw) => Tool(p,"bring",raw);
    [OnCommand("freeze")]
    private void Freeze([FromSource] Player? p,[FromRawCommand] string raw) => Tool(p,"freeze",raw);
    [OnCommand("heal")]
    private void Heal([FromSource] Player? p,[FromRawCommand] string raw) => Tool(p,"heal",raw);
    [OnCommand("revive")]
    private void Revive([FromSource] Player? p,[FromRawCommand] string raw) => Tool(p,"revive",raw);
    [OnCommand("spectate")]
    private void Spectate([FromSource] Player? p,[FromRawCommand] string raw) => Tool(p,"spectate",raw);
    [OnCommand("noclip")]
    private void Noclip([FromSource] Player? p) => Tool(p,"noclip","noclip");
    [OnCommand("warn")]
    private void Warn([FromSource] Player? p,[FromRawCommand] string raw) => Tool(p,"warn",raw);
    [OnCommand("setrole")]
    private void SetRole([FromSource] Player? p,[FromRawCommand] string raw) => Tool(p,"setrole",raw);

    private async void Tool(Player? p,string action,string raw)
    {
        var actor = p == null ? null : Active.Find(p.Handle);
        void Reply(string message)
        {
            if (p == null) API.Log.Info(message);
            else if (Active.Find(p.Handle)==actor) API.EmitClient(p.Handle,"core:admin:feedback",message);
        }
        try
        {
            if (p != null && (action=="setrole" || !Allowed(p,action))) { Reply("Permission denied."); return; }
            if (actor == null && action is "tpm" or "tp" or "bring" or "noclip" or "spectate")
            { Reply("This command requires an in-game player."); return; }
            var parts=raw.Split(' ',3,StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
            var detail=parts.Length==3 ? parts[2] : "";
            if (action=="tpm")
            {
                if (actor==null || actor.Home!=0 || Location(actor)==null)
                { Reply("Return to the normal world and exit staff modes first."); return; }
                if (actor.NextWaypoint>Environment.TickCount64) { Reply("Wait a moment before teleporting again."); return; }
                actor.NextWaypoint=Environment.TickCount64+3000;
            }
            var self = (action is "noclip" or "tpm") || (parts.Length==1 && action is "heal" or "revive" or "spectate");
            var target=self ? actor : parts.Length>1 && int.TryParse(parts[1],out var key) ? Active.Find(key) : null;
            if (target == null || (action=="warn" && detail.Length is < 1 or > 255) ||
                (action=="setrole" && detail is not ("mod" or "admin" or "user")))
            { Reply($"Usage: {action} serverId" + (action=="warn" ? " reason" : action=="setrole" ? " user|mod|admin" : "")); return; }
            if (actor!=null && actor!=target && Protected(target)) { Reply("Protected target."); return; }
            if (actor!=null && (actor.Flying || actor.Watching) && action is "noclip" or "spectate" &&
                !(action=="noclip" && actor.Flying || action=="spectate" && actor.Watching && self))
            { Reply("Exit the active mode first."); return; }
            var id=target.Handle!.Value;
            var recipient=id;
            var payload=action is "warn" or "setrole" ? detail : "";
            if (action is "tp" or "bring" or "spectate")
            {
                if (Native.GetPlayerRoutingBucket(p!.StrHandle)!=Native.GetPlayerRoutingBucket(id.ToString()))
                { Reply("Different routing bucket."); return; }
                if (action=="spectate")
                {
                    recipient=p.Handle;
                    payload=target==actor ? "0" : id.ToString();
                }
                else
                {
                    recipient=action=="tp" ? p.Handle : id;
                    var ped=Native.GetPlayerPed(action=="tp" ? id.ToString() : p.StrHandle);
                    if (ped==0) { Reply("No destination."); return; }
                    var v=Native.GetEntityCoords(ped);
                    payload=JsonSerializer.Serialize(new[]{v.X+1f,v.Y,v.Z});
                }
            }
            if (!await Moderate(_connection!,actor?.Account?.Id,action,target.Account!.Id,payload)) return;
            if (Active.Find(id)!=target || (p!=null && (Active.Find(p.Handle)!=actor || !Allowed(p,action)))) return;
            if (action=="setrole")
            {
                target.Account=target.Account with { Role=detail };
                target.Flying=target.Watching=false;
            }
            if (action=="freeze") payload=(target.Frozen=!target.Frozen) ? "1" : "0";
            if (action=="noclip") payload=(target.Flying=!target.Flying) ? "1" : "0";
            if (action=="spectate") actor!.Watching=payload!="0";
            API.EmitClient(recipient,"core:staff",action,payload);
            if(action!="tpm") Reply($"{action} sent to ID {recipient}.");
        }
        catch(Exception ex) { API.Log.Error($"[core] Staff command failed ({ex.GetType().Name})."); }
    }

    [OnNetEvent("core:watch:ended")]
    private void WatchEnded([FromSource] Player? p)
    {
        if (p!=null && Active.Find(p.Handle) is {} entry) entry.Watching=false;
    }
}


using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using Core.Shared;
using System.Numerics;

namespace Core.Server;

public sealed partial class Accounts
{
    private static Vector3? Location(Sessions.Entry e)
    {
        if (e.Custody > DateTime.UtcNow || !e.Spawned || e.Frozen || e.Watching || e.Flying || e.Handle is not int handle) return null;
        var id = handle.ToString();
        if (Native.GetPlayerRoutingBucket(id) != 0 && e.Home == 0) return null;
        var ped = Native.GetPlayerPed(id);
        return ped != 0 && Native.GetEntityHealth(ped) > 0 ? Native.GetEntityCoords(ped) : null;
    }

    [OnNetEvent("rp:begin")]
    private void Begin([FromSource] Player? player, string key)
    {
        if (player == null || Active.Find(player.Handle) is not { } e || e.Action.Current != null || e.Processing ||
            key == null || key.Length > 24 || Location(e) is not { } position) return;
        var place = Place.Closest(position);
        if (place?.Id == "safe" && key == "safe")
        {
            StartRobbery(e, place);
            return;
        }
        if (place?.Id == key && e.Action.Start(place, position, Environment.TickCount64))
            API.EmitClient(player.Handle, "rp:progress", key, place.Duration);
    }

    [OnNetEvent("rp:cancel")]
    private void Cancel([FromSource] Player? player)
    {
        if (player != null) Active.Find(player.Handle)?.Action.Cancel();
    }

    private void Interactions()
    {
        var now = Environment.TickCount64;
        foreach (var e in Active.Online())
        {
            if (!e.Spawned) continue;
            try
            {
                MonitorHealth(e, now);
                if (e.Phone != null && !e.InCall && now >= e.RingUntil) Hangup(e);
                if (now >= e.NextDecay)
                {
                    var first = e.NextDecay == 0;
                    e.NextDecay = now + 60000;
                    e.Changes = UpdateNeeds(e, e.Changes, first ? 0 : -1, first ? 0 : -2);
                }
                if (e.Action.Current == null) continue;
                var done = e.Action.Poll(Location(e), now);
                if (e.Action.Current != null) continue;
                API.EmitClient(e.Handle!.Value, "rp:progress", "", 0);
                if (done == null) continue;
                if (e.Home != 0 && done.Id != "inside") continue;
                if (done.Id == "safe") { CompleteRobbery(e); continue; }
                if (done.Id != "canteen") { OpenMenu(e, done.Id); continue; }
                e.Changes = UpdateNeeds(e, e.Changes, 35, 45);
            }
            catch (Exception ex)
            {
                e.Action.Cancel();
                API.Log.Warn($"[core] Player update failed ({ex.GetType().Name}).");
            }
        }
    }

    private async Task UpdateNeeds(Sessions.Entry e, Task previous, int food, int drink)
    {
        try
        {
            await previous;
            var state = await Needs.Change(_connection!, e.Account!.Id, food, drink);
            if (e.Handle is int id && Active.Find(id) == e)
                API.EmitClient(id, "rp:needs", state.Hunger, state.Thirst);
        }
        catch (Exception ex) { API.Log.Warn($"[core] Status persistence failed ({ex.GetType().Name})."); }
    }
}






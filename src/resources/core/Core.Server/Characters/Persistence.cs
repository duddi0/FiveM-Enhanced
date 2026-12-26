using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using Core.Shared;
using System.Text.Json;

namespace Core.Server;

public sealed partial class Accounts
{
    private int _samples;

    [OnNetEvent("core:spawned")]
    private void Spawned([FromSource] Player? player)
    {
        if (player != null && Active.Find(player.Handle) is {} e) e.Spawned = true;
    }

    private static void Capture(Sessions.Entry e)
    {
        if (!e.Spawned || e.Flying || e.Watching || e.Handle == null) return;
        try
        {
            var id = e.Handle.Value.ToString();
            if (Native.GetPlayerRoutingBucket(id) != 0 || Native.GetPlayerIdentifierByType(id,"license") != e.License) return;
            var ped = Native.GetPlayerPed(id);
            if (ped == 0 || Native.GetEntityHealth(ped) <= 0) return;
            var v = Native.GetEntityCoords(ped);
            float[] point = [v.X,v.Y,v.Z,Native.GetEntityHeading(ped)];
            if (CharacterData.Safe(point)) e.Latest = point;
        }
        catch (Exception ex) { API.Log.Warn($"[core] Position unavailable ({ex.GetType().Name})."); }
    }

    private void SamplePositions()
    {
        var persist = ++_samples % 10 == 0;
        foreach (var e in Active.Online())
        {
            Capture(e);
            if (persist) QueueSave(e);
        }
    }

    private void QueueSave(Sessions.Entry e)
    {
        if (e.Latest is not {} point || e.Account == null) return;
        e.Pending = Persist(e.Pending, e.Account.Id, point);
    }

    private async Task Persist(Task previous, long account, float[] point)
    {
        try
        {
            await previous;
            if (!await new LoginStore(_connection!).Save(account, null, point))
                API.Log.Warn("[core] Character position was not saved.");
        }
        catch (Exception ex) { API.Log.Error($"[core] Position save failed ({ex.GetType().Name})."); }
    }

    [OnNetEvent("core:look:save")]
    private async void SaveLook([FromSource] Player? player, string data)
    {
        if (player == null || Active.Find(player.Handle) is not {} e || !e.Spawned ||
            e.SavingLook || e.NextLook > DateTime.UtcNow || data == null || data.Length > 128) return;
        e.NextLook = DateTime.UtcNow.AddSeconds(1);
        e.SavingLook = true;
        var ok = false;
        try
        {
            var look = JsonSerializer.Deserialize<int[]>(data);
            if (CharacterData.Valid(look) && await new LoginStore(_connection!).Save(e.Account!.Id, look, null))
            {
                e.Account = e.Account with { Look = look };
                ok = true;
            }
        }
        catch (Exception ex) { API.Log.Warn($"[core] Appearance save failed ({ex.GetType().Name})."); }
        finally { e.SavingLook = false; }
        if (Active.Find(player.Handle) == e) API.EmitClient(player.Handle,"core:look:result",ok);
    }
}

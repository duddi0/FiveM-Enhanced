using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using Core.Shared;
using System.Text.Json;

namespace Core.Server;

public sealed partial class Accounts
{
    private static void PublishWallet(long account, Profile profile)
    {
        // Notification failures must never turn a committed transaction into a failed purchase.
        try
        {
            var player = Active.Online().FirstOrDefault(e => e.Account?.Id == account);
            if (player?.Handle is not int id) return;
            var car = profile.Vehicle;
            API.EmitClient(id, "hud:wallet", JsonSerializer.Serialize(new {
                cash = profile.Cash, bank = profile.Bank, net = car?.Network ?? 0,
                plate = car?.Plate ?? "", fuel = car?.Fuel ?? 0
            }));
        }
        catch (Exception ex) { API.Log.Warn($"[core] Wallet display failed ({ex.GetType().Name})."); }
    }

    [OnCommand("radio")]
    private void Radio([FromSource] Player? player, [FromRawCommand] string raw)
    {
        if (player == null || Active.Find(player.Handle) is not {} e || !e.Spawned ||
            Environment.TickCount64 < e.NextRadio) return;
        e.NextRadio = Environment.TickCount64 + 1000;
        var args = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (args.Length != 2 || !int.TryParse(args[1], out var channel) || !HudMetrics.ValidChannel(channel))
        {
            Notice(e, "Use /radio 1–99 to join a public channel or /radio 0 to leave.");
            return;
        }
        var previous = e.Radio;
        e.Radio = channel;
        if (previous > 0 && previous != channel) SyncRadio(previous);
        if (channel > 0) SyncRadio(channel);
        else API.EmitClient(player.Handle, "hud:radio", 0, "[]");
    }

    private static void SyncRadio(int channel)
    {
        var members = Active.Online().Where(e => e.Radio == channel).Select(e => e.Handle!.Value).ToArray();
        foreach (var id in members)
            API.EmitClient(id, "hud:radio", channel, JsonSerializer.Serialize(members.Where(other => other != id)));
    }
}

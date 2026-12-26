using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using Core.Shared;

namespace Core.Server;

public sealed class ServerMain : IScript
{
    public void Initialize()
    {
        API.Log.Info("[core] Server initialized on .NET 10.");
    }

    [OnEvent("onResourceStart")]
    private void OnResourceStart(string resourceName)
    {
        if (resourceName == Native.GetCurrentResourceName())
        {
            API.Log.Info($"[core] Resource '{resourceName}' started.");
        }
    }

    [OnNetEvent(CoreEvents.ServerPing)]
    private void OnClientPing([FromSource] Player? player, string message)
    {
        if (player is null)
        {
            return;
        }

        API.Log.Info($"[core] Ping from {player.Name} ({player.Handle}): {message}");
        API.EmitClient(player.Handle, CoreEvents.ClientPong, $"Server received: {message}");
    }

    [OnCommand("corestatus")]
    private void OnStatusCommand([FromSource] Player? source)
    {
        var caller = source is null ? "console" : $"{source.Name} ({source.Handle})";
        API.Log.Info($"[core] Status requested by {caller}. Online players: {API.Players.Count}");
    }
}

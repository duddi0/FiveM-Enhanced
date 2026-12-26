using CitizenFX.FiveM.Client;
using CitizenFX.FiveM.Shared.Script;
using Core.Shared;

namespace Core.Client;

public sealed class ClientMain : IScript
{
    public void Initialize()
    {
        API.Log.Info("[core] Client initialized on .NET 10.");
    }

    [OnCommand("pingserver")]
    private void OnPingServerCommand()
    {
        API.EmitServer(CoreEvents.ServerPing, "Hello from client");
    }

    [OnNetEvent(CoreEvents.ClientPong)]
    private void OnClientPong(string response)
    {
        API.Log.Info($"[core] {response}");
    }
}

using System.Text.Json;
using CitizenFX.FiveM.Client;
using CitizenFX.FiveM.Client.Script;
using CitizenFX.FiveM.Shared.Script;
using Core.Shared;

namespace Core.Client;

public sealed class ClientMain : IScript
{
    private static readonly string[] CandidateModels = ["mp_m_freemode_01", "a_m_y_skater_01", "player_zero"];
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private const float DefaultSpawnX = 195.5f;
    private const float DefaultSpawnY = -933.3f;
    private const float DefaultSpawnZ = 30.7f;
    private const float DefaultSpawnHeading = 144.0f;

    private bool _isSpawning;
    private bool _panelOpen;

    public void Initialize()
    {
        API.Log.Info("[core] Client initialized on .NET 10.");
        _ = InitialSpawnAsync();
        _ = HudLoopAsync();
    }

    [OnCommand("ui")]
    private void OnToggleUiCommand()
    {
        SetPanelOpen(!_panelOpen);
    }

    [OnCommand("respawn")]
    private void OnRespawnCommand()
    {
        _ = SpawnPlayerAsync(DefaultSpawnX, DefaultSpawnY, DefaultSpawnZ, DefaultSpawnHeading);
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
        ShowToast("Server Pong", response, "success");
    }

    [OnNuiCallback("ui:close")]
    private void OnNuiClose(object? data, NuiCallback cb)
    {
        SetPanelOpen(false);
        cb(new { ok = true });
    }

    [OnNuiCallback("ui:pingServer")]
    private void OnNuiPingServer(IDictionary<string, object>? data, NuiCallback cb)
    {
        var message = "Hello from Core NUI";
        if (data is not null && data.TryGetValue("message", out var value) && value is not null)
        {
            message = value.ToString() ?? message;
        }

        API.EmitServer(CoreEvents.ServerPing, message);
        cb(new { ok = true });
    }

    [OnNuiCallback("ui:respawn")]
    private void OnNuiRespawn(object? data, NuiCallback cb)
    {
        _ = SpawnPlayerAsync(DefaultSpawnX, DefaultSpawnY, DefaultSpawnZ, DefaultSpawnHeading);
        cb(new { ok = true });
    }

    private void SetPanelOpen(bool open)
    {
        _panelOpen = open;
        Native.SetNuiFocus(open, open);
        SendNui("panel:setOpen", new { open });
    }

    private static void SendNui(string type, object payload)
    {
        var json = JsonSerializer.Serialize(new { type, payload }, JsonOptions);
        Native.SendNuiMessage(json);
    }

    private static void ShowToast(string title, string message, string variant = "info", int durationMs = 4000)
    {
        SendNui("toast:show", new { title, message, variant, durationMs });
    }

    private async Task HudLoopAsync()
    {
        while (true)
        {
            await API.Delay(250);

            if (!Native.NetworkIsSessionStarted())
            {
                continue;
            }

            var playerId = Native.PlayerId();
            var ped = Native.PlayerPedId();
            var rawHealth = Native.GetEntityHealth(ped);
            var rawMaxHealth = Native.GetEntityMaxHealth(ped);
            var healthRange = Math.Max(1, rawMaxHealth - 100);
            var healthPct = Math.Clamp((rawHealth - 100) * 100f / healthRange, 0f, 100f);
            var armorPct = Math.Clamp(Native.GetPedArmour(ped), 0, 100);

            SendNui("hud:update", new
            {
                visible = true,
                playerName = Native.GetPlayerName(playerId),
                serverId = Native.GetPlayerServerId(playerId),
                health = healthPct,
                armor = armorPct,
            });
        }
    }

    private async Task InitialSpawnAsync()
    {
        try
        {
            while (!Native.NetworkIsSessionStarted())
            {
                await API.Delay(50);
            }

            if (API.Players.Local.State.TryGet<bool>("core:spawned", out var alreadySpawned) && alreadySpawned)
            {
                API.Log.Info("[core] Hot-reloaded client script without respawning.");
                ShowToast("Core Reloaded", "Client UI and scripts reloaded cleanly.", "info", 3000);
                return;
            }

            // Allow initial streaming & game registries a moment to settle on session start.
            await API.Delay(500);
            await SpawnPlayerAsync(DefaultSpawnX, DefaultSpawnY, DefaultSpawnZ, DefaultSpawnHeading);
        }
        catch (Exception ex)
        {
            API.Log.Error($"[core] Initial spawn failed: {ex}");
        }
    }

    private static async Task<uint?> TryLoadFirstAvailableModelAsync()
    {
        foreach (var modelName in CandidateModels)
        {
            var hash = unchecked((uint)Native.GetHashKey(modelName));

            // Wait briefly for CD image / model tables to mount right after session start.
            for (var i = 0; i < 60 && (!Native.IsModelInCdimage(hash) || !Native.IsModelValid(hash)); i++)
            {
                await API.Delay(50);
            }

            if (!Native.IsModelInCdimage(hash) || !Native.IsModelValid(hash))
            {
                API.Log.Warn($"[core] Model '{modelName}' (0x{hash:X8}) unavailable (cdimage={Native.IsModelInCdimage(hash)}, valid={Native.IsModelValid(hash)}).");
                continue;
            }

            Native.RequestModel(hash);
            for (var i = 0; i < 300 && !Native.HasModelLoaded(hash); i++)
            {
                if (i > 0 && i % 40 == 0)
                {
                    Native.RequestModel(hash);
                }

                await API.Delay(50);
            }

            if (Native.HasModelLoaded(hash))
            {
                API.Log.Info($"[core] Loaded ped model '{modelName}'.");
                return hash;
            }

            API.Log.Warn($"[core] Timed out waiting for ped model '{modelName}' (0x{hash:X8}) to load.");
        }

        return null;
    }

    private async Task SpawnPlayerAsync(float x, float y, float z, float heading)
    {
        if (_isSpawning)
        {
            return;
        }

        _isSpawning = true;
        try
        {
            if (Native.IsPlayerSwitchInProgress())
            {
                Native.StopPlayerSwitch();
            }

            if (!Native.IsScreenFadedOut())
            {
                Native.DoScreenFadeOut(250);
                for (var i = 0; i < 40 && !Native.IsScreenFadedOut(); i++)
                {
                    await API.Delay(10);
                }
            }

            var playerId = Native.PlayerId();
            var modelHash = await TryLoadFirstAvailableModelAsync();
            if (modelHash.HasValue)
            {
                Native.SetPlayerModel(playerId, modelHash.Value);
                Native.SetModelAsNoLongerNeeded(modelHash.Value);
            }
            else
            {
                API.Log.Error("[core] Could not load any candidate ped model; spawning with current ped.");
            }

            var ped = Native.PlayerPedId();
            Native.SetPedDefaultComponentVariation(ped);
            Native.FreezeEntityPosition(ped, true);

            Native.RequestCollisionAtCoord(x, y, z);
            Native.SetEntityCoordsNoOffset(ped, x, y, z, false, false, false);

            for (var i = 0; i < 200 && !Native.HasCollisionLoadedAroundEntity(ped); i++)
            {
                await API.Delay(10);
            }

            Native.NetworkResurrectLocalPlayer(x, y, z, heading, 0, false, true, 0, 0);

            ped = Native.PlayerPedId();
            Native.ClearPedTasksImmediately(ped);
            Native.RemoveAllPedWeapons(ped, true);
            Native.FreezeEntityPosition(ped, false);
            Native.SetEntityVisible(ped, true, false);
            Native.SetPlayerControl(playerId, true, 0);
            API.Players.Local.State.Set("core:spawned", true, false);

            API.Log.Info("[core] Player spawned.");
            ShowToast("Welcome", "Use /ui to open the Core menu.", "success");
        }
        catch (Exception ex)
        {
            API.Log.Error($"[core] SpawnPlayerAsync error: {ex}");
        }
        finally
        {
            Native.ShutdownLoadingScreen();
            Native.ShutdownLoadingScreenNui();
            Native.DoScreenFadeIn(500);
            _isSpawning = false;
        }
    }
}

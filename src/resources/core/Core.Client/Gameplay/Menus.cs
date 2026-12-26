using System.Text.Json;
using CitizenFX.FiveM.Client;
using CitizenFX.FiveM.Client.Script;
using CitizenFX.FiveM.Shared.Script;

namespace Core.Client;

public sealed partial class ClientMain
{
    private bool _menu;
    private string[] _slots = [];

    [OnNetEvent("rp:bar")]
    private void Slots(string data)
    {
        _slots = JsonSerializer.Deserialize<string[]>(data) ?? [];
        SendNui("world:bar", _slots);
    }


    [OnNetEvent("rp:call")]
    private void PhoneCall(int other)
    {
        Native.MumbleClearVoiceTarget(2);
        if (other != 0) Native.MumbleAddVoiceTargetPlayerByServerId(2, other);
        Native.MumbleSetVoiceTarget(other == 0 ? 0 : 2);
        ShowToast("Phone", other == 0 ? "Call ended" : "Connected. Hang up in /phone.");
    }

    private string _weather = "";
    [OnNetEvent("rp:time")]
    private void Clock(int minute, string weather)
    {
        Native.NetworkOverrideClockTime(minute / 60, minute % 60, 0);
        if (_weather != weather) Native.SetWeatherTypeOvertimePersist(weather, 8);
        _weather = weather;
    }

    [OnNetEvent("rp:hospital")]
    private void Hospital()
    {
        CloseMenu("");
        CloseLook(false);
        _ = SpawnPlayerAsync(298.3f, -584.6f, 43.3f, 70);
    }

    [OnNetEvent("rp:service")]
    private void Service(string text) => ShowToast("Public services", text, "info", 8000);

    [OnNetEvent("rp:waypoint")]
    private void Route(float x, float y) => Native.SetNewWaypoint(x, y);

    [OnNetEvent("rp:repair")]
    private void Repair(int net)
    {
        var car = Native.GetVehiclePedIsIn(Native.PlayerPedId(), false);
        if (car != 0 && Native.NetworkGetNetworkIdFromEntity(car) == net) Native.SetVehicleFixed(car);
    }

    [OnNetEvent("rp:fuel")]
    private void Fuel(int net, int fuel)
    {
        var car = Native.GetVehiclePedIsIn(Native.PlayerPedId(), false);
        if (car == 0 || Native.NetworkGetNetworkIdFromEntity(car) != net) return;
        Native.SetVehicleFuelLevel(car, fuel);
        if (fuel == 0) Native.SetVehicleEngineOn(car, false, true, true);
        if (fuel <= 10) ShowToast("Low fuel", $"{fuel}% remaining.", "warning");
    }

    [OnNetEvent("rp:menu")]
    private void Menu(string data)
    {

        if (!_menu && !Available()) return;
        _menu = true;
        Native.SetNuiFocus(true, true);
        SendNui("rp:menu", JsonSerializer.Deserialize<JsonElement>(data));
    }

    [OnNetEvent("rp:close")]
    private void CloseMenu(string message)
    {
        if (_menu)
        {
            _menu = false;
            Native.SetNuiFocus(false, false);
            SendNui("rp:close", new { });
        }
        if (message.Length != 0) ShowToast("City", message);
    }

    [OnNuiCallback("rp:close")]
    private void LeaveMenu(object? data, NuiCallback cb)
    {
        API.EmitServer("rp:dismiss");
        CloseMenu("");
        cb(new { ok = true });
    }

    [OnNuiCallback("rp:submit")]
    private void SubmitMenu(IDictionary<string, object>? form, NuiCallback cb)
    {
        string Read(string k) => form != null && form.TryGetValue(k, out var v) && v is string s ? s : "";
        if (_menu) API.EmitServer("rp:submit", Read("ticket"), Read("key"), Read("value"), Read("recipient"));
        cb(new { ok = _menu });
    }
}








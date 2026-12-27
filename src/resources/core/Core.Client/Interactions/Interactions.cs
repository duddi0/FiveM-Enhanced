using CitizenFX.FiveM.Client;
using CitizenFX.FiveM.Shared.Script;
using Core.Shared;

namespace Core.Client;

public sealed partial class ClientMain
{
    private Place? _near;
    private bool _working, _worldReady;
    private int _host, _expires;
    private float _range = 8;

    private async Task World()
    {
        if (_worldReady) return;
        _worldReady = true;
        _ = InitMinimapAsync();
        _ = NearbyLoopAsync();
        Native.NetworkSetVoiceActive(true);
        Native.MumbleSetTalkerProximity(_range);
        Native.RegisterKeyMapping("belt", "Toggle seatbelt", "keyboard", "B");
        Native.RegisterKeyMapping("+coreradio", "Talk on public radio", "keyboard", "CAPITAL");
        Native.RegisterKeyMapping("interact", "Use nearby interaction", "keyboard", "E");
        Native.RegisterKeyMapping("voiceRange", "Cycle speaking distance", "keyboard", "F11");
        Native.RegisterKeyMapping("inventory", "Open inventory", "keyboard", "I");
        for (var i = 1; i <= 5; i++) Native.RegisterKeyMapping("slot" + i, "Use item " + i, "keyboard", i.ToString());
        foreach (var p in Place.All)
        {
            var blip = Native.AddBlipForCoord(p.Point.X, p.Point.Y, p.Point.Z);
            Native.SetBlipSprite(blip, p.Sprite);
            Native.SetBlipAsShortRange(blip, true);
        }
        var model = API.Hash("s_m_y_chef_01");
        if (!Native.IsModelInCdimage(model) || !Native.IsModelValid(model)) return;
        Native.RequestModel(model);
        for (var i = 0; i < 100 && !Native.HasModelLoaded(model); i++) await API.Delay(50);
        if (!Native.HasModelLoaded(model)) return;
        var pos = Place.All[0].Point;
        _host = Native.CreatePed(4, model, pos.X, pos.Y, pos.Z - 1, 62, false, false);
        Native.SetModelAsNoLongerNeeded(model);
        if (_host == 0) return;
        Native.SetBlockingOfNonTemporaryEvents(_host, true);
        Native.SetEntityInvincible(_host, true, false);
        Native.FreezeEntityPosition(_host, true);
    }

    private void Slot(int n)
    {
        if (!Available() || _working) return;
        if (n is >= 1 and <= 5) SendNui("world:barShow", new { durationMs = 4000 });
        API.EmitServer("rp:inventory", n);
    }
    [OnCommand("inventory")] private void Inventory() => Slot(0);
    [OnCommand("slot1")] private void One() => Slot(1);
    [OnCommand("slot2")] private void Two() => Slot(2);
    [OnCommand("slot3")] private void Three() => Slot(3);
    [OnCommand("slot4")] private void Four() => Slot(4);
    [OnCommand("slot5")] private void Five() => Slot(5);

    [OnCommand("voiceRange")]
    private void VoiceRange()
    {
        if (!_worldReady) return;
        _range = _range switch { 3 => 8, 8 => 20, _ => 3 };
        Native.MumbleSetTalkerProximity(_range);
        _voiceUntil = Environment.TickCount64 + 4000;
        SendNui("hud:update", new { range = _range, voiceVisible = true });
        ShowToast("Voice", $"Speaking distance: {_range} m");
    }

    private bool Available() => _worldReady && !_isSpawning && !_fly && !_frozen && _watch == 0 &&
        !_panelOpen && _draft == null && !Native.IsNuiFocused() && !Native.IsPauseMenuActive() &&
        !Native.IsEntityDead(Native.PlayerPedId(), false);

    [OnCommand("interact")]
    private void UseNearby()
    {
        if (_near != null && !_working && Available()) API.EmitServer("rp:begin", _near.Id);
    }

    [OnNetEvent("rp:needs")]
    private void NeedsChanged(int hunger, int thirst)
    {
        _hunger = hunger;
        _thirst = thirst;
        SendNui("hud:update", new { hunger, thirst });
        if (hunger <= 15 || thirst <= 15) ShowToast("Low supplies", "Visit the chef in Legion Square.", "warning");
    }

    [OnNetEvent("rp:progress")]
    private void Progress(string key, int duration)
    {
        if (duration > 0 && (_near?.Id != key || !Available())) { API.EmitServer("rp:cancel"); return; }
        _working = duration > 0;
        _expires = Native.GetGameTimer() + duration + 3000;
        SendNui("world:prompt", new { label = _near?.Label, duration });
    }

    private async Task NearbyLoopAsync()
    {
        long nextCheck = 0;
        while (_worldReady)
        {
            var now = Environment.TickCount64;
            if (!_working || now >= nextCheck)
            {
                nextCheck = now + 200;
                var place = Available() ? Place.Closest(Native.GetEntityCoords(Native.PlayerPedId(), false)) : null;
                if (_working && (place != _near || Native.GetGameTimer() > _expires))
                {
                    API.EmitServer("rp:cancel");
                    _working = false;
                }
                if (place != _near)
                {
                    _near = place;
                    SendNui("world:prompt", new { label = place?.Label, duration = 0 });
                }
            }
            if (_working && Native.IsControlJustPressed(0, 177))
            {
                API.EmitServer("rp:cancel");
                _working = false;
                _near = null;
                SendNui("world:prompt", new { label = (string?)null, duration = 0 });
            }
            await API.Delay(_working ? 0 : 200);
        }
    }
}




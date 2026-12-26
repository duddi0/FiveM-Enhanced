using CitizenFX.FiveM.Client;
using CitizenFX.FiveM.Shared.Script;
using Core.Shared;
using System.Text.Json;

namespace Core.Client;

public sealed partial class ClientMain
{
    private long? _cash, _bank, _seenCash, _seenBank;
    private int? _hunger, _thirst;
    private long _walletUntil, _voiceUntil;
    private int _fuelNet, _fuelLevel, _channel, _lastPed, _lastHealth, _lastSample, _minimap;
    private string _plate = "";
    private float _stress;
    private bool _transmitting, _phoneActive, _minimapReady;
    private int _beltPed, _beltCar, _currentCar;
    private bool _previousEject;
    private float _body;
    private readonly Dictionary<int, float> _harness = new();

    [OnNetEvent("hud:wallet")]
    private void Wallet(string data)
    {
        using var doc = JsonDocument.Parse(data);
        var p = doc.RootElement;
        _cash = p.GetProperty("cash").GetInt64();
        _bank = p.GetProperty("bank").GetInt64();
        _fuelNet = p.GetProperty("net").GetInt32();
        _fuelLevel = p.GetProperty("fuel").GetInt32();
        _plate = p.GetProperty("plate").GetString() ?? "";
    }

    [OnCommand("cash")]
    private void ShowCash()
    {
        if (_character == null || _isSpawning) return;
        _walletUntil = Environment.TickCount64 + 5000;
        SendNui("hud:update", new { cash = _cash, bank = _bank, walletVisible = true });
    }

    [OnNetEvent("hud:radio")]
    private void Radio(int channel, string peers)
    {
        var keep = _transmitting && channel > 0 && !_phoneActive && Available();
        StopRadio();
        Native.MumbleClearVoiceTarget(3);
        foreach (var peer in JsonSerializer.Deserialize<int[]>(peers) ?? [])
            Native.MumbleAddVoiceTargetPlayerByServerId(3, peer);
        if (_channel != channel)
            ShowToast("Radio", channel == 0 ? "Disconnected" : $"Channel {channel} · Hold Caps Lock to talk.");
        _channel = channel;
        if (keep) StartRadio();
    }

    [OnCommand("+coreradio")]
    private void StartRadio()
    {
        if (_channel == 0 || _phoneActive || !Available()) return;
        Native.MumbleSetVoiceTarget(3);
        _transmitting = true;
    }

    [OnCommand("-coreradio")]
    private void StopRadio()
    {
        if (!_transmitting) return;
        _transmitting = false;
        Native.MumbleSetVoiceTarget(0);
    }

    [OnTick]
    private void EquipmentControls()
    {
        if (_minimapReady && _character != null && Native.HasScaleformMovieLoaded(_minimap))
        {
            Native.BeginScaleformMovieMethod(_minimap, "SETUP_HEALTH_ARMOUR");
            Native.ScaleformMovieMethodAddParamInt(3);
            Native.EndScaleformMovieMethod();
        }
        if (_transmitting)
        {
            if (!Available()) StopRadio();
            else Native.SetControlNormal(0, 249, 1f);
        }
        if (_beltPed == 0) return;
        if (Native.PlayerPedId() != _beltPed || Native.GetVehiclePedIsIn(_beltPed, false) != _beltCar ||
            Native.IsEntityDead(_beltPed, false)) ReleaseBelt();
        else Native.DisableControlAction(0, 75, true);
    }

    private async Task InitMinimapAsync()
    {
        var handle = Native.RequestScaleformMovie("minimap");
        for (var i = 0; i < 100 && !Native.HasScaleformMovieLoaded(handle); i++)
            await API.Delay(50);
        if (!Native.HasScaleformMovieLoaded(handle)) return;
        _minimap = handle;
        Native.SetBigmapActive(true, false);
        await API.Delay(0);
        Native.SetBigmapActive(false, false);
        _minimapReady = true;
    }

    private void ReleaseBelt()
    {
        if (_beltPed != 0 && Native.DoesEntityExist(_beltPed))
            Native.SetPedConfigFlag(_beltPed, 32, _previousEject);
        _beltCar = _beltPed = 0;
    }

    [OnCommand("belt")]
    private void ToggleBelt()
    {
        if (_beltPed != 0) { ReleaseBelt(); return; }
        if (!Available()) return;
        var ped = Native.PlayerPedId();
        var car = Native.GetVehiclePedIsIn(ped, false);
        if (car == 0 || !HudMetrics.HasBelt(Native.GetVehicleClass(car))) return;
        if (_harness.GetValueOrDefault(car, 100) <= 0)
        {
            ShowToast("Harness", "Repair the vehicle before using this belt.", "warning");
            return;
        }
        _beltPed = ped;
        _beltCar = car;
        _previousEject = Native.GetPedConfigFlag(ped, 32, false);
        Native.SetPedConfigFlag(ped, 32, false);
    }

    private object? VehicleInfo(int car, int speed)
    {
        if (car == 0) { _currentCar = 0; return null; }
        var body = Native.GetVehicleBodyHealth(car);
        var vehicleClass = Native.GetVehicleClass(car);
        var hasBelt = HudMetrics.HasBelt(vehicleClass);
        var harness = _harness.GetValueOrDefault(car, 100);
        if (body >= 999.9f && (_currentCar != car || _body < 999.9f))
        {
            harness = 100;
        }
        else if (_currentCar == car)
        {
            if (body > _body + 5) harness = 100;
            harness = HudMetrics.Harness(harness, _body - body, car == _beltCar);
        }
        if (_currentCar != car && _harness.Count >= 64)
        {
            foreach (var stale in _harness.Keys.Where(id => !Native.DoesEntityExist(id)).ToArray())
                _harness.Remove(stale);
        }
        _body = body;
        _currentCar = car;
        _harness[car] = harness;
        if (harness <= 0 && car == _beltCar)
        {
            ReleaseBelt();
            ShowToast("Harness", "Harness broken from impact.", "warning");
        }
        var owned = _fuelNet > 0 && Native.NetworkGetEntityIsNetworked(car)
            && Native.NetworkGetNetworkIdFromEntity(car) == _fuelNet
            && Native.GetVehicleNumberPlateText(car)?.Trim() == _plate;
        return new
        {
            speed,
            altitude = HudMetrics.Altitude(Native.GetEntityHeightAboveGround(car), vehicleClass),
            engine = HudMetrics.Percent(Native.GetVehicleEngineHealth(car) / 10f),
            fuel = owned ? _fuelLevel : HudMetrics.Percent(Native.GetVehicleFuelLevel(car)),
            nitro = Native.IsNitrousActive(car) || Native.IsVehicleRocketBoostActive(car),
            belt = hasBelt ? (_beltCar == car ? "On" : "Off") : "N/A",
            harness = hasBelt ? HudMetrics.Percent(harness) : (int?)null
        };
    }

    private async Task HudLoopAsync()
    {
        while (true)
        {
            await API.Delay(_currentCar == 0 ? 250 : 125);
            CheckMenuFocus();
            if (_character == null || !Native.NetworkIsSessionStarted()) continue;
            try
            {
                var player = Native.PlayerId();
                var ped = Native.PlayerPedId();
                var car = Native.GetVehiclePedIsIn(ped, false);
                var speed = car == 0 ? 0 : HudMetrics.Speed(Native.GetEntitySpeed(car));
                var hp = Native.GetEntityHealth(ped);
                var now = Native.GetGameTimer();
                var tick = Environment.TickCount64;
                var delta = Math.Clamp((now - _lastSample) / 1000f, 0, 1);
                if (!_isSpawning && _cash.HasValue && _bank.HasValue && (_cash != _seenCash || _bank != _seenBank))
                {
                    _seenCash = _cash;
                    _seenBank = _bank;
                    _walletUntil = tick + 5000;
                }
                if (_isSpawning || Native.IsEntityDead(ped, false))
                {
                    _lastPed = 0;
                }
                else
                {
                    _stress = HudMetrics.Stress(_stress, ped == _lastPed ? _lastHealth - hp : 0,
                        Native.IsPedShooting(ped), speed, delta);
                    _lastPed = ped;
                    _lastHealth = hp;
                }
                _lastSample = now;
                var underwater = Native.IsPedSwimmingUnderWater(ped);
                var talking = Native.NetworkIsPlayerTalking(player);
                var chute = HudMetrics.Parachute(
                    Native.IsPedInParachuteFreeFall(ped),
                    Native.GetPedParachuteState(ped),
                    Native.GetPedParachuteLandingType(ped),
                    Native.HasPedGotWeapon(ped, API.Hash("GADGET_PARACHUTE"), 0));
                SendNui("hud:update", new
                {
                    visible = !_isSpawning && _draft == null && !Native.IsPauseMenuActive(),
                    playerName = _character,
                    serverId = Native.GetPlayerServerId(player),
                    health = HudMetrics.Percent((hp - 100) * 100f / Math.Max(1, Native.GetEntityMaxHealth(ped) - 100)),
                    armor = HudMetrics.Percent(Native.GetPedArmour(ped)),
                    hunger = _hunger,
                    thirst = _thirst,
                    stamina = HudMetrics.Stamina(Native.GetPlayerSprintStaminaRemaining(player)),
                    stress = HudMetrics.Percent(_stress),
                    oxygen = underwater
                        ? HudMetrics.Percent(Native.GetPlayerUnderwaterTimeRemaining(player) * 10) : 100,
                    underwater,
                    parachute = chute,
                    talking,
                    voiceVisible = talking || tick < _voiceUntil,
                    range = _range,
                    radio = _channel,
                    transmitting = _transmitting,
                    cash = _cash, bank = _bank,
                    walletVisible = tick < _walletUntil,
                    vehicle = VehicleInfo(car, speed)
                });
            }
            catch (Exception ex)
            {
                API.Log.Warn($"[core] HUD update failed ({ex.GetType().Name}).");
                await API.Delay(2000);
            }
        }
    }
}


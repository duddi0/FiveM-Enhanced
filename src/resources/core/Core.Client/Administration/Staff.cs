using System.Numerics;
using System.Text.Json;
using CitizenFX.FiveM.Client;
using CitizenFX.FiveM.Shared.Script;

namespace Core.Client;

public sealed partial class ClientMain
{
    private bool _fly, _frozen, _flyLoop, _watchLoop;
    private int _watch;

    [OnNetEvent("core:staff")]
    private void Staff(string action,string data)
    {
        var ped=Native.PlayerPedId();
        switch(action)
        {
            case "setrole":
                Fly(false);
                StopWatching();
                ShowToast("Staff role",data);
                break;
            case "warn":
                ShowToast("Staff warning",data,"warning",9000);
                break;
            case "freeze":
                _frozen=data=="1";
                Native.FreezeEntityPosition(ped,_frozen || _fly || _draft!=null);
                ShowToast("Staff",_frozen ? "Movement frozen" : "Movement restored");
                break;
            case "tpm":
                _ = TeleportToWaypoint();
                break;
            case "tp":
            case "bring":
                var xyz=JsonSerializer.Deserialize<float[]>(data)!;
                Native.RequestCollisionAtCoord(xyz[0],xyz[1],xyz[2]);
                Native.SetEntityCoordsNoOffset(ped,xyz[0],xyz[1],xyz[2],false,false,false);
                break;
            case "revive":
                var v=Native.GetEntityCoords(ped,false);
                Native.NetworkResurrectLocalPlayer(v.X,v.Y,v.Z,Native.GetEntityHeading(ped),0,false,true,0,0);
                ped=Native.PlayerPedId();
                goto case "heal";
            case "heal":
                Native.SetEntityHealth(ped,Native.GetEntityMaxHealth(ped),0,0);
                break;
            case "noclip":
                CloseLook(false);
                Fly(data=="1");
                break;
            case "spectate":
                CloseLook(false);
                _watch=int.Parse(data);
                if (_watch==0) { StopWatching(); break; }
                var index=Native.GetPlayerFromServerId(_watch);
                if(index<0 || !Native.NetworkIsPlayerActive(index))
                {
                    StopWatching();
                    ShowToast("Spectate","Target out of streaming range. Use /tp first.");
                    break;
                }
                Native.NetworkSetInSpectatorMode(true,Native.GetPlayerPed(index));
                ShowToast("Spectate","Use /spectate to exit.");
                _ = WatchLoopAsync();
                break;
        }
    }

    private void StopWatching()
    {
        _watch=0;
        Native.NetworkSetInSpectatorMode(false,Native.PlayerPedId());
        API.EmitServer("core:watch:ended");
    }

    private void Fly(bool enabled)
    {
        _fly=enabled;
        var ped=Native.PlayerPedId();
        Native.SetEntityCollision(ped,!enabled,true);
        Native.SetEntityVisible(ped,!enabled,false);
        Native.FreezeEntityPosition(ped,enabled || _frozen || _draft!=null);
        Native.SetEntityInvincible(ped,enabled,false);
        if(enabled)
        {
            ShowToast("Noclip","WASD move, Q/E down/up, Shift fast. /noclip to exit.");
            _ = FlyLoopAsync();
        }
    }

    private async Task WatchLoopAsync()
    {
        if (_watchLoop) return;
        _watchLoop = true;
        try
        {
            while (_watch != 0)
            {
                var index = Native.GetPlayerFromServerId(_watch);
                if (index < 0 || !Native.NetworkIsPlayerActive(index)) StopWatching();
                await API.Delay(250);
            }
        }
        finally { _watchLoop = false; }
    }

    private async Task FlyLoopAsync()
    {
        if (_flyLoop) return;
        _flyLoop = true;
        try
        {
            while (_fly)
            {
                if (!_frozen && !_panelOpen && !Native.IsNuiFocused())
                {
                    static int Key(int code) => Native.IsControlPressed(0, code) ? 1 : 0;
                    var ped = Native.PlayerPedId();
                    var yaw = Native.GetGameplayCamRot(2).Z * MathF.PI / 180f;
                    var forward = new Vector3(-MathF.Sin(yaw), MathF.Cos(yaw), 0);
                    var right = new Vector3(forward.Y, -forward.X, 0);
                    var direction = forward * (Key(32) - Key(33)) + right * (Key(35) - Key(34)) + Vector3.UnitZ * (Key(38) - Key(44));
                    var pos = Native.GetEntityCoords(ped, false) + direction * Math.Min(.05f, Native.GetFrameTime()) * (Key(21) > 0 ? 30 : 6);
                    Native.SetEntityCoordsNoOffset(ped, pos.X, pos.Y, pos.Z, false, false, false);
                }
                await API.Delay(0);
            }
        }
        finally { _flyLoop = false; }
    }

    [OnEvent("onClientResourceStop")]
    private void Cleanup(string name)
    {
        if(name!=Native.GetCurrentResourceName()) return;
        _worldReady = false;
        Native.SetNuiFocus(false,false);
        Native.MumbleSetVoiceTarget(0);
        Native.MumbleClearVoiceTarget(2);
        Native.MumbleClearVoiceTarget(3);
        ReleaseBelt();
        if (_minimap != 0 && Native.HasScaleformMovieLoaded(_minimap))
        {
            Native.BeginScaleformMovieMethod(_minimap, "SETUP_HEALTH_ARMOUR");
            Native.ScaleformMovieMethodAddParamInt(0);
            Native.EndScaleformMovieMethod();
        }
        _minimapReady = false;
        if (_host != 0) Native.DeletePed(_host);
        if (_findingGround) Native.ClearFocus();
        _frozen=false;
        if (_fly) Fly(false);
        if (_watch!=0) StopWatching();
        CloseLook(false);
        Native.FreezeEntityPosition(Native.PlayerPedId(),false);
    }
}





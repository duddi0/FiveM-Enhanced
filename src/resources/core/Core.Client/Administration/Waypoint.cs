using CitizenFX.FiveM.Client;

namespace Core.Client;

public sealed partial class ClientMain
{
    private bool _findingGround;

    private bool CanTeleport(int ped, int vehicle) =>
        _character != null && !_isSpawning && !_fly && !_frozen && _watch == 0 && _draft == null &&
        Native.PlayerPedId() == ped && !Native.IsEntityDead(ped, false) &&
        Native.GetVehiclePedIsIn(ped, false) == vehicle &&
        (vehicle == 0 || Native.GetPedInVehicleSeat(vehicle, -1, false) == ped);

    private async Task TeleportToWaypoint()
    {
        if (_findingGround) return;
        const int waypointSprite = 8;
        var marker = Native.GetFirstBlipInfoId(waypointSprite);
        if (!Native.IsWaypointActive() || !Native.DoesBlipExist(marker))
        {
            ShowToast("Teleport", "Set a waypoint on the map first.", "warning");
            return;
        }
        var ped = Native.PlayerPedId();
        var vehicle = Native.GetVehiclePedIsIn(ped, false);
        if (!CanTeleport(ped, vehicle))
        {
            ShowToast("Teleport", "Stand on foot or take the driver seat first.", "warning");
            return;
        }

        var target = Native.GetBlipCoords(marker);
        _findingGround = true;
        try
        {
            // Stream the destination without moving the player until collision is available.
            for (var i = 0; i < 50; i++)
            {
                var height = (i % 4) switch { 0 => 50f, 1 => 200f, 2 => 450f, _ => 800f };
                Native.SetFocusPosAndVel(target.X, target.Y, height, 0, 0, 0);
                Native.RequestCollisionAtCoord(target.X, target.Y, height);
                await API.Delay(100);
                if (!CanTeleport(ped, vehicle) || !Native.DoesBlipExist(marker) ||
                    Native.GetBlipCoords(marker) != target) return;
                if (!Native.GetGroundZFor_3dCoord(target.X, target.Y, 1100, out var z, false, false) ||
                    !float.IsFinite(z) || z < -50 || z > 1000) continue;
                var hasWater = Native.GetWaterHeightNoWaves(target.X, target.Y, z + 1, out var water);
                if (!Core.Shared.CharacterData.DryGround(z, hasWater ? water : null))
                    continue;

                var entity = vehicle == 0 ? ped : vehicle;
                Native.SetEntityVelocity(entity, 0, 0, 0);
                Native.SetEntityCoordsNoOffset(entity, target.X, target.Y, z + 1f, false, false, false);
                if (vehicle != 0) Native.SetVehicleOnGroundProperly(vehicle, 5f);
                ShowToast("Teleport", "Arrived at your waypoint.", "success");
                return;
            }
            ShowToast("Teleport", "No dry ground found. Choose another waypoint.", "warning");
        }
        catch (Exception ex)
        {
            API.Log.Warn($"[core] Waypoint teleport failed ({ex.GetType().Name}).");
            ShowToast("Teleport", "Could not reach the waypoint.", "error");
        }
        finally
        {
            _findingGround = false;
            Native.ClearFocus();
        }
    }
}


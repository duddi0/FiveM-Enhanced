using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using System.Numerics;

namespace Core.Server;

internal sealed class Car
{
    public Guid Vin { get; set; }
    public string Model { get; set; } = "blista";
    public string Plate { get; set; } = "";
    public int Network { get; set; }
    public int Fuel { get; set; } = 100;
    public bool Locked { get; set; }
    public string State { get; set; } = "stored";

    internal void Transition(string op, bool exists)
    {
        switch (op)
        {
            case "retrieve" when State == "stored" && !exists && Fuel > 0: State = "retrieving"; break;
            case "activate" when State == "retrieving" && exists: State = "active"; break;
            case "store" when State == "active" && exists:
            case "recover" when State != "stored" && !exists:
                State = "stored"; Network = 0; Locked = false; Fuel = Math.Max(5, Fuel); break;
            default: throw new Refused("Vehicle unavailable for this action.");
        }
    }
}
internal sealed partial class Profile { public Car? Vehicle { get; set; } }

internal sealed partial class Gameplay
{
    internal Task<Profile> BuyCar(long id, Guid request, string model) =>
        Change(id, request, "purchase car", 0, (p, _) =>
        {
            Require(p.Vehicle == null, "Your garage is full.");
            p.Bank -= model switch { "blista" => 100000, "sultan" => 250000, _ => throw new Refused("Unknown model.") };
            p.Vehicle = new Car { Vin = request, Plate = "RP" + request.ToString("N")[..6].ToUpperInvariant(), Model = model };
        });
}

public sealed partial class Accounts
{
    private static int Entity(Car car)
    {
        if (car.Network <= 0) return 0;
        var ent = Native.NetworkGetEntityFromNetworkId(car.Network);
        return ent != 0 && Native.DoesEntityExist(ent) && Native.GetEntityModel(ent) == Native.GetHashKey(car.Model)
            && Native.GetVehicleNumberPlateText(ent)?.Trim() == car.Plate ? ent : 0;
    }

    private static async Task VehicleCommand(Gameplay game, Sessions.Entry e, Guid request, string menu, string key)
    {
        var id = e.Account!.Id;
        if (menu == "dealer") { await game.BuyCar(id, request, key); return; }
        var car = (await game.Read(id)).Vehicle ?? throw new Refused("No vehicle owned.");
        Gameplay.Require(Active.Find(e.Handle!.Value) == e && Here(e, menu), "Return to the service.");
        var ent = Entity(car);
        var pos = Location(e) ?? throw new Refused("Leave the vehicle first.");
        var close = ent != 0 && Vector3.Distance(pos, Native.GetEntityCoords(ent)) < 12;
        if (menu == "garage" && key == "retrieve")
        {
            await game.Change(id, request, key, 0, (p, _) => p.Vehicle!.Transition(key, ent != 0));
            Gameplay.Require(Active.Find(e.Handle!.Value) == e && Here(e, menu), "Return to the garage.");
            var handle = Native.CreateVehicleServerSetter(unchecked((uint)Native.GetHashKey(car.Model)), "automobile", 220.1f, -806.8f, 30.5f, 160);
            Gameplay.Require(handle != 0, "Spawn failed. Recover at impound.");
            try
            {
                Native.SetVehicleNumberPlateText(handle, car.Plate);
                var net = Native.NetworkGetNetworkIdFromEntity(handle);
                Gameplay.Require(net > 0, "Vehicle could not synchronize.");
                await game.Change(id, Guid.NewGuid(), "activate", 0, (p, _) =>
                {
                    p.Vehicle!.Transition("activate", true);
                    p.Vehicle.Network = net;
                });
            }
            catch { Native.DeleteEntity(handle); throw; }
            return;
        }
        if (menu == "garage" && key == "store" && close)
        {
            Gameplay.Require(Enumerable.Range(-1, 4).All(seat => Native.GetPedInVehicleSeat(ent, seat) == 0), "All passengers must exit.");
            Native.DeleteEntity(ent);
            Gameplay.Require(!Native.DoesEntityExist(ent), "Vehicle still in use.");
            await game.Change(id, request, key, 0, (p, _) => p.Vehicle!.Transition("store", true));
            return;
        }
        if (menu == "impound" && key == "recover")
        {
            await game.Change(id, request, key, 0, (p, _) => { p.Vehicle!.Transition("recover", ent != 0); p.Bank -= 2000; });
            return;
        }
        if (menu == "fuel" && key == "fill" && close && car.Fuel < 100)
        {
            await game.Change(id, request, key, 0, (p, _) => { p.Cash -= (100 - p.Vehicle!.Fuel) * 5; p.Vehicle.Fuel = 100; });
            if (Active.Find(e.Handle!.Value) == e) API.EmitClient(e.Handle.Value, "rp:fuel", car.Network, 100);
            return;
        }
        throw new Refused("Check vehicle location and state.");
    }

    [OnCommand("keys")]
    private async void Keys([FromSource] Player? player)
    {
        if (player == null || Active.Find(player.Handle) is not { } e || e.Processing ||
            Environment.TickCount64 < e.NextMenu || Location(e) == null) return;
        e.NextMenu = Environment.TickCount64 + 1000;
        e.Processing = true;
        try
        {
            var game = new Gameplay(_connection!);
            var id = e.Account!.Id;
            var car = (await game.Read(id)).Vehicle;
            if (car == null || Entity(car) is not > 0 || Location(e) is not { } pos || Active.Find(player.Handle) != e) return;
            var entity = Entity(car);
            if (Vector3.Distance(pos, Native.GetEntityCoords(entity)) > 15) return;
            var result = await game.Change(id, Guid.NewGuid(), "keys", 0, (p, _) => p.Vehicle!.Locked = !p.Vehicle.Locked);
            if (Entity(car) == entity) Native.SetVehicleDoorsLocked(entity, result.Vehicle!.Locked ? 2 : 1);
        }
        catch (Exception ex) { Failure(e, ex); }
        finally { e.Processing = false; }
    }

    private async void BurnFuel()
    {
        foreach (var e in Active.Online())
        {
            if (!e.Spawned || e.Processing || e.Handle is not int id) continue;
            try
            {
                var ped = Native.GetPlayerPed(id.ToString());
                var vehicle = ped == 0 ? 0 : Native.GetVehiclePedIsIn(ped, false);
                if (vehicle == 0 || Native.GetPedInVehicleSeat(vehicle, -1) != ped || Native.GetEntitySpeed(vehicle) < 1) continue;
                var game = new Gameplay(_connection!);
                var car = (await game.Read(e.Account!.Id)).Vehicle;
                if (car == null || Entity(car) != vehicle || Active.Find(id) != e) continue;
                var state = await game.Change(e.Account.Id, Guid.NewGuid(), "fuel", 0, (p, _) =>
                {
                    Gameplay.Require(p.Vehicle!.Network == car.Network, "Vehicle changed.");
                    p.Vehicle.Fuel = Math.Max(0, p.Vehicle.Fuel - 1);
                });
                if (Active.Find(id) == e) API.EmitClient(id, "rp:fuel", car.Network, state.Vehicle!.Fuel);
            }
            catch (Exception ex) { API.Log.Warn($"[core] Fuel update failed ({ex.GetType().Name})"); }
        }
    }
}


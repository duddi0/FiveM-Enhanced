using CitizenFX.FiveM.Server;
using Core.Shared;

namespace Core.Server;

internal sealed partial class Profile
{
    public string Job { get; set; } = "";
    public bool Duty { get; set; }
    public int Completed { get; set; }
    public DateTime Started { get; set; }
    public DateTime NextShift { get; set; }
    public long Paycheck { get; set; }
    internal long Contribution;
    internal int Grade => Math.Min(3, Completed / 10 + 1);
}

internal sealed partial class Gameplay
{
    internal static readonly Dictionary<string, (string Label, long Pay, int Seconds)> Work = new()
    {
        ["delivery"] = ("Parcel delivery", 5500, 20),
        ["taxi"] = ("Taxi", 9000, 55),
        ["truck"] = ("Trucking", 14000, 100),
        ["mechanic"] = ("Mechanic", 7500, 35)
    };

    internal Task<Profile> Shift(long id, Guid ticket, string menu, string key, bool hasVehicle, DateTime now) =>
        Change(id, ticket, "job:" + key, 0, (p, _) =>
        {
            if (menu == "work")
            {
                switch (key)
                {
                    case "collect":
                        Require(p.Paycheck > 0, "No wages due.");
                        p.Bank = checked(p.Bank + p.Paycheck); p.Paycheck = 0; return;
                    case "cancel":
                        Require(p.Duty, "No active assignment."); p.Duty = false; return;
                    default:
                        Require(Work.ContainsKey(key) && !p.Duty && p.NextShift <= now, "Finish your shift or wait for cooldown.");
                        if (p.Job != key) p.Completed = 0;
                        p.Job = key; p.Started = now; p.Duty = true; return;
                }
            }
            Require(Work.ContainsKey(menu) && key == "finish" && p.Job == menu && p.Duty, "No matching assignment.");
            var job = Work[menu];
            Require(now >= p.Started.AddSeconds(job.Seconds) && now <= p.Started.AddHours(1), "Too early or shift expired.");
            Require(menu == "delivery" || hasVehicle, "Bring the required vehicle.");
            if (menu == "mechanic")
            {
                var kit = p.Bag.FirstOrDefault(x => x.Value.Type == "kit");
                Require(kit.Key != 0, "A repair kit is required.");
                p.Bag.Remove(kit.Key);
            }
            var award = job.Pay * p.Grade;
            p.Contribution = award / 10;
            p.Paycheck = checked(p.Paycheck + award - p.Contribution);
            p.Duty = false; p.Completed++; p.NextShift = now.AddSeconds(30);
        });
}

public sealed partial class Accounts
{
    private static async Task RunJob(Gameplay game, Sessions.Entry e, Guid guid, string menu, string key)
    {
        var id = e.Handle!.Value;
        var ped = Native.GetPlayerPed(id.ToString());
        var veh = Native.GetVehiclePedIsIn(ped, false);
        var driver = veh != 0 && Native.GetPedInVehicleSeat(veh, -1) == ped;
        if (menu == "truck" && driver)
        {
            var hash = Native.GetEntityModel(veh);
            driver = new[] { "phantom", "hauler", "packer", "mule", "benson" }.Any(x => Native.GetHashKey(x) == hash);
        }
        var result = await game.Shift(e.Account!.Id, guid, menu, key, driver, DateTime.UtcNow);
        if (Active.Find(id) != e) return;
        if (menu == "mechanic") API.EmitClient(id, "rp:repair", Native.NetworkGetNetworkIdFromEntity(veh));
        var point = Place.All.First(p => p.Id == (result.Duty ? result.Job : "work")).Point;
        API.EmitClient(id, "rp:waypoint", point.X, point.Y);
    }
}

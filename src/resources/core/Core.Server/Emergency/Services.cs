using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using System.Numerics;

namespace Core.Server;

internal sealed partial class Profile
{
    public List<string> Records { get; set; } = [];
    public DateTime Custody { get; set; }
}

internal sealed partial class Gameplay
{
    internal static bool CanServe(string job, string action) => job switch
    {
        "ems" => action == "treat",
        "police" => action is "fine" or "custody" or "evidence",
        _ => false
    };

    internal Task<Profile> Case(long actor, long subject, string job, string action, string reason, DateTime now)
    {
        Require(subject > 0 && CanServe(job, action) && reason.Length is >= 2 and <= 120, "Unauthorized or missing reason.");
        return Change(actor, Guid.NewGuid(), action, subject, (a, b) =>
        {
            if (action == "fine") b!.Bank -= 2500;
            if (action == "custody") b!.Custody = now.AddMinutes(2);
            var line = $"{now:u} {action} by #{actor} for #{subject}: {reason}";
            foreach (var entry in new[] { a, b! })
            {
                entry.Records.Add(line);
                if (entry.Records.Count > 100) entry.Records.RemoveAt(0);
            }
        });
    }
}

public sealed partial class Accounts
{
    private static void Notice(Sessions.Entry e, string text)
    {
        if (e.Handle is int id && Active.Find(id) == e) API.EmitClient(id, "rp:service", text);
    }

    private static bool Authorized(Sessions.Entry e) => e.Service is "police" or "ems" &&
        Native.IsPlayerAceAllowed(e.Handle!.Value.ToString(), "core.job." + e.Service);

    private static void Dispatch(Sessions.Entry e, string description)
    {
        e.Call = description; e.Responder = null;
        foreach (var officer in Active.Online().Where(Authorized))
            Notice(officer, $"Call #{e.Handle}: {description}. /respond {e.Handle}");
    }

    private static void MonitorHealth(Sessions.Entry e, long now)
    {
        var ped = Native.GetPlayerPed(e.Handle!.Value.ToString());
        if (ped == 0) return;
        if (e.Custody > DateTime.UtcNow)
        {
            var cell = new Vector3(459.6f, -994.4f, 24.9f);
            if (Vector3.DistanceSquared(Native.GetEntityCoords(ped), cell) > 25)
                Native.SetEntityCoords(ped, cell.X, cell.Y, cell.Z, false, false, false, false);
        }
        else if (e.Custody != default)
        {
            e.Custody = default;
            Native.SetEntityCoords(ped, 441.4f, -981.9f, 30.7f, false, false, false, false);
        }
        if (Native.GetEntityHealth(ped) > 0)
        {
            if (e.DownSince != 0) { e.Call = ""; e.DownSince = 0; }
            return;
        }
        if (e.DownSince != 0) return;
        e.DownSince = now;
        Dispatch(e, "Medical emergency");
        Notice(e, "EMS notified. Use /respawn after 60 seconds for hospital recovery.");
    }

    [OnNetEvent("rp:hospital")]
    private void Hospital([FromSource] Player? player)
    {
        if (player == null || Active.Find(player.Handle) is not { } e || e.DownSince == 0 ||
            Environment.TickCount64 - e.DownSince < 60000 || e.Custody > DateTime.UtcNow) return;
        var ped = Native.GetPlayerPed(player.StrHandle);
        if (ped == 0 || Native.GetEntityHealth(ped) > 0) return;
        if (e.Home != 0) Door(e, 0);
        e.DownSince = 0; e.Call = "";
        API.EmitClient(player.Handle, "rp:hospital");
    }

    [OnCommand("duty")]
    private void Duty([FromSource] Player? p, [FromRawCommand] string raw)
    {
        if (p == null || Active.Find(p.Handle) is not { } e || Location(e) == null) return;
        var role = raw.Split(' ').Last();
        e.Service = role is "police" or "ems" && Native.IsPlayerAceAllowed(p.StrHandle, "core.job." + role) ? role : "";
        Notice(e, e.Service == "" ? "Off duty. Requires the police or EMS ACE." : "On duty: " + e.Service);
        if (Authorized(e)) foreach (var call in Active.Online().Where(x => x.Call != "")) Notice(e, $"#{call.Handle} {call.Call}");
    }

    [OnCommand("911")]
    private void Call([FromSource] Player? p, [FromRawCommand] string raw)
    {
        if (p == null || Active.Find(p.Handle) is not { } e || !e.Spawned || raw.Length is < 6 or > 124 ||
           Environment.TickCount64 < e.NextCall) return;
        e.NextCall = Environment.TickCount64 + 30000;
        Dispatch(e, raw[4..]); Notice(e, "Emergency call sent.");
    }

    [OnCommand("respond")]
    private void Respond([FromSource] Player? p, [FromRawCommand] string raw)
    {
        if (p == null || Active.Find(p.Handle) is not { } e || !Authorized(e) ||
           !int.TryParse(raw.Split(' ').Last(), out int id) || Active.Find(id) is not { } caller || caller.Call == "") return;
        if (caller.Responder is int other && other != p.Handle && Active.Find(other) is { } unit && Authorized(unit)) return;
        var ped = Native.GetPlayerPed(id.ToString());
        if (ped == 0) return;
        caller.Responder = p.Handle;
        var at = Native.GetEntityCoords(ped);
        API.EmitClient(p.Handle, "rp:waypoint", at.X, at.Y);
        Notice(caller, "A unit is responding.");
    }

    [OnCommand("treat")]
    private void Treat([FromSource] Player? p, [FromRawCommand] string raw) => HandleCase(p, "treat", raw);
    [OnCommand("fine")]
    private void Fine([FromSource] Player? p, [FromRawCommand] string raw) => HandleCase(p, "fine", raw);
    [OnCommand("custody")]
    private void Custody([FromSource] Player? p, [FromRawCommand] string raw) => HandleCase(p, "custody", raw);
    [OnCommand("evidence")]
    private void Evidence([FromSource] Player? p, [FromRawCommand] string raw) => HandleCase(p, "evidence", raw);
    [OnCommand("records")]
    private void Records([FromSource] Player? p, [FromRawCommand] string raw) => HandleCase(p, "records", raw);

    private async void HandleCase(Player? p, string action, string raw)
    {
        if (p == null || Active.Find(p.Handle) is not { } e || !Authorized(e) || Location(e) is not { } pos ||
            Environment.TickCount64 < e.NextService) return;
        e.NextService = Environment.TickCount64 + 3000;
        var args = raw.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (args.Length < 2 || !int.TryParse(args[1], out int id) || Active.Find(id) is not { } t || t == e) return;
        var ped = Native.GetPlayerPed(id.ToString());
        if (ped == 0 || Vector3.Distance(pos, Native.GetEntityCoords(ped)) > 4 || Native.GetPlayerRoutingBucket(id.ToString()) != 0) return;
        try
        {
            var store = new Gameplay(_connection!);
            var account = t.Account!.Id;
            if (action == "records" && e.Service == "police")
            {
                var log = await store.Read(account);
                Notice(e, string.Join(" | ", log.Records.TakeLast(3).Prepend("Recent records")));
                return;
            }
            await store.Case(e.Account!.Id, account, e.Service, action, args.Length == 3 ? args[2] : action == "treat" ? "medical care" : "", DateTime.UtcNow);
            if (Active.Find(id) != t) return;
            if (action == "custody") t.Custody = DateTime.UtcNow.AddMinutes(2);
            if (action == "treat") API.EmitClient(id, "core:staff", Native.GetEntityHealth(ped) <= 0 ? "revive" : "heal", "");
            t.Call = ""; t.Responder = null;
            Notice(t, action == "fine" ? "Fine paid: $25" : action == "custody" ? "In custody for two minutes." : action);
            Notice(e, "Recorded: " + action);
        }
        catch (Refused ex) { Notice(e, ex.Message); }
        catch (Exception ex) { Failure(e, ex); }
    }
}


using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using Core.Shared;

namespace Core.Server;

internal sealed partial class Profile
{
    public Dictionary<long, string> Contacts { get; set; } = [];
    public List<string> Messages { get; set; } = [];
    public bool OwnsHome { get; set; }
    public HashSet<long> Keys { get; set; } = [];
    public Dictionary<int, Item> Cabinet { get; set; } = [];
    internal bool Allows(long owner, long visitor) => OwnsHome && (owner == visitor || Keys.Contains(visitor));
}

internal sealed partial class Gameplay
{
    internal Task<Profile> World(long id, Guid ticket, string action, long other, string text = "") =>
        Change(id, ticket, action, other, (p, b) =>
        {
            switch (action)
            {
                case "contact" when b != null && p.Contacts.Count < 50 && text.Length is > 0 and <= 32:
                    p.Contacts[other] = text; break;
                case "text" when b != null && text.Length is > 0 and <= 120:
                    p.Messages.Add($"To #{other}: {text}"); b.Messages.Add($"From #{id}: {text}");
                    if (p.Messages.Count > 50) p.Messages.RemoveAt(0);
                    if (b.Messages.Count > 50) b.Messages.RemoveAt(0);
                    break;
                case "buy" when !p.OwnsHome && other == 0: p.Bank -= 150000; p.OwnsHome = true; break;
                case "grant" when b != null && p.OwnsHome && p.Keys.Count < 10: p.Keys.Add(other); break;
                case "revoke" when b != null && p.OwnsHome: p.Keys.Remove(other); break;
                default: throw new Refused("Check account, text and access.");
            }
        });

    internal Task<Profile> Cabinet(long id, long owner, Guid ticket, bool put, int slot) =>
        Change(id, ticket, "cabinet", owner == id ? 0 : owner, (p, b) =>
        {
            var home = b ?? p;
            Require(home.Allows(owner, id), "Key revoked.");
            if (put)
            {
                Require(home.Cabinet.Count < 24, "Cabinet full.");
                if (!p.Bag.Remove(slot, out var item)) throw new Refused("Empty pocket.");
                home.Cabinet.Add(Enumerable.Range(1, 24).First(n => !home.Cabinet.ContainsKey(n)), item);
            }
            else
            {
                if (!home.Cabinet.Remove(slot, out var item)) throw new Refused("Empty drawer.");
                p.Add(item);
            }
        });
}

public sealed partial class Accounts
{
    private static void Weather()
    {
        var minutes = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 2;
        var weather = new[] { "CLEAR", "CLOUDS", "EXTRASUNNY", "RAIN" }[(minutes / 360) % 4];
        foreach (var e in Active.Online())
            API.EmitClient(e.Handle!.Value, "rp:time", (int)(minutes % 1440), weather);
    }

    [OnCommand("phone")]
    private void Phone([FromSource] Player? p)
    {
        if (p == null || Active.Find(p.Handle) is not { } e || Environment.TickCount64 < e.NextMenu) return;
        e.NextMenu = Environment.TickCount64 + 1000;
        OpenMenu(e, "phone");
    }

    private static void Hangup(Sessions.Entry e)
    {
        if (e.Phone is not { } peer) return;
        foreach (var party in new[] { e, peer })
        {
            party.Phone = null; party.InCall = false; party.Incoming = false;
            if (Active.Find(party.Handle!.Value) == party) API.EmitClient(party.Handle.Value, "rp:call", 0);
        }
    }

    private static void Door(Sessions.Entry e, long owner)
    {
        var id = e.Handle!.Value;
        if (Active.Find(id) != e) return;
        var pos = Place.All.First(x => x.Id == (owner == 0 ? "home" : "inside")).Point;
        var ped = Native.GetPlayerPed(id.ToString());
        if (ped == 0) return;
        Native.SetPlayerRoutingBucket(id.ToString(), owner == 0 ? 0 : checked((int)owner + 1000000));
        e.Home = owner;
        Native.SetEntityCoords(ped, pos.X, pos.Y, pos.Z, false, false, false, false);
        API.EmitClient(id, "rp:close", "");
    }

    private static async Task WorldService(Gameplay game, Sessions.Entry e, Guid ticket, string menu, string key, string value, long target)
    {
        var id = e.Account!.Id;
        var handle = e.Handle!.Value;
        if (menu == "inside")
        {
            if (key == "exit") { Door(e, 0); return; }
            Gameplay.Require(key.StartsWith("put:") || key.StartsWith("get:"), "Invalid drawer.");
            Gameplay.Require(int.TryParse(key[4..], out var drawer) && drawer is > 0 and <= 24, "Invalid drawer.");
            await game.Cabinet(id, e.Home, ticket, key.StartsWith("put:"), drawer);
            return;
        }
        if (menu == "home")
        {
            if (key is "enter" or "visit")
            {
                var owner = key == "enter" ? id : target;
                Gameplay.Require(owner > 0 && owner < 1000000000 && (await game.Read(owner)).Allows(owner, id), "No key.");
                if (Active.Find(handle) == e && Here(e, "home")) Door(e, owner);
                return;
            }
            Gameplay.Require(key is "buy" or "grant" or "revoke", "Invalid action.");
            await game.World(id, ticket, key, key == "buy" ? 0 : target);
            if (key == "revoke") foreach (var guest in Active.Online().Where(x => x.Home == id && x.Account!.Id == target)) Door(guest, 0);
            return;
        }
        var recipient = Active.Online().FirstOrDefault(x => x.Account!.Id == target);
        switch (key)
        {
            case "contact":
            case "text":
                await game.World(id, ticket, key, target, value.Trim());
                if (key == "text" && recipient != null) Notice(recipient, $"Message from #{id}. Open /phone.");
                break;
            case "dial":
                if (recipient == null || recipient == e || e.Phone != null || recipient.Phone != null) throw new Refused("Line unavailable.");
                e.Phone = recipient; recipient.Phone = e; recipient.Incoming = true;
                recipient.RingUntil = e.RingUntil = Environment.TickCount64 + 25000;
                Notice(recipient, $"Incoming call from #{id}. Use /phone to answer.");
                break;
            case "answer":
                if (!e.Incoming || e.Phone is not { } peer) throw new Refused("No incoming call.");
                e.Incoming = false; e.InCall = peer.InCall = true;
                API.EmitClient(handle, "rp:call", peer.Handle!.Value);
                API.EmitClient(peer.Handle.Value, "rp:call", handle);
                break;
            case "end": Hangup(e); break;
            default:
                var dest = Place.All.FirstOrDefault(x => "gps:" + x.Id == key && x.Id != "inside");
                if (dest == null) throw new Refused("Unknown destination.");
                API.EmitClient(handle, "rp:waypoint", dest.Point.X, dest.Point.Y);
                break;
        }
    }
}



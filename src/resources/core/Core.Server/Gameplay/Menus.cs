using System.Globalization;
using System.Text.Json;
using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using Core.Shared;

namespace Core.Server;

public sealed partial class Accounts
{
    // CasCore blocks JsonSerializerOptions.Web. The React menu expects camelCase keys.
    private static readonly JsonSerializerOptions MenuJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static void QuickBar(Sessions.Entry e, Profile profile)
    {
        if (e.Handle is not int id || Active.Find(id) != e) return;
        var names = Enumerable.Range(1, 5).Select(index => profile.Bag.TryGetValue(index, out var item)
            ? Catalog.Get(item.Type).Name : "").ToArray();
        API.EmitClient(id, "rp:bar", JsonSerializer.Serialize(names));
    }

    private sealed record Option(string Key, string Label);
    private static bool Here(Sessions.Entry e, string menu) =>
        Location(e) is { } point && (menu == "phone" || (e.Home == 0 && menu == "bag") ||
        (e.Home != 0) == (menu == "inside") && Place.All.Any(place => place.Id == menu && place.Near(point)));

    [OnNetEvent("rp:inventory")]
    private void Inventory([FromSource] Player? player, int slot)
    {
        if (player == null || Active.Find(player.Handle) is not { } e || e.Processing ||
            Environment.TickCount64 < e.NextMenu || !Here(e, "bag")) return;
        e.NextMenu = Environment.TickCount64 + 750;
        if (slot == 0) OpenMenu(e, "bag");
        else if (slot is >= 1 and <= 5) QuickUse(e, slot);
    }

    private async void QuickUse(Sessions.Entry e, int slot)
    {
        e.Processing = true;
        try
        {
            QuickBar(e, await new Gameplay(_connection!).Inventory(e.Account!.Id, Guid.NewGuid(), "bag", "use:" + slot));
            e.Changes = UpdateNeeds(e, e.Changes, 0, 0);
        }
        catch (Exception ex) { Failure(e, ex); }
        finally { e.Processing = false; }
    }

    private async void OpenMenu(Sessions.Entry e, string menu)
    {
        if (e.Processing || !Here(e, menu)) return;
        e.Processing = true;
        try { await Render(e, menu, ""); }
        catch (Exception ex) { Failure(e, ex); }
        finally { e.Processing = false; }
    }

    private static void Failure(Sessions.Entry e, Exception ex)
    {
        API.Log.Warn($"[core] Gameplay error ({ex.GetType().Name})");
        if (e.Handle is int id && Active.Find(id) == e)
            API.EmitClient(id, "rp:close", ex is Refused ? ex.Message : "Service unavailable. Try again.");
    }

    private async Task Render(Sessions.Entry e, string menu, string message, string replyTo = "")
    {
        var version = ++e.MenuVersion;
        var game = new Gameplay(_connection!);
        var account = e.Account!.Id;
        var profile = await game.Read(account);
        var options = new List<Option>();
        var lines = new List<string>();
        var title = "Banking";
        if (menu == "atm")
        {
            options.AddRange([new("deposit", "Deposit"), new("withdraw", "Withdraw"), new("transfer", "Transfer")]);
            lines.AddRange(await game.History(account));
        }
        if (menu is "dealer" or "garage" or "impound" or "fuel")
        {
            title = Place.All.First(p => p.Id == menu).Label;
            if (profile.Vehicle is { } car) lines.Add($"{car.Model} • {car.Plate} • {car.State} • Fuel {car.Fuel}%");
            if (menu == "dealer") options.AddRange([new("blista", "Blista · $1,000"), new("sultan", "Sultan · $2,500")]);
            if (menu == "garage") options.AddRange([new("retrieve", "Retrieve"), new("store", "Store nearby")]);
            if (menu == "impound") options.Add(new("recover", "Recover missing car · $20"));
            if (menu == "fuel") options.Add(new("fill", "Fill tank · $0.05 per unit"));
        }
        if (menu == "work" || Gameplay.Work.ContainsKey(menu))
        {
            title = Place.All.First(x => x.Id == menu).Label;
            lines.Add($"{(profile.Duty ? profile.Job : "Off duty")} • Grade {profile.Grade} • Wages ${profile.Paycheck / 100m:0.00}");
            if (menu == "work")
            {
                if (profile.Duty) options.Add(new("cancel", "Cancel route"));
                else foreach (var (job, info) in Gameplay.Work) options.Add(new(job, info.Label));
                if (profile.Paycheck > 0) options.Add(new("collect", "Collect wages"));
                lines.Add("Routes expire after one hour. Return here for wages. Society share: 10%.");
                lines.Add("Taxi requires a vehicle. Trucking requires a truck. Mechanic requires a vehicle and repair kit.");
            }
            else options.Add(new("finish", "Complete assignment"));
        }
        if (menu == "phone")
        {
            title = "Phone";
            options.AddRange([new("contact", "Save contact"), new("text", "Message"), new("dial", "Call"), new("answer", "Answer"), new("end", "Hang up")]);
            foreach (var place in Place.All.Where(x => x.Id != "inside")) options.Add(new("gps:" + place.Id, "GPS · " + place.Id));
            lines.AddRange(profile.Contacts.Select(k => $"#{k.Key} • {k.Value}"));
            lines.AddRange(profile.Messages.TakeLast(8).Reverse());
        }
        if (menu == "home")
        {
            title = "Apartment lobby";
            if (profile.OwnsHome)
            {
                options.AddRange([new("enter", "Enter home"), new("grant", "Give key"), new("revoke", "Revoke key")]);
                lines.Add("Key holders: " + string.Join(", ", profile.Keys));
            }
            else options.Add(new("buy", "Purchase · $1,500"));
            options.Add(new("visit", "Visit with key"));
        }
        if (menu == "inside")
        {
            title = "Apartment";
            options.Add(new("exit", "Leave"));
            var home = await game.Read(e.Home);
            foreach (var (slot, item) in profile.Bag) options.Add(new("put:" + slot, $"Store {item.Type} #{slot}"));
            foreach (var (slot, item) in home.Cabinet) options.Add(new("get:" + slot, $"Take {item.Type} #{slot}"));
        }
        if (menu == "bench")
        {
            title = "Workshop";
            options.AddRange([new("craft", "Craft tool · 1 repair kit"), new("sell", "Trade sealed payout · $200")]);
        }
        if (menu == "shop")
        {
            title = "General store";
            foreach (var (k, g) in Catalog.Items.Where(x => x.Value.Price > 0)) options.Add(new("buy:" + k, $"{g.Name} · ${g.Price / 100m:0.00}"));
        }
        if (menu is "bag" or "stash" or "shop")
        {
            if (menu != "shop") title = menu == "bag" ? "Inventory" : "Storage";
            lines.Add($"{profile.Weight / 1000m:0.0} / 10 kg    •    {profile.Bag.Count} / 12 slots");
            foreach (var (slot, item) in profile.Bag.OrderBy(k => k.Key))
            {
                var goods = Catalog.Get(item.Type);
                lines.Add($"[{slot}] {goods.Name}  {goods.Weight}g");
                if (menu == "bag") options.Add(new("drop:" + slot, $"Drop #{slot}"));
                if (menu == "stash") options.Add(new("store:" + slot, $"Store #{slot}"));
                if (menu == "bag" && goods.Food + goods.Drink > 0) options.Add(new("use:" + slot, $"Use #{slot}"));
            }
            if (menu == "bag" && Location(e) is { } point)
                foreach (var (owner, drop) in await game.Nearby(point))
                    options.Add(new($"pickup:{owner}:{drop.Item.Serial:N}", $"Pick up {Catalog.Get(drop.Item.Type).Name}"));
            if (menu == "stash") foreach (var (i, item) in profile.Stash)
                options.Add(new("take:" + i, $"Take {Catalog.Get(item.Type).Name} #{i}"));
        }
        if (e.Handle is not int id || Active.Find(id) != e || version != e.MenuVersion) return;
        if (!Here(e, menu)) { API.EmitClient(id, "rp:close", "Move closer."); return; }
        QuickBar(e, profile);
        e.Choices = options.Select(o => o.Key).ToHashSet(StringComparer.Ordinal);
        e.Menu = menu;
        e.Ticket = Guid.NewGuid();
        var json = JsonSerializer.Serialize(new
        {
            menu,
            title,
            account,
            ticket = e.Ticket.ToString("N"),
            replyTo,
            cash = profile.Cash,
            bank = profile.Bank,
            options,
            lines,
            message
        }, MenuJson);
        API.EmitClient(id, "rp:menu", json);
    }

    [OnNetEvent("rp:dismiss")]
    private void Dismiss([FromSource] Player? player)
    {
        if (player == null || Active.Find(player.Handle) is not { } e) return;
        e.Ticket = Guid.Empty;
        e.Choices.Clear();
        e.MenuVersion++;
    }

    [OnNetEvent("rp:submit")]
    private async void Purchase([FromSource] Player? p, string ticket, string key, string value, string recipient)
    {
        if (p == null || Active.Find(p.Handle) is not { } e || e.Processing ||
            ticket?.Length != 32 || !Guid.TryParseExact(ticket, "N", out var guid) || guid == Guid.Empty ||
            e.Ticket != guid || key == null || key.Length > 64 || value == null || value.Length > 160 ||
            recipient == null || recipient.Length > 18) return;
        e.Ticket = Guid.Empty;
        var menu = e.Menu;
        var version = e.MenuVersion;
        if (!e.Choices.Contains(key) || Environment.TickCount64 < e.NextSubmit)
        {
            API.EmitClient(p.Handle, "rp:close", "Please reopen the service.");
            return;
        }
        e.NextSubmit = Environment.TickCount64 + 200;
        if (!Here(e, menu)) { API.EmitClient(p.Handle, "rp:close", "Move closer."); return; }
        e.Processing = true;
        try
        {
            var result = "Done";
            try
            {
                var game = new Gameplay(_connection!);
                var account = e.Account!.Id;
                long.TryParse(recipient, out var target);
                if (menu == "atm")
                {
                    Gameplay.Require(decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
                        && amount > 0 && amount <= 1000000 && decimal.Round(amount, 2) == amount, "Enter a positive dollar amount.");
                    await game.Money(account, guid, key, (long)(amount * 100), key == "transfer" ? target : 0);
                }
                else if (menu == "bag" && key.StartsWith("drop:") && int.TryParse(key[5..], out var slot) && Location(e) is { } at)
                    await game.Put(account, guid, slot, at);
                else if (menu == "bag" && key.Split(':') is ["pickup", var owner, var serial] &&
                    long.TryParse(owner, out var who) && who > 0 && Guid.TryParseExact(serial, "N", out var item) && Location(e) is { } point)
                    await game.Pickup(account, guid, who, point, item);
                else if (menu is "bag" or "shop" or "stash")
                {
                    await game.Inventory(account, guid, menu, key);
                    if (menu == "bag") e.Changes = UpdateNeeds(e, e.Changes, 0, 0);
                }
                else if (menu is "dealer" or "garage" or "impound" or "fuel") await VehicleCommand(game, e, guid, menu, key);
                else if (menu == "work" || Gameplay.Work.ContainsKey(menu)) await RunJob(game, e, guid, menu, key);
                else if (menu is "phone" or "home" or "inside") await WorldService(game, e, guid, menu, key, value, target);
                else if (menu == "bench" && key is "craft" or "sell") await game.Crime(account, guid, key, false);
                else throw new Refused("Unknown service.");
            }
            catch (Refused refused) { result = refused.Message; }
            if (version != e.MenuVersion) return;
            if (Active.Find(p.Handle) == e && Here(e, menu)) await Render(e, menu, result, ticket);
            else if (Active.Find(p.Handle) == e) API.EmitClient(p.Handle, "rp:close", "");
        }
        catch (Exception ex) { Failure(e, ex); }
        finally { e.Processing = false; }
    }
}

using CitizenFX.FiveM.Server;
using Core.Shared;

namespace Core.Server;

internal sealed partial class Gameplay
{
    internal Task<Profile> Crime(long id, Guid ticket, string action, bool police) =>
        Change(id, ticket, action, 0, (p, _) =>
        {
            var required = action switch
            {
                "craft" => "kit",
                "robbery" when police => "tool",
                "sell" => "loot",
                _ => throw new Refused("Police presence required.")
            };
            var slot = p.Bag.FirstOrDefault(pair => pair.Value.Type == required).Key;
            Require(slot > 0, "Missing " + Catalog.Get(required).Name);
            p.Bag.Remove(slot);
            if (action == "sell") p.Cash += 20000;
            else p.Add(new Item(action == "craft" ? "tool" : "loot", ticket, id));
            if (action == "robbery")
            {
                p.Records.Add($"{DateTime.UtcNow:u} • Store safe evidence {ticket:N}");
                if (p.Records.Count > 100) p.Records.RemoveAt(0);
            }
        });
}

public sealed partial class Accounts
{
    private static bool Officers(Sessions.Entry e) => Active.Online().Any(o => o != e && o.Service == "police" && Authorized(o));

    private async void StartRobbery(Sessions.Entry e, Place safe)
    {
        if (e.Processing || Environment.TickCount64 < e.NextMenu) return;
        e.NextMenu = Environment.TickCount64 + 3000;
        if (!Officers(e) || e.Service != "") { Notice(e, "Requires on-duty police and an off-duty civilian."); return; }
        e.Processing = true;
        try
        {
            var profile = await new Gameplay(_connection!).Read(e.Account!.Id);
            if (!profile.Bag.Values.Any(item => item.Type == "tool")) { Notice(e, "Craft a bypass tool at the workshop."); return; }
            if (Active.Find(e.Handle!.Value) != e || Location(e) is not { } pos || !e.Action.Start(safe, pos, Environment.TickCount64)) return;
            Dispatch(e, "Store safe alarm");
            API.EmitClient(e.Handle.Value, "rp:progress", safe.Id, safe.Duration);
        }
        catch (Exception ex) { Failure(e, ex); }
        finally { e.Processing = false; }
    }

    private async void CompleteRobbery(Sessions.Entry e)
    {
        if (e.Processing || e.Service != "") return;
        e.Processing = true;
        try
        {
            await new Gameplay(_connection!).Crime(e.Account!.Id, Guid.NewGuid(), "robbery", Officers(e));
            Notice(e, "Sealed payout collected. Visit the workshop.");
        }
        catch (Refused ex) { Notice(e, ex.Message); }
        catch (Exception ex) { Failure(e, ex); }
        finally { e.Processing = false; }
    }
}

using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using System.Text.Json;

namespace Core.Server;

public sealed partial class Accounts
{
    internal static readonly Sessions Active = new();

    [OnEvent("playerJoining")]
    private async void Joined([FromSource] Player? player, string oldId)
    {
        if (player == null) return;
        var license = Native.GetPlayerIdentifierByType(player.StrHandle, "license");
        if (string.IsNullOrEmpty(license) || !Active.Bind(license, oldId, player.Handle))
        {
            Native.DropPlayer(player.StrHandle, "Missing or expired login. Please reconnect.");
            return;
        }
        var id = player.Handle;
        var entry = Active.Connected(id);
        Native.SetPlayerRoutingBucket(player.StrHandle, 100000 + id);
        await API.Delay(300000);
        if (entry != null && Active.Connected(id) == entry && entry.Account == null)
            Native.DropPlayer(id.ToString(), "Login timed out. Please reconnect.");
    }

    [OnEvent("playerDropped")]
    private void Left([FromSource] Player? player)
    {
        if (player != null && Active.Connected(player.Handle) is {} e)
        {
            Hangup(e);
            Capture(e);
            QueueSave(e);
            Active.Release(e);
            if (e.Radio > 0) SyncRadio(e.Radio);
        }
    }

    internal static bool CanSubmit(bool verified, bool registered, string action) =>
        verified ? action == "create" : action == (registered ? "login" : "signup");

    [OnNetEvent("core:auth:submit")]
    private async void Submit([FromSource] Player? player, string action, string first, string second,
        string third, string fourth)
    {
        if (player == null || Active.Connected(player.Handle) is not {} e || e.Authenticating) return;
        var id = player.Handle;
        var name = player.Name;
        bool Current() => Active.Connected(id) == e;
        void Reply(string error)
        {
            if (Current()) API.EmitClient(id, "core:auth:result", e.Verified, error);
        }
        if (e.Account != null) { SendCharacter(id,e.Account); return; }
        if (e.NextAttempt > DateTime.UtcNow) { Reply("Wait a moment before trying again."); return; }
        e.NextAttempt = DateTime.UtcNow.AddMilliseconds(700);
        if (first == null || second == null || third == null || fourth == null ||
            first.Length > 24 || second.Length > 128 || third.Length > 128 || fourth.Length > 8)
        { Reply("Check the form fields."); return; }
        e.Authenticating = true;
        try
        {
            var store = new LoginStore(_connection!);
            var account = await store.Read(e.License);
            if (!Current()) return;
            if (!CanSubmit(e.Verified,account.Registered,action))
            {
                Reply(e.Verified ? "" : account.Registered ? "This license already has an account. Choose Login." :
                    "No account linked to this license. Choose Sign up.");
                return;
            }
            if (!e.Verified)
            {
                if (!await store.Authenticate(account, first, second, third))
                {
                    Reply(account.Registered ? "Login failed. After five failed attempts wait five minutes." :
                        "Username unavailable or invalid password. Check your details.");
                    return;
                }
                e.Verified = true;
            }
            else if (account.Name == null && !await store.Create(account.Id,first.Trim(),second.Trim(),third,fourth))
            {
                Reply("Check your name, date of birth and model.");
                return;
            }
            if (!Current()) return;
            account = await store.Read(e.License);
            if (account.Name == null) { Reply(""); return; }
            var result = await AdmitAsync(_connection!, e.License, name, _whitelist);
            if (!Current()) return;
            if (result != "ok") { Native.DropPlayer(id.ToString(), result); return; }
            var profile=await new Gameplay(_connection!).Read(account.Id);
            e.Custody=profile.Custody;
            if (!Current()) return;
            Native.SetPlayerRoutingBucket(id.ToString(),0);
            e.Account = account;
            SendCharacter(id,account);
            QuickBar(e,profile);
            PublishWallet(account.Id,profile);
        }
        catch (Exception ex)
        {
            API.Log.Error($"[core] Login failed ({ex.GetType().Name}).");
            Reply("Account service unavailable. Try again.");
        }
        finally { e.Authenticating=false; }
    }

    private static void SendCharacter(int id, Identity a) =>
        API.EmitClient(id,"core:character:ready",a.Name!,a.Female,
            JsonSerializer.Serialize(a.Look),JsonSerializer.Serialize(a.Position));
}





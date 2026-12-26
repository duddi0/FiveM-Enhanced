using CitizenFX.FiveM.Client;
using CitizenFX.FiveM.Client.Script;
using CitizenFX.FiveM.Shared.Script;

namespace Core.Client;

public sealed partial class ClientMain
{
    [OnNuiCallback("auth:submit")]
    private void SubmitLogin(IDictionary<string,object>? form, NuiCallback cb)
    {
        string Read(string key) => form != null && form.TryGetValue(key,out var value) && value is string text ? text : "";
        var action = Read("action");
        var ok = _character == null && (action is "login" or "signup" or "create");
        if (ok)
        {
            if (action == "create")
                API.EmitServer("core:auth:submit",action,Read("first"),Read("last"),Read("dob"),Read("model"));
            else
                API.EmitServer("core:auth:submit",action,Read("username"),Read("password"),Read("confirm"),"");
        }
        cb(new { ok });
    }

    [OnNetEvent("core:auth:result")]
    private void LoginResponse(bool verified, string error) =>
        SendNui("auth:result",new { verified,error });
}

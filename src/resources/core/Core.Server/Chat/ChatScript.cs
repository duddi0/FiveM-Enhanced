using CitizenFX.FiveM.Server;
using CitizenFX.FiveM.Server.Entities;
using CitizenFX.FiveM.Shared.Script;
using CitizenFX.FiveM.Shared.Serialization;
using Core.Shared.Chat;

namespace Core.Server.Chat;

public sealed class ChatScript : IScript
{
    public void Initialize()
    {
        API.Log.Info("[chat] Server chat initialized.");
    }

    [OnNetEvent(ChatEvents.Init)]
    private void OnChatInit([FromSource] Player? player)
    {
        if (player is null)
        {
            return;
        }

        RefreshCommands(player);
    }

    [OnNetEvent(ChatEvents.MessageEntered)]
    private void OnMessageEntered([FromSource] Player? player, string? author, int[]? color, string? message, string? mode)
    {
        if (player is null || string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        var senderName = Accounts.Active.Find(player.Handle)?.Account?.Name;
        if (senderName == null) return;
        RouteMessage(player.Handle, senderName, message.Trim(), mode, fromConsole: false);
    }

    [OnEvent(ChatEvents.CommandFallback)]
    private void OnCommandFallback([FromSource] Player? player, string? command)
    {
        if (player is null || string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        if (Accounts.Active.Find(player.Handle)?.Account?.Name is {} character)
            RouteMessage(player.Handle, character, "/" + command.Trim(), mode: null, fromConsole: true);
        Native.CancelEvent();
    }

    [OnEvent("playerJoining")]
    private void OnPlayerJoining([FromSource] Player? player)
    {
        if (player is null || Native.GetConvarInt("chat_showJoins", 1) == 0)
        {
            return;
        }

        BroadcastSystem($"^2* {player.Name} joined.");
    }

    [OnEvent("playerDropped")]
    private void OnPlayerDropped([FromSource] Player? player, string? reason)
    {
        if (player is null || Native.GetConvarInt("chat_showQuits", 1) == 0)
        {
            return;
        }

        var suffix = string.IsNullOrWhiteSpace(reason) ? "disconnected" : reason;
        BroadcastSystem($"^2* {player.Name} left ({suffix}).");
    }

    [OnEvent("onServerResourceStart")]
    private async void OnServerResourceStart(string resourceName)
    {
        await API.Delay(500);
        foreach (var player in API.Players.All)
        {
            RefreshCommands(player);
        }
    }

    [OnCommand("say")]
    private void OnSayCommand([FromSource] Player? source, [FromRawCommand] string? rawCommand)
    {
        if (source != null && !Accounts.Allowed(source, "say")) return;
        var text = rawCommand is not null && rawCommand.Length > 4
            ? rawCommand[4..].Trim()
            : string.Empty;

        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var author = source is null ? "console" : source.Name;
        var handle = source?.Handle ?? 0;
        RouteMessage(handle, author, text, mode: null, fromConsole: true);
    }

    private static void RouteMessage(int sourceHandle, string author, string message, string? mode, bool fromConsole)
    {
        var args = string.IsNullOrEmpty(author)
            ? new[] { message }
            : new[] { author, message };

        API.EmitLocal(ChatEvents.LegacyChatMessage, sourceHandle, author, message);

        if (!Native.WasEventCanceled())
        {
            API.EmitClient(-1, ChatEvents.AddMessage, new Dictionary<string, object?>
            {
                ["color"] = new[] { 255, 255, 255 },
                ["multiline"] = true,
                ["args"] = args,
                ["mode"] = mode,
            });
        }

        if (!fromConsole)
        {
            API.Log.Info($"{author}: {message}");
        }
    }

    private static void BroadcastSystem(string text)
    {
        API.EmitClient(-1, ChatEvents.AddMessage, new Dictionary<string, object?>
        {
            ["color"] = new[] { 255, 255, 255 },
            ["multiline"] = true,
            ["args"] = new[] { text },
        });
    }

    private static void RefreshCommands(Player player)
    {
        try
        {
            var commandNames = ChatCommandParser.ParseCommandNames(Native.GetRegisteredCommands());
            if (commandNames.Count == 0)
            {
                return;
            }

            var suggestions = new List<Dictionary<string, object>>();
            var srcStr = player.Handle.ToString();

            foreach (var name in commandNames)
            {
                if (Native.IsPlayerAceAllowed(srcStr, $"command.{name}"))
                {
                    suggestions.Add(new Dictionary<string, object>
                    {
                        ["name"] = "/" + name,
                        ["help"] = string.Empty,
                    });
                }
            }

            if (suggestions.Count > 0)
            {
                API.EmitClient(player.Handle, ChatEvents.AddSuggestions, suggestions);
            }
        }
        catch (Exception ex)
        {
            API.Log.Warn($"[chat] Failed to refresh server command suggestions: {ex.Message}");
        }
    }
}




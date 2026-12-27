using System.Collections;
using System.Text.Json;
using CitizenFX.FiveM.Client;
using CitizenFX.FiveM.Client.Script;
using CitizenFX.FiveM.Shared.Script;
using Core.Shared.Chat;

namespace Core.Client.Chat;

public sealed class ChatScript : IScript
{
    private const string HideStateKvpKey = "core_chat_hide_state";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private enum ChatHideState
    {
        WhenActive = 0,
        Visible = 1,
        Hidden = 2,
    }

    private bool _chatInputActive;
    private bool _chatLoaded;
    private ChatHideState _hideState = ChatHideState.WhenActive;

    public void Initialize()
    {
        API.Log.Info("[chat] Client chat initialized.");

        var saved = Native.GetResourceKvpString(HideStateKvpKey);
        if (int.TryParse(saved, out var parsed) && Enum.IsDefined(typeof(ChatHideState), parsed))
        {
            _hideState = (ChatHideState)parsed;
        }

        Native.RegisterKeyMapping("openchat", "Open chat", "keyboard", "T");
        Native.RegisterKeyMapping("toggleChat", "Toggle chat visibility", "keyboard", "l");
        _ = InitializeSuggestionsAsync();
        _ = ChatLoopAsync();
    }

    [OnCommand("openchat")]
    private void OnOpenChatCommand()
    {
        if (_chatInputActive || Native.IsScreenFadedOut() || Native.IsPauseMenuActive() || Native.IsNuiFocused())
        {
            return;
        }

        _chatInputActive = true;
        if (!_chatLoaded)
        {
            _chatLoaded = true;
            PushAllSuggestions();
        }
        Native.SetNuiFocus(true, false);
        SendNui(ChatEvents.NuiMessageOpen, new { open = true });
    }

    private async Task InitializeSuggestionsAsync()
    {
        await API.Delay(500);
        if (!_chatLoaded)
        {
            PushAllSuggestions();
        }
    }

    [OnCommand("toggleChat")]
    private void OnToggleChatCommand(string[]? args)
    {
        if (args is { Length: > 0 })
        {
            _hideState = args[0].ToLowerInvariant() switch
            {
                "visible" or "show" => ChatHideState.Visible,
                "hidden" or "hide" => ChatHideState.Hidden,
                _ => ChatHideState.WhenActive,
            };
        }
        else
        {
            _hideState = _hideState switch
            {
                ChatHideState.WhenActive => ChatHideState.Visible,
                ChatHideState.Visible => ChatHideState.Hidden,
                _ => ChatHideState.WhenActive,
            };
        }

        Native.SetResourceKvp(HideStateKvpKey, ((int)_hideState).ToString());
        SyncVisibility();
    }

    [OnCommand("clearchat")]
    private void OnClearCommand()
    {
        SendNui(ChatEvents.NuiMessageClear, new { });
    }

    [OnNetEvent(ChatEvents.AddMessage)]
    private void OnAddMessage(object? payload)
    {
        var dto = NormalizeMessage(payload);
        if (dto is not null)
        {
            SendNui(ChatEvents.NuiMessageAdd, dto);
        }
    }

    [OnNetEvent(ChatEvents.LegacyChatMessage)]
    private void OnLegacyChatMessage(string? author, int[]? color, string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        SendNui(ChatEvents.NuiMessageAdd, new ChatMessageDto(author ?? string.Empty, text, color));
    }

    [OnNetEvent(ChatEvents.AddSuggestion)]
    private void OnAddSuggestion(string? name, string? help, object? rawParams)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var parsedParams = ParseParams(rawParams);
        SendNui(ChatEvents.NuiMessageSuggestions, new
        {
            suggestions = new[]
            {
                new ChatSuggestionDto(name, help ?? string.Empty, parsedParams),
            },
        });
    }

    [OnNetEvent(ChatEvents.AddSuggestions)]
    private void OnAddSuggestions(object? rawList)
    {
        var list = ParseSuggestionList(rawList);
        if (list.Count > 0)
        {
            SendNui(ChatEvents.NuiMessageSuggestions, new { suggestions = list });
        }
    }

    [OnNetEvent(ChatEvents.RemoveSuggestion)]
    private void OnRemoveSuggestion(string? name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            SendNui(ChatEvents.NuiMessageRemoveSuggestion, new { name });
        }
    }

    [OnNetEvent(ChatEvents.Clear)]
    private void OnClearChat()
    {
        SendNui(ChatEvents.NuiMessageClear, new { });
    }

    [OnEvent("onClientResourceStart")]
    private async void OnClientResourceStart(string resourceName)
    {
        await API.Delay(500);
        if (_chatLoaded)
        {
            RefreshClientCommands();
        }
    }

    [OnEvent("onClientResourceStop")]
    private async void OnClientResourceStop(string resourceName)
    {
        await API.Delay(500);
        if (_chatLoaded)
        {
            RefreshClientCommands();
        }
    }

    [OnNuiCallback(ChatEvents.NuiLoaded)]
    private void OnNuiLoaded(object? data, NuiCallback cb)
    {
        _chatLoaded = true;
        PushAllSuggestions();
        cb(new { ok = true });
    }

    private void PushAllSuggestions()
    {
        API.EmitServer(ChatEvents.Init);
        RefreshClientCommands();
        SyncVisibility();

        var builtIns = new[]
        {
            new ChatSuggestionDto("/ui", "Toggle Core control panel"),
            new ChatSuggestionDto("/cash", "Show cash and bank balance"),
            new ChatSuggestionDto("/respawn", "Respawn player at Legion Square"),
            new ChatSuggestionDto("/pingserver", "Send test ping to server"),
            new ChatSuggestionDto("/toggleChat", "Cycle chat visibility mode", new[]
            {
                new ChatParamDto("mode", "whenactive | visible | hidden"),
            }),
            new ChatSuggestionDto("/clearchat", "Clear chat messages"),
        };

        SendNui(ChatEvents.NuiMessageSuggestions, new { suggestions = builtIns });
    }

    [OnNuiCallback(ChatEvents.NuiSubmit)]
    private void OnNuiSubmit(IDictionary<string, object>? data, NuiCallback cb)
    {
        CloseChatInput();

        if (data is not null &&
            data.TryGetValue("message", out var msgObj) &&
            msgObj is not null)
        {
            var message = msgObj.ToString()?.Trim() ?? string.Empty;
            if (!string.IsNullOrEmpty(message))
            {
                if (message.StartsWith('/'))
                {
                    Native.ExecuteCommand(message[1..]);
                }
                else
                {
                    var mode = data.TryGetValue("mode", out var modeObj) ? modeObj?.ToString() : null;
                    var playerName = Native.GetPlayerName(Native.PlayerId());
                    API.EmitServer(ChatEvents.MessageEntered, playerName, new[] { 255, 255, 255 }, message, mode);
                }
            }
        }

        cb(new { ok = true });
    }

    [OnNuiCallback(ChatEvents.NuiClose)]
    private void OnNuiClose(object? data, NuiCallback cb)
    {
        CloseChatInput();
        cb(new { ok = true });
    }

    private async Task ChatLoopAsync()
    {
        var lastSuppressed = false;

        while (true)
        {
            await API.Delay(250);

            var suppressed = Native.IsScreenFadedOut() || Native.IsPauseMenuActive();
            if (suppressed != lastSuppressed)
            {
                lastSuppressed = suppressed;
                if (_chatLoaded)
                {
                    SyncVisibility(suppressed);
                }
            }
        }
    }

    private void CloseChatInput()
    {
        _chatInputActive = false;
        Native.SetNuiFocus(false, false);
    }

    private void SyncVisibility(bool? suppressedOverride = null)
    {
        var suppressed = suppressedOverride ?? (Native.IsScreenFadedOut() || Native.IsPauseMenuActive());
        var mode = suppressed ? "hidden" : _hideState switch
        {
            ChatHideState.Visible => "visible",
            ChatHideState.Hidden => "hidden",
            _ => "whenactive",
        };
        SendNui(ChatEvents.NuiMessageVisibility, new { mode });
    }

    private static void RefreshClientCommands()
    {
        try
        {
            var commandNames = ChatCommandParser.ParseCommandNames(Native.GetRegisteredCommands());
            if (commandNames.Count == 0)
            {
                return;
            }

            var suggestions = new List<ChatSuggestionDto>();
            foreach (var name in commandNames)
            {
                if (!string.Equals(name, "toggleChat", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(name, "openchat", StringComparison.OrdinalIgnoreCase) &&
                    Native.IsAceAllowed($"command.{name}"))
                {
                    suggestions.Add(new ChatSuggestionDto("/" + name, string.Empty));
                }
            }

            if (suggestions.Count > 0)
            {
                SendNui(ChatEvents.NuiMessageSuggestions, new { suggestions });
            }
        }
        catch (Exception ex)
        {
            API.Log.Warn($"[chat] Failed to refresh client command suggestions: {ex.Message}");
        }
    }

    private static void SendNui(string type, object payload)
    {
        var json = JsonSerializer.Serialize(new { type, payload }, JsonOptions);
        Native.SendNuiMessage(json);
    }

    private static ChatMessageDto? NormalizeMessage(object? payload)
    {
        if (payload is null)
        {
            return null;
        }

        if (payload is string str)
        {
            return new ChatMessageDto(string.Empty, str);
        }

        if (payload is ChatMessageDto dto)
        {
            return dto;
        }

        if (payload is IDictionary dict)
        {
            var author = string.Empty;
            var text = string.Empty;

            if (TryGetDictValue(dict, "args", out var argsObj) && argsObj is IEnumerable argsEnum)
            {
                var parts = new List<string>();
                foreach (var item in argsEnum)
                {
                    if (item is not null)
                    {
                        parts.Add(item.ToString() ?? string.Empty);
                    }
                }

                if (parts.Count == 1)
                {
                    text = parts[0];
                }
                else if (parts.Count >= 2)
                {
                    author = parts[0];
                    text = string.Join(" ", parts.Skip(1));
                }
            }

            int[]? color = null;
            if (TryGetDictValue(dict, "color", out var colorObj) && colorObj is IEnumerable colorEnum)
            {
                var rgb = new List<int>();
                foreach (var c in colorEnum)
                {
                    if (c is not null && int.TryParse(c.ToString(), out var channel))
                    {
                        rgb.Add(Math.Clamp(channel, 0, 255));
                    }
                }
                if (rgb.Count >= 3)
                {
                    color = [rgb[0], rgb[1], rgb[2]];
                }
            }

            var mode = TryGetDictValue(dict, "mode", out var modeObj) ? modeObj?.ToString() : null;
            if (string.IsNullOrEmpty(author) && string.IsNullOrEmpty(text))
            {
                return null;
            }

            return new ChatMessageDto(author, text, color, mode);
        }

        return new ChatMessageDto(string.Empty, payload.ToString() ?? string.Empty);
    }

    private static List<ChatSuggestionDto> ParseSuggestionList(object? rawList)
    {
        var result = new List<ChatSuggestionDto>();
        if (rawList is not IEnumerable items)
        {
            return result;
        }

        foreach (var item in items)
        {
            if (item is IDictionary dict &&
                TryGetDictValue(dict, "name", out var nameObj) &&
                nameObj is not null)
            {
                var name = nameObj.ToString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                var help = TryGetDictValue(dict, "help", out var helpObj) ? helpObj?.ToString() ?? string.Empty : string.Empty;
                var parms = TryGetDictValue(dict, "params", out var pObj) ? ParseParams(pObj) : null;
                result.Add(new ChatSuggestionDto(name, help, parms));
            }
        }

        return result;
    }

    private static ChatParamDto[]? ParseParams(object? rawParams)
    {
        if (rawParams is ChatParamDto[] typed)
        {
            return typed;
        }

        if (rawParams is not IEnumerable items)
        {
            return null;
        }

        var list = new List<ChatParamDto>();
        foreach (var item in items)
        {
            if (item is IDictionary dict &&
                TryGetDictValue(dict, "name", out var nObj) &&
                nObj is not null)
            {
                var name = nObj.ToString() ?? string.Empty;
                var help = TryGetDictValue(dict, "help", out var hObj) ? hObj?.ToString() ?? string.Empty : string.Empty;
                list.Add(new ChatParamDto(name, help));
            }
        }

        return list.Count > 0 ? list.ToArray() : null;
    }

    private static bool TryGetDictValue(IDictionary dict, string key, out object? value)
    {
        if (dict.Contains(key))
        {
            value = dict[key];
            return true;
        }

        foreach (DictionaryEntry entry in dict)
        {
            if (string.Equals(entry.Key?.ToString(), key, StringComparison.OrdinalIgnoreCase))
            {
                value = entry.Value;
                return true;
            }
        }

        value = null;
        return false;
    }
}

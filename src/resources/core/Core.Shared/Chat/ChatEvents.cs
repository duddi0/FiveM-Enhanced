namespace Core.Shared.Chat;

/// <summary>
/// FiveM event names and NUI channel constants for the chat module.
/// Kept separate from CoreEvents.cs so main files remain untouched.
/// </summary>
public static class ChatEvents
{
    public const string Init = "chat:init";
    public const string AddMessage = "chat:addMessage";
    public const string LegacyChatMessage = "chatMessage";
    public const string AddSuggestion = "chat:addSuggestion";
    public const string AddSuggestions = "chat:addSuggestions";
    public const string RemoveSuggestion = "chat:removeSuggestion";
    public const string Clear = "chat:clear";
    public const string MessageEntered = "_chat:messageEntered";
    public const string CommandFallback = "__cfx_internal:commandFallback";

    public const string NuiLoaded = "chat:loaded";
    public const string NuiSubmit = "chat:submit";
    public const string NuiClose = "chat:close";

    public const string NuiMessageOpen = "chat:open";
    public const string NuiMessageAdd = "chat:message";
    public const string NuiMessageSuggestions = "chat:suggestions";
    public const string NuiMessageRemoveSuggestion = "chat:removeSuggestion";
    public const string NuiMessageClear = "chat:clear";
    public const string NuiMessageVisibility = "chat:setVisibility";
}

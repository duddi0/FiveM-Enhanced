namespace Core.Shared.Chat;

public sealed record ChatParamDto(string Name, string Help);

public sealed record ChatSuggestionDto(string Name, string Help, ChatParamDto[]? Params = null);

public sealed record ChatMessageDto(
    string Author,
    string Text,
    int[]? Color = null,
    string? Mode = null);

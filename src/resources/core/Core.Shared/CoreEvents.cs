namespace Core.Shared;

/// <summary>
/// Shared network event names used by both Core.Server and Core.Client.
/// </summary>
public static class CoreEvents
{
    public const string ServerPing = "core:server:ping";
    public const string ClientPong = "core:client:pong";
}

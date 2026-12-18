namespace Nexus.DesktopAgent.Services.AI;

/// <summary>Transport abstraction for an AI chat provider.</summary>
public interface IAiChatClient
{
    Task<AiChatResponse> ChatAsync(
        IReadOnlyList<AiChatMessage> messages,
        CancellationToken cancellationToken = default);
}

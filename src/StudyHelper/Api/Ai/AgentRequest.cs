namespace StudyHelper.Api.Ai;

/// <summary>Request body for sending a task to the AI agent.</summary>
public sealed record AgentRequest
{
    public string? Request { get; init; }
}

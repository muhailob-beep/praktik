using System.Text.Json;

namespace StudyHelper.Api.Ai;

/// <summary>Response returned by an agent execution.</summary>
public sealed record AgentRunResponse(string Response, IReadOnlyList<AgentAction> Actions);

/// <summary>Describes a tool invoked during an agent execution.</summary>
public sealed record AgentAction(string Tool, JsonElement Arguments);

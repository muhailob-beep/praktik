namespace StudyHelper.Api.Ai;

/// <summary>Request body for asking a question using note context.</summary>
public sealed record AskQuestionRequest
{
    public string? Question { get; init; }
}

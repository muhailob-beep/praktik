namespace StudyHelper.Api.Notes;

/// <summary>Request body for creating a note.</summary>
public sealed record CreateNoteRequest
{
    public string? Title { get; init; }

    public string? Text { get; init; }
}

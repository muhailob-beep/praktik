namespace StudyHelper.Api.Notes;

/// <summary>Request body for updating a note.</summary>
public sealed record UpdateNoteRequest
{
    public string? Title { get; init; }

    public string? Text { get; init; }
}

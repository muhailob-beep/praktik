namespace StudyHelper.Api.Notes;

/// <summary>A note returned by the API.</summary>
public sealed record NoteResponse(int Id, string Title, string Text);

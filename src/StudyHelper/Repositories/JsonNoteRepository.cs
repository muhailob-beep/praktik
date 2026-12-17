using System.Text.Json;
using StudyHelper.Models;

namespace StudyHelper.Repositories;

public sealed class JsonNoteRepository : INoteRepository
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _filePath;

    public JsonNoteRepository(IWebHostEnvironment environment)
    {
        _filePath = Path.Combine(environment.ContentRootPath, "notes.json");
    }

    public async Task<IReadOnlyList<Note>> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath))
        {
            return [];
        }

        await using var stream = File.OpenRead(_filePath);
        return await JsonSerializer.DeserializeAsync<List<Note>>(stream, cancellationToken: cancellationToken)
            ?? [];
    }

    public async Task SaveAsync(
        IReadOnlyCollection<Note> notes,
        CancellationToken cancellationToken = default)
    {
        await using var stream = File.Create(_filePath);
        await JsonSerializer.SerializeAsync(stream, notes, SerializerOptions, cancellationToken);
    }
}

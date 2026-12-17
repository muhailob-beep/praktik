using System.ComponentModel;
using System.Globalization;
using StudyHelper.Api.Notes;

namespace StudyHelper.Services;

public sealed class AgentTools(
    INoteService noteService,
    EmbeddingService embeddings,
    VectorStore vectorStore)
{
    [Description("Повертає поточну дату у форматі yyyy-MM-dd")]
    public string GetToday() =>
        DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Description("Шукає релевантні нотатки за запитом")]
    public async Task<IReadOnlyList<string>> SearchNotesAsync(
        string query,
        int topK = 3,
        CancellationToken cancellationToken = default)
    {
        var vector = await embeddings.CreateAsync(query, cancellationToken);
        return await vectorStore.SearchAsync(vector, topK, cancellationToken);
    }

    [Description("Створює нотатку із заголовком і текстом")]
    public Task<NoteResponse> CreateNoteAsync(
        string title,
        string text,
        CancellationToken cancellationToken = default) =>
        noteService.CreateAsync(title, text, cancellationToken);
}

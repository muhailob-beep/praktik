using System.ComponentModel;
using System.Globalization;
using Npgsql;

namespace StudyHelper.Services;

public sealed class AgentTools(
    INoteService noteService,
    EmbeddingService embeddings,
    VectorStore vectorStore,
    ILogger<AgentTools> logger)
{
    [Description("Повертає поточну дату у форматі yyyy-MM-dd")]
    public string GetToday() =>
        DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Description("Шукає релевантні навчальні нотатки за текстовим запитом. Якщо нічого не знайдено, повідомляє про це.")]
    public async Task<string> SearchNotesAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return "Вкажіть запит для пошуку нотаток.";
        }

        var vector = await embeddings.CreateAsync(query, cancellationToken);
        List<string> notes;
        try
        {
            notes = await vectorStore.SearchAsync(vector, topK: 3, cancellationToken);
        }
        catch (NpgsqlException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Could not search notes because PostgreSQL is unavailable");
            return "База нотаток тимчасово недоступна, тому конспекти не вдалося перевірити.";
        }

        return notes.Count == 0
            ? "Релевантних нотаток не знайдено."
            : string.Join(
                "\n\n",
                notes.Select((note, index) => $"Нотатка {index + 1}:\n{note}"));
    }

    [Description("Створює навчальну нотатку. Назва має бути непорожньою, а текст — щонайменше 10 символів після обрізання пробілів.")]
    public async Task<string> CreateNoteAsync(
        string title,
        string text,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return "Не вдалося створити нотатку: назва не може бути порожньою.";
        }

        var trimmedText = text?.Trim();
        if (trimmedText is null || trimmedText.Length < 10)
        {
            return "Не вдалося створити нотатку: текст має містити щонайменше 10 символів після обрізання пробілів.";
        }

        var note = await noteService.CreateAsync(
            title.Trim(),
            trimmedText,
            cancellationToken);
        return $"Нотатку «{note.Title}» створено успішно (ID: {note.Id}).";
    }
}

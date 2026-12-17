using StudyHelper.Api.Notes;

namespace StudyHelper.Services;

public interface INoteService
{
    Task<IReadOnlyList<NoteResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<NoteResponse?> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task<NoteResponse> CreateAsync(string title, string text, CancellationToken cancellationToken);

    Task<NoteResponse?> UpdateAsync(
        int id,
        string title,
        string text,
        CancellationToken cancellationToken);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}

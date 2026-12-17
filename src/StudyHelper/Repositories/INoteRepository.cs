using StudyHelper.Models;

namespace StudyHelper.Repositories;

public interface INoteRepository
{
    Task<IReadOnlyList<Note>> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(IReadOnlyCollection<Note> notes, CancellationToken cancellationToken = default);
}

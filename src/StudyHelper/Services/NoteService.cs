using System.Globalization;
using StudyHelper.Api.Notes;
using StudyHelper.Models;
using StudyHelper.Repositories;

namespace StudyHelper.Services;

public sealed class NoteService(
    INoteRepository noteRepository,
    EmbeddingService embeddings,
    VectorStore vectorStore) : INoteService
{
    private static readonly StringComparer UkrainianTitleComparer =
        StringComparer.Create(CultureInfo.GetCultureInfo("uk-UA"), ignoreCase: true);

    private readonly SemaphoreSlim _storageLock = new(1, 1);

    public async Task<IReadOnlyList<NoteResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        await _storageLock.WaitAsync(cancellationToken);
        try
        {
            var notes = await noteRepository.LoadAsync(cancellationToken);

            return notes
                .OrderBy(note => note.Title, UkrainianTitleComparer)
                .Select(note => new NoteResponse(note.Id, note.Title, note.Text))
                .ToArray();
        }
        finally
        {
            _storageLock.Release();
        }
    }

    public async Task<NoteResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        await _storageLock.WaitAsync(cancellationToken);
        try
        {
            var notes = await noteRepository.LoadAsync(cancellationToken);
            var note = notes.FirstOrDefault(existingNote => existingNote.Id == id);
            return note is null ? null : new NoteResponse(note.Id, note.Title, note.Text);
        }
        finally
        {
            _storageLock.Release();
        }
    }

    public async Task<NoteResponse> CreateAsync(
        string title,
        string text,
        CancellationToken cancellationToken)
    {
        await _storageLock.WaitAsync(cancellationToken);
        try
        {
            var notes = (await noteRepository.LoadAsync(cancellationToken)).ToList();
            var id = checked(notes.Select(note => note.Id).DefaultIfEmpty(0).Max() + 1);
            var note = new Note
            {
                Id = id,
                Title = title,
                Text = text
            };

            notes.Add(note);
            await noteRepository.SaveAsync(notes, cancellationToken);
            await IndexNoteAsync(note, cancellationToken);

            return new NoteResponse(note.Id, note.Title, note.Text);
        }
        finally
        {
            _storageLock.Release();
        }
    }

    public async Task<NoteResponse?> UpdateAsync(
        int id,
        string title,
        string text,
        CancellationToken cancellationToken)
    {
        await _storageLock.WaitAsync(cancellationToken);
        try
        {
            var notes = (await noteRepository.LoadAsync(cancellationToken)).ToList();
            var note = notes.FirstOrDefault(existingNote => existingNote.Id == id);
            if (note is null)
            {
                return null;
            }

            note.Title = title;
            note.Text = text;

            await noteRepository.SaveAsync(notes, cancellationToken);
            await IndexNoteAsync(note, cancellationToken);

            return new NoteResponse(note.Id, note.Title, note.Text);
        }
        finally
        {
            _storageLock.Release();
        }
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        await _storageLock.WaitAsync(cancellationToken);
        try
        {
            var notes = (await noteRepository.LoadAsync(cancellationToken)).ToList();
            var note = notes.FirstOrDefault(existingNote => existingNote.Id == id);
            if (note is null)
            {
                return false;
            }

            notes.Remove(note);
            await noteRepository.SaveAsync(notes, cancellationToken);
            await vectorStore.DeleteAsync(id, cancellationToken);
            return true;
        }
        finally
        {
            _storageLock.Release();
        }
    }

    private async Task IndexNoteAsync(Note note, CancellationToken cancellationToken)
    {
        var content = $"Title: {note.Title}. Text: {note.Text}";
        var vector = await embeddings.CreateAsync(content, cancellationToken);
        await vectorStore.SaveAsync(note.Id, content, vector, cancellationToken);
    }
}

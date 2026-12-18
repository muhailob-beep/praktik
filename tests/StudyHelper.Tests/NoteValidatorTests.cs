using Microsoft.Extensions.Configuration;
using StudyHelper.Models;
using StudyHelper.Repositories;
using StudyHelper.Services;
using StudyHelper.Validators;

namespace StudyHelper.Tests;

public class NoteValidatorTests
{
    [Fact]
    public void IsValid_WithExactlyTenCharactersOfText_ReturnsTrue()
    {
        // Arrange
        var note = new Note { Title = "Valid title", Text = "1234567890" };

        // Act
        var result = NoteValidator.IsValid(note);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void IsValid_WithLongText_ReturnsTrue()
    {
        // Arrange
        var note = new Note { Title = "Valid title", Text = "A sufficiently long note text." };

        // Act
        var result = NoteValidator.IsValid(note);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void IsValid_WithWhitespaceOnlyTitle_ReturnsFalse()
    {
        // Arrange
        var note = new Note { Title = "   ", Text = "A sufficiently long note text." };

        // Act
        var result = NoteValidator.IsValid(note);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void IsValid_WithNineCharactersOfText_ReturnsFalse()
    {
        // Arrange
        var note = new Note { Title = "Valid title", Text = "123456789" };

        // Act
        var result = NoteValidator.IsValid(note);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task GetAllAsync_WithThreeNotes_SortsByTitleAlphabetically()
    {
        // Arrange
        var notes = new[]
        {
            new Note { Id = 1, Title = "Gamma", Text = "A sufficiently long note text." },
            new Note { Id = 2, Title = "Alpha", Text = "A sufficiently long note text." },
            new Note { Id = 3, Title = "Beta", Text = "A sufficiently long note text." }
        };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Ollama:Endpoint"] = "http://localhost:11434",
                ["Ollama:EmbeddingModel"] = "embeddinggemma",
                ["ConnectionStrings:Rag"] = "Host=localhost;Database=studyhelper"
            })
            .Build();
        var service = new NoteService(
            new InMemoryNoteRepository(notes),
            new EmbeddingService(configuration, new TestHttpClientFactory()),
            new VectorStore(configuration));

        // Act
        var result = await service.GetAllAsync(CancellationToken.None);

        // Assert
        Assert.Equal(["Alpha", "Beta", "Gamma"], result.Select(note => note.Title));
    }

    private sealed class InMemoryNoteRepository(IReadOnlyList<Note> notes) : INoteRepository
    {
        public Task<IReadOnlyList<Note>> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(notes);

        public Task SaveAsync(
            IReadOnlyCollection<Note> notes,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class TestHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new() { BaseAddress = new Uri("http://localhost:11434") };
    }
}

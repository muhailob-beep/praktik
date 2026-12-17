using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using StudyHelper.Models;

namespace StudyHelper.Services;

public sealed class AiService
{
    private const string UnavailableMessage = "AI-функція тимчасово недоступна, спробуйте пізніше";

    private readonly IChatClient _chat;
    private readonly EmbeddingService _embeddings;
    private readonly VectorStore _vectorStore;
    private readonly string _ai1Prompt;

    public AiService(
        IChatClient chat,
        EmbeddingService embeddings,
        VectorStore vectorStore)
    {
        _chat = chat;
        _embeddings = embeddings;
        _vectorStore = vectorStore;
        var promptPath = Path.Combine(AppContext.BaseDirectory, "Prompts", "ai1-system.txt");
        _ai1Prompt = File.ReadAllText(promptPath);
    }

    public async Task<string> AskAsync(string instructions, string userText)
    {
        var agent = _chat.AsAIAgent(instructions: instructions);
        var response = await agent.RunAsync(userText);
        return response.Text;
    }

    public async Task<string> AskWithContextAsync(
        string question,
        int topK = 3,
        CancellationToken ct = default)
    {
        try
        {
            var queryVector = await _embeddings.CreateAsync(question, ct);
            var notes = await _vectorStore.SearchAsync(queryVector, topK, ct);
            var context = notes.Count == 0
                ? "Релевантних нотаток не знайдено."
                : string.Join(
                    "\n\n",
                    notes.Select((note, index) => $"Нотатка {index + 1}:\n{note}"));

            var prompt = $"""
                Відповідай українською мовою, спираючись лише на наведені нотатки.
                Не вигадуй фактів і не додавай інформацію з інших джерел.
                Якщо нотатки не містять відповіді, прямо скажи, що в них недостатньо інформації.

                Контекст:
                {context}

                Запитання: {question}
                """;
            var response = await _chat.GetResponseAsync(prompt, cancellationToken: ct);
            return response.Text;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            throw new AiServiceUnavailableException(UnavailableMessage, exception);
        }
    }

    public async Task<QuestionsResult> GetQuestionsAsync(string noteText)
    {
        try
        {
            var agent = new ChatClientAgent(_chat, instructions: _ai1Prompt);
            var response = await agent.RunAsync<QuestionsResult>(
                noteText,
                options: new ChatClientAgentRunOptions(
                    new ChatOptions { Temperature = 0.2f }));
            var result = response.Result;

            if (result?.Questions is not { Count: 5 })
            {
                throw new JsonException("The response must contain exactly 5 questions.");
            }

            return result;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            throw new AiServiceUnavailableException(UnavailableMessage, exception);
        }
    }
}

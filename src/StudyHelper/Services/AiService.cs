using System.Diagnostics;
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
    private readonly ILogger<AiService> _logger;
    private readonly string _ai1Prompt;
    private readonly string _ai2Prompt;

    public AiService(
        IChatClient chat,
        EmbeddingService embeddings,
        VectorStore vectorStore,
        ILogger<AiService> logger)
    {
        _chat = chat;
        _embeddings = embeddings;
        _vectorStore = vectorStore;
        _logger = logger;
        var promptPath = Path.Combine(AppContext.BaseDirectory, "Prompts", "ai1-system.txt");
        _ai1Prompt = File.ReadAllText(promptPath);
        var ai2PromptPath = Path.Combine(AppContext.BaseDirectory, "Prompts", "ai2-system.txt");
        _ai2Prompt = File.ReadAllText(ai2PromptPath);
    }

    public async Task<string> AskAsync(
        string instructions,
        string userText,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var agent = _chat.AsAIAgent(instructions: instructions);
        var response = await agent.RunAsync(
            PromptData.Wrap("user_text", userText),
            options: new ChatClientAgentRunOptions(new ChatOptions { MaxOutputTokens = 500 }),
            cancellationToken: cancellationToken);
        LogUsage(
            "ai-1",
            stopwatch,
            response.Usage?.InputTokenCount ?? 0L,
            response.Usage?.OutputTokenCount ?? 0L);
        return response.Text;
    }

    public async Task<string> AskWithContextAsync(
        string question,
        int topK = 3,
        CancellationToken ct = default)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var queryVector = await _embeddings.CreateAsync(question, ct);
            var notes = await _vectorStore.SearchAsync(queryVector, topK, ct);
            var context = notes.Count == 0
                ? "Релевантних нотаток не знайдено."
                : string.Join(
                    "\n\n",
                    notes.Select((note, index) => $"Нотатка {index + 1}:\n{note}"));

            var userMessage = string.Join(
                "\n",
                PromptData.Wrap("context", context),
                PromptData.Wrap("question", question));
            var response = await _chat.GetResponseAsync(
                [
                    new ChatMessage(ChatRole.System, _ai2Prompt),
                    new ChatMessage(ChatRole.User, userMessage)
                ],
                new ChatOptions { MaxOutputTokens = 500 },
                ct);
            LogUsage(
                "ai-2",
                stopwatch,
                response.Usage?.InputTokenCount ?? 0L,
                response.Usage?.OutputTokenCount ?? 0L);
            return response.Text;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException
            || exception is TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new AiServiceUnavailableException(UnavailableMessage, exception);
        }
    }

    public async Task<QuestionsResult> GetQuestionsAsync(
        string noteText,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var agent = new ChatClientAgent(_chat, instructions: _ai1Prompt);
            var response = await agent.RunAsync<QuestionsResult>(
                PromptData.Wrap("user_text", noteText),
                options: new ChatClientAgentRunOptions(
                    new ChatOptions { Temperature = 0.2f, MaxOutputTokens = 500 }),
                cancellationToken: cancellationToken);
            LogUsage(
                "ai-1",
                stopwatch,
                response.Usage?.InputTokenCount ?? 0L,
                response.Usage?.OutputTokenCount ?? 0L);
            var result = response.Result;

            if (result?.Questions is not { Count: 5 })
            {
                throw new JsonException("The response must contain exactly 5 questions.");
            }

            return result;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException
            || exception is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new AiServiceUnavailableException(UnavailableMessage, exception);
        }
    }

    private void LogUsage(string feature, Stopwatch stopwatch, long inputTokens, long outputTokens)
    {
        _logger.LogInformation(
            "AI {Feature}: {Ms} ms, input {In} tokens, output {Out} tokens",
            feature,
            stopwatch.ElapsedMilliseconds,
            inputTokens,
            outputTokens);
    }
}

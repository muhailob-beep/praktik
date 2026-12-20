using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;
using StudyHelper.Api.Ai;

namespace StudyHelper.Services;

public sealed class AgentService(
    IChatClient chat,
    AgentTools tools,
    ILogger<AgentService> logger)
{
    public const int MaximumIterationsPerRequest = 2;
    private readonly string _systemPrompt = File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Prompts", "ai3-system.txt"));

    public async Task<AgentRunResponse> RunAsync(
        string request,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        long inputTokens = 0;
        long outputTokens = 0;
        var getToday = AIFunctionFactory.Create(
            tools.GetToday,
            new AIFunctionFactoryOptions
            {
                Name = "get_today",
                Description = "Повертає поточну дату у форматі yyyy-MM-dd"
            });
        var searchNotes = AIFunctionFactory.Create(
            tools.SearchNotesAsync,
            new AIFunctionFactoryOptions
            {
                Name = "search_notes",
                Description = "Шукає релевантні навчальні нотатки за текстовим запитом."
            });
        var createNote = AIFunctionFactory.Create(
            tools.CreateNoteAsync,
            new AIFunctionFactoryOptions
            {
                Name = "create_note",
                Description = "Створює навчальну нотатку з назвою та текстом, що відповідають вимогам."
            });
        var functions = new Dictionary<string, AIFunction>(StringComparer.Ordinal)
        {
            [getToday.Name] = getToday,
            [searchNotes.Name] = searchNotes,
            [createNote.Name] = createNote
        };
        var chatOptions = new ChatOptions
        {
            Tools = [getToday, searchNotes, createNote],
            MaxOutputTokens = 200
        };
        chatOptions.AddOllamaOption(OllamaOption.Think, false);
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, _systemPrompt),
            new(ChatRole.User, request)
        };
        var actions = new List<AgentAction>();

        for (var iteration = 0; iteration < MaximumIterationsPerRequest; iteration++)
        {
            var response = await chat.GetResponseAsync(messages, chatOptions, cancellationToken);
            inputTokens += response.Usage?.InputTokenCount ?? 0L;
            outputTokens += response.Usage?.OutputTokenCount ?? 0L;
            messages.AddRange(response.Messages);

            var functionCalls = response.Messages
                .SelectMany(message => message.Contents)
                .OfType<FunctionCallContent>()
                .ToArray();

            if (functionCalls.Length == 0)
            {
                LogUsage(stopwatch, inputTokens, outputTokens);
                return new AgentRunResponse(response.Text, actions);
            }

            foreach (var functionCall in functionCalls)
            {
                if (actions.Count >= MaximumIterationsPerRequest)
                {
                    AddToolResult(
                        messages,
                        functionCall.CallId,
                        "Досягнуто ліміту викликів інструментів для цього запиту.");
                    continue;
                }

                if (!functions.TryGetValue(functionCall.Name, out var function))
                {
                    AddToolResult(messages, functionCall.CallId, "Запитаний інструмент не знайдено.");
                    continue;
                }

                actions.Add(new AgentAction(
                    functionCall.Name,
                    JsonSerializer.SerializeToElement(functionCall.Arguments)));

                var result = await function.InvokeAsync(
                    new AIFunctionArguments(functionCall.Arguments),
                    cancellationToken);
                AddToolResult(messages, functionCall.CallId, result);
            }

            if (actions.Count >= MaximumIterationsPerRequest)
            {
                return await CompleteAsync(
                    messages,
                    actions,
                    stopwatch,
                    inputTokens,
                    outputTokens,
                    cancellationToken);
            }
        }

        return await CompleteAsync(
            messages,
            actions,
            stopwatch,
            inputTokens,
            outputTokens,
            cancellationToken);
    }

    private async Task<AgentRunResponse> CompleteAsync(
        List<ChatMessage> messages,
        IReadOnlyList<AgentAction> actions,
        Stopwatch stopwatch,
        long inputTokens,
        long outputTokens,
        CancellationToken cancellationToken)
    {
        messages.Add(new ChatMessage(
            ChatRole.User,
            "Ліміт ітерацій виклику інструментів досягнуто. Заверши відповідь лише на основі вже отриманих результатів."));
        var completion = await chat.GetResponseAsync(
            messages,
            new ChatOptions { ToolMode = ChatToolMode.None, MaxOutputTokens = 200 },
            cancellationToken);
        LogUsage(
            stopwatch,
            inputTokens + (completion.Usage?.InputTokenCount ?? 0L),
            outputTokens + (completion.Usage?.OutputTokenCount ?? 0L));
        return new AgentRunResponse(completion.Text, actions);
    }

    private static void AddToolResult(
        ICollection<ChatMessage> messages,
        string callId,
        object? result)
    {
        messages.Add(new ChatMessage(
            ChatRole.Tool,
            new List<AIContent>
            {
                new FunctionResultContent(
                    callId,
                    PromptData.Wrap("tool_result", result?.ToString() ?? string.Empty))
            }));
    }

    private void LogUsage(Stopwatch stopwatch, long inputTokens, long outputTokens)
    {
        logger.LogInformation(
            "AI {Feature}: {Ms} ms, input {In} tokens, output {Out} tokens",
            "ai-3",
            stopwatch.ElapsedMilliseconds,
            inputTokens,
            outputTokens);
    }
}

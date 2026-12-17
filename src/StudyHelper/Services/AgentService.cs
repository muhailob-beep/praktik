using System.Text.Json;
using Microsoft.Extensions.AI;
using StudyHelper.Api.Ai;

namespace StudyHelper.Services;

public sealed class AgentService(IChatClient chat, AgentTools tools)
{
    public const int MaximumIterationsPerRequest = 5;

    public async Task<AgentRunResponse> RunAsync(
        string request,
        CancellationToken cancellationToken = default)
    {
        var getToday = AIFunctionFactory.Create(
            tools.GetToday,
            new AIFunctionFactoryOptions
            {
                Name = "get_today",
                Description = "Повертає поточну дату у форматі yyyy-MM-dd"
            });
        var functions = new Dictionary<string, AIFunction>(StringComparer.Ordinal)
        {
            [getToday.Name] = getToday
        };
        var chatOptions = new ChatOptions { Tools = [getToday] };
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, "Відповідай українською мовою. Використовуй інструменти, коли це доречно."),
            new(ChatRole.User, request)
        };
        var actions = new List<AgentAction>();

        for (var iteration = 0; iteration < MaximumIterationsPerRequest; iteration++)
        {
            var response = await chat.GetResponseAsync(messages, chatOptions, cancellationToken);
            messages.AddRange(response.Messages);

            var functionCalls = response.Messages
                .SelectMany(message => message.Contents)
                .OfType<FunctionCallContent>()
                .ToArray();

            if (functionCalls.Length == 0)
            {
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
                var finalResponse = await chat.GetResponseAsync(
                    messages,
                    new ChatOptions { ToolMode = ChatToolMode.None },
                    cancellationToken);
                return new AgentRunResponse(finalResponse.Text, actions);
            }
        }

        var completion = await chat.GetResponseAsync(
            messages,
            new ChatOptions { ToolMode = ChatToolMode.None },
            cancellationToken);
        return new AgentRunResponse(completion.Text, actions);
    }

    private static void AddToolResult(
        ICollection<ChatMessage> messages,
        string callId,
        object? result)
    {
        messages.Add(new ChatMessage(
            ChatRole.Tool,
            new List<AIContent> { new FunctionResultContent(callId, result) }));
    }
}

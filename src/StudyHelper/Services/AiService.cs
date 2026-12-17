using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using StudyHelper.Models;

namespace StudyHelper.Services;

public sealed class AiService
{
    private const string UnavailableMessage = "AI-функція тимчасово недоступна, спробуйте пізніше";

    private readonly IChatClient _chat;
    private readonly string _ai1Prompt;

    public AiService(IChatClient chat)
    {
        _chat = chat;
        var promptPath = Path.Combine(AppContext.BaseDirectory, "Prompts", "ai1-system.txt");
        _ai1Prompt = File.ReadAllText(promptPath);
    }

    public async Task<string> AskAsync(string instructions, string userText)
    {
        var agent = _chat.AsAIAgent(instructions: instructions);
        var response = await agent.RunAsync(userText);
        return response.Text;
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

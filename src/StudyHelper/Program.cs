using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.AI;
using OllamaSharp;
using StudyHelper.Api.Ai;
using StudyHelper.Endpoints;
using StudyHelper.Repositories;
using StudyHelper.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddSingleton<INoteRepository, JsonNoteRepository>();
builder.Services.AddSingleton<INoteService, NoteService>();
builder.Services.AddSingleton<IChatClient>(serviceProvider =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var endpoint = configuration["Ollama:Endpoint"]
        ?? throw new InvalidOperationException("Configuration value 'Ollama:Endpoint' is required.");
    var chatModel = configuration["Ollama:ChatModel"]
        ?? throw new InvalidOperationException("Configuration value 'Ollama:ChatModel' is required.");

    var httpClient = new HttpClient
    {
        BaseAddress = new Uri(endpoint),
        Timeout = TimeSpan.FromMinutes(3)
    };

    return new OllamaApiClient(httpClient, chatModel);
});
builder.Services.AddSingleton<AiService>();

builder.Services.AddSingleton<EmbeddingService>();
builder.Services.AddSingleton<VectorStore>();
builder.Services.AddScoped<AgentTools>();
builder.Services.AddScoped<AgentService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapNotes();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast");

app.MapPost("/ai/ask", async Task<Results<Ok<string>, ProblemHttpResult>> (
    AskQuestionRequest request,
    AiService aiService,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Question))
    {
        return TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Питання не може бути порожнім.");
    }

    try
    {
        var answer = await aiService.AskWithContextAsync(request.Question, ct: ct);
        return TypedResults.Ok(answer);
    }
    catch (AiServiceUnavailableException exception)
    {
        return TypedResults.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: exception.Message,
            detail: exception.Message);
    }
})
.WithName("AskWithContext")
.WithSummary("Ask a question using relevant notes")
.WithDescription("Answers in Ukrainian using matching note context without inventing facts.")
.Produces<string>(StatusCodes.Status200OK)
.ProducesProblem(StatusCodes.Status400BadRequest)
.ProducesProblem(StatusCodes.Status503ServiceUnavailable);

app.MapPost("/ai/agent", async Task<Results<Ok<AgentRunResponse>, ProblemHttpResult>> (
    AgentRequest request,
    AgentService agentService,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Request))
    {
        return TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Запит агента не може бути порожнім.");
    }

    var result = await agentService.RunAsync(request.Request, ct);
    return TypedResults.Ok(result);
})
.WithName("RunAiAgent")
.WithSummary("Send a task to the AI agent")
.WithDescription("Runs the learning assistant and returns its response and executed tool actions.")
.Produces<AgentRunResponse>(StatusCodes.Status200OK)
.ProducesProblem(StatusCodes.Status400BadRequest);

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
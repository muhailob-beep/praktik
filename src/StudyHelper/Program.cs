using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Http.Resilience;
using OllamaSharp;
using Polly.Timeout;
using StudyHelper.Api.Ai;
using StudyHelper.Endpoints;
using StudyHelper.Eval;
using StudyHelper.Repositories;
using StudyHelper.Services;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("ai", limiterOptions =>
    {
        limiterOptions.PermitLimit = 10;
        limiterOptions.Window = TimeSpan.FromMinutes(1);
    });
});
builder.Services.AddSingleton<INoteRepository, JsonNoteRepository>();
builder.Services.AddSingleton<INoteService, NoteService>();
builder.Services
    .AddHttpClient("ollama", (serviceProvider, client) =>
    {
        var endpoint = serviceProvider.GetRequiredService<IConfiguration>()["Ollama:Endpoint"]
            ?? throw new InvalidOperationException("Configuration value 'Ollama:Endpoint' is required.");
        client.BaseAddress = new Uri(endpoint);
        client.Timeout = Timeout.InfiniteTimeSpan;
    })
    .AddStandardResilienceHandler(options =>
    {
        options.AttemptTimeout.Timeout = TimeSpan.FromMinutes(2);
        options.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(2);
        options.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(4);
        options.Retry.DisableFor(HttpMethod.Post);
    });
builder.Services.AddSingleton<IChatClient>(serviceProvider =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var chatModel = configuration["Ollama:ChatModel"]
        ?? throw new InvalidOperationException("Configuration value 'Ollama:ChatModel' is required.");

    var httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
    return new OllamaApiClient(httpClientFactory.CreateClient("ollama"), chatModel);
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
app.UseRateLimiter();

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

app.MapPost("/ai/ask", async Task<IResult> (
    AskQuestionRequest request,
    AiService aiService,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Question))
    {
        return TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Питання не може бути порожнім.");
    }

    if (request.Question.Length > 1000)
    {
        return Results.BadRequest("Text is too long");
    }

    try
    {
        var answer = await aiService.AskWithContextAsync(request.Question, ct: ct);
        return TypedResults.Ok(answer);
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
        logger.LogError(exception, "AI endpoint ai-2 failed");
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
})
.WithName("AskWithContext")
.WithSummary("Ask a question using relevant notes")
.WithDescription("Answers in Ukrainian using matching note context without inventing facts.")
.Produces<string>(StatusCodes.Status200OK)
.ProducesProblem(StatusCodes.Status400BadRequest)
.Produces(StatusCodes.Status503ServiceUnavailable)
.RequireRateLimiting("ai");

app.MapPost("/ai/agent", async Task<IResult> (
    AgentRequest request,
    AgentService agentService,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Request))
    {
        return TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Запит агента не може бути порожнім.");
    }

    if (request.Request.Length > 1000)
    {
        return Results.BadRequest("Text is too long");
    }

    try
    {
        var result = await agentService.RunAsync(request.Request, ct);
        return TypedResults.Ok(result);
    }
    catch (TimeoutRejectedException exception)
    {
        logger.LogWarning(exception, "AI endpoint ai-3 timed out");
        return TypedResults.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "Модель не відповіла вчасно.",
            detail: "Спробуйте коротший запит або перевірте навантаження Ollama.");
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
        logger.LogError(exception, "AI endpoint ai-3 failed");
        return TypedResults.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "AI-функція тимчасово недоступна.",
            detail: "Перевірте, що Ollama запущена й модель доступна. Подробиці помилки записані в журналі сервера.");
    }
})
.WithName("RunAiAgent")
.WithSummary("Send a task to the AI agent")
.WithDescription("Runs the learning assistant and returns its response and executed tool actions.")
.Produces<AgentRunResponse>(StatusCodes.Status200OK)
.ProducesProblem(StatusCodes.Status400BadRequest)
.ProducesProblem(StatusCodes.Status503ServiceUnavailable)
.RequireRateLimiting("ai");

if (app.Environment.IsDevelopment())
{
    app.MapGet("/ai/eval", async (
        AiService aiService,
        ILogger<Program> logger,
        CancellationToken ct) =>
    {
        var casesPath = Path.Combine(AppContext.BaseDirectory, "Eval", "ai1-cases.json");
        var cases = await File.ReadAllTextAsync(casesPath, ct);
        var evalCases = System.Text.Json.JsonSerializer.Deserialize<List<EvalCase>>(
            cases,
            new System.Text.Json.JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? throw new InvalidOperationException("The AI evaluation case file is invalid.");

        var report = new List<string>();
        var passed = 0;
        foreach (var evalCase in evalCases)
        {
            try
            {
                var result = await aiService.GetQuestionsAsync(evalCase.Input, ct);
                var isPass = result.Questions.Count == 5
                    && result.Questions.All(question => question.EndsWith('?'));
                if (isPass)
                {
                    passed++;
                }

                report.Add($"{(isPass ? "PASS" : "FAIL")}: {evalCase.Name}");
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "AI evaluation case {CaseName} failed", evalCase.Name);
                report.Add($"FAIL: {evalCase.Name}");
            }
        }

        report.Add($"Pass rate: {passed}/{evalCases.Count}");
        return Results.Ok(report);
    })
    .WithName("EvaluateAiQuestions")
    .WithSummary("Evaluate AI question generation against sample cases")
    .Produces<List<string>>(StatusCodes.Status200OK)
    .RequireRateLimiting("ai");
}

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
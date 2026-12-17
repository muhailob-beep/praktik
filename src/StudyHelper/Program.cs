using Microsoft.Extensions.AI;
using OllamaSharp;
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

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapNotes();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast =  Enumerable.Range(1, 5).Select(index =>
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

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

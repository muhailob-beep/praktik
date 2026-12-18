using Microsoft.Extensions.AI;
using OllamaSharp;

public class EmbeddingService
{
    private readonly IEmbeddingGenerator<string, Embedding<float>> _gen;

    public EmbeddingService(IConfiguration config, IHttpClientFactory httpClientFactory)
    {
        _gen = new OllamaApiClient(
            httpClientFactory.CreateClient("ollama"),
            config["Ollama:EmbeddingModel"]!);
    }

    public async Task<float[]> CreateAsync(string text, CancellationToken cancellationToken = default)
    {
        ReadOnlyMemory<float> vector =
            await _gen.GenerateVectorAsync(text, cancellationToken: cancellationToken);
        return vector.ToArray();
    }
}
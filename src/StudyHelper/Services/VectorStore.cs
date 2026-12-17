using Npgsql;
using Pgvector;

public class VectorStore
{
    private readonly NpgsqlDataSource _db;

    public VectorStore(IConfiguration config)
    {
        var builder = new NpgsqlDataSourceBuilder(
            config.GetConnectionString("Rag"));
        builder.UseVector();
        _db = builder.Build();
    }

    public async Task SaveAsync(
        int recordId,
        string content,
        float[] vector,
        CancellationToken cancellationToken = default)
    {
        await using var cmd = _db.CreateCommand(
            "INSERT INTO record_embeddings " +
            "(record_id, content, embedding) " +
            "VALUES ($1, $2, $3) ON CONFLICT (record_id) " +
            "DO UPDATE SET content = $2, embedding = $3");
        cmd.Parameters.AddWithValue(recordId);
        cmd.Parameters.AddWithValue(content);
        cmd.Parameters.AddWithValue(new Vector(vector));
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task DeleteAsync(int recordId, CancellationToken cancellationToken = default)
    {
        await using var cmd = _db.CreateCommand(
            "DELETE FROM record_embeddings WHERE record_id = $1");
        cmd.Parameters.AddWithValue(recordId);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<List<string>> SearchAsync(
        float[] queryVector,
        int topK = 3,
        CancellationToken cancellationToken = default)
    {
        await using var cmd = _db.CreateCommand(
            "SELECT content FROM record_embeddings " +
            "ORDER BY embedding <=> $1 LIMIT $2");
        cmd.Parameters.AddWithValue(new Vector(queryVector));
        cmd.Parameters.AddWithValue(topK);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        var results = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(reader.GetString(0));
        }
        return results;
    }
}
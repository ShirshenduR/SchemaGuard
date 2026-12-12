using System.Text.Json;
using Npgsql;
using SchemaGuard.Application.Analysis;

namespace SchemaGuard.Infrastructure.Analysis;

public sealed class PostgresAnalysisRepository : IAnalysisRepository
{
    private readonly string _connectionString;

    public PostgresAnalysisRepository(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        _connectionString = connectionString;
    }

    public async Task<string> SaveAsync(
        AnalysisResult result,
        string organizationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(organizationId);

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var id = Guid.NewGuid().ToString("N");
        await using var insert = connection.CreateCommand();
        insert.CommandText =
            """
            INSERT INTO schemaguard_analysis_runs (id, organization_id, result_json)
            VALUES ($1, $2, $3::jsonb)
            """;
        insert.Parameters.AddWithValue(id);
        insert.Parameters.AddWithValue(organizationId);
        insert.Parameters.AddWithValue(
            JsonSerializer.Serialize(result));

        await insert.ExecuteNonQueryAsync(cancellationToken);
        return id;
    }

    public async Task<AnalysisResult?> GetAsync(
        string id,
        string organizationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(organizationId);

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT result_json
            FROM schemaguard_analysis_runs
            WHERE id = $1 AND organization_id = $2
            """;
        command.Parameters.AddWithValue(id);
        command.Parameters.AddWithValue(organizationId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        var json = reader.GetString(0);
        return JsonSerializer.Deserialize<AnalysisResult>(json);
    }

    public async Task<IReadOnlyList<AnalysisHistoryItem>> ListAsync(
        string organizationId,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(organizationId);
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT id, result_json, created_at
            FROM schemaguard_analysis_runs
            WHERE organization_id = $1
            ORDER BY created_at DESC
            LIMIT $2
            """;
        command.Parameters.AddWithValue(organizationId);
        command.Parameters.AddWithValue(Math.Clamp(take, 1, 200));

        var items = new List<AnalysisHistoryItem>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var result = JsonSerializer.Deserialize<AnalysisResult>(
                reader.GetString(1));
            if (result is null)
                continue;

            items.Add(new AnalysisHistoryItem(
                reader.GetString(0),
                result.OverallScore,
                result.OverallLevel,
                reader.GetFieldValue<DateTimeOffset>(2)));
        }

        return items;
    }
}

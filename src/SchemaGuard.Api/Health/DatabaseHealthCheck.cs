using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace SchemaGuard.Api.Health;

public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly string _connectionString;

    public DatabaseHealthCheck(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("SchemaGuard")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:SchemaGuard is required for database health checks.");
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand(
                "SELECT to_regclass('public.schemaguard_analysis_runs') IS NOT NULL",
                connection);
            var schemaExists = (bool?)await command.ExecuteScalarAsync(cancellationToken);
            if (schemaExists != true)
            {
                return HealthCheckResult.Unhealthy(
                    "The SchemaGuard database schema has not been installed.");
            }

            return HealthCheckResult.Healthy();
        }
        catch (NpgsqlException exception)
        {
            return HealthCheckResult.Unhealthy(
                "The configured database is unavailable.",
                exception);
        }
    }
}

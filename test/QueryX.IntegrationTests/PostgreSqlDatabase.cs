using Npgsql;

namespace QueryX.IntegrationTests;

public sealed class PostgreSqlDatabase : IAsyncLifetime
{
    private readonly string database = $"queryx_test_{Guid.NewGuid():N}";
    private string? admin;
    private bool created;

    public string ConnectionString => new NpgsqlConnectionStringBuilder(admin) { Database = database, Pooling = false }.ConnectionString;

    public async Task InitializeAsync()
    {
        admin = Environment.GetEnvironmentVariable("QUERYX_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(admin))
            throw new InvalidOperationException("Set QUERYX_TEST_POSTGRES to a disposable PostgreSQL admin connection with CREATEDB access.");
        await using var connection = new NpgsqlConnection(admin);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE {database}", connection);
        await command.ExecuteNonQueryAsync();
        created = true;
    }

    public async Task DisposeAsync()
    {
        if (!created) return;
        await using var connection = new NpgsqlConnection(admin);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE {database}", connection);
        await command.ExecuteNonQueryAsync();
    }
}
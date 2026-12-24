using Dapper;
using Reach.Infra.Persistence;

namespace Reach.Relay.LocalFile;

internal sealed record LocalFileCursor(long CurrentIndex, DateTimeOffset CreationTime);

public sealed class LocalFileCursorRepository : IDbInitializable
{
    private const string TableName = "local_file_relay_cursors";

    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<LocalFileCursorRepository> _logger;

    public LocalFileCursorRepository(
        DbConnectionFactory dbConnectionFactory,
        ILogger<LocalFileCursorRepository> logger
    )
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
    }

    public void EnsureCreated()
    {
        _logger.ZLogDebug($"Ensuring {TableName} schema is created");

        using var connection = _dbConnectionFactory.CreateConnection();

        connection.Execute(
            $"""
            CREATE TABLE IF NOT EXISTS {TableName}(
                name TEXT PRIMARY KEY,
                current_index INTEGER NOT NULL,
                creation_time TEXT NOT NULL
            ) STRICT;
            """
        );
    }

    internal async Task Store(
        string name,
        LocalFileCursor cursor,
        CancellationToken cancellationToken
    )
    {
        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        await connection
            .ExecuteAsync(
                $"""
                INSERT INTO {TableName}(name, current_index, creation_time)
                VALUES ($Name, $CurrentIndex, $CreationTime)
                ON CONFLICT(name) DO UPDATE SET
                    current_index = excluded.current_index,
                    creation_time = excluded.creation_time
                """,
                new
                {
                    Name = name,
                    cursor.CurrentIndex,
                    CreationTime = cursor.CreationTime.ToIsoString(),
                }
            )
            .ConfigureAwait(false);
    }

    internal async Task<LocalFileCursor?> Retrieve(string name, CancellationToken cancellationToken)
    {
        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        var result = await connection
            .QuerySingleOrDefaultAsync<DbLocalFileCursor>(
                $"""
                SELECT current_index, creation_time
                FROM {TableName}
                WHERE name = $Name
                LIMIT 1
                """,
                new { Name = name }
            )
            .ConfigureAwait(false);

        return result?.ToLocalFileCursor();
    }
}

internal sealed record DbLocalFileCursor(long CurrentIndex, string CreationTime)
{
    public LocalFileCursor ToLocalFileCursor() =>
        new(CurrentIndex, DateTimeOffset.FromIsoString(CreationTime));
}

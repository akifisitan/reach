using Dapper;
using Reach.Infra.Persistence;

namespace Reach.Relay.Confluence;

internal sealed record ConfluenceCursor(long NextPosition);

public sealed class ConfluenceCursorRepository : IDbInitializable
{
    private const string TableName = "confluence_relay_cursors";

    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<ConfluenceCursorRepository> _logger;

    public ConfluenceCursorRepository(
        DbConnectionFactory dbConnectionFactory,
        ILogger<ConfluenceCursorRepository> logger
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
                next_position INTEGER NOT NULL
            ) STRICT;
            """
        );
    }

    internal async Task Store(
        string name,
        ConfluenceCursor cursor,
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
                INSERT INTO {TableName}(name, next_position)
                VALUES ($Name, $NextPosition)
                ON CONFLICT(name) DO UPDATE SET next_position = excluded.next_position
                """,
                new { Name = name, cursor.NextPosition }
            )
            .ConfigureAwait(false);
    }

    internal async Task<ConfluenceCursor?> Retrieve(
        string name,
        CancellationToken cancellationToken
    )
    {
        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        return await connection
            .QuerySingleOrDefaultAsync<ConfluenceCursor>(
                $"""
                SELECT next_position
                FROM {TableName}
                WHERE name = $Name
                LIMIT 1
                """,
                new { Name = name }
            )
            .ConfigureAwait(false);
    }
}

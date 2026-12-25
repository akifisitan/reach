using Dapper;
using Reach.Infra.Persistence;

namespace Reach.Module.Example.Bookmarks;

internal interface IBookmarkStore
{
    Task<Bookmark?> TryAdd(string name, string url, CancellationToken cancellationToken);
    Task<Bookmark?> Get(string name, CancellationToken cancellationToken);
    Task<IReadOnlyList<Bookmark>> List(CancellationToken cancellationToken);
    Task<bool> Remove(string name, CancellationToken cancellationToken);
}

internal sealed class SqliteBookmarkStore : IBookmarkStore, IDbInitializable
{
    private const string TableName = "bookmarks";

    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<SqliteBookmarkStore> _logger;
    private readonly TimeProvider _timeProvider;

    public SqliteBookmarkStore(
        DbConnectionFactory dbConnectionFactory,
        ILogger<SqliteBookmarkStore> logger,
        TimeProvider timeProvider
    )
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public void EnsureCreated()
    {
        _logger.ZLogDebug($"Ensuring {TableName} schema is created");

        using var connection = _dbConnectionFactory.CreateConnection();

        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS bookmarks(
                name_key TEXT NOT NULL PRIMARY KEY,
                name TEXT NOT NULL,
                url TEXT NOT NULL,
                created_at TEXT NOT NULL
            ) STRICT;
            """
        );
    }

    public async Task<Bookmark?> TryAdd(
        string name,
        string url,
        CancellationToken cancellationToken
    )
    {
        var createdAt = _timeProvider.GetUtcNow();

        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        var added = await connection
            .ExecuteAsync(
                """
                INSERT INTO bookmarks(name_key, name, url, created_at)
                VALUES ($NameKey, $Name, $Url, $CreatedAt)
                ON CONFLICT(name_key) DO NOTHING
                """,
                new
                {
                    NameKey = name.ToUpperInvariant(),
                    Name = name,
                    Url = url,
                    CreatedAt = createdAt.ToIsoString(),
                }
            )
            .ConfigureAwait(false);

        return added == 1 ? new Bookmark(name, url, createdAt) : null;
    }

    public async Task<Bookmark?> Get(string name, CancellationToken cancellationToken)
    {
        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        var row = await connection
            .QuerySingleOrDefaultAsync<DbBookmarkRow>(
                """
                SELECT name, url, created_at AS CreatedAt
                FROM bookmarks
                WHERE name_key = $NameKey
                LIMIT 1
                """,
                new { NameKey = name.ToUpperInvariant() }
            )
            .ConfigureAwait(false);

        return row?.ToBookmark();
    }

    public async Task<IReadOnlyList<Bookmark>> List(CancellationToken cancellationToken)
    {
        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        var rows = await connection
            .QueryAsync<DbBookmarkRow>(
                """
                SELECT name, url, created_at AS CreatedAt
                FROM bookmarks
                ORDER BY name_key
                """
            )
            .ConfigureAwait(false);

        return [.. rows.Select(static row => row.ToBookmark())];
    }

    public async Task<bool> Remove(string name, CancellationToken cancellationToken)
    {
        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        var affected = await connection
            .ExecuteAsync(
                """
                DELETE FROM bookmarks
                WHERE name_key = $NameKey
                """,
                new { NameKey = name.ToUpperInvariant() }
            )
            .ConfigureAwait(false);

        return affected > 0;
    }
}

internal sealed record DbBookmarkRow(string Name, string Url, string CreatedAt)
{
    public Bookmark ToBookmark() =>
        new(Name, Url, DateTimeOffset.FromIsoString(CreatedAt).ToUniversalTime());
}

using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Reach.Infra.Persistence;

namespace Reach.Module.Toolkit.ResultStore.Sqlite;

public sealed class SqliteResultStore<TResult> : IResultStore<TResult>, IDbInitializable
    where TResult : class
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<SqliteResultStore<TResult>> _logger;
    private readonly IPersistencePayloadSerializer _payloadSerializer;
    private readonly TimeProvider _timeProvider;
    private readonly string _tableName;

    private const string TableColumns =
        "id,status,result_data,error_message,creation_time,completion_time";

    public TimeSpan StalenessThreshold { get; }

    public SqliteResultStore(
        DbConnectionFactory dbConnectionFactory,
        ILogger<SqliteResultStore<TResult>> logger,
        IOptions<SqliteResultStoreOptions<TResult>> options,
        IPersistencePayloadSerializer payloadSerializer,
        TimeProvider timeProvider
    )
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
        _tableName = options.Value.TableName;
        StalenessThreshold = options.Value.StalenessThreshold;
        _payloadSerializer = payloadSerializer;
        _timeProvider = timeProvider;
    }

    public void EnsureCreated()
    {
        _logger.ZLogDebug($"Ensuring {_tableName} schema is created");

        using var connection = _dbConnectionFactory.CreateConnection();

        connection.Execute(
            $"""
            CREATE TABLE IF NOT EXISTS {_tableName}(
                id TEXT PRIMARY KEY,
                status INTEGER NOT NULL,
                result_data TEXT,
                error_message TEXT,
                creation_time TEXT NOT NULL,
                completion_time TEXT
            ) STRICT;
            """
        );
    }

    public async Task Insert(string id, CancellationToken cancellationToken)
    {
        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        try
        {
            await connection
                .ExecuteAsync(
                    $"""
                    INSERT INTO {_tableName}(id, status, result_data, error_message, creation_time, completion_time)
                    VALUES ($Id, $Status, NULL, NULL, $CreationTime, NULL)
                    """,
                    new
                    {
                        Id = id,
                        Status = ResultStoreStatus.Ongoing,
                        CreationTime = _timeProvider.GetLocalNow().ToIsoString(),
                    }
                )
                .ConfigureAwait(false);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new ResultAlreadyExistsException(id);
        }
    }

    public async Task<ResultStoreEntry<TResult>?> GetValue(
        string id,
        CancellationToken cancellationToken
    )
    {
        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        var result = await connection
            .QuerySingleOrDefaultAsync<DbResultStoreEntry>(
                $"""
                SELECT {TableColumns}
                FROM {_tableName}
                WHERE id = $Id
                LIMIT 1
                """,
                new { Id = id }
            )
            .ConfigureAwait(false);

        return result?.ToEntry(_payloadSerializer.Deserialize<TResult>);
    }

    public async Task<bool> TrySetAsComplete(
        string id,
        TResult result,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(result);

        var data = _payloadSerializer.Serialize(result);

        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        var rows = await connection
            .ExecuteAsync(
                $"""
                UPDATE {_tableName}
                SET status = $Status, result_data = $ResultData, error_message = NULL, completion_time = $CompletionTime
                WHERE id = $Id AND status = $Ongoing
                """,
                new
                {
                    Id = id,
                    Ongoing = ResultStoreStatus.Ongoing,
                    Status = ResultStoreStatus.Complete,
                    ResultData = data,
                    CompletionTime = _timeProvider.GetLocalNow().ToIsoString(),
                }
            )
            .ConfigureAwait(false);

        return rows > 0;
    }

    public async Task<bool> TrySetAsFailed(
        string id,
        string error,
        CancellationToken cancellationToken
    )
    {
        var connection = await _dbConnectionFactory
            .CreateConnection(cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        var rows = await connection
            .ExecuteAsync(
                $"""
                UPDATE {_tableName}
                SET status = $Status, error_message = $ErrorMessage, completion_time = $CompletionTime
                WHERE id = $Id AND status = $Ongoing
                """,
                new
                {
                    Id = id,
                    Ongoing = ResultStoreStatus.Ongoing,
                    Status = ResultStoreStatus.Failed,
                    ErrorMessage = error,
                    CompletionTime = _timeProvider.GetLocalNow().ToIsoString(),
                }
            )
            .ConfigureAwait(false);

        return rows > 0;
    }
}

internal sealed record DbResultStoreEntry(
    string Id,
    ResultStoreStatus Status,
    string? ResultData,
    string? ErrorMessage,
    string CreationTime,
    string? CompletionTime
)
{
    public ResultStoreEntry<TResult> ToEntry<TResult>(Func<string, TResult> deserializer)
        where TResult : class =>
        new()
        {
            Status = Status,
            Result = ResultData is { } resultData ? deserializer(resultData) : null,
            ErrorMessage = ErrorMessage,
            CreationTime = DateTimeOffset.FromIsoString(CreationTime),
        };
}

using Dapper;
using Microsoft.Data.Sqlite;
using Reach.Infra.DurableQueue;
using Reach.Infra.Persistence;
using Reach.Relay;

namespace Reach.Remote.Agent;

internal sealed class CommandResultOutbox : IDbInitializable
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly IDurableQueue<RelayCommand> _commandQueue;
    private readonly ILogger<CommandResultOutbox> _logger;
    private readonly IRelayPayloadSerializer _payloadSerializer;
    private readonly CommandResultOutboxOptions _options;

    public CommandResultOutbox(
        DbConnectionFactory dbConnectionFactory,
        IDurableQueue<RelayCommand> commandQueue,
        ILogger<CommandResultOutbox> logger,
        IRelayPayloadSerializer payloadSerializer,
        IOptions<CommandResultOutboxOptions> options
    )
    {
        _dbConnectionFactory = dbConnectionFactory;
        _commandQueue = commandQueue;
        _logger = logger;
        _payloadSerializer = payloadSerializer;
        _options = options.Value;
    }

    public void EnsureCreated()
    {
        _logger.ZLogDebug($"Ensuring {_options.TableName} schema is created");

        using var connection = _dbConnectionFactory.CreateConnection();

        connection.Execute(
            $"""
            CREATE TABLE IF NOT EXISTS {_options.TableName}(
                command_id TEXT PRIMARY KEY,
                status INTEGER NOT NULL,
                result_data TEXT NOT NULL,
                creation_time TEXT NOT NULL,
                try_count INTEGER NOT NULL,
                last_try_time TEXT,
                next_try_time TEXT,
                posted_time TEXT,
                poison_time TEXT,
                poison_error TEXT
            ) STRICT;

            CREATE INDEX IF NOT EXISTS idx_{_options.TableName}_status_next_try_time ON {_options.TableName}(status, next_try_time);
            """
        );
    }

    public async Task CompleteCommandWithResult(
        RelayCommand command,
        RelayCommandResult result,
        CancellationToken cancellationToken
    )
    {
        if (command.Id != result.CommandId)
        {
            throw new InvalidOperationException(
                $"Command result {nameof(result.CommandId)} does not match command id"
            );
        }

        await using var connection = await _dbConnectionFactory.CreateConnection(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await connection.ExecuteAsync(
                $"""
                INSERT INTO {_options.TableName}(command_id, status, result_data, creation_time, try_count, last_try_time, next_try_time, posted_time, poison_time, poison_error)
                VALUES ($CommandId, $Status, $ResultData, $CreationTime, 0, NULL, NULL, NULL, NULL, NULL)
                """,
                new
                {
                    CommandId = command.Id,
                    Status = CommandResultOutboxStatus.Pending,
                    ResultData = _payloadSerializer.Serialize(result),
                    CreationTime = DateTimeOffset.Now.ToIsoString(),
                },
                transaction: transaction
            );
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            _logger.ZLogInformation($"Result outbox entry already exists for {command.Id}");
        }

        await _commandQueue.Complete(command, connection, transaction, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<CommandResultOutboxItem?> PickPending(CancellationToken cancellationToken)
    {
        await using var connection = await _dbConnectionFactory.CreateConnection(cancellationToken);

        var now = DateTimeOffset.Now;
        var record = await connection.QuerySingleOrDefaultAsync<DbCommandResultOutboxRecord>(
            $"""
            WITH next_record AS (
                SELECT command_id
                FROM {_options.TableName}
                WHERE (
                    status = $PendingStatus
                    AND (next_try_time IS NULL OR next_try_time <= $Now)
                )
                OR (
                    status = $ProcessingStatus
                    AND last_try_time <= $ProcessingExpiredBefore
                )
                ORDER BY creation_time
                LIMIT 1
            )
            UPDATE {_options.TableName}
            SET status = $NextStatus, try_count = try_count + 1, last_try_time = $Now, next_try_time = NULL
            WHERE command_id = (SELECT command_id FROM next_record)
            RETURNING command_id, result_data;
            """,
            new
            {
                PendingStatus = CommandResultOutboxStatus.Pending,
                ProcessingStatus = CommandResultOutboxStatus.Processing,
                NextStatus = CommandResultOutboxStatus.Processing,
                Now = now.ToIsoString(),
                ProcessingExpiredBefore = now.Subtract(_options.ProcessingLease).ToIsoString(),
            }
        );

        if (record is null)
        {
            return null;
        }

        try
        {
            var result = _payloadSerializer.Deserialize<RelayCommandResult>(record.ResultData);

            if (record.CommandId != result.CommandId)
            {
                throw new InvalidOperationException(
                    $"Outbox command id {record.CommandId} does not match result command id {result.CommandId}"
                );
            }

            return new(record.CommandId, result);
        }
        catch (Exception ex)
        {
            await MarkPoisoned(record.CommandId, ex.Message, cancellationToken);

            throw;
        }
    }

    public async Task MarkPosted(string commandId, CancellationToken cancellationToken)
    {
        await using var connection = await _dbConnectionFactory.CreateConnection(cancellationToken);

        await connection.ExecuteAsync(
            $"""
            UPDATE {_options.TableName}
            SET status = $Status, posted_time = $PostedTime, next_try_time = NULL
            WHERE command_id = $CommandId
            """,
            new
            {
                CommandId = commandId,
                Status = CommandResultOutboxStatus.Posted,
                PostedTime = DateTimeOffset.Now.ToIsoString(),
            }
        );
    }

    public async Task MarkPendingForRetry(string commandId, CancellationToken cancellationToken)
    {
        await using var connection = await _dbConnectionFactory.CreateConnection(cancellationToken);

        var record = await connection.QuerySingleAsync<DbOutboxRetryRecord>(
            $"""
            SELECT try_count
            FROM {_options.TableName}
            WHERE command_id = $CommandId
            """,
            new { CommandId = commandId }
        );

        var retryDelay = _options.RetryBaseDelay * Math.Pow(2, Math.Min(record.TryCount - 1, 10));

        if (retryDelay > _options.RetryMaxDelay)
        {
            retryDelay = _options.RetryMaxDelay;
        }

        await connection.ExecuteAsync(
            $"""
            UPDATE {_options.TableName}
            SET status = $Status, next_try_time = $NextTryTime
            WHERE command_id = $CommandId
            """,
            new
            {
                CommandId = commandId,
                Status = CommandResultOutboxStatus.Pending,
                NextTryTime = DateTimeOffset.Now.Add(retryDelay).ToIsoString(),
            }
        );
    }

    private async Task MarkPoisoned(
        string commandId,
        string errorMessage,
        CancellationToken cancellationToken
    )
    {
        await using var connection = await _dbConnectionFactory.CreateConnection(cancellationToken);

        await connection.ExecuteAsync(
            $"""
            UPDATE {_options.TableName}
            SET status = $Status, poison_time = $PoisonTime, poison_error = $PoisonError
            WHERE command_id = $CommandId
            """,
            new
            {
                CommandId = commandId,
                Status = CommandResultOutboxStatus.Poisoned,
                PoisonTime = DateTimeOffset.Now.ToIsoString(),
                PoisonError = errorMessage,
            }
        );
    }
}

internal sealed record CommandResultOutboxItem(string CommandId, RelayCommandResult Result);

internal sealed record CommandResultOutboxOptions
{
    public required string TableName { get; set; }
    public TimeSpan ProcessingLease { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(5);
}

internal sealed record DbCommandResultOutboxRecord(string CommandId, string ResultData);

internal sealed record DbOutboxRetryRecord(int TryCount);

internal enum CommandResultOutboxStatus
{
    Pending = 0,
    Processing = 1,
    Posted = 2,
    Poisoned = 3,
}

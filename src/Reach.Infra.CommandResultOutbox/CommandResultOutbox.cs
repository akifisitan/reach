using Reach.Infra.Persistence;
using Reach.Relay;

namespace Reach.Infra.CommandResultOutbox;

public sealed class CommandResultOutbox : IDbInitializable
{
    private readonly ICommandResultOutboxStore _store;

    public CommandResultOutbox(ICommandResultOutboxStore store)
    {
        _store = store;
    }

    public void EnsureCreated()
    {
        _store.EnsureCreated();
    }

    public Task CompleteCommandWithResult(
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

        return _store.CompleteCommandWithResult(command, result, cancellationToken);
    }

    public Task<CommandResultOutboxItem?> PickPending(CancellationToken cancellationToken)
    {
        return _store.PickPending(cancellationToken);
    }

    public Task MarkPosted(string commandId, CancellationToken cancellationToken)
    {
        return _store.MarkPosted(commandId, cancellationToken);
    }

    public Task MarkPendingForRetry(string commandId, CancellationToken cancellationToken)
    {
        return _store.MarkPendingForRetry(commandId, cancellationToken);
    }
}

public sealed record CommandResultOutboxItem(string CommandId, RelayCommandResult Result);

public sealed record CommandResultOutboxOptions
{
    public TimeSpan ProcessingLease { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(5);
}

public sealed record SqliteCommandResultOutboxOptions
{
    public required string TableName { get; set; }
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

using Reach.Relay;

namespace Reach.Module.Toolkit.ResultStore;

public interface ICommandResultPersister<T>
    where T : class
{
    Task<bool> Store(RelayCommandResult<T> result, CancellationToken cancellationToken);
}

public sealed class CommandResultPersister<T> : ICommandResultPersister<T>
    where T : class
{
    private readonly IResultStore<T> _store;

    public CommandResultPersister(IResultStore<T> store)
    {
        _store = store;
    }

    public Task<bool> Store(RelayCommandResult<T> result, CancellationToken cancellationToken) =>
        result.Outcome switch
        {
            CommandOutcome<T>.Success success => _store.TrySetAsComplete(
                result.CommandId,
                success.Value,
                cancellationToken
            ),
            CommandOutcome<T>.Error error => _store.TrySetAsFailed(
                result.CommandId,
                error.Message,
                cancellationToken
            ),
            _ => throw new InvalidOperationException("Unknown command outcome."),
        };
}

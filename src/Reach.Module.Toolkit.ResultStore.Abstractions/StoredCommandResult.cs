using Microsoft.Extensions.Logging;
using Reach.Relay;
using ZLogger;

namespace Reach.Module.Toolkit.ResultStore;

public static class StoredCommandResultExtensions
{
    public static ModuleFeatureBuilder WithStoredCommandResult<T>(this ModuleFeatureBuilder feature)
        where T : class => feature.WithRelayCommandResultHandler<StoredCommandResultHandler<T>>();

    public static Task<bool> Store<T>(
        this IResultStore<T> store,
        RelayCommandResult<T> result,
        CancellationToken cancellationToken
    )
        where T : class =>
        result.Outcome switch
        {
            CommandOutcome<T>.Success success => store.TrySetAsComplete(
                result.CommandId,
                success.Value,
                cancellationToken
            ),
            CommandOutcome<T>.Error error => store.TrySetAsFailed(
                result.CommandId,
                error.Message,
                cancellationToken
            ),
            _ => throw new InvalidOperationException("Unknown command outcome."),
        };
}

internal sealed class StoredCommandResultHandler<T>
    : RelayCommandResultHandler<RelayCommandResult<T>>
    where T : class
{
    private readonly IResultStore<T> _store;
    private readonly ILogger<StoredCommandResultHandler<T>> _logger;

    public StoredCommandResultHandler(
        IResultStore<T> store,
        ILogger<StoredCommandResultHandler<T>> logger
    )
    {
        _store = store;
        _logger = logger;
    }

    protected override async Task<Unit> Handle(
        RelayCommandResult<T> result,
        CancellationToken cancellationToken
    )
    {
        if (!await _store.Store(result, cancellationToken).ConfigureAwait(false))
        {
            _logger.ZLogWarning($"No pending entry for command {result.CommandId}");
        }

        return new();
    }
}

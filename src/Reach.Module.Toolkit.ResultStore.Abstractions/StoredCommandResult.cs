using Microsoft.Extensions.Logging;
using Reach.Relay;
using ZLogger;

namespace Reach.Module.Toolkit.ResultStore;

public static class StoredCommandResultExtensions
{
    public static ModuleFeatureBuilder WithStoredCommandResult<T>(this ModuleFeatureBuilder feature)
        where T : class => feature.WithRelayCommandResultHandler<StoredCommandResultHandler<T>>();
}

internal sealed class StoredCommandResultHandler<T>
    : RelayCommandResultHandler<RelayCommandResult<T>>
    where T : class
{
    private readonly ICommandResultPersister<T> _persister;
    private readonly ILogger<StoredCommandResultHandler<T>> _logger;

    public StoredCommandResultHandler(
        ICommandResultPersister<T> persister,
        ILogger<StoredCommandResultHandler<T>> logger
    )
    {
        _persister = persister;
        _logger = logger;
    }

    protected override async Task<Unit> Handle(
        RelayCommandResult<T> result,
        CancellationToken cancellationToken
    )
    {
        if (!await _persister.Store(result, cancellationToken).ConfigureAwait(false))
        {
            _logger.ZLogWarning($"No pending entry for command {result.CommandId}");
        }

        return new();
    }
}

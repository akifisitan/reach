using Reach.Module.Toolkit.ResultStore;
using Reach.Relay;

namespace Reach.Module.Example.Echo.Features.Echo;

internal sealed class EchoCommandResultHandler
    : RelayCommandResultHandler<RelayCommandResult<EchoResult>>
{
    private readonly ICommandResultPersister<EchoResult> _persister;
    private readonly ILogger<EchoCommandResultHandler> _logger;

    public EchoCommandResultHandler(
        ICommandResultPersister<EchoResult> persister,
        ILogger<EchoCommandResultHandler> logger
    )
    {
        _persister = persister;
        _logger = logger;
    }

    protected override async Task<Unit> Handle(
        RelayCommandResult<EchoResult> result,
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

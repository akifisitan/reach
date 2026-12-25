using Microsoft.Extensions.Logging;
using Reach.Module.Toolkit.ResultStore;
using Reach.Relay;
using ZLogger;

namespace Reach.Module.SoapSearch.Features.SoapSearchStart;

internal sealed class SoapSearchCommandResultHandler
    : RelayCommandResultHandler<RelayCommandResult<SoapSearchResult>>
{
    private readonly ICommandResultPersister<SoapSearchResult> _persister;
    private readonly ILogger<SoapSearchCommandResultHandler> _logger;

    public SoapSearchCommandResultHandler(
        ICommandResultPersister<SoapSearchResult> persister,
        ILogger<SoapSearchCommandResultHandler> logger
    )
    {
        _persister = persister;
        _logger = logger;
    }

    protected override async Task<Unit> Handle(
        RelayCommandResult<SoapSearchResult> result,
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

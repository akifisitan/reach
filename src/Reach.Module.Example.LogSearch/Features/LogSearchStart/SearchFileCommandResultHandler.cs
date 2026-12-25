using Reach.Module.Toolkit.ResultStore;
using Reach.Relay;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStart;

internal sealed class SearchFileCommandResultHandler
    : RelayCommandResultHandler<RelayCommandResult<SearchFileResult>>
{
    private readonly ICommandResultPersister<SearchFileResult> _persister;
    private readonly ILogger<SearchFileCommandResultHandler> _logger;

    public SearchFileCommandResultHandler(
        ICommandResultPersister<SearchFileResult> persister,
        ILogger<SearchFileCommandResultHandler> logger
    )
    {
        _persister = persister;
        _logger = logger;
    }

    protected override async Task<Unit> Handle(
        RelayCommandResult<SearchFileResult> result,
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

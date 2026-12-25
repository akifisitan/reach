using Reach.Module.Example.LogSearch.Features.LogSearchStart;
using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

internal sealed class LogSearchStatusHandler
    : RpcHandler<LogSearchStatusPayload, LogSearchStatusResult>
{
    private readonly ILogger<LogSearchStatusHandler> _logger;
    private readonly IResultStore<SearchFileCommandResult> _resultStore;
    private readonly TimeProvider _timeProvider;

    public LogSearchStatusHandler(
        ILogger<LogSearchStatusHandler> logger,
        IResultStore<SearchFileCommandResult> resultStore,
        TimeProvider timeProvider
    )
    {
        _logger = logger;
        _resultStore = resultStore;
        _timeProvider = timeProvider;
    }

    protected override async Task<LogSearchStatusResult> Handle(
        LogSearchStatusPayload payload,
        CancellationToken cancellationToken
    )
    {
        var storedValue = await _resultStore
            .GetValue(payload.CorrelationId, cancellationToken)
            .ConfigureAwait(false);

        if (storedValue is null)
        {
            return new LogSearchStatusResult.NotFound();
        }

        if (storedValue.Result is not null)
        {
            return new LogSearchStatusResult.Success(new(storedValue.Result.Content));
        }

        if (storedValue.Status is ResultStoreStatus.Failed)
        {
            return new LogSearchStatusResult.Error(storedValue.ErrorMessage ?? "Search failed");
        }

        if (
            _timeProvider.GetLocalNow() - storedValue.CreationTime
            > _resultStore.StalenessThreshold
        )
        {
            return new LogSearchStatusResult.Expired();
        }

        return new LogSearchStatusResult.Ongoing();
    }
}

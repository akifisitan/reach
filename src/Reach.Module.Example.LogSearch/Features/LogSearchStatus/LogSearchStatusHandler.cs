using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

internal sealed class LogSearchStatusHandler
    : CommandStatusHandler<LogSearchStatusPayload, LogSearchStatusSuccessResult>
{
    private readonly ILogger<LogSearchStatusHandler> _logger;
    private readonly IResultStore<SearchFileResult> _resultStore;
    private readonly TimeProvider _timeProvider;

    public LogSearchStatusHandler(
        ILogger<LogSearchStatusHandler> logger,
        IResultStore<SearchFileResult> resultStore,
        TimeProvider timeProvider
    )
    {
        _logger = logger;
        _resultStore = resultStore;
        _timeProvider = timeProvider;
    }

    protected override async Task<CommandStatus<LogSearchStatusSuccessResult>> Handle(
        LogSearchStatusPayload payload,
        CancellationToken cancellationToken
    )
    {
        var storedValue = await _resultStore
            .GetValue(payload.CorrelationId, cancellationToken)
            .ConfigureAwait(false);

        if (storedValue is null)
        {
            return NotFound();
        }

        if (storedValue.Result is not null)
        {
            return Success(new(storedValue.Result.Content));
        }

        if (storedValue.Status is ResultStoreStatus.Failed)
        {
            return Error(storedValue.ErrorMessage ?? "Search failed");
        }

        if (
            _timeProvider.GetLocalNow() - storedValue.CreationTime
            > _resultStore.StalenessThreshold
        )
        {
            return Expired();
        }

        return Ongoing();
    }
}

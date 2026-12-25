using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.Example.RemoteClock.Features.Clock;

internal sealed class ClockPollHandler : CommandStatusHandler<ClockPollPayload, ClockMeasurement>
{
    private readonly ILogger<ClockPollHandler> _logger;
    private readonly IResultStore<ClockMeasurement> _resultStore;

    public ClockPollHandler(
        ILogger<ClockPollHandler> logger,
        IResultStore<ClockMeasurement> resultStore
    )
    {
        _logger = logger;
        _resultStore = resultStore;
    }

    protected override async Task<CommandStatus<ClockMeasurement>> Handle(
        ClockPollPayload payload,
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
            _logger.ZLogDebug($"[{payload.CorrelationId}] Returning remote clock measurement");
            return Success(storedValue.Result);
        }

        if (storedValue.Status is ResultStoreStatus.Failed)
        {
            return Error(storedValue.ErrorMessage ?? "Remote clock sample failed.");
        }

        return Ongoing();
    }
}

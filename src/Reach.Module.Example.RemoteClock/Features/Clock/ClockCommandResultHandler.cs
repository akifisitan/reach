using Reach.Module.Toolkit.ResultStore;
using Reach.Relay;

namespace Reach.Module.Example.RemoteClock.Features.Clock;

internal sealed class ClockCommandResultHandler
    : RelayCommandResultHandler<RelayCommandResult<RemoteClockResult>>
{
    private readonly IResultStore<ClockMeasurement> _resultStore;
    private readonly IClockCalculator _calculator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ClockCommandResultHandler> _logger;

    public ClockCommandResultHandler(
        IResultStore<ClockMeasurement> resultStore,
        IClockCalculator calculator,
        TimeProvider timeProvider,
        ILogger<ClockCommandResultHandler> logger
    )
    {
        _resultStore = resultStore;
        _calculator = calculator;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task<Unit> Handle(
        RelayCommandResult<RemoteClockResult> result,
        CancellationToken cancellationToken
    )
    {
        var t4 = _timeProvider.GetUtcNow();

        switch (result.Outcome)
        {
            case CommandOutcome<RemoteClockResult>.Success success:
                var entry = await _resultStore
                    .GetValue(result.CommandId, cancellationToken)
                    .ConfigureAwait(false);
                if (entry?.Status != ResultStoreStatus.Ongoing)
                {
                    _logger.ZLogWarning(
                        $"[{result.CommandId}] Ignoring clock result with no pending send timestamp (possible duplicate delivery)"
                    );
                    return new();
                }

                var measurement = _calculator.Calculate(
                    entry.CreationTime.ToUniversalTime(),
                    success.Value.RemoteReceiveUtc,
                    success.Value.RemoteResponseUtc,
                    t4
                );

                var completed = await _resultStore
                    .TrySetAsComplete(result.CommandId, measurement, cancellationToken)
                    .ConfigureAwait(false);

                if (!completed)
                {
                    _logger.ZLogWarning(
                        $"[{result.CommandId}] Ignoring duplicate or already-finalized clock result"
                    );
                }

                return new();

            case CommandOutcome<RemoteClockResult>.Error error:
                var failed = await _resultStore
                    .TrySetAsFailed(result.CommandId, error.Message, cancellationToken)
                    .ConfigureAwait(false);

                if (!failed)
                {
                    _logger.ZLogWarning(
                        $"[{result.CommandId}] Ignoring duplicate or unknown clock error outcome"
                    );
                }

                return new();

            default:
                throw new InvalidOperationException(
                    $"Unknown command outcome '{result.Outcome.GetType()}'."
                );
        }
    }
}

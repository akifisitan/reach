using Reach.Relay;

namespace Reach.Module.Example.RemoteClock.Features.Clock;

internal sealed class ClockCommandHandler : RelayCommandHandler<ClockCommand, RemoteClockResult>
{
    private readonly ILogger<ClockCommandHandler> _logger;
    private readonly TimeProvider _timeProvider;

    public ClockCommandHandler(ILogger<ClockCommandHandler> logger, TimeProvider timeProvider)
    {
        _logger = logger;
        _timeProvider = timeProvider;
    }

    protected override Task<CommandOutcome<RemoteClockResult>> Execute(
        ClockCommand command,
        CancellationToken cancellationToken
    )
    {
        var t2 = _timeProvider.GetUtcNow();
        _logger.ZLogInformation($"[{command.Id}] Captured remote receive timestamp {t2:O}");
        var t3 = _timeProvider.GetUtcNow();

        return Task.FromResult(Success(new RemoteClockResult(t2, t3)));
    }
}

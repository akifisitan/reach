using Reach.Plugin.Abstractions;

namespace Reach.Plugin.Example.Features.Ping;

internal sealed class PingCommandResultHandler : RelayCommandResultHandler<PingCommandResult>
{
    private readonly ILogger<PingCommandResultHandler> _logger;
    private readonly PingResultStore _pingResultStore;

    public PingCommandResultHandler(
        ILogger<PingCommandResultHandler> logger,
        PingResultStore pingResultStore
    )
    {
        _logger = logger;
        _pingResultStore = pingResultStore;
    }

    protected override Task<Unit> Handle(
        PingCommandResult result,
        CancellationToken cancellationToken
    )
    {
        if (!_pingResultStore.TrySetAsComplete(result))
        {
            _logger.ZLogError($"What happened to the existing value?");

            return Task.FromResult(new Unit());
        }

        _logger.ZLogInformation($"Received value from remote successfully. Result: {result}");

        return Task.FromResult(new Unit());
    }
}

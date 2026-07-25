using Reach.Plugin.Abstractions;

namespace Reach.Plugin.Example.Features.Ping;

internal sealed class PingCommandResultHandler : RelayCommandResultHandler<PingCommandResult>
{
    private readonly ILogger<PingCommandResultHandler> _logger;

    public PingCommandResultHandler(ILogger<PingCommandResultHandler> logger)
    {
        _logger = logger;
    }

    protected override Task<Unit> Handle(
        PingCommandResult result,
        CancellationToken cancellationToken
    )
    {
        _logger.ZLogInformation($"Received value from remote successfully. Result: {result}");

        return Task.FromResult(new Unit());
    }
}

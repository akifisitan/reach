using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.Example.RemoteClock.Features.Clock;

internal sealed class ClockRpcHandler : RemoteCommandRpcHandler<ClockStartPayload, ClockCommand>
{
    private readonly ILogger<ClockRpcHandler> _logger;
    private readonly IResultStore<ClockMeasurement> _resultStore;

    public ClockRpcHandler(
        ILogger<ClockRpcHandler> logger,
        IResultStore<ClockMeasurement> resultStore
    )
    {
        _logger = logger;
        _resultStore = resultStore;
    }

    protected override async Task<ClockCommand> PrepareCommand(
        ClockStartPayload payload,
        CancellationToken cancellationToken
    )
    {
        var id = Guid.CreateVersion7().ToString("N");

        _logger.ZLogInformation($"[{id}] Preparing remote clock sample");

        await _resultStore.Insert(id, cancellationToken).ConfigureAwait(false);

        return new ClockCommand(id);
    }

    protected override Task HandleSubmissionFailure(
        ClockCommand command,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        return _resultStore.TrySetAsFailed(command.Id, exception.Message, cancellationToken);
    }
}

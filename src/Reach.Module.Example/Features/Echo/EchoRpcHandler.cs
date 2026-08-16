using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.Example.Features.Echo;

internal sealed class EchoRpcHandler : RemoteCommandRpcHandler<EchoPayload>
{
    private readonly ILogger<EchoRpcHandler> _logger;
    private readonly IResultStore<EchoCommandResult> _resultStore;

    public EchoRpcHandler(
        ILogger<EchoRpcHandler> logger,
        IResultStore<EchoCommandResult> resultStore
    )
    {
        _logger = logger;
        _resultStore = resultStore;
    }

    protected override async Task<RemoteCommandRequest> Handle(
        EchoPayload payload,
        CancellationToken cancellationToken
    )
    {
        var id = Guid.CreateVersion7().ToString("N");

        var command = new EchoCommand(id, payload.Message);

        _logger.ZLogInformation($"[{id}] Preparing {command} for remote submission");

        await _resultStore.Insert(id, cancellationToken);

        return new RemoteCommandRequest(command);
    }
}

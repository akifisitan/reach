using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.LogSearch.Features.LogSearchStart;

internal sealed class LogSearchStartHandler : RemoteCommandRpcHandler<LogSearchStartPayload>
{
    private readonly ILogger<LogSearchStartHandler> _logger;
    private readonly IResultStore<SearchFileCommandResult> _resultStore;

    public LogSearchStartHandler(
        ILogger<LogSearchStartHandler> logger,
        IResultStore<SearchFileCommandResult> resultStore
    )
    {
        _logger = logger;
        _resultStore = resultStore;
    }

    protected override async Task<RemoteCommandRequest> Handle(
        LogSearchStartPayload payload,
        CancellationToken cancellationToken
    )
    {
        var id = Guid.CreateVersion7().ToString("N");

        var command = new SearchFileCommand(
            id,
            payload.Query,
            payload.ServerName,
            payload.StartTime,
            payload.EndTime
        );

        _logger.ZLogInformation($"[{command.Id}] Preparing {command} for remote submission");

        await _resultStore.Insert(id, cancellationToken);

        return new RemoteCommandRequest(command);
    }
}

namespace Reach.Module.Example.SystemInfo.Features.SystemInfo;

internal sealed class SystemInfoRpcHandler : RpcHandler<SystemInfoPayload, SystemInfoResult>
{
    private readonly ILogger<SystemInfoRpcHandler> _logger;
    private readonly ISystemInfoProvider _provider;

    public SystemInfoRpcHandler(ILogger<SystemInfoRpcHandler> logger, ISystemInfoProvider provider)
    {
        _logger = logger;
        _provider = provider;
    }

    protected override Task<SystemInfoResult> Handle(
        SystemInfoPayload payload,
        CancellationToken cancellationToken
    )
    {
        _logger.ZLogDebug($"Collecting local server system information");

        return Task.FromResult(_provider.GetSystemInfo());
    }
}

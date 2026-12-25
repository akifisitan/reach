namespace Reach.Module.Example.SystemInfo.Features.SystemInfo;

internal sealed record SystemInfoCliCommandPayload : CliCommandPayload;

internal sealed record SystemInfoCliCommandResult(int StatusCode) : CliCommandResult(StatusCode);

internal sealed record SystemInfoPayload : RpcPayload;

internal sealed record SystemInfoResult(
    string MachineName,
    string OsDescription,
    string Architecture,
    string DotNetVersion,
    int ProcessorCount,
    TimeSpan ServerUptime
) : RpcResult;

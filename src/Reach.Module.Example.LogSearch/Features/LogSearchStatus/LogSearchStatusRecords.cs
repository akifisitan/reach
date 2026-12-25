namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

internal sealed record LogSearchStatusCliCommandPayload(string CorrelationId) : CliCommandPayload;

internal sealed record LogSearchStatusCliCommandResult(int StatusCode)
    : CliCommandResult(StatusCode);

internal sealed record LogSearchStatusPayload(string CorrelationId) : RpcPayload;

internal sealed record LogSearchStatusSuccessResult(string Content);

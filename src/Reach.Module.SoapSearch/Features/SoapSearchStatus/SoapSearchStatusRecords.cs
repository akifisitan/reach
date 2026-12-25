namespace Reach.Module.SoapSearch.Features.SoapSearchStatus;

internal sealed record SoapSearchStatusCliPayload(string CorrelationId) : CliCommandPayload;

internal sealed record SoapSearchStatusCliResult(int StatusCode) : CliCommandResult(StatusCode);

internal sealed record SoapSearchStatusPayload(string CorrelationId) : RpcPayload;

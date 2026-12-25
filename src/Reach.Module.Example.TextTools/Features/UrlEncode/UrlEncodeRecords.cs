namespace Reach.Module.Example.TextTools.Features.UrlEncode;

internal sealed record UrlEncodeCliCommandPayload(string? Input) : CliCommandPayload;

internal sealed record UrlEncodeCliCommandResult(int StatusCode) : CliCommandResult(StatusCode);

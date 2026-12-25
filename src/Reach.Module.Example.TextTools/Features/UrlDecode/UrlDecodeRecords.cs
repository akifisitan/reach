namespace Reach.Module.Example.TextTools.Features.UrlDecode;

internal sealed record UrlDecodeCliCommandPayload(string? Input) : CliCommandPayload;

internal sealed record UrlDecodeCliCommandResult(int StatusCode) : CliCommandResult(StatusCode);

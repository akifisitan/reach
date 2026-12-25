namespace Reach.Module.Example.TextTools.Features.JsonFormat;

internal sealed record JsonFormatCliCommandPayload(string? Input) : CliCommandPayload;

internal sealed record JsonFormatCliCommandResult(int StatusCode) : CliCommandResult(StatusCode);

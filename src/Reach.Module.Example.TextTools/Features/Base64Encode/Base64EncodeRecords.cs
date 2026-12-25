namespace Reach.Module.Example.TextTools.Features.Base64Encode;

internal sealed record Base64EncodeCliCommandPayload(string? Input) : CliCommandPayload;

internal sealed record Base64EncodeCliCommandResult(int StatusCode) : CliCommandResult(StatusCode);

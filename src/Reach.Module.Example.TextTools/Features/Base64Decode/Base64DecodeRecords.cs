namespace Reach.Module.Example.TextTools.Features.Base64Decode;

internal sealed record Base64DecodeCliCommandPayload(string? Input) : CliCommandPayload;

internal sealed record Base64DecodeCliCommandResult(int StatusCode) : CliCommandResult(StatusCode);

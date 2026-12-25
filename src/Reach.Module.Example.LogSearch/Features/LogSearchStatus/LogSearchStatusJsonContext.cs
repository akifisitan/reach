namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

[JsonSerializable(typeof(LogSearchStatusPayload))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>.NotFound))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>.Ongoing))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>.Success))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>.Expired))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>.Error))]
internal sealed partial class LogSearchStatusJsonContext : JsonSerializerContext;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

[JsonSerializable(typeof(LogSearchStatusPayload))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>.NotFound))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>.Ongoing))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>.Success))]
[JsonSerializable(typeof(CommandStatus<LogSearchStatusSuccessResult>.Error))]
[JsonSerializable(typeof(LogSearchResultsPayload))]
[JsonSerializable(typeof(CommandStatus<LogSearchResultsSuccessResult>))]
[JsonSerializable(typeof(CommandStatus<LogSearchResultsSuccessResult>.NotFound))]
[JsonSerializable(typeof(CommandStatus<LogSearchResultsSuccessResult>.Ongoing))]
[JsonSerializable(typeof(CommandStatus<LogSearchResultsSuccessResult>.Success))]
[JsonSerializable(typeof(CommandStatus<LogSearchResultsSuccessResult>.Error))]
internal sealed partial class LogSearchStatusJsonContext : JsonSerializerContext;

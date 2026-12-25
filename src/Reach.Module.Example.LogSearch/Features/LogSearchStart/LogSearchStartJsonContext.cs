using Reach.Relay;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStart;

[JsonSerializable(typeof(LogSearchStartPayload))]
[JsonSerializable(typeof(SearchFileCommand))]
[JsonSerializable(typeof(RelayCommandResult<SearchFileResult>))]
[JsonSerializable(typeof(CommandOutcome<SearchFileResult>.Success))]
[JsonSerializable(typeof(CommandOutcome<SearchFileResult>.Error))]
internal sealed partial class LogSearchStartJsonContext : JsonSerializerContext;

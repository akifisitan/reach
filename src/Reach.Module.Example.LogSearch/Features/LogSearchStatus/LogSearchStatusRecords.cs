namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

internal sealed record LogSearchStatusCliCommandPayload(string CorrelationId, bool ShowResults)
    : CliCommandPayload;

internal sealed record LogSearchStatusCliCommandResult(int StatusCode)
    : CliCommandResult(StatusCode);

internal sealed record LogSearchStatusPayload(string CorrelationId) : RpcPayload;

internal sealed record LogSearchStatusSuccessResult(int TotalLines, int TotalMatches);

internal sealed record LogSearchResultsPayload(string CorrelationId) : RpcPayload;

internal sealed record LogSearchResultsSuccessResult(int TotalMatches, SearchMatch[] Matches);

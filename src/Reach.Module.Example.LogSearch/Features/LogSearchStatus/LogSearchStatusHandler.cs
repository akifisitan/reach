using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

internal sealed class LogSearchStatusHandler
    : CommandStatusHandler<LogSearchStatusPayload, LogSearchStatusSuccessResult>
{
    private readonly SearchResults _results;

    public LogSearchStatusHandler(SearchResults results)
    {
        _results = results;
    }

    protected override Task<CommandStatus<LogSearchStatusSuccessResult>> Handle(
        LogSearchStatusPayload payload,
        CancellationToken cancellationToken
    ) =>
        _results.Read<LogSearchStatusSuccessResult>(
            payload.CorrelationId,
            x => new(x.TotalLines, x.TotalMatches),
            cancellationToken
        );
}

internal sealed class LogSearchResultsHandler
    : CommandStatusHandler<LogSearchResultsPayload, LogSearchResultsSuccessResult>
{
    private readonly SearchResults _results;

    public LogSearchResultsHandler(SearchResults results)
    {
        _results = results;
    }

    protected override Task<CommandStatus<LogSearchResultsSuccessResult>> Handle(
        LogSearchResultsPayload payload,
        CancellationToken cancellationToken
    ) =>
        _results.Read<LogSearchResultsSuccessResult>(
            payload.CorrelationId,
            x => new(x.TotalMatches, x.Matches),
            cancellationToken
        );
}

internal sealed class SearchResults
{
    private readonly IResultStore<SearchFileResult> _store;

    public SearchResults(IResultStore<SearchFileResult> store)
    {
        _store = store;
    }

    public async Task<CommandStatus<T>> Read<T>(
        string id,
        Func<SearchFileResult, T> project,
        CancellationToken cancellationToken
    )
    {
        var entry = await _store.GetValue(id, cancellationToken).ConfigureAwait(false);
        if (entry is null)
        {
            return new CommandStatus<T>.NotFound();
        }
        if (entry.Result is { } result)
        {
            return new CommandStatus<T>.Success(project(result));
        }
        if (entry.Status == ResultStoreStatus.Failed)
        {
            return new CommandStatus<T>.Error(entry.ErrorMessage ?? "Search failed");
        }
        return new CommandStatus<T>.Ongoing();
    }
}

using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.SoapSearch.Features.SoapSearchStatus;

internal sealed class SoapSearchStatusHandler
    : CommandStatusHandler<SoapSearchStatusPayload, SoapSearchResult>
{
    private readonly IResultStore<SoapSearchResult> _resultStore;

    public SoapSearchStatusHandler(IResultStore<SoapSearchResult> resultStore)
    {
        _resultStore = resultStore;
    }

    protected override async Task<CommandStatus<SoapSearchResult>> Handle(
        SoapSearchStatusPayload payload,
        CancellationToken cancellationToken
    )
    {
        var value = await _resultStore
            .GetValue(payload.CorrelationId, cancellationToken)
            .ConfigureAwait(false);
        if (value is null)
        {
            return NotFound();
        }

        if (value.Result is not null)
        {
            return Success(value.Result);
        }

        if (value.Status == ResultStoreStatus.Failed)
        {
            return Error(value.ErrorMessage ?? "Search failed");
        }

        return Ongoing();
    }
}

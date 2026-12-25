using Reach.Module.SoapSearch.Features.SoapSearchStart;
using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.SoapSearch.Features.SoapSearchStatus;

internal sealed class SoapSearchStatusHandler
    : RpcHandler<SoapSearchStatusPayload, SoapSearchStatusResult>
{
    private readonly IResultStore<SoapSearchCommandResult> _resultStore;
    private readonly TimeProvider _timeProvider;

    public SoapSearchStatusHandler(
        IResultStore<SoapSearchCommandResult> resultStore,
        TimeProvider timeProvider
    )
    {
        _resultStore = resultStore;
        _timeProvider = timeProvider;
    }

    protected override async Task<SoapSearchStatusResult> Handle(
        SoapSearchStatusPayload payload,
        CancellationToken cancellationToken
    )
    {
        var value = await _resultStore
            .GetValue(payload.CorrelationId, cancellationToken)
            .ConfigureAwait(false);
        if (value is null)
        {
            return new SoapSearchStatusResult.NotFound();
        }

        if (value.Result?.Outcome is SoapSearchCommandOutcome.Success success)
        {
            return new SoapSearchStatusResult.Success(success.Value);
        }

        if (value.Status == ResultStoreStatus.Failed)
        {
            return new SoapSearchStatusResult.Error(value.ErrorMessage ?? "Search failed");
        }

        return _timeProvider.GetLocalNow() - value.CreationTime > _resultStore.StalenessThreshold
            ? new SoapSearchStatusResult.Expired()
            : new SoapSearchStatusResult.Ongoing();
    }
}

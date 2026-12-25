using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.SoapSearch.Features.SoapSearchStart;

internal sealed class SoapSearchCommandResultHandler
    : RelayCommandResultHandler<SoapSearchCommandResult>
{
    private readonly IResultStore<SoapSearchCommandResult> _resultStore;

    public SoapSearchCommandResultHandler(IResultStore<SoapSearchCommandResult> resultStore)
    {
        _resultStore = resultStore;
    }

    protected override async Task<Unit> Handle(
        SoapSearchCommandResult result,
        CancellationToken cancellationToken
    )
    {
        switch (result.Outcome)
        {
            case SoapSearchCommandOutcome.Success:
                await _resultStore
                    .TrySetAsComplete(result, cancellationToken)
                    .ConfigureAwait(false);
                break;
            case SoapSearchCommandOutcome.Error error:
                await _resultStore
                    .TrySetAsFailed(result.CommandId, error.Message, cancellationToken)
                    .ConfigureAwait(false);
                break;
        }

        return new();
    }
}

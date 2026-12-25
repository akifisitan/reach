using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.Example.Echo.Features.Echo;

internal sealed class EchoPollHandler : CommandStatusHandler<EchoPollPayload, EchoResult>
{
    private readonly ILogger<EchoPollHandler> _logger;
    private readonly IResultStore<EchoResult> _resultStore;

    public EchoPollHandler(ILogger<EchoPollHandler> logger, IResultStore<EchoResult> resultStore)
    {
        _logger = logger;
        _resultStore = resultStore;
    }

    protected override async Task<CommandStatus<EchoResult>> Handle(
        EchoPollPayload payload,
        CancellationToken cancellationToken
    )
    {
        var storedValue = await _resultStore
            .GetValue(payload.CorrelationId, cancellationToken)
            .ConfigureAwait(false);

        if (storedValue is null)
        {
            return NotFound();
        }

        if (storedValue.Result is not null)
        {
            _logger.ZLogInformation($"[{payload.CorrelationId}] Returning received echo");

            return Success(storedValue.Result);
        }

        if (storedValue.Status is ResultStoreStatus.Failed)
        {
            return Error(storedValue.ErrorMessage ?? "Echo failed");
        }

        return Ongoing();
    }
}

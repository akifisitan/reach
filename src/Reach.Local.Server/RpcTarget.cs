using Polly;
using Polly.Registry;
using Reach.Hosting;
using Reach.Module;
using Reach.Relay;

namespace Reach.Local.Server;

internal sealed class RpcTarget
{
    private readonly IHandlerDispatcher<RpcPayload, RpcResult> _handler;
    private readonly IRpcPayloadSerializer _payloadSerializer;
    private readonly ResiliencePipeline _chaosPipeline;
    private readonly ILogger<RpcTarget> _logger;
    private readonly ILocalRelay _relay;

    public RpcTarget(
        IHandlerDispatcher<RpcPayload, RpcResult> handler,
        IRpcPayloadSerializer payloadSerializer,
        ResiliencePipelineProvider<string> resiliencePipelineProvider,
        ILogger<RpcTarget> logger,
        ILocalRelay relay
    )
    {
        _handler = handler;
        _payloadSerializer = payloadSerializer;
        _chaosPipeline = resiliencePipelineProvider.GetPipeline(ChaosPolicyNames.RpcTransport);
        _logger = logger;
        _relay = relay;
    }

    public async Task<string> Invoke(string payload, CancellationToken cancellationToken)
    {
        var value = _payloadSerializer.Deserialize<RpcPayload>(payload);

        var result = await _chaosPipeline.ExecuteAsync(
            async ct => await _handler.Handle(value, ct),
            cancellationToken
        );

        if (result is not IRemoteInvocable invocable)
        {
            return _payloadSerializer.Serialize(result);
        }

        RpcResult rpcResult;

        try
        {
            var postResult = await _chaosPipeline.ExecuteAsync(
                async ct => await _relay.PostToRemote(invocable.Command, cancellationToken),
                cancellationToken
            );

            rpcResult = invocable.SuccessFactory(postResult);
        }
        catch (Exception ex)
        {
            rpcResult = invocable.ErrorFactory(ex);
        }

        return _payloadSerializer.Serialize(rpcResult);
    }

    public bool HealthCheck() => true;
}

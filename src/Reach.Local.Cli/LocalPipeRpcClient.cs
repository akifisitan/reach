using System.IO.Pipes;
using Reach.Local.Contracts;
using Reach.Module;
using StreamJsonRpc;

namespace Reach.Local.Cli;

internal sealed class LocalPipeRpcClient : IRpcClient
{
    private readonly ILogger<LocalPipeRpcClient> _logger;
    private readonly IRpcPayloadSerializer _payloadSerializer;
    private readonly ILocalRpcEndpoint _endpoint;

    public LocalPipeRpcClient(
        ILogger<LocalPipeRpcClient> logger,
        IRpcPayloadSerializer payloadSerializer,
        ILocalRpcEndpoint endpoint
    )
    {
        _logger = logger;
        _payloadSerializer = payloadSerializer;
        _endpoint = endpoint;
    }

    public async Task<TOut> Invoke<TIn, TOut>(TIn payload, CancellationToken cancellationToken)
        where TIn : RpcPayload
        where TOut : RpcResult
    {
        var connection = await CreateConnection(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        var serializedPayload = _payloadSerializer.Serialize((RpcPayload)payload);

        var result = await connection
            .Rpc.InvokeWithCancellationAsync<string>(
                LocalRpcShared.MainMethodName,
                [serializedPayload],
                cancellationToken
            )
            .ConfigureAwait(false);

        return (TOut)_payloadSerializer.Deserialize<RpcResult>(result);
    }

    public async Task<bool> CheckConnection(CancellationToken cancellationToken)
    {
        var connection = await CreateConnection(
                connectionTimeoutMs: 100,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        await using var connectionScope = connection.ConfigureAwait(false);

        var result = await connection
            .Rpc.InvokeWithCancellationAsync<bool>(
                LocalRpcShared.HealthCheckMethodName,
                [],
                cancellationToken
            )
            .ConfigureAwait(false);

        return result;
    }

    private async Task<RpcConnection> CreateConnection(
        int connectionTimeoutMs = 1000 * 2,
        CancellationToken cancellationToken = default
    )
    {
        _logger.ZLogInformation($"Attempting to connect to {_endpoint.PipeName}");

        var pipe = new NamedPipeClientStream(
            ".",
            _endpoint.PipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous
        );

        await pipe.ConnectAsync(connectionTimeoutMs, cancellationToken).ConfigureAwait(false);

        _logger.ZLogInformation($"Connected to {_endpoint.PipeName}");

        var rpc = new JsonRpc(
            new LengthHeaderMessageHandler(pipe, pipe, LocalRpcShared.CreateFormatter())
        );

        rpc.StartListening();

        _logger.ZLogInformation($"Started listening to rpc");

        return new(rpc, pipe);
    }

    private sealed class RpcConnection : IAsyncDisposable
    {
        public JsonRpc Rpc { get; }
        private readonly NamedPipeClientStream _stream;

        public RpcConnection(JsonRpc jsonRpc, NamedPipeClientStream stream)
        {
            Rpc = jsonRpc;
            _stream = stream;
        }

        public async ValueTask DisposeAsync()
        {
            await _stream.DisposeAsync().ConfigureAwait(false);
            Rpc.Dispose();
        }
    }
}

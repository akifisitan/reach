using Reach.Plugin.Abstractions;

namespace Reach.Plugin.Example.Features.Ping;

internal sealed class PingCliCommandHandler
    : CliCommandHandler<PingCliCommandPayload, PingCliCommandResult>
{
    private readonly ILogger<PingCliCommandHandler> _logger;
    private readonly IRpcClient _rpcClient;

    public PingCliCommandHandler(ILogger<PingCliCommandHandler> logger, IRpcClient rpcClient)
    {
        _logger = logger;
        _rpcClient = rpcClient;
    }

    protected override async Task<PingCliCommandResult> Handle(
        PingCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var pingPayload = new PingPayload(Guid.NewGuid().ToString("N"), payload.Message);

            var result = await _rpcClient.Invoke<PingPayload, PingResult>(
                pingPayload,
                cancellationToken
            );

            switch (result)
            {
                case PingResult.Success success:
                {
                    Console.WriteLine($"Ping sent. Can poll with {success.CorrelationId}");

                    return new(0);
                }
                case PingResult.Error err:
                {
                    Console.WriteLine(err.Message);

                    return new(1);
                }
                default:
                    throw new NotSupportedException();
            }
        }
        catch (OperationCanceledException)
        {
            return new(1);
        }
        catch (Exception ex)
        {
            _logger.ZLogError(ex, $"An error occurred");

            return new(1);
        }
    }
}

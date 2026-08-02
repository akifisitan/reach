using Polly;
using Polly.Registry;
using Reach.Hosting;
using Reach.Infra.DurableQueue;
using Reach.Relay;

namespace Reach.Remote.Agent;

internal sealed class CommandResultPoster
{
    private readonly ILogger<CommandResultPoster> _logger;
    private readonly IDurableQueue<RelayCommand> _commandQueue;
    private readonly IRemoteRelay _relay;
    private readonly IRelayPayloadSerializer _payloadSerializer;
    private readonly ResiliencePipeline _retryPipeline;

    public CommandResultPoster(
        ILogger<CommandResultPoster> logger,
        IDurableQueue<RelayCommand> commandQueue,
        IRemoteRelay relay,
        IRelayPayloadSerializer payloadSerializer,
        ResiliencePipelineProvider<string> resiliencePipelineProvider
    )
    {
        _logger = logger;
        _commandQueue = commandQueue;
        _relay = relay;
        _payloadSerializer = payloadSerializer;
        _retryPipeline = resiliencePipelineProvider.GetPipeline(Constants.DefaultRetryPolicy);
    }

    public async Task Start(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();

            UnpostedResult? unposted;

            try
            {
                unposted = await _commandQueue.PickUnposted(cancellationToken);

                if (unposted is null)
                {
                    await Task.Delay(Random.Shared.Next(1500, 1700), cancellationToken);

                    continue;
                }
            }
            catch (Exception ex)
            {
                _logger.ZLogError(ex, $"An error occurred while picking an unposted result");

                await Task.Delay(Random.Shared.Next(2050, 2200), cancellationToken);

                continue;
            }

            try
            {
                var result = _payloadSerializer.Deserialize<RelayCommandResult>(
                    unposted.ResultData
                );

                await _relay.PostToLocal(result, cancellationToken);
            }
            catch (Exception ex)
            {
                // TODO: maybe add backoff since a failed one can block others?
                // Posting failures are retried forever: the result stays unposted and the
                // local side dedups reposts via AlreadyQueuedException
                _logger.ZLogError(
                    ex,
                    $"An error occurred while posting result {unposted.Id} to local, will retry"
                );

                await Task.Delay(Random.Shared.Next(2000, 2200), cancellationToken);

                continue;
            }

            try
            {
                await _retryPipeline.ExecuteAsync(
                    async ct =>
                    {
                        await _commandQueue.MarkPosted(unposted.Id, ct);
                    },
                    cancellationToken
                );
            }
            catch (Exception ex)
            {
                _logger.ZLogError(ex, $"An error occurred while marking result as posted");
            }
        }
    }
}

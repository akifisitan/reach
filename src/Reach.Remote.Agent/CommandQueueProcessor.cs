using Polly;
using Polly.Registry;
using Reach.Hosting;
using Reach.Infra.DurableQueue;
using Reach.Module;
using Reach.Relay;

namespace Reach.Remote.Agent;

internal sealed class CommandQueueProcessor
{
    private readonly ILogger<CommandQueueProcessor> _logger;
    private readonly IDurableQueue<RelayCommand> _commandQueue;
    private readonly IHandlerDispatcher<RelayCommand, RelayCommandResult> _handler;
    private readonly IRelayPayloadSerializer _payloadSerializer;
    private readonly ResiliencePipeline _retryPipeline;

    public CommandQueueProcessor(
        ILogger<CommandQueueProcessor> logger,
        IDurableQueue<RelayCommand> commandQueue,
        IHandlerDispatcher<RelayCommand, RelayCommandResult> handler,
        IRelayPayloadSerializer payloadSerializer,
        ResiliencePipelineProvider<string> resiliencePipelineProvider
    )
    {
        _logger = logger;
        _commandQueue = commandQueue;
        _handler = handler;
        _payloadSerializer = payloadSerializer;
        _retryPipeline = resiliencePipelineProvider.GetPipeline(Constants.DefaultRetryPolicy);
    }

    public async Task Start(bool isForRetry, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();

            RelayCommand? value;

            try
            {
                value = isForRetry
                    ? await _commandQueue.PickForRetry(cancellationToken)
                    : await _commandQueue.Pick(cancellationToken);

                if (value is null)
                {
                    await Task.Delay(Random.Shared.Next(1500, 1700), cancellationToken);

                    continue;
                }
            }
            catch (Exception ex)
            {
                _logger.ZLogError(ex, $"An error occurred while picking from the queue");

                await Task.Delay(Random.Shared.Next(2050, 2200), cancellationToken);

                continue;
            }

            string? resultData = null;

            try
            {
                // Handle is a costly operation, so the result is stored with the queue entry
                // and posted to local by a separate workflow (see CommandResultPoster). This
                // way a posting failure never causes the command to be handled again
                var commandResult = await _handler.Handle(value, cancellationToken);

                resultData = _payloadSerializer.Serialize(commandResult);
            }
            catch (Exception ex)
            {
                _logger.ZLogError(ex, $"An error occurred while handling");
            }

            try
            {
                await _retryPipeline.ExecuteAsync(
                    async ct =>
                    {
                        if (resultData is not null)
                        {
                            await _commandQueue.Complete(value, resultData, ct);
                        }
                        else
                        {
                            await _commandQueue.Fail(value, ct);
                        }
                    },
                    cancellationToken
                );
            }
            catch (Exception ex)
            {
                _logger.ZLogError(ex, $"An error occurred while updating value");
            }
        }
    }
}

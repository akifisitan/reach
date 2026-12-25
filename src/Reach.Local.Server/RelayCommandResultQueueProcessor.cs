using Polly;
using Polly.Registry;
using Reach.Hosting;
using Reach.Infra.DurableQueue;
using Reach.Module;
using Reach.Relay;

namespace Reach.Local.Server;

internal sealed class RelayCommandResultQueueProcessor
{
    private readonly ILogger<RelayCommandResultQueueProcessor> _logger;
    private readonly IDurableQueue<RelayCommandResult> _queue;
    private readonly IHandlerDispatcher<RelayCommandResult, Unit> _handlerDispatcher;
    private readonly ResiliencePipeline _retryPipeline;
    private readonly ResiliencePipeline _chaosPipeline;
    private readonly WorkerPollingOptions _polling;

    public RelayCommandResultQueueProcessor(
        ILogger<RelayCommandResultQueueProcessor> logger,
        IDurableQueue<RelayCommandResult> queue,
        IHandlerDispatcher<RelayCommandResult, Unit> handlerDispatcher,
        ResiliencePipelineProvider<string> resiliencePipelineProvider,
        IOptions<WorkerPollingOptions> polling
    )
    {
        _logger = logger;
        _polling = polling.Value;
        _queue = queue;
        _handlerDispatcher = handlerDispatcher;
        _retryPipeline = resiliencePipelineProvider.GetPipeline(RetryPolicyNames.Default);
        _chaosPipeline = resiliencePipelineProvider.GetPipeline(ChaosPolicyNames.RelayResult);
    }

    public async Task Start(bool isForRetry, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var value = await PickFromQueue(isForRetry, cancellationToken).ConfigureAwait(false);

            if (value is null)
            {
                continue;
            }

            var isSuccess = await Process(value, cancellationToken).ConfigureAwait(false);

            await UpdateResult(isSuccess, value, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<RelayCommandResult?> PickFromQueue(
        bool isForRetry,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var value = isForRetry
                ? await _queue.PickForRetry(cancellationToken).ConfigureAwait(false)
                : await _queue.Pick(cancellationToken).ConfigureAwait(false);

            if (value is null)
            {
                await Task.Delay(_polling.IdleDelay(), cancellationToken).ConfigureAwait(false);

                return null;
            }

            _logger.ZLogDebug($"Picked result {value.CommandId} from the queue");

            return value;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.ZLogError(
                $"An error occurred while picking from the queue ({ex.GetType().Name})"
            );

            await Task.Delay(_polling.ErrorDelay(), cancellationToken).ConfigureAwait(false);

            return null;
        }
    }

    private async Task<bool> Process(RelayCommandResult value, CancellationToken cancellationToken)
    {
        try
        {
            await _chaosPipeline
                .ExecuteAsync(
                    ct => new ValueTask<Unit>(_handlerDispatcher.Handle(value, ct)),
                    cancellationToken
                )
                .ConfigureAwait(false);

            _logger.ZLogDebug($"Processed result successfully {value.CommandId}");

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.ZLogWarning(
                $"An error occurred while processing result {value.CommandId} ({ex.GetType().Name})"
            );

            return false;
        }
    }

    private async Task UpdateResult(
        bool isSuccess,
        RelayCommandResult value,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _retryPipeline
                .ExecuteAsync(
                    async ct =>
                    {
                        if (isSuccess)
                        {
                            await _queue.Complete(value, ct).ConfigureAwait(false);

                            _logger.ZLogDebug($"Updated result {value.CommandId} as complete");
                        }
                        else
                        {
                            await _queue.Fail(value, ct).ConfigureAwait(false);

                            _logger.ZLogDebug($"Updated result {value.CommandId} as failed");
                        }
                    },
                    cancellationToken
                )
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.ZLogError(
                $"An error occurred while updating result {value.CommandId} ({ex.GetType().Name})"
            );
        }
    }
}

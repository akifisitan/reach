using Polly;
using Polly.Registry;
using Reach.Hosting;
using Reach.Infra.DurableQueue;
using Reach.Relay;

namespace Reach.Remote.Agent;

internal sealed class LocalRelayPoller
{
    private readonly IRemoteRelay _relay;
    private readonly ILogger<LocalRelayPoller> _logger;
    private readonly IDurableQueue<RelayCommand> _commandQueue;
    private readonly ResiliencePipeline _retryPipeline;
    private readonly ResiliencePipeline _chaosPipeline;
    private readonly WorkerPollingOptions _polling;

    public LocalRelayPoller(
        IRemoteRelay relay,
        ILogger<LocalRelayPoller> logger,
        IDurableQueue<RelayCommand> commandQueue,
        ResiliencePipelineProvider<string> resiliencePipelineProvider,
        IOptions<WorkerPollingOptions> polling
    )
    {
        _relay = relay;
        _polling = polling.Value;
        _logger = logger;
        _commandQueue = commandQueue;
        _retryPipeline = resiliencePipelineProvider.GetPipeline(RetryPolicyNames.Default);
        _chaosPipeline = resiliencePipelineProvider.GetPipeline(ChaosPolicyNames.RelayPoll);
    }

    public async Task Start(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using var enumerator = _relay
                    .PollFromLocal(cancellationToken: cancellationToken)
                    .GetAsyncEnumerator(cancellationToken);

                while (
                    await _chaosPipeline.ExecuteAsync(
                        _ => enumerator.MoveNextAsync(),
                        cancellationToken
                    )
                )
                {
                    var delivery = enumerator.Current;
                    var command = delivery.Value;

                    _logger.ZLogDebug($"Received command {command.Id} from local");

                    if (!await EnqueueCommand(command, cancellationToken))
                    {
                        break;
                    }

                    if (!await Commit(delivery, cancellationToken))
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.ZLogWarning(
                    $"An error occurred while polling from local ({ex.GetType().Name})"
                );
            }

            await Task.Delay(_polling.RelayRecoveryDelay(), cancellationToken);
        }
    }

    private async Task<bool> EnqueueCommand(
        RelayCommand command,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _retryPipeline.ExecuteAsync(
                ct => new ValueTask(_commandQueue.Enqueue(command, ct)),
                cancellationToken
            );

            _logger.ZLogInformation($"Queued command {command.Id} from local relay");

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (AlreadyQueuedException)
        {
            _logger.ZLogDebug($"Skipping already queued command {command.Id}");

            return true;
        }
        catch (Exception ex)
        {
            _logger.ZLogError(
                $"An error occurred while queueing command {command.Id} ({ex.GetType().Name})"
            );

            return false;
        }
    }

    private async Task<bool> Commit(
        RelayDelivery<RelayCommand> delivery,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await delivery.Commit(cancellationToken);

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.ZLogError(
                $"An error occurred while committing delivery {delivery.Value.Id} ({ex.GetType().Name})"
            );

            return false;
        }
    }
}

using Polly;
using Polly.Registry;
using Reach.Hosting;
using Reach.Infra.CommandResultOutbox;
using Reach.Relay;

namespace Reach.Remote.Agent;

internal sealed class CommandResultPoster
{
    private readonly ILogger<CommandResultPoster> _logger;
    private readonly CommandResultOutbox _commandResultOutbox;
    private readonly IRemoteRelay _relay;
    private readonly ResiliencePipeline _retryPipeline;
    private readonly ResiliencePipeline _chaosPipeline;
    private readonly WorkerPollingOptions _polling;

    public CommandResultPoster(
        ILogger<CommandResultPoster> logger,
        IRemoteRelay relay,
        CommandResultOutbox commandResultOutbox,
        ResiliencePipelineProvider<string> resiliencePipelineProvider,
        IOptions<WorkerPollingOptions> polling
    )
    {
        _logger = logger;
        _polling = polling.Value;
        _relay = relay;
        _commandResultOutbox = commandResultOutbox;
        _retryPipeline = resiliencePipelineProvider.GetPipeline(RetryPolicyNames.Default);
        _chaosPipeline = resiliencePipelineProvider.GetPipeline(ChaosPolicyNames.RelayPost);
    }

    public async Task Start(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var item = await PickFromOutbox(cancellationToken);

            if (item is null)
            {
                continue;
            }

            var isSuccess = await PostToLocal(item, cancellationToken);

            await MarkAsPosted(isSuccess, item, cancellationToken);
        }
    }

    private async Task<CommandResultOutboxItem?> PickFromOutbox(CancellationToken cancellationToken)
    {
        try
        {
            var item = await _commandResultOutbox.PickPending(cancellationToken);

            if (item is null)
            {
                await Task.Delay(_polling.IdleDelay(), cancellationToken);

                return null;
            }

            return item;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.ZLogError(
                $"An error occurred while picking an outbox result ({ex.GetType().Name})"
            );

            await Task.Delay(_polling.ErrorDelay(), cancellationToken);

            return null;
        }
    }

    private async Task<bool> PostToLocal(
        CommandResultOutboxItem item,
        CancellationToken cancellationToken
    )
    {
        try
        {
            _logger.ZLogDebug($"Posting result {item.CommandId} to local");

            await _chaosPipeline.ExecuteAsync(
                ct => new ValueTask<PostToLocalResult>(_relay.PostToLocal(item.Result, ct)),
                cancellationToken
            );

            _logger.ZLogInformation($"Posted result {item.CommandId} to local relay");

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.ZLogWarning(
                $"An error occurred while posting result {item.CommandId} to local, will retry ({ex.GetType().Name})"
            );

            return false;
        }
    }

    private async Task MarkAsPosted(
        bool isSuccess,
        CommandResultOutboxItem item,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _retryPipeline.ExecuteAsync(
                async ct =>
                {
                    if (isSuccess)
                    {
                        await _commandResultOutbox.MarkPosted(item.CommandId, ct);

                        _logger.ZLogDebug($"Updating result {item.CommandId} as posted");
                    }
                    else
                    {
                        _logger.ZLogDebug($"Updating result {item.CommandId} for retry");

                        await _commandResultOutbox.MarkPendingForRetry(
                            item.CommandId,
                            cancellationToken
                        );
                    }
                },
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.ZLogError($"An error occurred while updating result ({ex.GetType().Name})");
        }
    }
}

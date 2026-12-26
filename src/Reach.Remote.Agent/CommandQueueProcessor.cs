using Polly;
using Polly.Registry;
using Reach.Hosting;
using Reach.Infra.CommandResultOutbox;
using Reach.Infra.DurableQueue;
using Reach.Module;
using Reach.Relay;

namespace Reach.Remote.Agent;

internal sealed class CommandQueueProcessor
{
    private readonly ILogger<CommandQueueProcessor> _logger;
    private readonly IDurableQueue<RelayCommand> _commandQueue;
    private readonly IHandlerResolver<RelayCommand, RelayCommandResult> _handlerResolver;
    private readonly CommandResultOutbox _commandResultOutbox;
    private readonly ResiliencePipeline _retryPipeline;
    private readonly WorkerPollingOptions _workerPollingOptions;
    private readonly DurableQueueOptions _durableQueueOptions;

    public CommandQueueProcessor(
        ILogger<CommandQueueProcessor> logger,
        IDurableQueue<RelayCommand> commandQueue,
        IHandlerResolver<RelayCommand, RelayCommandResult> handlerResolver,
        CommandResultOutbox commandResultOutbox,
        ResiliencePipelineProvider<string> resiliencePipelineProvider,
        IOptions<WorkerPollingOptions> pollingOptions,
        IOptions<DurableQueueOptions> queueOptions
    )
    {
        _logger = logger;
        _workerPollingOptions = pollingOptions.Value;
        _durableQueueOptions = queueOptions.Value;
        _commandQueue = commandQueue;
        _handlerResolver = handlerResolver;
        _commandResultOutbox = commandResultOutbox;
        _retryPipeline = resiliencePipelineProvider.GetPipeline(RetryPolicyNames.Default);
    }

    public async Task Start(bool isForRetry, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var queueItem = await PickFromQueue(isForRetry, cancellationToken);

            if (queueItem is null)
            {
                continue;
            }

            var result = await ProcessCommand(
                queueItem.Payload,
                queueItem.Attempt,
                cancellationToken
            );

            await MarkAsComplete(queueItem.Payload, result, cancellationToken);
        }
    }

    private async Task<QueueItem<RelayCommand>?> PickFromQueue(
        bool isForRetry,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var command = isForRetry
                ? await _commandQueue.PickForRetry(cancellationToken)
                : await _commandQueue.Pick(cancellationToken);

            if (command is null)
            {
                await Task.Delay(_workerPollingOptions.IdleDelay(), cancellationToken);

                return null;
            }

            return command;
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

            await Task.Delay(_workerPollingOptions.ErrorDelay(), cancellationToken);

            return null;
        }
    }

    private async Task<RelayCommandResult?> ProcessCommand(
        RelayCommand command,
        int attempt,
        CancellationToken cancellationToken
    )
    {
        var handler = (IRelayCommandHandler)_handlerResolver.Resolve(command);
        try
        {
            var commandResult = await handler.Handle(command, cancellationToken);

            _logger.ZLogDebug($"Handled command {command.Id}");

            return commandResult;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.ZLogWarning(
                $"An error occurred while handling command {command.Id} ({ex.GetType().Name})"
            );

            if (attempt >= _durableQueueOptions.MaxTryCount)
            {
                return handler.Error(command, $"Remote execution failed after {attempt} attempts.");
            }
            return null;
        }
    }

    private async Task MarkAsComplete(
        RelayCommand command,
        RelayCommandResult? commandResult,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _retryPipeline.ExecuteAsync(
                async ct =>
                {
                    if (commandResult is not null)
                    {
                        await _commandResultOutbox.CompleteCommandWithResult(
                            command,
                            commandResult,
                            ct
                        );

                        _logger.ZLogDebug($"Updated command {command.Id} as complete");
                    }
                    else
                    {
                        await _commandQueue.Fail(command, ct);

                        _logger.ZLogDebug($"Updated command {command.Id} as failed");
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
            _logger.ZLogError(
                $"An error occurred while updating command {command.Id} ({ex.GetType().Name})"
            );
        }
    }
}

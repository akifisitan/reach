using System.Collections.Frozen;
using Polly;
using Polly.Registry;
using Reach.Hosting;
using Reach.Module;
using Reach.Relay;

namespace Reach.Local.Server;

internal sealed class RemoteCommandCoordinator
{
    private readonly ResiliencePipeline _relayPostChaosPipeline;
    private readonly ResiliencePipeline _retryPipeline;
    private readonly ILogger<RemoteCommandCoordinator> _logger;
    private readonly ILocalRelay _relay;

    private static readonly TimeSpan _compensationTimeout = TimeSpan.FromSeconds(5);

    private readonly FrozenDictionary<
        Type,
        IRemoteCommandSubmissionFailureHandler
    > _failureHandlers;

    public RemoteCommandCoordinator(
        IEnumerable<IRemoteCommandSubmissionFailureHandler> failureHandlers,
        ResiliencePipelineProvider<string> resiliencePipelineProvider,
        ILogger<RemoteCommandCoordinator> logger,
        ILocalRelay relay
    )
    {
        _failureHandlers = failureHandlers.ToFrozenDictionary(x => x.CommandType);
        _relayPostChaosPipeline = resiliencePipelineProvider.GetPipeline(
            ChaosPolicyNames.RelayPost
        );
        _retryPipeline = resiliencePipelineProvider.GetPipeline(RetryPolicyNames.Default);
        _logger = logger;
        _relay = relay;
    }

    public async Task<RemoteCommandSubmissionResult> Submit(
        RemoteCommandRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _retryPipeline.ExecuteAsync(
                async retryToken =>
                    await _relayPostChaosPipeline.ExecuteAsync(
                        async relayToken => await _relay.PostToRemote(request.Command, relayToken),
                        retryToken
                    ),
                cancellationToken
            );

            _logger.ZLogInformation($"[{request.CorrelationId}] Remote command accepted by relay");

            return new RemoteCommandSubmissionResult.Accepted(request.CorrelationId);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.ZLogError(ex, $"[{request.CorrelationId}] Failed to submit remote command");

            await Compensate(request.Command, ex);

            return new RemoteCommandSubmissionResult.Failed(
                request.CorrelationId,
                new RemoteCommandSubmissionError(
                    RemoteCommandSubmissionErrorCodes.SubmissionFailed,
                    "The remote command could not be submitted."
                )
            );
        }
    }

    private async Task Compensate(RelayCommand command, Exception submissionException)
    {
        if (!_failureHandlers.TryGetValue(command.GetType(), out var failureHandler))
        {
            return;
        }

        using var timeout = new CancellationTokenSource(_compensationTimeout);

        try
        {
            await failureHandler.Handle(command, submissionException, timeout.Token);
        }
        catch (Exception ex)
        {
            _logger.ZLogError(
                ex,
                $"[{command.Id}] Failed to compensate for remote command submission failure"
            );
        }
    }
}

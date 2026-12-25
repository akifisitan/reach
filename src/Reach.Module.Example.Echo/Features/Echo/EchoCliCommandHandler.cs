using Reach.Cli;

namespace Reach.Module.Example.Echo.Features.Echo;

internal sealed class EchoCliCommandHandler
    : CliCommandHandler<EchoCliCommandPayload, EchoCliCommandResult>
{
    private readonly ILogger<EchoCliCommandHandler> _logger;
    private readonly IRpcClient _rpcClient;
    private readonly IConsoleWriter _consoleWriter;

    public EchoCliCommandHandler(
        ILogger<EchoCliCommandHandler> logger,
        IRpcClient rpcClient,
        IConsoleWriter consoleWriter
    )
    {
        _logger = logger;
        _rpcClient = rpcClient;
        _consoleWriter = consoleWriter;
    }

    protected override async Task<EchoCliCommandResult> Handle(
        EchoCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        cancellationToken = timeout.Token;
        try
        {
            var result = await _rpcClient
                .Invoke<EchoPayload, RemoteCommandSubmissionResult>(
                    new EchoPayload(payload.Message),
                    cancellationToken
                )
                .ConfigureAwait(false);

            if (result is RemoteCommandSubmissionResult.Failed failed)
            {
                _consoleWriter.WriteLine(failed.Error.Message);

                return new(1);
            }

            if (result is not RemoteCommandSubmissionResult.Accepted accepted)
            {
                throw new NotSupportedException();
            }

            _consoleWriter.WriteLine("Echo sent, waiting for reply...");

            while (true)
            {
                var pollResult = await _rpcClient
                    .Invoke<EchoPollPayload, CommandStatus<EchoResult>>(
                        new EchoPollPayload(accepted.CorrelationId),
                        cancellationToken
                    )
                    .ConfigureAwait(false);

                if (pollResult is CommandStatus<EchoResult>.Ongoing)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(payload.PollMs), cancellationToken)
                        .ConfigureAwait(false);

                    continue;
                }

                if (pollResult is CommandStatus<EchoResult>.NotFound)
                {
                    _consoleWriter.WriteLine(
                        $"No echo found for correlation id {accepted.CorrelationId}"
                    );

                    return new(1);
                }

                if (pollResult is CommandStatus<EchoResult>.Error pollError)
                {
                    _consoleWriter.WriteLine($"Echo failed: {pollError.Message}");

                    return new(1);
                }

                if (pollResult is not CommandStatus<EchoResult>.Success pollSuccess)
                {
                    throw new NotSupportedException();
                }

                _consoleWriter.WriteLine($"Received from remote: {pollSuccess.Value.Reply}");

                return new(0);
            }
        }
        catch (Exception ex)
        {
            _consoleWriter.WriteLine($"An error occurred: {ex.Message}");

            _logger.ZLogError(ex, $"An error occurred");

            return new(1);
        }
    }
}

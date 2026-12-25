using Reach.Relay;

namespace Reach.Module.Example.Echo.Features.Echo;

internal sealed class EchoCommandHandler : RelayCommandHandler<EchoCommand, EchoResult>
{
    private readonly ILogger<EchoCommandHandler> _logger;
    private readonly IEchoFormatter _echoFormatter;
    private readonly EchoOptions _options;

    public EchoCommandHandler(
        ILogger<EchoCommandHandler> logger,
        IEchoFormatter echoFormatter,
        IOptions<EchoOptions> options
    )
    {
        _logger = logger;
        _echoFormatter = echoFormatter;
        _options = options.Value;
    }

    protected override async Task<CommandOutcome<EchoResult>> Execute(
        EchoCommand command,
        CancellationToken cancellationToken
    )
    {
        _logger.ZLogInformation($"Running remote execute for {command}");

        await Task.Delay(_options.ExecutionDelayMs, cancellationToken).ConfigureAwait(false);

        return Success(new(_echoFormatter.Format(command.Message)));
    }
}

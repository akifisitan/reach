using Reach.Cli;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

internal sealed class LogSearchStatusCliCommandHandler
    : CliCommandHandler<LogSearchStatusCliCommandPayload, LogSearchStatusCliCommandResult>
{
    private readonly ILogger<LogSearchStatusCliCommandHandler> _logger;
    private readonly IRpcClient _localClient;
    private readonly IConsoleWriter _consoleWriter;

    public LogSearchStatusCliCommandHandler(
        ILogger<LogSearchStatusCliCommandHandler> logger,
        IRpcClient localClient,
        IConsoleWriter consoleWriter
    )
    {
        _logger = logger;
        _localClient = localClient;
        _consoleWriter = consoleWriter;
    }

    protected override async Task<LogSearchStatusCliCommandResult> Handle(
        LogSearchStatusCliCommandPayload cliPayload,
        CancellationToken cancellationToken
    )
    {
        try
        {
            if (cliPayload.ShowResults)
            {
                var details = await _localClient
                    .Invoke<LogSearchResultsPayload, CommandStatus<LogSearchResultsSuccessResult>>(
                        new(cliPayload.CorrelationId),
                        cancellationToken
                    )
                    .ConfigureAwait(false);
                return Print(details, x =>
                {
                    foreach (var match in x.Matches)
                    {
                        _consoleWriter.WriteLine($"{match.LineNumber}  {match.Content}");
                    }
                    _consoleWriter.WriteLine(
                        $"Showing {x.Matches.Length} of {x.TotalMatches} matches."
                    );
                });
            }
            var result = await _localClient
                .Invoke<LogSearchStatusPayload, CommandStatus<LogSearchStatusSuccessResult>>(
                    new(cliPayload.CorrelationId),
                    cancellationToken
                )
                .ConfigureAwait(false);

            return Print(result, x =>
                _consoleWriter.WriteLine(
                    $"Completed\nScanned {x.TotalLines} lines.\nFound {x.TotalMatches} matches."
                )
            );
        }
        catch (Exception ex)
        {
            _consoleWriter.WriteLine($"An error occurred: {ex.Message}");

            _logger.ZLogError(ex, $"An error occurred");

            return new(1);
        }
    }

    private LogSearchStatusCliCommandResult Print<T>(CommandStatus<T> status, Action<T> print)
    {
        switch (status)
        {
            case CommandStatus<T>.Success success:
                print(success.Value);
                return new(0);
            case CommandStatus<T>.Ongoing:
                _consoleWriter.WriteLine("Ongoing");
                return new(0);
            case CommandStatus<T>.Error error:
                _consoleWriter.WriteLine(error.Message);
                break;
            case CommandStatus<T>.NotFound:
                _consoleWriter.WriteLine("Search not found.");
                break;
            default:
                throw new NotSupportedException();
        }
        return new(1);
    }
}

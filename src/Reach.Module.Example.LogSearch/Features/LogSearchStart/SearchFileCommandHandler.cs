using Reach.Relay;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStart;

internal sealed class SearchFileCommandHandler
    : RelayCommandHandler<SearchFileCommand, SearchFileResult>
{
    private readonly IFileSearcher _fileSearcher;
    private readonly ILogger<SearchFileCommandHandler> _logger;

    public SearchFileCommandHandler(
        IFileSearcher fileSearcher,
        ILogger<SearchFileCommandHandler> logger
    )
    {
        _fileSearcher = fileSearcher;
        _logger = logger;
    }

    protected override async Task<CommandOutcome<SearchFileResult>> Execute(
        SearchFileCommand command,
        CancellationToken cancellationToken
    )
    {
        _logger.ZLogInformation($"Running server execute for {command}");

        try
        {
            var result = await _fileSearcher
                .Search(command.Query, cancellationToken)
                .ConfigureAwait(false);

            return Success(result);
        }
        catch (FileNotFoundException)
        {
            return Error("Sample log not found.");
        }
    }
}

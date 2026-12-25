using Microsoft.Extensions.Options;

namespace Reach.Module.Example.LogSearch;

internal interface IFileSearcher
{
    Task<SearchFileResult> Search(string query, CancellationToken cancellationToken);
}

internal sealed class FileSearcher : IFileSearcher
{
    private readonly ILogger<FileSearcher> _logger;

    private readonly bool _simulateLatency;

    public FileSearcher(ILogger<FileSearcher> logger, IOptions<LogSearchOptions>? options = null)
    {
        _logger = logger;
        _simulateLatency = options?.Value.SimulateLatency ?? true;
    }

    public async Task<SearchFileResult> Search(string query, CancellationToken cancellationToken)
    {
        _logger.ZLogInformation($"Searching in file for {query}...");

        if (_simulateLatency)
        {
            await Task.Delay(Random.Shared.Next(1500, 5000), cancellationToken)
                .ConfigureAwait(false);
        }
        cancellationToken.ThrowIfCancellationRequested();

        var result = new SearchFileResult(Guid.NewGuid().ToString(), Random.Shared.Next(1, 999999));

        _logger.ZLogInformation($"Search complete: {result}");

        return result;
    }
}

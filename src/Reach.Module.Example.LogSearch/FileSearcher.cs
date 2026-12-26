namespace Reach.Module.Example.LogSearch;

internal interface IFileSearcher
{
    Task<SearchFileResult> Search(string query, CancellationToken cancellationToken);
}

internal sealed class FileSearcher : IFileSearcher
{
    private readonly ILogger<FileSearcher> _logger;

    public FileSearcher(ILogger<FileSearcher> logger)
    {
        _logger = logger;
    }

    public async Task<SearchFileResult> Search(string query, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        cancellationToken.ThrowIfCancellationRequested();
        var lines = 0;
        var total = 0;
        var matches = new List<SearchMatch>();
        var path = Path.Combine(AppContext.BaseDirectory, "sample.txt");
        await foreach (
            var line in File.ReadLinesAsync(path, cancellationToken).ConfigureAwait(false)
        )
        {
            lines++;
            if (!line.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            total++;
            if (matches.Count < 100)
            {
                matches.Add(new(lines, line));
            }
        }
        _logger.ZLogDebug($"Found {total} matching lines");
        return new(lines, total, matches.ToArray());
    }
}

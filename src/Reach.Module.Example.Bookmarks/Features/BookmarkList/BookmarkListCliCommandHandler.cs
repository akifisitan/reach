using Reach.Cli;

namespace Reach.Module.Example.Bookmarks.Features.BookmarkList;

internal sealed class BookmarkListCliCommandHandler
    : CliCommandHandler<BookmarkListCliCommandPayload, BookmarkListCliCommandResult>
{
    private readonly ILogger<BookmarkListCliCommandHandler> _logger;
    private readonly IRpcClient _rpcClient;
    private readonly IConsoleWriter _consoleWriter;

    public BookmarkListCliCommandHandler(
        ILogger<BookmarkListCliCommandHandler> logger,
        IRpcClient rpcClient,
        IConsoleWriter consoleWriter
    )
    {
        _logger = logger;
        _rpcClient = rpcClient;
        _consoleWriter = consoleWriter;
    }

    protected override async Task<BookmarkListCliCommandResult> Handle(
        BookmarkListCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        cancellationToken = timeout.Token;

        try
        {
            var result = await _rpcClient
                .Invoke<BookmarkListPayload, BookmarkListResult>(
                    new BookmarkListPayload(),
                    cancellationToken
                )
                .ConfigureAwait(false);

            if (result.Bookmarks.Count == 0)
            {
                _consoleWriter.WriteLine("No bookmarks saved.");
                return new(0);
            }

            foreach (var bookmark in result.Bookmarks)
            {
                _consoleWriter.WriteLine($"{bookmark.Name}: {bookmark.Url}");
            }

            return new(0);
        }
        catch (Exception ex)
        {
            _consoleWriter.WriteLine($"An error occurred: {ex.Message}");
            _logger.ZLogError(ex, $"Failed to list bookmarks");
            return new(1);
        }
    }
}

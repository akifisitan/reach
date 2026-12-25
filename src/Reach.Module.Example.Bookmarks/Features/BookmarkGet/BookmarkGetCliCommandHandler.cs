using Reach.Cli;

namespace Reach.Module.Example.Bookmarks.Features.BookmarkGet;

internal sealed class BookmarkGetCliCommandHandler
    : CliCommandHandler<BookmarkGetCliCommandPayload, BookmarkGetCliCommandResult>
{
    private readonly ILogger<BookmarkGetCliCommandHandler> _logger;
    private readonly IRpcClient _rpcClient;
    private readonly IConsoleWriter _consoleWriter;

    public BookmarkGetCliCommandHandler(
        ILogger<BookmarkGetCliCommandHandler> logger,
        IRpcClient rpcClient,
        IConsoleWriter consoleWriter
    )
    {
        _logger = logger;
        _rpcClient = rpcClient;
        _consoleWriter = consoleWriter;
    }

    protected override async Task<BookmarkGetCliCommandResult> Handle(
        BookmarkGetCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        cancellationToken = timeout.Token;

        try
        {
            var result = await _rpcClient
                .Invoke<BookmarkGetPayload, BookmarkGetResult>(
                    new BookmarkGetPayload(payload.Name),
                    cancellationToken
                )
                .ConfigureAwait(false);

            switch (result)
            {
                case BookmarkGetResult.Found found:
                    _consoleWriter.WriteLine($"{found.Bookmark.Name}: {found.Bookmark.Url}");
                    return new(0);
                case BookmarkGetResult.NotFound notFound:
                    _consoleWriter.WriteLine($"Bookmark '{notFound.Name}' not found.");
                    return new(1);
                default:
                    throw new NotSupportedException(
                        $"Unexpected result type '{result.GetType()}'."
                    );
            }
        }
        catch (Exception ex)
        {
            _consoleWriter.WriteLine($"An error occurred: {ex.Message}");
            _logger.ZLogError(ex, $"Failed to get bookmark");
            return new(1);
        }
    }
}

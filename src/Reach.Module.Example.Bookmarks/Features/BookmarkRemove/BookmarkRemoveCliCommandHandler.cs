using Reach.Cli;

namespace Reach.Module.Example.Bookmarks.Features.BookmarkRemove;

internal sealed class BookmarkRemoveCliCommandHandler
    : CliCommandHandler<BookmarkRemoveCliCommandPayload, BookmarkRemoveCliCommandResult>
{
    private readonly ILogger<BookmarkRemoveCliCommandHandler> _logger;
    private readonly IRpcClient _rpcClient;
    private readonly IConsoleWriter _consoleWriter;

    public BookmarkRemoveCliCommandHandler(
        ILogger<BookmarkRemoveCliCommandHandler> logger,
        IRpcClient rpcClient,
        IConsoleWriter consoleWriter
    )
    {
        _logger = logger;
        _rpcClient = rpcClient;
        _consoleWriter = consoleWriter;
    }

    protected override async Task<BookmarkRemoveCliCommandResult> Handle(
        BookmarkRemoveCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        cancellationToken = timeout.Token;

        try
        {
            var result = await _rpcClient
                .Invoke<BookmarkRemovePayload, BookmarkRemoveResult>(
                    new BookmarkRemovePayload(payload.Name),
                    cancellationToken
                )
                .ConfigureAwait(false);

            switch (result)
            {
                case BookmarkRemoveResult.Removed removed:
                    _consoleWriter.WriteLine($"Removed bookmark '{removed.Name}'.");
                    return new(0);
                case BookmarkRemoveResult.NotFound notFound:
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
            _logger.ZLogError(ex, $"Failed to remove bookmark");
            return new(1);
        }
    }
}

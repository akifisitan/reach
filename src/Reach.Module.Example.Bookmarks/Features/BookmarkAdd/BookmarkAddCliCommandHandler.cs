using Reach.Cli;

namespace Reach.Module.Example.Bookmarks.Features.BookmarkAdd;

internal sealed class BookmarkAddCliCommandHandler
    : CliCommandHandler<BookmarkAddCliCommandPayload, BookmarkAddCliCommandResult>
{
    private readonly ILogger<BookmarkAddCliCommandHandler> _logger;
    private readonly IRpcClient _rpcClient;
    private readonly IConsoleWriter _consoleWriter;

    public BookmarkAddCliCommandHandler(
        ILogger<BookmarkAddCliCommandHandler> logger,
        IRpcClient rpcClient,
        IConsoleWriter consoleWriter
    )
    {
        _logger = logger;
        _rpcClient = rpcClient;
        _consoleWriter = consoleWriter;
    }

    protected override async Task<BookmarkAddCliCommandResult> Handle(
        BookmarkAddCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        cancellationToken = timeout.Token;

        try
        {
            var result = await _rpcClient
                .Invoke<BookmarkAddPayload, BookmarkAddResult>(
                    new BookmarkAddPayload(payload.Name, payload.Url),
                    cancellationToken
                )
                .ConfigureAwait(false);

            switch (result)
            {
                case BookmarkAddResult.Success success:
                    _consoleWriter.WriteLine(
                        $"Added bookmark '{success.Bookmark.Name}' -> {success.Bookmark.Url}"
                    );
                    return new(0);
                case BookmarkAddResult.AlreadyExists exists:
                    _consoleWriter.WriteLine($"Bookmark '{exists.Name}' already exists.");
                    return new(1);
                case BookmarkAddResult.InvalidInput invalid:
                    _consoleWriter.WriteLine(invalid.Message);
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
            _logger.ZLogError(ex, $"Failed to add bookmark");
            return new(1);
        }
    }
}

namespace Reach.Module.Example.Bookmarks.Features.BookmarkRemove;

internal sealed class BookmarkRemoveRpcHandler
    : RpcHandler<BookmarkRemovePayload, BookmarkRemoveResult>
{
    private readonly IBookmarkStore _store;

    public BookmarkRemoveRpcHandler(IBookmarkStore store)
    {
        _store = store;
    }

    protected override async Task<BookmarkRemoveResult> Handle(
        BookmarkRemovePayload payload,
        CancellationToken cancellationToken
    )
    {
        var name = (payload.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return new BookmarkRemoveResult.NotFound(name);
        }

        var removed = await _store.Remove(name, cancellationToken).ConfigureAwait(false);
        return removed
            ? new BookmarkRemoveResult.Removed(name)
            : new BookmarkRemoveResult.NotFound(name);
    }
}

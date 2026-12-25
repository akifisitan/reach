namespace Reach.Module.Example.Bookmarks.Features.BookmarkGet;

internal sealed class BookmarkGetRpcHandler : RpcHandler<BookmarkGetPayload, BookmarkGetResult>
{
    private readonly IBookmarkStore _store;

    public BookmarkGetRpcHandler(IBookmarkStore store)
    {
        _store = store;
    }

    protected override async Task<BookmarkGetResult> Handle(
        BookmarkGetPayload payload,
        CancellationToken cancellationToken
    )
    {
        var name = (payload.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return new BookmarkGetResult.NotFound(name);
        }

        var bookmark = await _store.Get(name, cancellationToken).ConfigureAwait(false);
        return bookmark is null
            ? new BookmarkGetResult.NotFound(name)
            : new BookmarkGetResult.Found(bookmark);
    }
}

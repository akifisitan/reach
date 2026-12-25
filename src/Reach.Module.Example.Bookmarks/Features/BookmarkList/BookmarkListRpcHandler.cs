namespace Reach.Module.Example.Bookmarks.Features.BookmarkList;

internal sealed class BookmarkListRpcHandler : RpcHandler<BookmarkListPayload, BookmarkListResult>
{
    private readonly IBookmarkStore _store;

    public BookmarkListRpcHandler(IBookmarkStore store)
    {
        _store = store;
    }

    protected override async Task<BookmarkListResult> Handle(
        BookmarkListPayload payload,
        CancellationToken cancellationToken
    )
    {
        var bookmarks = await _store.List(cancellationToken).ConfigureAwait(false);
        return new BookmarkListResult(bookmarks);
    }
}

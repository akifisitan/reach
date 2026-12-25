namespace Reach.Module.Example.Bookmarks.Features.BookmarkAdd;

internal sealed class BookmarkAddRpcHandler : RpcHandler<BookmarkAddPayload, BookmarkAddResult>
{
    private readonly IBookmarkValidator _validator;
    private readonly IBookmarkStore _store;

    public BookmarkAddRpcHandler(IBookmarkValidator validator, IBookmarkStore store)
    {
        _validator = validator;
        _store = store;
    }

    protected override async Task<BookmarkAddResult> Handle(
        BookmarkAddPayload payload,
        CancellationToken cancellationToken
    )
    {
        if (
            !_validator.TryValidate(
                payload.Name,
                payload.Url,
                out var normalizedName,
                out var normalizedUrl,
                out var error
            )
        )
        {
            return new BookmarkAddResult.InvalidInput(error!);
        }

        var created = await _store
            .TryAdd(normalizedName, normalizedUrl, cancellationToken)
            .ConfigureAwait(false);

        return created is null
            ? new BookmarkAddResult.AlreadyExists(normalizedName)
            : new BookmarkAddResult.Success(created);
    }
}

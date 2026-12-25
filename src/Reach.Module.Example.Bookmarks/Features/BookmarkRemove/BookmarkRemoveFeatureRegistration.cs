namespace Reach.Module.Example.Bookmarks.Features.BookmarkRemove;

internal static class BookmarkRemoveFeatureRegistration
{
    public static ModuleBuilder AddBookmarkRemoveFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<BookmarkRemoveCliCommand>()
                .WithJson(BookmarkRemoveJsonContext.Default)
                .WithCliCommandHandler<BookmarkRemoveCliCommandHandler>()
                .WithRpcHandler<BookmarkRemoveRpcHandler>("example.bookmarks.remove")
                .WithRpcResultCase<BookmarkRemoveResult, BookmarkRemoveResult.Removed>("removed")
                .WithRpcResultCase<BookmarkRemoveResult, BookmarkRemoveResult.NotFound>("notFound")
        );

        return module;
    }
}

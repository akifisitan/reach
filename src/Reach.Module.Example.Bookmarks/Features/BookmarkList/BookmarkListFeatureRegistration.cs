namespace Reach.Module.Example.Bookmarks.Features.BookmarkList;

internal static class BookmarkListFeatureRegistration
{
    public static ModuleBuilder AddBookmarkListFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<BookmarkListCliCommand>()
                .WithJson(BookmarkListJsonContext.Default)
                .WithCliCommandHandler<BookmarkListCliCommandHandler>()
                .WithRpcHandler<BookmarkListRpcHandler>("example.bookmarks.list")
        );

        return module;
    }
}

namespace Reach.Module.Example.Bookmarks.Features.BookmarkGet;

internal static class BookmarkGetFeatureRegistration
{
    public static ModuleBuilder AddBookmarkGetFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<BookmarkGetCliCommand>()
                .WithJson(BookmarkGetJsonContext.Default)
                .WithCliCommandHandler<BookmarkGetCliCommandHandler>()
                .WithRpcHandler<BookmarkGetRpcHandler>("example.bookmarks.get")
                .WithRpcResultCase<BookmarkGetResult, BookmarkGetResult.Found>("found")
                .WithRpcResultCase<BookmarkGetResult, BookmarkGetResult.NotFound>("notFound")
        );

        return module;
    }
}

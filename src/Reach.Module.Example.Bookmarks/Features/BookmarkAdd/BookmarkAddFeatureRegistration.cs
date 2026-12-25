namespace Reach.Module.Example.Bookmarks.Features.BookmarkAdd;

internal static class BookmarkAddFeatureRegistration
{
    public static ModuleBuilder AddBookmarkAddFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<BookmarkAddCliCommand>()
                .WithJson(BookmarkAddJsonContext.Default)
                .WithCliCommandHandler<BookmarkAddCliCommandHandler>()
                .WithRpcHandler<BookmarkAddRpcHandler>("example.bookmarks.add")
                .WithRpcResultCase<BookmarkAddResult, BookmarkAddResult.Success>("success")
                .WithRpcResultCase<BookmarkAddResult, BookmarkAddResult.AlreadyExists>(
                    "alreadyExists"
                )
                .WithRpcResultCase<BookmarkAddResult, BookmarkAddResult.InvalidInput>(
                    "invalidInput"
                )
        );

        return module;
    }
}

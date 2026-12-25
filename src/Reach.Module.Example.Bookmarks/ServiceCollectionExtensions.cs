using Reach.Infra.Persistence;
using Reach.Module.Example.Bookmarks.Features.BookmarkAdd;
using Reach.Module.Example.Bookmarks.Features.BookmarkGet;
using Reach.Module.Example.Bookmarks.Features.BookmarkList;
using Reach.Module.Example.Bookmarks.Features.BookmarkRemove;

namespace Reach.Module.Example.Bookmarks;

public static class ServiceCollectionExtensions
{
    public static ModuleBuilder AddExampleBookmarksModule(this ModuleBuilder module)
    {
        module.OnLocalServer(services =>
        {
            services.AddSingleton<IBookmarkValidator, BookmarkValidator>();
            services.AddSingleton<SqliteBookmarkStore>();
            services.AddSingleton<IBookmarkStore>(sp =>
                sp.GetRequiredService<SqliteBookmarkStore>()
            );
            services.AddSingleton<IDbInitializable>(sp =>
                sp.GetRequiredService<SqliteBookmarkStore>()
            );
        });

        module.AddRootCliCommand<BookmarksCliCommand>();

        module.AddBookmarkAddFeature();
        module.AddBookmarkGetFeature();
        module.AddBookmarkListFeature();
        module.AddBookmarkRemoveFeature();
        return module;
    }
}

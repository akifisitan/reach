using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Reach.Infra.Persistence;
using Reach.Module.Example.Bookmarks;
using Reach.Module.Example.Bookmarks.Features.BookmarkAdd;
using Reach.Module.Example.Bookmarks.Features.BookmarkGet;
using Reach.Module.Example.Bookmarks.Features.BookmarkList;
using Reach.Module.Example.Bookmarks.Features.BookmarkRemove;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Reach.Module.Tests.Bookmarks;

internal sealed class BookmarksTests
{
    [Test]
    [Arguments("docs", "https://example.com", true)]
    [Arguments("  Docs  ", "  http://localhost:8080/path?q=1  ", true)]
    [Arguments("", "https://example.com", false)]
    [Arguments("docs", "/relative/path", false)]
    [Arguments("docs", "ftp://example.com/file", false)]
    [Arguments("docs", "file:///C:/temp/a.txt", false)]
    [Arguments("docs", "not-a-url", false)]
    public async Task ValidatorEnforcesNonEmptyNameAndHttpHttpsUrls(
        string name,
        string url,
        bool expectedValid
    )
    {
        var validator = new BookmarkValidator();

        var valid = validator.TryValidate(name, url, out _, out _, out var error);

        await Assert.That(valid).IsEqualTo(expectedValid);
        if (expectedValid)
        {
            await Assert.That(error).IsNull();
        }
        else
        {
            await Assert.That(error).IsNotNullOrWhiteSpace();
        }
    }

    [Test]
    public async Task SqliteStoreSupportsCaseInsensitiveUniqueCrudAndAlphabeticalList()
    {
        var dbPath = Path.Combine(
            Path.GetTempPath(),
            $"reach-bookmarks-test-{Guid.NewGuid():N}.db"
        );
        try
        {
            var token = TestContext.Current!.Execution.CancellationToken;
            var dbOptions = MsOptions.Create(new DbConnectionFactoryOptions { DbPath = dbPath });
            var factory = new DbConnectionFactory(
                NullLogger<DbConnectionFactory>.Instance,
                dbOptions
            );
            var store = new SqliteBookmarkStore(
                factory,
                NullLogger<SqliteBookmarkStore>.Instance,
                TimeProvider.System
            );
            var initializer = new DatabaseInitializer(
                factory,
                NullLogger<DatabaseInitializer>.Instance,
                dbOptions,
                [store]
            );
            initializer.Initialize();

            IHandler<RpcPayload, RpcResult> addHandler = new BookmarkAddRpcHandler(
                new BookmarkValidator(),
                store
            );
            IHandler<RpcPayload, RpcResult> getHandler = new BookmarkGetRpcHandler(store);
            IHandler<RpcPayload, RpcResult> listHandler = new BookmarkListRpcHandler(store);
            IHandler<RpcPayload, RpcResult> removeHandler = new BookmarkRemoveRpcHandler(store);

            var addedUber = await addHandler.Handle(
                new BookmarkAddPayload("über", "https://zeta.example.com"),
                token
            );
            await Assert.That(addedUber).IsTypeOf<BookmarkAddResult.Success>();

            var addedApples = await addHandler.Handle(
                new BookmarkAddPayload("äpfel", "http://alpha.example.com"),
                token
            );
            await Assert.That(addedApples).IsTypeOf<BookmarkAddResult.Success>();

            // Duplicate with different casing must return AlreadyExists and not update.
            var duplicate = await addHandler.Handle(
                new BookmarkAddPayload("ÄPFEL", "https://changed.example.com"),
                token
            );
            await Assert.That(duplicate).IsTypeOf<BookmarkAddResult.AlreadyExists>();

            var invalid = await addHandler.Handle(
                new BookmarkAddPayload("bad", "ftp://example.com"),
                token
            );
            await Assert.That(invalid).IsTypeOf<BookmarkAddResult.InvalidInput>();

            // Case-insensitive get returns original URL.
            var found = await getHandler.Handle(new BookmarkGetPayload("Äpfel"), token);
            await Assert.That(found).IsTypeOf<BookmarkGetResult.Found>();
            await Assert
                .That(((BookmarkGetResult.Found)found).Bookmark.Url)
                .IsEqualTo("http://alpha.example.com");

            var missing = await getHandler.Handle(new BookmarkGetPayload("missing"), token);
            await Assert.That(missing).IsTypeOf<BookmarkGetResult.NotFound>();

            // List returns alphabetical order (case-insensitive).
            var list = (BookmarkListResult)
                await listHandler.Handle(new BookmarkListPayload(), token);
            await Assert.That(list.Bookmarks.Count).IsEqualTo(2);
            await Assert.That(list.Bookmarks[0].Name).IsEqualTo("äpfel");
            await Assert.That(list.Bookmarks[1].Name).IsEqualTo("über");

            // Case-insensitive remove, then second remove returns NotFound.
            var removed = await removeHandler.Handle(new BookmarkRemovePayload("ÜBER"), token);
            await Assert.That(removed).IsTypeOf<BookmarkRemoveResult.Removed>();

            var removedAgain = await removeHandler.Handle(new BookmarkRemovePayload("über"), token);
            await Assert.That(removedAgain).IsTypeOf<BookmarkRemoveResult.NotFound>();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }
}

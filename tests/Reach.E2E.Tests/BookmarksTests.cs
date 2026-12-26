namespace Reach.E2E.Tests;

internal sealed class BookmarksTests : ReachTests
{
    [Test]
    public async Task AddedBookmarkCanBeFoundListedAndRemoved()
    {
        const string url = "https://example.com/docs";
        await Run("bookmarks", "add", "--name", "Docs", "--url", url);
        await Assert.That(await Run("bookmarks", "get", "--name", "docs")).Contains(url);
        await Assert.That(await Run("bookmarks", "list")).Contains(url);
        await Run("bookmarks", "remove", "--name", "Docs");
        var missing = await Fixture.Session.Run(
            ["bookmarks", "get", "--name", "docs"],
            Token,
            expectedCode: 1
        );
        await Assert.That(missing.Output).Contains("not found");
    }
}

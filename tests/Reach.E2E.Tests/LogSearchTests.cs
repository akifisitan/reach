namespace Reach.E2E.Tests;

internal sealed class LogSearchTests : ReachTests
{
    [Test]
    public async Task SubmittedSearchCompletes()
    {
        var start = await Run("search", "start", "-s", "app", "-q", "error");
        var output = await Poll("search", start);
        await Assert.That(output).Contains("Success");
    }
}

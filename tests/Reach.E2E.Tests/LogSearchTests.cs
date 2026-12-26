namespace Reach.E2E.Tests;

internal sealed class LogSearchTests : ReachTests
{
    [Test]
    public async Task SubmittedSearchCompletes()
    {
        var start = await Run("logsearch", "start", "-q", "eRrOr");
        var output = await Poll("logsearch", start);
        await Assert.That(output).Contains("Found 2 matches");
        var results = await Run(
            "logsearch",
            "results",
            "--correlation-id",
            start.Trim().Split(' ')[^1]
        );
        await Assert.That(results).Contains("2  ERROR Connection refused");
        await Assert.That(results).Contains("4  ERROR Connection timeout");
    }
}

namespace Reach.E2E.Tests;

internal sealed class RemoteClockTests : ReachTests
{
    [Test]
    public async Task ReportsEstimateFromTwoSamples()
    {
        var output = await Run("clock", "--samples", "2", "--poll-ms", "10");
        await Assert.That(output).Contains("Lowest-latency estimate (2 samples)");
    }
}

namespace Reach.E2E.Tests;

internal sealed class SystemInfoTests : ReachTests
{
    [Test]
    public async Task ReportsServerMachine()
    {
        var output = await Run("system-info");
        await Assert.That(output).Contains(Environment.MachineName);
    }
}

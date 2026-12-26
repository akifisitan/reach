namespace Reach.E2E.Tests;

internal sealed class TextToolsTests
{
    [Test]
    public async Task EncodesWithoutRunningDaemons()
    {
        await using var session = ReachFixture.CreateSession();
        var result = await session.Run(
            ["text", "base64-encode", "hello"],
            TestContext.Current!.Execution.CancellationToken
        );
        await Assert.That(result.Output).IsEqualTo("aGVsbG8=");
        await Assert.That(result.Error).IsEmpty();
    }
}

namespace Reach.E2E.Tests;

internal sealed class EchoTests : ReachTests
{
    [Test]
    public async Task ConcurrentRequestsReceiveTheirOwnReplies()
    {
        await Task.WhenAll(
            Enumerable
                .Range(0, 4)
                .Select(async i =>
                {
                    var message = $"concurrent-{i}-{Guid.NewGuid():N}";
                    var output = await Run("echo", "-m", message, "--poll-ms", "10");
                    await Assert.That(output).Contains($"echo: {message}");
                })
        );
    }
}

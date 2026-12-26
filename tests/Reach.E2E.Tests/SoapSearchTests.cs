namespace Reach.E2E.Tests;

internal sealed class SoapSearchTests : ReachTests
{
    [Test]
    public async Task FindsBothEnvelopesInLiveLog()
    {
        var metadata = Path.Combine(Fixture.Session.Root, "metadata.json");
        await File.WriteAllTextAsync(
            metadata,
            """
            [{"Name":"application","TeamName":"team","UK":"","ACI":"","SearchTerm":"","LogSearchPattern":"","LogPath":"logs","Servers":["server1"],"ArchiveDirectoryName":"application"}]
            """,
            Token
        );
        var logs = Directory.CreateDirectory(Path.Combine(Fixture.Session.Root, "server1", "logs"));
        var log = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "trace.log"),
            Token
        );
        await File.WriteAllTextAsync(Path.Combine(logs.FullName, "trace.log"), log, Token);
        var now = DateTimeOffset.UtcNow;
        var start = await Run(
            "soap-search",
            "start",
            "--siid",
            "fixture-complete",
            "--application",
            "application",
            "--servers",
            "server1",
            "--strategy",
            "Live",
            "--start-time",
            now.AddHours(-1).ToString("O"),
            "--end-time",
            now.AddHours(1).ToString("O")
        );
        var output = await Poll("soap-search", start);
        await Assert.That(output).StartsWith("Complete");
        await Assert.That(output).Contains("<ns12:field57>");
        await Assert.That(output).Contains("</ns14:Body>");
    }
}

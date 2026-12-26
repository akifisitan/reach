using TUnit.Core.Interfaces;

namespace Reach.E2E.Tests;

internal sealed class ReachFixture : IAsyncInitializer, IAsyncDisposable
{
    public DevSession Session { get; } = CreateSession();

    public static DevSession CreateSession() =>
        new(configuration: new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name);

    public async Task InitializeAsync()
    {
        Session.KeepLogs = true;
        Session.Configuration["SoapSearch__MetadataFilePath"] = Path.Combine(
            Session.Root,
            "metadata.json"
        );
        Session.Configuration["SoapSearch__LiveServerBasePath"] = Session.Root;
        await Session.Start(CancellationToken.None);
        Session.KeepLogs = false;
    }

    public ValueTask DisposeAsync() => Session.DisposeAsync();
}

internal abstract class ReachTests
{
    [ClassDataSource<ReachFixture>(Shared = SharedType.PerTestSession)]
    public required ReachFixture Fixture { get; init; }

    protected static CancellationToken Token => TestContext.Current!.Execution.CancellationToken;

    [After(Test)]
    public void PreserveFailureLogs(TestContext context)
    {
        if (context.Execution.Result?.State == TestState.Failed)
        {
            Fixture.Session.KeepLogs = true;
            Console.WriteLine($"Session logs: {Fixture.Session.Root}");
        }
    }

    protected async Task<string> Run(params string[] args) =>
        (await Fixture.Session.Run(args, Token)).Output;

    protected async Task<string> Poll(string command, string submission)
    {
        var id = submission.Trim().Split(' ')[^1];
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        while (true)
        {
            var result = await Fixture.Session.Run(
                [command, "status", "--correlation-id", id],
                timeout.Token
            );
            if (
                !result.Output.StartsWith("Ongoing", StringComparison.Ordinal)
                && !result.Output.StartsWith("Result: Ongoing", StringComparison.Ordinal)
            )
            {
                return result.Output;
            }
            await Task.Delay(100, timeout.Token);
        }
    }
}

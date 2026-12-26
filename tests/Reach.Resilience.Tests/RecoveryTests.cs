using Microsoft.Data.Sqlite;

namespace Reach.Resilience.Tests;

[NotInParallel]
internal sealed class RecoveryTests : IAsyncDisposable
{
    private static CancellationToken Token => TestContext.Current!.Execution.CancellationToken;
    private readonly DevSession session = new(
        configuration: new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name
    )
    {
        KeepLogs = true,
    };

    [After(Test)]
    public void Cleanup()
    {
        session.KeepLogs = TestContext.Current!.Execution.Result?.State != TestState.Passed;
    }

    public ValueTask DisposeAsync() => session.DisposeAsync();

    private async Task<long> Scalar(string profile, string sql)
    {
        var path = Path.Combine(session.Root, profile, "db", "reach.db");
        await using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            }.ToString()
        );
        await connection.OpenAsync(Token);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (long)(await command.ExecuteScalarAsync(Token) ?? 0L);
    }

    private static async Task Until(Func<Task<bool>> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while (!await condition())
        {
            await Task.Delay(100, timeout.Token);
        }
    }

    [Test]
    public async Task UnavailableRelayRejectsSubmission()
    {
        await using var proxy = new RelayProxy(session.Record) { RejectCommands = true };
        await session.Start(Token, proxy: proxy.Start);
        var failed = await session.Run(["logsearch", "start", "-q", "error"], Token, 1);
        await Assert.That(failed.Output).Contains("could not be submitted");
        await Assert.That(proxy.CommandAttempts).IsEqualTo(4);
    }

    [Test]
    public async Task LostAcknowledgementAndDuplicateResultAreConsumedOnce()
    {
        await using var proxy = new RelayProxy(session.Record)
        {
            LoseFirstAcknowledgement = true,
            DuplicateResults = true,
        };
        await session.Start(Token, proxy: proxy.Start);
        var id = await Start();
        await Assert.That(await Wait(id)).Contains("Found 2 matches");
        await Assert.That(proxy.CommandAttempts).IsEqualTo(2);
        await Assert.That(proxy.ResultAttempts).IsEqualTo(1);
        foreach (var profile in new[] { "remote", "local" })
        {
            await Until(async () =>
                await Scalar(
                    profile,
                    "SELECT COALESCE(MAX(next_position),0) FROM confluence_relay_cursors"
                ) == 2
            );
        }
        await Assert
            .That(await Scalar("remote", "SELECT SUM(try_count) FROM relay_command_queue"))
            .IsEqualTo(1L);
        await Assert
            .That(await Scalar("local", "SELECT SUM(try_count) FROM relay_command_result_queue"))
            .IsEqualTo(1L);
    }

    [Test]
    public async Task OutboxRetriesWithoutExecutingAgain()
    {
        await using var proxy = new RelayProxy(session.Record) { RejectResults = true };
        await session.Start(Token, proxy: proxy.Start);
        var id = await Start();
        await Until(async () =>
            proxy.ResultAttempts > 0
            && await Scalar(
                "remote",
                "SELECT COUNT(*) FROM command_result_outbox WHERE status=0 AND try_count>0"
            ) == 1
        );
        await Assert.That(await Read(id)).Contains("Ongoing");
        proxy.RejectResults = false;
        await Assert.That(await Wait(id)).Contains("Found 2 matches");
        await Assert.That(proxy.ResultAttempts).IsGreaterThan(1);
        await Assert
            .That(await Scalar("remote", "SELECT SUM(try_count) FROM relay_command_queue"))
            .IsEqualTo(1L);
    }

    private async Task<string> Start(string query = "error")
    {
        var result = await session.Run(["logsearch", "start", "-q", query], Token);
        return result.Output.Trim().Split(' ')[^1];
    }

    private async Task<string> Read(string id, string operation = "status", int code = 0) =>
        (await session.Run(["logsearch", operation, "--correlation-id", id], Token, code)).Output;

    private async Task<string> Wait(string id, int code = 0)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        while (true)
        {
            var result = await session.Run(
                ["logsearch", "status", "--correlation-id", id],
                timeout.Token,
                expectedCode: null
            );
            if (!result.Output.StartsWith("Ongoing", StringComparison.Ordinal))
            {
                return await Read(id, code: code);
            }
            await Task.Delay(100, timeout.Token);
        }
    }

    [Test]
    public async Task OfflineAgentCompletesPendingSearchAfterLocalRestart()
    {
        await session.Start(Token, startRemote: false);
        var id = await Start();
        await session.RestartLocal(Token);
        await Assert.That(await Read(id)).Contains("Ongoing");
        await Assert.That(await Read(id, "results")).Contains("Ongoing");
        session.StartRemote();
        await Assert.That(await Wait(id)).Contains("Found 2 matches");
    }

    [Test]
    public async Task CompletedResultsSurviveBothRestarts()
    {
        await session.Start(Token);
        var id = await Start();
        await Assert.That(await Wait(id)).Contains("Found 2 matches");
        await session.RestartRemote(Token);
        await session.RestartLocal(Token);
        await Assert.That(await Read(id, "results")).Contains("Connection refused");
        await Assert.That(await Wait(await Start("absent"))).Contains("Found 0 matches");
    }

    [Test]
    public async Task CountsEveryMatchButReturnsOnlyTheFirstHundred()
    {
        var sampleLog = Path.Combine(session.IsolateRemote(), "sample.txt");
        await File.WriteAllLinesAsync(
            sampleLog,
            Enumerable.Range(1, 103).Select(i => $"Error {i}"),
            Token
        );
        await session.Start(Token);
        var id = await Start();
        await Assert.That(await Wait(id)).Contains("Found 103 matches");
        var details = await Read(id, "results");
        await Assert.That(details).Contains("100  Error 100");
        await Assert.That(details).DoesNotContain("101  Error");
        await Assert.That(details).Contains("Showing 100 of 103 matches.");
    }

    [Test]
    public async Task MissingLogReturnsBusinessError()
    {
        var sampleLog = Path.Combine(session.IsolateRemote(), "sample.txt");
        File.Delete(sampleLog);
        await session.Start(Token);
        await Assert.That(await Wait(await Start(), 1)).Contains("Sample log not found");
        await Assert
            .That(await Scalar("remote", "SELECT SUM(try_count) FROM relay_command_queue"))
            .IsEqualTo(1L);
    }

    [Test]
    public async Task UnexpectedReadFailureEventuallyReturnsSafeError()
    {
        var sampleLog = Path.Combine(session.IsolateRemote(), "sample.txt");
        File.Delete(sampleLog);
        Directory.CreateDirectory(sampleLog);
        session.Configuration["DurableQueueOptions__MaxTryCount"] = "3";
        session.Configuration["DurableQueueOptions__RetryDelay"] = "00:00:00.100";
        await session.Start(Token);
        await Assert
            .That(await Wait(await Start(), 1))
            .Contains("Remote execution failed after 3 attempts");
        await Assert
            .That(await Scalar("remote", "SELECT SUM(try_count) FROM relay_command_queue"))
            .IsEqualTo(3L);
    }

    [Test]
    public async Task InvalidInputRejectedWithoutSubmission()
    {
        var result = await session.Run(["logsearch", "start", "-q", "   "], Token, 1);
        await Assert.That(result.Output).Contains("Query must contain text");
    }
}

#:project ../src/Reach.Infra.Credentials/Reach.Infra.Credentials.csproj

using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using Reach.Infra.Credentials;

const string mockToken = "reach-local-mock-token";

if (args is ["-h" or "--help"])
{
    Console.WriteLine(
        """
        Usage:
          dotnet run --file scripts/dev.cs                     Run smoke tests for the examples and log search
          dotnet run --file scripts/dev.cs -- --verify         Restore tools, format, build, test, then run smoke suite
          dotnet run --file scripts/dev.cs -- <reach args...>  Run a single Reach CLI command against an isolated session
          dotnet run --file scripts/dev.cs -- --exec <cmd>     Run a custom shell command
          dotnet run --file scripts/dev.cs -- --serve          Keep daemons running in the foreground until Ctrl+C
        """
    );
    return 0;
}

var repo = Directory.GetCurrentDirectory();
if (!File.Exists(Path.Combine(repo, "Reach.slnx")))
{
    await Console.Error.WriteLineAsync("Run from the repository root.");
    return 1;
}

var ext = OperatingSystem.IsWindows() ? ".exe" : "";
var reachExe = Path.Combine(
    repo,
    "src",
    "Reach.Local.App",
    "bin",
    "Debug",
    "net10.0",
    "reach" + ext
);
var remoteExe = Path.Combine(
    repo,
    "src",
    "Reach.Remote.Agent",
    "bin",
    "Debug",
    "net10.0",
    "reachrd" + ext
);
var mockExe = Path.Combine(
    repo,
    "tools",
    "Reach.Mock.ConfluenceApi",
    "bin",
    "Debug",
    "net10.0",
    "Reach.Mock.ConfluenceApi" + ext
);

var verify = args is ["--verify"];
if (await RunBuild(verify) != 0)
{
    return 1;
}

var sessionRoot = Path.Combine(repo, ".reach", "dev", Guid.NewGuid().ToString("N")[..12]);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var daemons = new List<Process>();
var exitCode = 0;

try
{
    var mockInfo = CreateStartInfo(mockExe, ["--port", "0"], redirect: false);
    mockInfo.RedirectStandardOutput = true;
    var mock = StartSessionProcess(mockInfo);
    var mockUrl = await WaitForMock(mock, cts.Token);
    await PrepareSession(sessionRoot, mockUrl);

    if (verify || args.Length == 0)
    {
        var text = await RunCaptured(reachExe, ["text", "base64-encode", "hello"], cts.Token);
        if (text.Code != 0 || text.Output != "aGVsbG8=" || text.Error.Length != 0)
        {
            throw new InvalidOperationException(
                $"Standalone text failed ({text.Code}): {text.Output} {text.Error}"
            );
        }
    }

    var local = StartDaemon(reachExe);
    var remote = StartDaemon(remoteExe);
    await WaitUntilReady(cts.Token);

    if (args is ["--serve"])
    {
        Console.WriteLine($"REACH_SESSION_ROOT={sessionRoot}");
        Console.WriteLine($"REACH_CLI={reachExe}");
        Console.WriteLine($"REACH_MOCK_CONFLUENCE_URL={mockUrl}");
        Console.WriteLine($"PIDs: local={local.Id}, remote={remote.Id}, confluenceMock={mock.Id}");
        Console.WriteLine("Press Ctrl+C to stop.");
        try
        {
            await Task.Delay(Timeout.Infinite, cts.Token);
        }
        catch (OperationCanceledException) { }
    }
    else if (args is ["--exec", .. var execArgs])
    {
        if (execArgs.Length == 0)
        {
            await Console.Error.WriteLineAsync("Missing command after --exec.");
            exitCode = 1;
        }
        else
        {
            var command = string.Join(' ', execArgs);
            var (shell, shellArgs) = OperatingSystem.IsWindows()
                ? ("pwsh", new[] { "-NoProfile", "-Command", command })
                : ("sh", new[] { "-c", command });
            var info = CreateStartInfo(shell, shellArgs, redirect: false);
            info.Environment["PATH"] =
                Path.GetDirectoryName(reachExe) + Path.PathSeparator + info.Environment["PATH"];
            exitCode = await RunStreaming(info, cts.Token);
        }
    }
    else if (!verify && args.Length > 0)
    {
        exitCode = await RunStreaming(CreateStartInfo(reachExe, args, redirect: false), cts.Token);
    }
    else
    {
        await RunDefaultSuite(cts.Token);
        Console.WriteLine("E2E passed.");
    }
}
catch (Exception ex) when (ex is not OperationCanceledException)
{
    exitCode = 1;
    await Console.Error.WriteLineAsync(ex.Message);
    await Console.Error.WriteLineAsync($"Session logs kept at: {sessionRoot}");
}
finally
{
    foreach (var daemon in daemons)
    {
        if (!daemon.HasExited)
        {
            daemon.Kill(entireProcessTree: true);
        }
        await daemon.WaitForExitAsync(CancellationToken.None);
        daemon.Dispose();
    }

    if (exitCode == 0 && Directory.Exists(sessionRoot))
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                Directory.Delete(sessionRoot, recursive: true);
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == 5)
                {
                    await Console.Error.WriteLineAsync(
                        $"Could not remove session {sessionRoot}: {ex.Message}"
                    );
                    exitCode = 1;
                    break;
                }

                await Task.Delay(100 << attempt);
            }
        }
    }
}

return exitCode;

async Task<int> RunBuild(bool verifyAll)
{
    var commands = verifyAll
        ? new string[][]
        {
            ["tool", "restore"],
            ["csharpier", "format", "."],
            ["build"],
            ["test", "--no-build"],
        }
        : new string[][] { ["build", "scripts/dev.slnf", "--verbosity", "quiet"] };

    foreach (var command in commands)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            WorkingDirectory = repo,
        };
        foreach (var arg in command)
        {
            info.ArgumentList.Add(arg);
        }
        using var process = Process.Start(info)!;
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
        {
            return process.ExitCode;
        }
    }

    return 0;
}

async Task PrepareSession(string root, Uri mockUrl)
{
    Directory.CreateDirectory(root);

    await WriteConfig(Path.Combine(root, "confluence.json"), json =>
    {
        json.WriteString("BaseUrl", mockUrl.AbsoluteUri);
        json.WriteNumber("LocalToRemotePageId", 1);
        json.WriteNumber("RemoteToLocalPageId", 2);
        json.WriteNumber("PollDelayMs", 500);
        json.WriteNumber("BatchLimit", 100);
    });
    var credentialStore = new DataProtectionCredentialFileStore(
        Path.Combine(root, "confluence.credential"),
        Path.Combine(root, "credential-keys"),
        "Reach.ConfluenceCredential.v1"
    );
    credentialStore.Save(mockToken);

    var commands = Path.Combine(root, "commands.jsonl");
    var results = Path.Combine(root, "results.jsonl");
    await File.WriteAllTextAsync(commands, "");
    await File.WriteAllTextAsync(results, "");
    await WriteConfig(Path.Combine(root, "local-file.json"), json =>
    {
        json.WriteString("LocalToRemoteFilePath", commands);
        json.WriteString("RemoteToLocalFilePath", results);
        json.WriteNumber("PollDelayMs", 10);
    });
}

static async Task WriteConfig(string path, Action<Utf8JsonWriter> writeProperties)
{
    await using var stream = File.Create(path);
    await using var json = new Utf8JsonWriter(stream);
    json.WriteStartObject();
    writeProperties(json);
    json.WriteEndObject();
}

ProcessStartInfo CreateStartInfo(string fileName, string[] arguments, bool redirect)
{
    var info = new ProcessStartInfo(fileName)
    {
        UseShellExecute = false,
        RedirectStandardOutput = redirect,
        RedirectStandardError = redirect,
        WorkingDirectory = repo,
    };
    foreach (var arg in arguments)
    {
        info.ArgumentList.Add(arg);
    }

    info.Environment["REACH_SESSION_ROOT"] = sessionRoot;
    info.Environment["REACH_CLI"] = reachExe;
    info.Environment["REACH_CONFIG_CommandResultOutboxOptions__ProcessingLease"] = "00:00:00.250";
    info.Environment["REACH_CONFIG_WorkerPollingOptions__IdleDelayMs"] = "10";
    info.Environment["REACH_CONFIG_WorkerPollingOptions__IdleJitterMs"] = "0";
    info.Environment["REACH_CONFIG_WorkerPollingOptions__ErrorDelayMs"] = "10";
    info.Environment["REACH_CONFIG_WorkerPollingOptions__ErrorJitterMs"] = "0";
    info.Environment["REACH_CONFIG_WorkerPollingOptions__RelayRecoveryDelayMs"] = "10";
    info.Environment["REACH_CONFIG_WorkerPollingOptions__RelayRecoveryJitterMs"] = "0";
    info.Environment["REACH_CONFIG_EchoOptions__ExecutionDelayMs"] = "0";
    return info;
}

Process StartDaemon(string exe)
{
    var info = CreateStartInfo(exe, ["serve"], redirect: true);
    var process = StartSessionProcess(info);
    // Drain pipes so child processes never block on full stdout/stderr buffers.
    _ = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
    _ = process.StandardError.ReadToEndAsync(CancellationToken.None);
    return process;
}

Process StartSessionProcess(ProcessStartInfo info)
{
    var process = Process.Start(info)!;
    daemons.Add(process);
    return process;
}

async Task<Uri> WaitForMock(Process mock, CancellationToken ct)
{
    const string addressPrefix = "REACH_MOCK_CONFLUENCE_URL=";
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(TimeSpan.FromSeconds(30));

    try
    {
        while (await mock.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
        {
            if (!line.StartsWith(addressPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            _ = mock.StandardOutput.ReadToEndAsync(CancellationToken.None);
            var url = new Uri(line[addressPrefix.Length..]);
            using var client = new HttpClient { BaseAddress = url };
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                mockToken
            );
            using var response = await client.GetAsync(
                "confluence/rest/api/user/current",
                timeout.Token
            );
            response.EnsureSuccessStatusCode();
            return url;
        }
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
        throw new TimeoutException("The Confluence mock did not become ready within 30 seconds.");
    }

    throw new InvalidOperationException("The Confluence mock exited before reporting its URL.");
}

static async Task<int> RunStreaming(ProcessStartInfo info, CancellationToken ct)
{
    using var process = Process.Start(info)!;
    await process.WaitForExitAsync(ct);
    return process.ExitCode;
}

async Task<(int Code, string Output, string Error)> RunCaptured(
    string fileName,
    string[] arguments,
    CancellationToken ct
)
{
    using var process = Process.Start(CreateStartInfo(fileName, arguments, redirect: true))!;
    var stdout = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
    var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(TimeSpan.FromSeconds(30));
    try
    {
        await process.WaitForExitAsync(timeout.Token);
    }
    catch (Exception ex)
    {
        process.Kill(entireProcessTree: true);
        await process.WaitForExitAsync(CancellationToken.None);
        if (ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"{fileName} {arguments[0]} timed out after 30 seconds.",
                ex
            );
        }

        throw;
    }

    return (process.ExitCode, await stdout, await stderr);
}

async Task WaitUntilReady(CancellationToken ct)
{
    var deadline = DateTime.UtcNow.AddSeconds(30);
    while (DateTime.UtcNow < deadline)
    {
        if (daemons.Any(p => p.HasExited))
        {
            throw new InvalidOperationException("A daemon exited during startup.");
        }

        var health = await RunCaptured(reachExe, ["health"], ct);
        if (health.Code == 0)
        {
            return;
        }

        await Task.Delay(100, ct);
    }

    throw new TimeoutException("Local server did not become ready.");
}

async Task RunDefaultSuite(CancellationToken ct)
{
    async Task CheckOutput(string[] command, string expected)
    {
        var result = await RunCaptured(reachExe, command, ct);
        if (result.Code != 0 || !result.Output.Contains(expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"{string.Join(' ', command)} failed ({result.Code}): {result.Output} {result.Error}"
            );
        }
    }

    await CheckOutput(["system-info"], "Server Uptime:");
    await CheckOutput(["clock", "--samples", "2", "--poll-ms", "10"], "Lowest-latency estimate");
    const string url = "https://example.com";
    await CheckOutput(["bookmarks", "add", "--name", "Docs", "--url", url], "Added bookmark");
    await CheckOutput(["bookmarks", "get", "--name", "docs"], $"Docs: {url}");
    await CheckOutput(["bookmarks", "list"], $"Docs: {url}");
    await CheckOutput(["bookmarks", "remove", "--name", "Docs"], "Removed bookmark");

    await Task.WhenAll(
        Enumerable
            .Range(0, 4)
            .Select(async i =>
            {
                var message = $"concurrent-{i}-{Guid.NewGuid():N}";
                var result = await RunCaptured(
                    reachExe,
                    ["echo", "-m", message, "--poll-ms", "10"],
                    ct
                );
                var ok =
                    result.Code == 0
                    && result
                        .Output.Split('\n')
                        .Any(line => line.TrimEnd() == $"Received from remote: echo: {message}");
                if (!ok)
                {
                    throw new InvalidOperationException(
                        $"Echo failed ({result.Code}): {result.Output} {result.Error}"
                    );
                }
            })
    );

    var start = await RunCaptured(reachExe, ["search", "start", "-s", "app", "-q", "error"], ct);
    var prefix = "Can poll with ";
    var correlationId = start
        .Output.Split('\n')
        .Select(line => line.Trim())
        .FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal))
        ?[prefix.Length..];
    if (start.Code != 0 || string.IsNullOrWhiteSpace(correlationId))
    {
        throw new InvalidOperationException(
            $"Search start failed ({start.Code}): {start.Output} {start.Error}"
        );
    }

    var deadline = DateTime.UtcNow.AddSeconds(30);
    while (DateTime.UtcNow < deadline)
    {
        var status = await RunCaptured(
            reachExe,
            ["search", "status", "--correlation-id", correlationId],
            ct
        );
        if (status.Code != 0)
        {
            throw new InvalidOperationException(
                $"Search status failed ({status.Code}): {status.Output} {status.Error}"
            );
        }

        if (status.Output.Contains("Success", StringComparison.Ordinal))
        {
            return;
        }

        await Task.Delay(100, ct);
    }

    throw new TimeoutException($"Search {correlationId} did not complete in time.");
}

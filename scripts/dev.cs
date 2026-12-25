using System.Diagnostics;
using System.Text.Json;

if (args is ["-h" or "--help"])
{
    Console.WriteLine(
        """
        Usage:
          dotnet run --file scripts/dev.cs                     Run default smoke suite (concurrent echo + search)
          dotnet run --file scripts/dev.cs -- --verify         Restore tools, format, build, test, then run smoke suite
          dotnet run --file scripts/dev.cs -- <reach args...>  Run a single Reach CLI command against an isolated session
          dotnet run --file scripts/dev.cs -- --exec <cmd>     Run a custom shell command
          dotnet run --file scripts/dev.cs -- --serve          Keep daemons running in the foreground until Ctrl+C
          dotnet run --file scripts/dev.cs -- --no-build ...   Reuse existing Debug binaries for a fresh session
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

var skipBuild = args is ["--no-build", ..];
if (skipBuild)
{
    args = args[1..];
    if (args is ["--verify", ..])
    {
        await Console.Error.WriteLineAsync("--verify requires a build. Remove --no-build.");
        return 1;
    }
    if (!File.Exists(reachExe) || !File.Exists(remoteExe))
    {
        await Console.Error.WriteLineAsync("Missing Debug binaries. Run once without --no-build.");
        return 1;
    }
}

var verify = args is ["--verify"];
if (!skipBuild && await RunBuild(verify) != 0)
{
    return 1;
}

var sessionRoot = Path.Combine(repo, ".reach", "dev", Guid.NewGuid().ToString("N")[..12]);
await PrepareSession(sessionRoot);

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
    var local = StartDaemon(reachExe);
    var remote = StartDaemon(remoteExe);
    await WaitUntilReady(cts.Token);

    if (args is ["--serve"])
    {
        Console.WriteLine($"REACH_SESSION_ROOT={sessionRoot}");
        Console.WriteLine($"REACH_CLI={reachExe}");
        Console.WriteLine($"PIDs: local={local.Id}, remote={remote.Id}");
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
        : new string[][]
        {
            ["build", "src/Reach.Local.App", "--verbosity", "quiet"],
            ["build", "src/Reach.Remote.Agent", "--verbosity", "quiet"],
        };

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

async Task PrepareSession(string root)
{
    Directory.CreateDirectory(root);

    var commands = Path.Combine(root, "commands.jsonl");
    var results = Path.Combine(root, "results.jsonl");
    await File.WriteAllTextAsync(commands, "");
    await File.WriteAllTextAsync(results, "");
    await using var stream = File.Create(Path.Combine(root, "local-file.json"));
    await using var json = new Utf8JsonWriter(stream);
    json.WriteStartObject();
    json.WriteString("LocalToRemoteFilePath", commands);
    json.WriteString("RemoteToLocalFilePath", results);
    json.WriteNumber("PollDelayMs", 10);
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
    var process = Process.Start(info)!;
    // Drain pipes so child processes never block on full stdout/stderr buffers.
    _ = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
    _ = process.StandardError.ReadToEndAsync(CancellationToken.None);
    daemons.Add(process);
    return process;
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

using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using Reach.Infra.Credentials;

internal sealed class DevSession : IAsyncDisposable
{
    private const string mockToken = "reach-local-mock-token";
    private readonly List<Process> daemons = [];
    private readonly string repo;
    private readonly string reachExe;
    private string remoteExe;
    private Process? local;
    private Process? remote;

    public string IsolateRemote()
    {
        var source = Path.GetDirectoryName(remoteExe)!;
        var target = Directory.CreateDirectory(Path.Combine(Root, "agent")).FullName;
        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }
        remoteExe = Path.Combine(target, Path.GetFileName(remoteExe));
        return target;
    }

    public void StartRemote()
    {
        if (remote is { HasExited: false })
        {
            throw new InvalidOperationException("Agent already running.");
        }
        remote = StartDaemon(remoteExe);
    }

    private async Task Stop(Process process, CancellationToken ct)
    {
        Record($"Stopping {process.Id}");
        process.Kill(entireProcessTree: true);
        await process.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromSeconds(15), ct);
        daemons.Remove(process);
        process.Dispose();
    }

    public async Task RestartRemote(CancellationToken ct)
    {
        await Stop(remote!, ct);
        remote = null;
        StartRemote();
    }

    public async Task RestartLocal(CancellationToken ct)
    {
        await Stop(local!, ct);
        local = StartDaemon(reachExe);
        await WaitUntilReady(ct);
    }

    private readonly string mockExe;
    public string Root { get; }
    public bool KeepLogs { get; set; }
    public Dictionary<string, string> Configuration { get; } = new();

    public DevSession(string? workingDirectory = null, string configuration = "Debug")
    {
        var directory = new DirectoryInfo(workingDirectory ?? AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Reach.slnx")))
        {
            directory = directory.Parent;
        }
        repo = directory?.FullName
            ?? throw new InvalidOperationException("Cannot find Reach.slnx.");
        Root = Path.Combine(repo, ".reach", "dev", Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(Root);
        var ext = OperatingSystem.IsWindows() ? ".exe" : "";
        string Binary(string project, string name) =>
            Path.Combine(repo, project, "bin", configuration, "net10.0", name + ext);
        reachExe = Binary("src/Reach.Local.App", "reach");
        remoteExe = Binary("src/Reach.Remote.Agent", "reachrd");
        mockExe = Binary("tools/Reach.Mock.ConfluenceApi", "Reach.Mock.ConfluenceApi");
    }

    public async Task Start(
        CancellationToken ct,
        bool printDetails = false,
        bool startRemote = true,
        Func<Uri, CancellationToken, Task<Uri>>? proxy = null
    )
    {
        var mockInfo = CreateStartInfo(mockExe, ["--port", "0"], redirect: false);
        mockInfo.RedirectStandardOutput = true;
        var mock = StartSessionProcess(mockInfo);
        var mockUrl = await WaitForMock(mock, ct);
        await PrepareSession(Root, proxy is null ? mockUrl : await proxy(mockUrl, ct));
        local = StartDaemon(reachExe);
        if (startRemote)
        {
            StartRemote();
        }
        await WaitUntilReady(ct);
        if (printDetails)
        {
            Console.WriteLine($"REACH_SESSION_ROOT={Root}");
            Console.WriteLine($"REACH_CLI={reachExe}");
            Console.WriteLine($"REACH_MOCK_CONFLUENCE_URL={mockUrl}");
            Console.WriteLine(
                $"PIDs: local={local.Id}, remote={remote?.Id}, confluenceMock={mock.Id}"
            );
        }
    }

    public async Task<(string Output, string Error)> Run(
        string[] args,
        CancellationToken ct,
        int? expectedCode = 0
    )
    {
        Record($"Running {string.Join(' ', args.Take(2))}");
        var result = await RunCaptured(reachExe, args, ct);
        if (expectedCode.HasValue && result.Code != expectedCode)
        {
            throw new InvalidOperationException(
                $"reach {string.Join(' ', args)} exited with {result.Code}, expected {expectedCode}. {result.Output} {result.Error}"
            );
        }
        return (result.Output, result.Error);
    }

    public async Task<int> Forward(string[] args, CancellationToken ct)
    {
        if (args is ["--exec", .. var execArgs])
        {
            if (execArgs.Length == 0)
            {
                throw new ArgumentException("Missing command after --exec.");
            }
            var command = string.Join(' ', execArgs);
            var (shell, shellArgs) = OperatingSystem.IsWindows()
                ? ("pwsh", new[] { "-NoProfile", "-Command", command })
                : ("sh", new[] { "-c", command });
            var info = CreateStartInfo(shell, shellArgs, redirect: false);
            info.Environment["PATH"] =
                Path.GetDirectoryName(reachExe) + Path.PathSeparator + info.Environment["PATH"];
            return await RunStreaming(info, ct);
        }
        return await RunStreaming(CreateStartInfo(reachExe, args, false), ct);
    }

    public async ValueTask DisposeAsync()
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

        if (KeepLogs)
        {
            await Console.Error.WriteLineAsync($"Session logs kept at: {Root}");
        }
        if (!KeepLogs && Directory.Exists(Root))
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    Directory.Delete(Root, recursive: true);
                    break;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    if (attempt == 5)
                    {
                        throw;
                    }

                    await Task.Delay(100 << attempt);
                }
            }
        }
    }

    private async Task PrepareSession(string root, Uri mockUrl)
    {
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

    private static async Task WriteConfig(string path, Action<Utf8JsonWriter> writeProperties)
    {
        await using var stream = File.Create(path);
        await using var json = new Utf8JsonWriter(stream);
        json.WriteStartObject();
        writeProperties(json);
        json.WriteEndObject();
    }

    private ProcessStartInfo CreateStartInfo(string fileName, string[] arguments, bool redirect)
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

        info.Environment["REACH_SESSION_ROOT"] = Root;
        info.Environment["REACH_CLI"] = reachExe;
        info.Environment["REACH_CONFIG_CommandResultOutboxOptions__ProcessingLease"] =
            "00:00:00.250";
        info.Environment["REACH_CONFIG_WorkerPollingOptions__IdleDelayMs"] = "10";
        info.Environment["REACH_CONFIG_WorkerPollingOptions__IdleJitterMs"] = "0";
        info.Environment["REACH_CONFIG_WorkerPollingOptions__ErrorDelayMs"] = "10";
        info.Environment["REACH_CONFIG_WorkerPollingOptions__ErrorJitterMs"] = "0";
        info.Environment["REACH_CONFIG_WorkerPollingOptions__RelayRecoveryDelayMs"] = "10";
        info.Environment["REACH_CONFIG_WorkerPollingOptions__RelayRecoveryJitterMs"] = "0";
        info.Environment["REACH_CONFIG_EchoOptions__ExecutionDelayMs"] = "0";
        foreach (var (key, value) in Configuration)
        {
            info.Environment["REACH_CONFIG_" + key] = value;
        }
        return info;
    }

    private Process StartDaemon(string exe)
    {
        var info = CreateStartInfo(exe, ["serve"], redirect: true);
        var process = StartSessionProcess(info);
        // Drain pipes so child processes never block on full stdout/stderr buffers.
        _ = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        _ = process.StandardError.ReadToEndAsync(CancellationToken.None);
        return process;
    }

    private readonly Lock actionLock = new();

    public void Record(string action)
    {
        lock (actionLock)
        {
            File.AppendAllText(
                Path.Combine(Root, "actions.log"),
                $"{DateTimeOffset.UtcNow:O} {action}{Environment.NewLine}"
            );
        }
    }

    private Process StartSessionProcess(ProcessStartInfo info)
    {
        var process = Process.Start(info)!;
        daemons.Add(process);
        Record($"Started {Path.GetFileName(info.FileName)} {process.Id}");
        return process;
    }

    private async Task<Uri> WaitForMock(Process mock, CancellationToken ct)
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
            throw new TimeoutException(
                "The Confluence mock did not become ready within 30 seconds."
            );
        }

        throw new InvalidOperationException("The Confluence mock exited before reporting its URL.");
    }

    private static async Task<int> RunStreaming(ProcessStartInfo info, CancellationToken ct)
    {
        using var process = Process.Start(info)!;
        try
        {
            await process.WaitForExitAsync(ct);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        return process.ExitCode;
    }

    private async Task<(int Code, string Output, string Error)> RunCaptured(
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

    private async Task WaitUntilReady(CancellationToken ct)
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
}

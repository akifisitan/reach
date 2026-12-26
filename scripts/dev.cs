#!/usr/bin/env dotnet
#:project ../src/Reach.Infra.Credentials/Reach.Infra.Credentials.csproj
#:include dev-session.cs

using System.Diagnostics;

if (args is ["-h" or "--help"])
{
    Console.WriteLine(
        """
        dotnet run --file scripts/dev.cs                     Start an isolated session until Ctrl+C
        dotnet run --file scripts/dev.cs -- <reach args...>  Run a Reach command
        dotnet run --file scripts/dev.cs -- --exec <cmd>     Run a shell command
        """
    );
    return 0;
}

if (args is ["--verify"])
{
    using var verify = Process.Start("dotnet", "run --file scripts/verify.cs");
    await verify.WaitForExitAsync();
    return verify.ExitCode;
}

using var build = Process.Start("dotnet", "build scripts/dev.slnf --verbosity quiet");
await build.WaitForExitAsync();
if (build.ExitCode != 0)
{
    return build.ExitCode;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

await using var session = new DevSession(Directory.GetCurrentDirectory());
try
{
    await session.Start(cts.Token, printDetails: args is [] or ["--serve"]);
    if (args is [] or ["--serve"])
    {
        Console.WriteLine("Press Ctrl+C to stop.");
        await Task.Delay(Timeout.Infinite, cts.Token);
    }

    var code = await session.Forward(args, cts.Token);
    session.KeepLogs = code != 0;
    return code;
}
catch (OperationCanceledException) when (cts.IsCancellationRequested)
{
    return 0;
}
catch (Exception ex)
{
    session.KeepLogs = true;
    await Console.Error.WriteLineAsync(ex.Message);
    return 1;
}

#!/usr/bin/env dotnet
using System.Diagnostics;

var commands = new[]
{
    "tool restore",
    "csharpier format .",
    "build",
    "test --no-build --project tests/Reach.Module.Tests",
    "test --no-build --project tests/Reach.E2E.Tests",
};

if (args.Contains("--resilience"))
{
    commands = [.. commands, "test --no-build --project tests/Reach.Resilience.Tests"];
}
foreach (var command in commands)
{
    Console.WriteLine($"dotnet {command}");
    using var process = Process.Start("dotnet", command);
    await process.WaitForExitAsync();
    if (process.ExitCode != 0)
    {
        return process.ExitCode;
    }
}
return 0;

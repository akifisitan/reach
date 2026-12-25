# reach

Reach sends commands from a local CLI to a remote agent through a relay and brings the results back.

## Quick start

Install the .NET 10 SDK, then run this from the repository root to try Echo on one machine.

```powershell
dotnet run --file scripts/dev.cs -- echo -m hello --poll-ms 10
```

The dev runner builds both executables, starts the local server and remote agent, and connects them through temporary relay files. Look for this reply in the output.

```text
Received from remote: echo: hello
```

The runner stops both processes when the command finishes and removes the session directory on success.

## Architecture

`reach` (CLI) ⇄ local RPC pipe ⇄ `reach serve` ⇄ file relay ⇄ `reachrd serve`

Outside the dev runner, configure the relay once on each machine. Both sides need access to the same two files, one for commands and one for results.

| Machine | Configure the relay | Start the daemon |
| --- | --- | --- |
| Local | `reach setup relay` | `reach serve` |
| Remote | `reachrd setup relay` | `reachrd serve` |

Leave both daemons running in the foreground. Open another terminal on the local machine to run commands such as `reach echo -m hello`.

## Development

### Verify changes

```powershell
dotnet run --file scripts/dev.cs -- --verify
```

This restores local tools, **formats files in place**, builds the solution, runs module tests, then checks concurrent Echo requests and a LogSearch job through both daemons.

To repeat the same module tests after a successful Debug build, run the test assembly directly. This skips project discovery and compilation.

```sh
dotnet tests/Reach.Module.Tests/bin/Debug/net10.0/Reach.Module.Tests.dll
```

This runs only the existing module test binary. After edits, rebuild with `dotnet test` or run the full verification above.

For a shorter feedback loop, run `dotnet test` for [module logic](tests/README.md) alone or `dotnet run --file scripts/dev.cs` for the smoke tests alone.

### Debug the daemons

```powershell
dotnet run --file scripts/dev.cs -- --serve
```

Attach your debugger to the printed process IDs. To use the same session from another terminal, set `REACH_SESSION_ROOT` there to the printed path and run the executable shown as `REACH_CLI`. Press Ctrl+C in the runner terminal to stop both daemons.

### Run several commands in one session

Each runner invocation creates a fresh session. Use `--exec` to run several commands together. This example checks the server and sends a message if the check succeeds.

```sh
dotnet run --file scripts/dev.cs -- --exec "reach health && reach echo -m hello --poll-ms 10"
```

The runner puts the freshly built `reach` first on the child shell's `PATH` and sets `REACH_SESSION_ROOT` and `REACH_CLI` for that session.

## Configuration

The dev runner creates sessions under `.reach/dev/`. If a command fails, look in the session's `cli/logs/`, `local/logs/` and `remote/logs/` directories.

Outside the runner, set `REACH_SESSION_ROOT` to an absolute directory to isolate databases, relay configuration and the local RPC pipe from the default application data.

Reach loads settings in this order. Later values override earlier ones.

1. `local/config.json` for the CLI and server or `remote/config.json` for the agent, under the session or application data directory.
2. `config.json` beside the executable.
3. Environment variables prefixed with `REACH_CONFIG_`. Use `__` between sections, as in `REACH_CONFIG_EchoOptions__ExecutionDelayMs`.

## Publishing

Publish `Reach.Local.App` (`reach`) and `Reach.Remote.Agent` (`reachrd`) as trimmed, single-file executables for `win-x64` by default.

```powershell
./publish.ps1
```

To compile both executables with native AOT, run the following command.

```powershell
./publish.ps1 -Mode Aot
```

Use `-Runtime` to target another platform.

```powershell
./publish.ps1 -Mode Regular -Runtime linux-x64
```

The script writes each package to `artifacts/publish/<Mode>/<Runtime>/<ProjectName>` and excludes `.pdb` and `.xml` files.

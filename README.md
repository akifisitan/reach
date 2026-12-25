# reach

Reach sends commands from a local CLI to a remote agent through a relay and brings the results back.

## Quick start

Install the .NET 10 SDK, then run this from the repository root to try Echo on one machine.

```powershell
dotnet run --file scripts/dev.cs -- echo -m hello --poll-ms 10
```

The dev runner builds and starts the local server, remote agent, and a loopback Confluence API mock. The daemons exchange commands and results through comments on the mock's two pages. Look for this reply in the output.

```text
Received from remote: echo: hello
```

The runner stops the daemons and the mock when the command finishes and removes the session directory on success.

## Architecture

`reach` (CLI) ⇄ local RPC pipe ⇄ `reach serve` ⇄ Relay ⇄ `reachrd serve`

Create two pages on the Confluence server, one for commands and one for results. Run relay setup on each machine. Enter the same Confluence server origin and page IDs on both machines, and supply a personal access token with permission to read both pages and post comments. Reach saves the token in a protected credential file.

| Machine | Configure the relay | Start the daemon |
| --- | --- | --- |
| Local | `reach setup relay` | `reach serve` |
| Remote | `reachrd setup relay` | `reachrd serve` |

Leave both daemons running in the foreground. Open another terminal on the local machine to run commands such as `reach echo -m hello`.

## Development

### Returning a remote command result

Give each command its own result record. Reach dispatches by the exact type of
`RelayCommandResult<T>`, so two commands sharing a payload type would share a route.
The [LogSearch handler](src/Reach.Module.Example.LogSearch/Features/LogSearchStart/SearchFileCommandHandler.cs)
returns the searcher's record directly through `Success(result)`. The framework attaches the command ID.

Return `Error(message)` for an anticipated failure that should end the job. Use a message
safe to show the caller. Let cancellation and unexpected exceptions propagate to the remote
worker. Exhausting retries does not send an error to the polling client.

Register the command and result together in the module's JSON registration. For example,
`jsonTypeInfo.RegisterRelayCommand<SearchFileCommand, SearchFileResult>()` derives
`searchFile.result` from the command's `searchFile` tag. Include the command and these
three types in the source-generated JSON context for Native AOT.

```csharp
[JsonSerializable(typeof(RelayCommandResult<SearchFileResult>))]
[JsonSerializable(typeof(CommandOutcome<SearchFileResult>.Success))]
[JsonSerializable(typeof(CommandOutcome<SearchFileResult>.Error))]
```

Echo, LogSearch and SOAP each register a named local result handler. The memory and
SQLite stores register an `ICommandResultPersister<T>` that maps outcomes to store
operations. Each handler decides how to handle a missing or closed entry.

- Use `.WithStoredCommandResult<SearchFileResult>()` with a registered memory or SQLite
  store. Insert the pending ID before submitting the command. The first success or failure
  closes that entry. The handler logs and acknowledges duplicate or unknown IDs.
- Use `.WithRelayCommandResultHandler<MyHandler>()` for custom behavior. Derive from
  `RelayCommandResultHandler<RelayCommandResult<SearchFileResult>>` to receive both cases.
  Call `await persister.Store(result, cancellationToken)` to reuse the same persistence logic.
  It returns false if no pending entry matched. Make any other side effects safe to repeat.

The generic envelope changes the relay and stored result formats. Upgrade both daemons
together and use a fresh profile for development. Existing queued and stored results have
no automatic migration.

### Verify changes

```powershell
dotnet run --file scripts/dev.cs -- --verify
```

This restores local tools, **formats files in place**, builds the solution, runs module tests, then checks concurrent Echo requests and a LogSearch job through both daemons.

For a shorter feedback loop, run `dotnet test` for [module logic](tests/README.md) alone or `dotnet run --file scripts/dev.cs` for the smoke tests alone.

### Debug the daemons

```powershell
dotnet run --file scripts/dev.cs -- --serve
```

Attach your debugger to the printed process IDs. To use the same session from another terminal, set `REACH_SESSION_ROOT` there to the printed path and run the executable shown as `REACH_CLI`. The runner also prints the mock's URL. Press Ctrl+C in the runner terminal to stop the daemons and the mock.

### Run several commands in one session

Each runner invocation creates a fresh session. Use `--exec` to run several commands together. This example checks the server and sends a message if the check succeeds.

```sh
dotnet run --file scripts/dev.cs -- --exec "reach health && reach echo -m hello --poll-ms 10"
```

The runner puts the freshly built `reach` first on the child shell's `PATH` and sets `REACH_SESSION_ROOT` and `REACH_CLI` for that session.

### Local relay testing

The Confluence API mock and LocalFile relay are for local testing only.

The runner starts a fresh mock on an OS-assigned loopback port and provisions the Confluence configuration and protected dummy credential for each session. For manual setup, start the mock on its default port, 8090. Pass `-- --port 8091` to choose a different port.

```powershell
dotnet run --project tools/Reach.Mock.ConfluenceApi
```

Use `http://127.0.0.1:8090/` as the Confluence server origin, page `1` for commands, page `2` for results, and `reach-local-mock-token` as the personal access token. Both pages start empty and their comments are discarded when the mock stops.

To try LocalFile, swap the relay registration and its namespace import in `src/Reach.Hosting/ServiceCollectionExtensions.cs`, and swap the relay project reference in `src/Reach.Hosting/Reach.Hosting.csproj`. Rerun the dev runner. It also creates `local-file.json` and two empty JSONL files for each session.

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

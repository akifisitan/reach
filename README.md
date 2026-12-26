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

### Choosing where a module runs

Each host passes its `ModuleHost` to `AddReachModules(host)`. Define module and feature
extensions on `ModuleBuilder`. Register dependencies inside the callbacks for the
hosts that consume them. For example, RemoteClock shares its calculator with the CLI
and stores measurements on the local server.

```csharp
module.OnHosts([ModuleHost.LocalCli, ModuleHost.LocalServer], services =>
    services.AddSingleton<IClockCalculator, ClockCalculator>());
module.OnLocalServer(services => services.AddMemoryResultStore<ClockMeasurement>());
module.AddClockFeature();
```

Use `OnLocalCli` for CLI dependencies and `OnRemoteAgent` for remote workers.
Declare features outside these callbacks so every host can validate the full set of
handler descriptors. The builder registers CLI commands and their handlers on the CLI,
RPC and relay result handlers on the local server, and relay command handlers on the agent.
The CLI and server share RPC mappings. The server and agent share relay mappings.
A feature can use one JSON context for both transports.

### Registering a module operation

Register a handler and its source-generated JSON context together. The generic handler
base supplies the request and response types to `IWireTypeRegistry`. The registry records
the wire names once at startup. The JSON provider uses those mappings when it loads
the generated metadata. Keep JSON attributes on the context so business records and
handlers stay independent of the serializer.

For an ordinary RPC, derive `CountHandler` from `RpcHandler<CountPayload, CountResult>`.
Include both records in the context with `[JsonSerializable]`.

```csharp
module.AddFeature(feature => feature
    .WithJson(CountJsonContext.Default)
    .WithRpcHandler<CountHandler>("count"));
```

The request travels as `count` and the response as `count.result`. Each distinct wire
name needs its own type under the same base. These names stay stable across C# renames.

For a custom union, declare the cases next to the handler. Include the request, abstract
result and each case in the context. For example, the first case below travels as
`lookup.result.found`. See [the registration validation tests](tests/Reach.Module.Tests/WireRegistrationTests.cs).

```csharp
module.AddFeature(feature => feature
    .WithJson(LookupJsonContext.Default)
    .WithRpcHandler<LookupHandler>("lookup")
    .WithRpcResultCase<LookupResult, LookupResult.Found>("found")
    .WithRpcResultCase<LookupResult, LookupResult.Missing>("missing"));
```

For polling, derive from `CommandStatusHandler<TPayload, TValue>`. Use
`.WithCommandStatusHandler<LogSearchStatusHandler>("example.logSearch.status")`
to register all four cases. Include the payload, `CommandStatus<TValue>` and its cases
in the [status context](src/Reach.Module.Example.LogSearch/Features/LogSearchStatus/LogSearchStatusJsonContext.cs).
[LogSearch](src/Reach.Module.Example.LogSearch/README.md) reads one SQLite result through
two RPCs. The status RPC returns counts and the results RPC returns matching lines.
Pending jobs stay `Ongoing` until a result arrives. A CLI timeout only stops that caller from waiting.

### Returning a remote command result

Give each command its own result record. Reach dispatches by the exact type of
`RelayCommandResult<T>`, so two commands sharing a payload type would share a route.
The [LogSearch handler](src/Reach.Module.Example.LogSearch/Features/LogSearchStart/SearchFileCommandHandler.cs)
returns the searcher's record directly through `Success(result)`. The framework attaches the command ID.

Return `Error(message)` for an anticipated failure that should end the job. Use a message
safe to show the caller. Let cancellation and unexpected exceptions propagate to the remote
worker. On the last failed execution attempt, the agent puts a safe error in the same
durable outbox used for successful results. Retrying result delivery reads the outbox
without rerunning the command. An interrupted execution can still run again, so design
handlers for at-least-once execution.

The local server and agent each bind and validate their own `DurableQueueOptions`.
The default is four attempts. The delay before a retry is the base delay (10 seconds)
multiplied by the number of attempts so far. Set `REACH_CONFIG_DurableQueueOptions__MaxTryCount`
and `REACH_CONFIG_DurableQueueOptions__RetryDelay` (for example `00:00:02`) to override them.
Both values must be positive. Each application fixes its queue table name in code.

Register the start RPC with `.WithRemoteCommandRpcHandler<LogSearchStartHandler>("example.logSearch.start")`.
The [feature registration](src/Reach.Module.Example.LogSearch/Features/LogSearchStart/LogSearchStartFeatureRegistration.cs)
uses `.WithRelayCommandHandler<SearchFileCommandHandler>()` to derive `searchFile.result`
from the command's `searchFile` tag. Include the RPC payload, command and these three
types in the source-generated JSON context for Native AOT.

```csharp
[JsonSerializable(typeof(RelayCommandResult<SearchFileResult>))]
[JsonSerializable(typeof(CommandOutcome<SearchFileResult>.Success))]
[JsonSerializable(typeof(CommandOutcome<SearchFileResult>.Error))]
```

Register one local result handler per command. LogSearch uses
`.WithRelayCommandResultHandler<SearchFileCommandResultHandler>()`. Its handler derives
from `RelayCommandResultHandler<RelayCommandResult<SearchFileResult>>` and receives
both success and failure outcomes.

The memory and SQLite stores register an `ICommandResultPersister<T>`. Insert the pending
ID before submitting the command. In the handler, call `await persister.Store(result, cancellationToken)`.
The first success or failure closes the entry. The call returns false for duplicate or
unknown IDs. Each handler decides how to respond. Make any other side effects safe to repeat.

Upgrade the CLI and both daemons together. Use a fresh profile for this alpha version
if you have queued commands or persisted results from the old LogSearch schema.

### Verify changes

```powershell
dotnet run --file scripts/verify.cs
```

This restores local tools, **formats files in place**, builds the solution once, then runs the module and end-to-end suites. The E2E tests run the CLI against isolated local services and a mock Confluence server.

To also run the isolated recovery scenarios, use `dotnet run --file scripts/verify.cs -- --resilience`.

For a shorter feedback loop, run `dotnet test --project tests/Reach.Module.Tests`. See [test commands](tests/README.md) to run the E2E suite or a single scenario.

### Debug the daemons

```powershell
dotnet run --file scripts/dev.cs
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

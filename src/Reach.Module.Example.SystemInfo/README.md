# SystemInfo

Immediate local server RPC example that returns a concrete response without using the remote relay.

## Architecture

- CLI command (`SystemInfoCliCommand`) dispatches `SystemInfoCliCommandPayload` to `SystemInfoCliCommandHandler`.
- The CLI handler invokes a single local named-pipe RPC (`example.systemInfo.get`) with `SystemInfoPayload` and expects a concrete `SystemInfoResult`.
- On the local server, `SystemInfoRpcHandler` delegates to `ISystemInfoProvider`, which reads built-in .NET runtime properties (`Environment.MachineName`, `RuntimeInformation.OSDescription`, `RuntimeInformation.OSArchitecture`, `RuntimeInformation.FrameworkDescription`, `Environment.ProcessorCount`) and computes server uptime from `TimeProvider`.
- No remote agent, relay, or database table is involved.

## Commands

```
reach system-info
```

Requires the local server (`reach serve`) to be running.

## Registration

Hosting calls `module.AddExampleSystemInfoModule()` from `AddReachModules(host)`. The local server registers the system information provider and captures its start time. The CLI registers the command.

## Limitations

- `ServerStartTime` captures `TimeProvider.System.GetUtcNow()` when `AddExampleSystemInfoModule()` runs during host construction, rather than reading OS process creation time.
- Reports only the local server host, not the remote agent.

# RemoteClock

Remote command example that samples the remote agent clock, transforms remote timestamps locally into a `ClockMeasurement`, and estimates round-trip latency and clock offset.

## Architecture

- `ClockCliCommand` exposes `reach clock [--samples 1..10] [--poll-ms 10..5000]`.
- `ClockCliCommandHandler` runs sequential samples, submitting each via `example.clock.start` and polling `example.clock.poll` until completion (same loop pattern as Echo, with no shared polling abstraction).
- `ClockRpcHandler` creates a pending entry immediately before submission. Its creation time serves as the local send timestamp `T1`.
- On the remote agent, `ClockCommandHandler` captures `T2` on receive and `T3` right before returning `RemoteClockResult(T2, T3)`.
- On the local server, `ClockCommandResultHandler` captures `T4` on receive, transforms `(T1, T2, T3, T4)` into a `ClockMeasurement`, and stores it in `IResultStore<ClockMeasurement>`. It handles both `Success` and `Error` outcomes and ignores duplicate deliveries without overwriting finalized entries.
- Formulas:
  - `Latency = (T4 - T1) - (T3 - T2)`
  - `EstimatedOffset = ((T2 - T1) + (T3 - T4)) / 2` (positive means remote clock is ahead of local clock)
- When `--samples` is greater than 1, the CLI prints a summary showing the lowest-latency estimate.

## Commands

```
reach clock
reach clock --samples 3 --poll-ms 100
```

Requires both the local server (`reach serve`) and remote agent (`reachrd serve`) to be running.

## Registration

Hosting calls `module.AddExampleRemoteClockModule()` from `AddReachModules(host)`. The CLI and local server share the clock calculator. The server stores measurements and handles relay results. The agent handles the clock command.

## Limitations

- Asymmetric relay delays skew the offset estimate. Because Reach relays poll on independent intervals (for example, Confluence comment polling), outbound (`T1 -> T2`) and inbound (`T3 -> T4`) delays are rarely symmetric. The NTP offset formula assumes symmetric transport delay, so error can be up to half the delay asymmetry. Taking multiple samples and picking the lowest-latency sample reduces queuing jitter but cannot remove fixed asymmetry.
- Read-only diagnostic. This module never modifies local or remote system clocks.
- `MemoryResultStore<ClockMeasurement>` lives in memory only, so in-flight samples do not survive a local server restart.

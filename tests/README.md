# Running tests

Run these commands from the repository root.

```powershell
dotnet test --project tests/Reach.Module.Tests
dotnet test --project tests/Reach.E2E.Tests
dotnet test --project tests/Reach.E2E.Tests --treenode-filter "/*/*/SoapSearchTests/*"
```

`dotnet test` runs all projects, including the slower resilience suite. For full verification, including formatting, run `dotnet run --file scripts/verify.cs`.

## Module tests

Exercise business rules directly. [RemoteClock](Reach.Module.Tests/RemoteClock/RemoteClockTests.cs) uses known timestamps to check latency and offset. [LogSearch](Reach.Module.Tests/LogSearch/FileSearcherTests.cs) covers cancellation. Pass `TestContext.Current!.Execution.CancellationToken` to async calls unless the test controls cancellation.

[Result store tests](Reach.Module.Tests/CommandResultTests.cs) cover duplicate delivery in memory and SQLite. [Registration tests](Reach.Module.Tests/WireRegistrationTests.cs) cover invalid message graphs.

## End-to-end tests

Add a test to [Reach.E2E.Tests](Reach.E2E.Tests) for a new CLI flow. TUnit discovers it automatically. Tests derived from `ReachTests` share a [session](../scripts/dev-session.cs) and can run concurrently. Use distinct data and check the CLI output. See [Bookmarks](Reach.E2E.Tests/BookmarksTests.cs) for a local RPC and [SOAP search](Reach.E2E.Tests/SoapSearchTests.cs) for a remote job.

[TextTools](Reach.E2E.Tests/TextToolsTests.cs) runs in its own session with no daemons. Failed daemon tests report the session directory under `.reach/dev` for debugging.

## Resilience tests

```powershell
dotnet test --project tests/Reach.Resilience.Tests
dotnet run --file scripts/verify.cs -- --resilience
```

Everyday verification skips these tests. They run sequentially, with a fresh session for each scenario. The harness can start the agent late, restart either daemon at a stable checkpoint, and isolate the agent files before changing its sample log.

A loopback proxy can refuse posts, drop an acknowledgement after a successful post or duplicate a result. The tests check CLI output and read SQLite queue attempts and relay cursors to verify duplicate handling. The queue age test advances a controlled clock. The harness terminates the process after the relevant state has been persisted. These checks cover persistence across restarts. Graceful shutdown and interruptions during execution remain untested.

Failed daemon scenarios keep logs and databases under the session directory printed by the test runner. Check `actions.log` for a timeline of process starts, stops, CLI calls and relay faults.

# Running tests

Run these commands from the repository root.

```powershell
dotnet test --project tests/Reach.Module.Tests
dotnet test --project tests/Reach.E2E.Tests
dotnet test --project tests/Reach.E2E.Tests --treenode-filter "/*/*/SoapSearchTests/*"
```

`dotnet test` runs both projects. For full verification, including formatting, run `dotnet run --file scripts/verify.cs`.

## Module tests

Exercise business rules directly. [RemoteClock](Reach.Module.Tests/RemoteClock/RemoteClockTests.cs) uses known timestamps to check latency and offset. [LogSearch](Reach.Module.Tests/LogSearch/FileSearcherTests.cs) covers cancellation. Pass `TestContext.Current!.Execution.CancellationToken` to async calls unless the test controls cancellation.

[Result store tests](Reach.Module.Tests/CommandResultTests.cs) cover duplicate delivery in memory and SQLite. [Registration tests](Reach.Module.Tests/WireRegistrationTests.cs) cover invalid message graphs.

## End-to-end tests

Add a test to [Reach.E2E.Tests](Reach.E2E.Tests) for a new CLI flow. TUnit discovers it automatically. Tests derived from `ReachTests` share a [session](../scripts/dev-session.cs) and can run concurrently. Use distinct data and check the CLI output. See [Bookmarks](Reach.E2E.Tests/BookmarksTests.cs) for a local RPC and [SOAP search](Reach.E2E.Tests/SoapSearchTests.cs) for a remote job.

[TextTools](Reach.E2E.Tests/TextToolsTests.cs) runs in its own session with no daemons. Failed daemon tests report the session directory under `.reach/dev` for debugging.

# Module tests

Use [Echo](Reach.Module.Tests/Echo/EchoFormatterTests.cs) for synchronous logic and [LogSearch](Reach.Module.Tests/LogSearch/FileSearcherTests.cs) for cancellation.
Exercise business logic directly. The smoke suite covers dispatch, RPC and relay transport.
See [command result tests](Reach.Module.Tests/CommandResultTests.cs) for standard and custom handlers,
and for duplicate delivery against the memory and SQLite stores.
Pass `TestContext.Current!.Execution.CancellationToken` to async calls unless the test controls cancellation.

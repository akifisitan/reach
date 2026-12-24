# Module tests

Use [Echo](Reach.Module.Tests/Echo/EchoFormatterTests.cs) for synchronous logic and [LogSearch](Reach.Module.Tests/LogSearch/FileSearcherTests.cs) for cancellation.
Exercise business logic directly. The smoke suite covers dispatch, RPC and relay transport.
Pass `TestContext.Current!.Execution.CancellationToken` to async calls unless the test controls cancellation.

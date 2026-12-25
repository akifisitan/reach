using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Reach.Infra.Persistence;
using Reach.Module.Example.Bookmarks;
using Reach.Module.Example.Bookmarks.Features.BookmarkAdd;
using Reach.Module.Example.Bookmarks.Features.BookmarkGet;
using Reach.Module.Example.Bookmarks.Features.BookmarkList;
using Reach.Module.Example.Bookmarks.Features.BookmarkRemove;
using Reach.Module.Example.Echo;
using Reach.Module.Example.Echo.Features.Echo;
using Reach.Module.Example.LogSearch;
using Reach.Module.Example.LogSearch.Features.LogSearchStart;
using Reach.Module.Example.LogSearch.Features.LogSearchStatus;
using Reach.Module.Example.RemoteClock;
using Reach.Module.Example.RemoteClock.Features.Clock;
using Reach.Module.Example.SystemInfo;
using Reach.Module.Example.SystemInfo.Features.SystemInfo;
using Reach.Module.Example.TextTools;
using Reach.Module.SoapSearch;
using Reach.Module.SoapSearch.Features.SoapSearchStart;
using Reach.Module.SoapSearch.Features.SoapSearchStatus;
using Reach.Relay;

namespace Reach.Module.Tests;

internal sealed class WireRegistrationTests
{
    private static IServiceCollection RegisterModules(ModuleHost host) =>
        new ServiceCollection()
            .AddWireJson()
            .AddModules(host, module =>
                module
                    .AddExampleBookmarksModule()
                    .AddExampleEchoModule()
                    .AddExampleLogSearchModule()
                    .AddExampleRemoteClockModule()
                    .AddExampleSystemInfoModule()
                    .AddExampleTextToolsModule()
                    .AddSoapSearchModule()
            );

    [Test]
    [Arguments(ModuleHost.LocalCli)]
    [Arguments(ModuleHost.LocalServer)]
    [Arguments(ModuleHost.RemoteAgent)]
    public async Task HostRegistersOnlyItsOwnServices(ModuleHost host)
    {
        var services = RegisterModules(host);
        bool Has<T>() => services.Any(service => service.ServiceType == typeof(T));
        var cli = host == ModuleHost.LocalCli;
        var server = host == ModuleHost.LocalServer;
        var agent = host == ModuleHost.RemoteAgent;
        await Assert.That(Has<IRootCliCommand>()).IsEqualTo(cli);
        await Assert.That(Has<IHandler<CliCommandPayload, CliCommandResult>>()).IsEqualTo(cli);
        await Assert.That(Has<IHandler<RpcPayload, RpcResult>>()).IsEqualTo(server);
        await Assert.That(Has<IRemoteCommandRpcHandler>()).IsEqualTo(server);
        await Assert.That(Has<IHandler<RelayCommand, RelayCommandResult>>()).IsEqualTo(agent);
        await Assert.That(Has<IHandler<RelayCommandResult, Unit>>()).IsEqualTo(server);
        await Assert.That(Has<IBookmarkStore>()).IsEqualTo(server);
        await Assert.That(Has<IDbInitializable>()).IsEqualTo(server);
        await Assert.That(Has<IClockCalculator>()).IsEqualTo(!agent);
        await Assert.That(Has<IFileSearcher>()).IsEqualTo(agent);
        await using var provider = services.BuildServiceProvider();
        provider.ValidateMessageGraph();
        var options = provider.GetRequiredService<JsonSerializerOptions>();
        bool Registered<T>() => options.GetTypeInfo(typeof(T)).PolymorphismOptions is not null;
        await Assert.That(Registered<RpcPayload>()).IsEqualTo(!agent);
        await Assert.That(Registered<RpcResult>()).IsEqualTo(!agent);
        await Assert.That(Registered<RelayCommand>()).IsEqualTo(!cli);
        await Assert.That(Registered<RelayCommandResult>()).IsEqualTo(!cli);
    }

    private sealed record Route(JsonSerializerOptions Sender, JsonSerializerOptions Receiver);

    [Test]
    public async Task AllModulesRoundTripBetweenHosts()
    {
        await using var cli = RegisterModules(ModuleHost.LocalCli).BuildServiceProvider();
        await using var server = RegisterModules(ModuleHost.LocalServer).BuildServiceProvider();
        await using var agent = RegisterModules(ModuleHost.RemoteAgent).BuildServiceProvider();
        var cliOptions = cli.GetRequiredService<JsonSerializerOptions>();
        var serverOptions = server.GetRequiredService<JsonSerializerOptions>();
        var agentOptions = agent.GetRequiredService<JsonSerializerOptions>();
        var requestRoute = new Route(cliOptions, serverOptions);
        var responseRoute = new Route(serverOptions, cliOptions);
        var commandRoute = new Route(serverOptions, agentOptions);
        var resultRoute = new Route(agentOptions, serverOptions);
        var start = DateTimeOffset.UtcNow;
        var end = start.AddHours(1);
        var request = new SoapSearchRequest(
            "id",
            "app",
            ["server"],
            start,
            end,
            SoapSearchStrategy.Live
        );
        var soap = new SoapSearchResult(
            "<request/>",
            null,
            SoapSearchOutcome.Partial,
            [new("trace.log", "missing response")]
        );

        await RoundTrip<RpcPayload>(requestRoute, new EchoPayload("hello"));
        await RoundTrip<RpcPayload>(requestRoute, new EchoPollPayload("id"));
        await RoundTrip<RpcPayload>(
            requestRoute,
            new LogSearchStartPayload("query", "server", start, end)
        );
        await RoundTrip<RpcPayload>(requestRoute, new LogSearchStatusPayload("id"));
        await RoundTrip<RpcPayload>(requestRoute, new SoapSearchStartPayload(request));
        await RoundTrip<RpcPayload>(requestRoute, new SoapSearchStatusPayload("id"));
        await RoundTrip<RpcResult>(responseRoute, new RemoteCommandSubmissionResult.Accepted("id"));
        await RoundTrip<RpcResult>(
            responseRoute,
            new RemoteCommandSubmissionResult.Failed("id", new("failed", "message"))
        );
        await RoundTrip<RelayCommand>(commandRoute, new EchoCommand("id", "hello"));
        await RoundTrip<RelayCommand>(
            commandRoute,
            new SearchFileCommand("id", "query", "server", start, end)
        );
        await RoundTrip<RelayCommand>(commandRoute, new SoapSearchCommand("id", request));
        await CheckOutcomes(resultRoute, new EchoResult("hello"));
        await CheckOutcomes(resultRoute, new SearchFileResult("text", 42));
        await CheckOutcomes(resultRoute, soap);
        await CheckStatuses(responseRoute, new EchoResult("hello"), "example.echo.poll");
        await CheckStatuses(
            responseRoute,
            new LogSearchStatusSuccessResult("text"),
            "example.logSearch.status"
        );
        await CheckStatuses(responseRoute, soap, "soapSearch.status");

        var systemInfo = new SystemInfoResult(
            "dev-box",
            "Windows 11",
            "X64",
            ".NET 10.0",
            8,
            TimeSpan.FromMinutes(12)
        );
        await RoundTrip<RpcPayload>(requestRoute, new SystemInfoPayload());
        await RoundTrip<RpcResult>(responseRoute, systemInfo);

        var bookmark = new Bookmark("docs", "https://example.com", start);
        await RoundTrip<RpcPayload>(
            requestRoute,
            new BookmarkAddPayload("docs", "https://example.com")
        );
        await RoundTrip<RpcResult>(responseRoute, new BookmarkAddResult.Success(bookmark));
        await RoundTrip<BookmarkAddResult>(
            responseRoute,
            new BookmarkAddResult.AlreadyExists("docs")
        );
        await RoundTrip<BookmarkAddResult>(
            responseRoute,
            new BookmarkAddResult.InvalidInput("bad url")
        );
        await RoundTrip<RpcPayload>(requestRoute, new BookmarkGetPayload("docs"));
        await RoundTrip<RpcResult>(responseRoute, new BookmarkGetResult.Found(bookmark));
        await RoundTrip<BookmarkGetResult>(responseRoute, new BookmarkGetResult.NotFound("docs"));
        await RoundTrip<RpcPayload>(requestRoute, new BookmarkListPayload());
        await RoundTrip<RpcResult>(responseRoute, new BookmarkListResult([bookmark]));
        await RoundTrip<RpcPayload>(requestRoute, new BookmarkRemovePayload("docs"));
        await RoundTrip<RpcResult>(responseRoute, new BookmarkRemoveResult.Removed("docs"));
        await RoundTrip<BookmarkRemoveResult>(
            responseRoute,
            new BookmarkRemoveResult.NotFound("docs")
        );

        var remoteClock = new RemoteClockResult(start, start.AddMilliseconds(2));
        var measurement = new ClockMeasurement(
            start,
            start.AddMilliseconds(50),
            start.AddMilliseconds(52),
            start.AddMilliseconds(102),
            TimeSpan.FromMilliseconds(100),
            TimeSpan.Zero
        );
        await RoundTrip<RpcPayload>(requestRoute, new ClockStartPayload());
        await RoundTrip<RpcPayload>(requestRoute, new ClockPollPayload("id"));
        await RoundTrip<RelayCommand>(commandRoute, new ClockCommand("id"));
        await CheckOutcomes(resultRoute, remoteClock);
        await CheckStatuses(responseRoute, measurement, "example.clock.poll");
    }

    private static async Task CheckOutcomes<T>(Route options, T value)
        where T : class
    {
        await RoundTrip<RelayCommandResult>(
            options,
            new RelayCommandResult<T>("id", new CommandOutcome<T>.Success(value))
        );
        await RoundTrip<RelayCommandResult>(
            options,
            new RelayCommandResult<T>("id", new CommandOutcome<T>.Error("message"))
        );
    }

    private static async Task CheckStatuses<T>(Route options, T value, string rpcName)
    {
        CommandStatus<T>[] statuses =
        [
            new CommandStatus<T>.NotFound(),
            new CommandStatus<T>.Ongoing(),
            new CommandStatus<T>.Success(value),
            new CommandStatus<T>.Expired(),
            new CommandStatus<T>.Error("failed"),
        ];
        var info = (JsonTypeInfo<RpcResult>)options.Sender.GetTypeInfo(typeof(RpcResult));
        var success = JsonSerializer.SerializeToElement(new CommandStatus<T>.Success(value), info);
        await Assert
            .That(success.GetProperty("$type").GetString())
            .IsEqualTo(rpcName + ".result.success");
        foreach (var status in statuses)
        {
            await RoundTrip<RpcResult>(options, status);
            await RoundTrip(options, status);
        }
    }

    private static async Task<T> RoundTrip<T>(Route options, T value)
        where T : class
    {
        var info = (JsonTypeInfo<T>)options.Sender.GetTypeInfo(typeof(T));
        var json = JsonSerializer.Serialize(value, info);
        var receiver = (JsonTypeInfo<T>)options.Receiver.GetTypeInfo(typeof(T));
        var restored = JsonSerializer.Deserialize(json, receiver);
        await Assert.That(restored?.GetType()).IsEqualTo(value.GetType());
        var sent = JsonNode.Parse(json)!.AsObject();
        var received = JsonSerializer.SerializeToNode(restored!, receiver)!.AsObject();
        if (value is RelayCommand or RelayCommandResult)
        {
            // The receiver assigns its own timestamp.
            sent.Remove("CreatedAt");
            received.Remove("CreatedAt");
        }
        await Assert.That(JsonNode.DeepEquals(sent, received)).IsTrue();
        return restored!;
    }

    [Test]
    public async Task OrdinaryRpcSupportsConcreteAndUnionResults()
    {
        var services = new ServiceCollection();
        services
            .AddWireJson()
            .AddModules(ModuleHost.LocalServer, module =>
                module.AddFeature(feature =>
                    feature
                        .WithJson(LookupJsonContext.Default)
                        .WithRpcHandler<CountHandler>("count")
                        .WithRpcResultCase<LookupResult, LookupResult.Found>("found")
                        .WithRpcHandler<LookupHandler>("lookup")
                        .WithRpcResultCase<LookupResult, LookupResult.Missing>("missing")
                )
            );
        await using var provider = services.BuildServiceProvider();
        provider.ValidateMessageGraph();
        var local = provider.GetRequiredService<JsonSerializerOptions>();
        var options = new Route(local, local);
        var dispatcher = provider.GetRequiredService<IHandlerDispatcher<RpcPayload, RpcResult>>();
        var token = TestContext.Current!.Execution.CancellationToken;
        var count = await RoundTrip<RpcPayload>(options, new CountPayload());
        var concrete = await RoundTrip(options, await dispatcher.Handle(count, token));
        await Assert.That(concrete).IsEqualTo(new CountResult(3));
        var lookup = await RoundTrip<RpcPayload>(options, new LookupPayload());
        var union = await RoundTrip(options, await dispatcher.Handle(lookup, token));
        await Assert.That(union).IsEqualTo(new LookupResult.Missing());
        await RoundTrip<RpcResult>(options, new LookupResult.Found("hello"));
        await RoundTrip<LookupResult>(options, new LookupResult.Found("hello"));
    }

    [Test]
    public async Task StartupRejectsMissingMetadata()
    {
        var services = new ServiceCollection();
        services
            .AddWireJson()
            .AddModules(ModuleHost.LocalServer, module =>
                module.AddFeature(feature =>
                    feature
                        .WithJson(IncompleteLookupContext.Default)
                        .WithRpcHandler<LookupHandler>("lookup")
                        .WithRpcResultCase<LookupResult, LookupResult.Found>("found")
                        .WithRpcResultCase<LookupResult, LookupResult.Missing>("missing")
                )
            );
        await using var provider = services.BuildServiceProvider();
        var error = await Assert
            .That(() => provider.ValidateMessageGraph())
            .Throws<InvalidOperationException>();
        await Assert.That(error?.Message).Contains("lookup.result.missing");
    }

    [Test]
    public async Task StartupIdentifiesMissingNestedOutcome()
    {
        var services = new ServiceCollection();
        services
            .AddWireJson()
            .AddModules(ModuleHost.LocalServer, module =>
                module.AddFeature(feature =>
                    feature
                        .WithJson(IncompleteEchoContext.Default)
                        .WithRelayCommandHandler<EchoCommandHandler>()
                        .WithRelayCommandResultHandler<EchoCommandResultHandler>()
                )
            );
        await using var provider = services.BuildServiceProvider();
        var error = await Assert
            .That(() => provider.ValidateMessageGraph())
            .Throws<InvalidOperationException>();
        await Assert.That(error?.Message).Contains(nameof(EchoResult));
        await Assert.That(error?.Message).Contains("error");
    }

    [Test]
    public async Task StartupRejectsConflictingNames()
    {
        var services = new ServiceCollection();
        services
            .AddWireJson()
            .AddModules(ModuleHost.LocalServer, module =>
                module.AddFeature(feature =>
                    feature
                        .WithJson(LookupJsonContext.Default)
                        .WithRpcHandler<CountHandler>("same")
                        .WithRpcHandler<LookupHandler>("same")
                        .WithRpcResultCase<LookupResult, LookupResult.Missing>("missing")
                )
            );
        await using var provider = services.BuildServiceProvider();
        var error = await Assert
            .That(() => provider.ValidateMessageGraph())
            .Throws<InvalidOperationException>();
        await Assert.That(error?.Message).Contains("Duplicate wire name");
    }

    [Test]
    public async Task StartupRejectsTwoNamesForOneResultType()
    {
        var services = new ServiceCollection();
        services
            .AddWireJson()
            .AddModules(ModuleHost.LocalServer, module =>
                module.AddFeature(feature =>
                    feature
                        .WithJson(LookupJsonContext.Default)
                        .WithRpcHandler<CountHandler>("count")
                        .WithRpcHandler<OtherCountHandler>("other")
                )
            );
        await using var provider = services.BuildServiceProvider();
        var error = await Assert
            .That(() => provider.ValidateMessageGraph())
            .Throws<InvalidOperationException>();
        await Assert.That(error?.Message).Contains("conflicting names");
    }

    private sealed class OtherCountHandler : RpcHandler<LookupPayload, CountResult>
    {
        protected override Task<CountResult> Handle(
            LookupPayload payload,
            CancellationToken cancellationToken
        ) => Task.FromResult(new CountResult(1));
    }

    private sealed class CountHandler : RpcHandler<CountPayload, CountResult>
    {
        protected override Task<CountResult> Handle(
            CountPayload payload,
            CancellationToken cancellationToken
        ) => Task.FromResult(new CountResult(3));
    }

    private sealed class LookupHandler : RpcHandler<LookupPayload, LookupResult>
    {
        protected override Task<LookupResult> Handle(
            LookupPayload payload,
            CancellationToken cancellationToken
        ) => Task.FromResult<LookupResult>(new LookupResult.Missing());
    }
}

internal sealed record CountPayload : RpcPayload;

internal sealed record CountResult(int Count) : RpcResult;

internal sealed record LookupPayload : RpcPayload;

internal abstract record LookupResult : RpcResult
{
    internal sealed record Found(string Value) : LookupResult;

    internal sealed record Missing : LookupResult;
}

[JsonSerializable(typeof(CountPayload))]
[JsonSerializable(typeof(CountResult))]
[JsonSerializable(typeof(LookupPayload))]
[JsonSerializable(typeof(LookupResult))]
[JsonSerializable(typeof(LookupResult.Found))]
[JsonSerializable(typeof(LookupResult.Missing))]
internal sealed partial class LookupJsonContext : JsonSerializerContext;

[JsonSerializable(typeof(LookupPayload))]
[JsonSerializable(typeof(LookupResult))]
[JsonSerializable(typeof(LookupResult.Found))]
internal sealed partial class IncompleteLookupContext : JsonSerializerContext;

[JsonSerializable(typeof(EchoCommand))]
[JsonSerializable(typeof(RelayCommandResult<EchoResult>))]
[JsonSerializable(typeof(CommandOutcome<EchoResult>.Success))]
internal sealed partial class IncompleteEchoContext : JsonSerializerContext;

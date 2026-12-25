using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Reach.Module.Example.Echo;
using Reach.Module.Example.Echo.Features.Echo;
using Reach.Module.Example.LogSearch;
using Reach.Module.Example.LogSearch.Features.LogSearchStart;
using Reach.Module.Example.LogSearch.Features.LogSearchStatus;
using Reach.Module.SoapSearch;
using Reach.Module.SoapSearch.Features.SoapSearchStart;
using Reach.Module.SoapSearch.Features.SoapSearchStatus;
using Reach.Relay;

namespace Reach.Module.Tests;

internal sealed class WireRegistrationTests
{
    [Test]
    public async Task AllModulesShareTheSameWireOptions()
    {
        await using var provider = new ServiceCollection()
            .AddWireJson()
            .AddExampleEchoModule()
            .AddExampleLogSearchModule()
            .AddSoapSearchModule()
            .BuildServiceProvider();
        provider.ValidateMessageGraph();
        var options = provider.GetRequiredService<JsonSerializerOptions>();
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

        await RoundTrip<RpcPayload>(options, new EchoPayload("hello"));
        await RoundTrip<RpcPayload>(options, new EchoPollPayload("id"));
        await RoundTrip<RpcPayload>(
            options,
            new LogSearchStartPayload("query", "server", start, end)
        );
        await RoundTrip<RpcPayload>(options, new LogSearchStatusPayload("id"));
        await RoundTrip<RpcPayload>(options, new SoapSearchStartPayload(request));
        await RoundTrip<RpcPayload>(options, new SoapSearchStatusPayload("id"));
        await RoundTrip<RpcResult>(options, new RemoteCommandSubmissionResult.Accepted("id"));
        await RoundTrip<RpcResult>(
            options,
            new RemoteCommandSubmissionResult.Failed("id", new("failed", "message"))
        );
        await RoundTrip<RelayCommand>(options, new EchoCommand("id", "hello"));
        await RoundTrip<RelayCommand>(
            options,
            new SearchFileCommand("id", "query", "server", start, end)
        );
        await RoundTrip<RelayCommand>(options, new SoapSearchCommand("id", request));
        await CheckOutcomes(options, new EchoResult("hello"));
        await CheckOutcomes(options, new SearchFileResult("text", 42));
        await CheckOutcomes(options, soap);
        await CheckStatuses(options, new EchoResult("hello"), "example.echo.poll");
        await CheckStatuses(
            options,
            new LogSearchStatusSuccessResult("text"),
            "example.logSearch.status"
        );
        await CheckStatuses(options, soap, "soapSearch.status");
    }

    private static async Task CheckOutcomes<T>(JsonSerializerOptions options, T value)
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

    private static async Task CheckStatuses<T>(
        JsonSerializerOptions options,
        T value,
        string rpcName
    )
    {
        CommandStatus<T>[] statuses =
        [
            new CommandStatus<T>.NotFound(),
            new CommandStatus<T>.Ongoing(),
            new CommandStatus<T>.Success(value),
            new CommandStatus<T>.Expired(),
            new CommandStatus<T>.Error("failed"),
        ];
        var info = (JsonTypeInfo<RpcResult>)options.GetTypeInfo(typeof(RpcResult));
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

    private static async Task<T> RoundTrip<T>(JsonSerializerOptions options, T value)
        where T : class
    {
        var info = (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T));
        var json = JsonSerializer.Serialize(value, info);
        var restored = JsonSerializer.Deserialize(json, info);
        await Assert.That(restored?.GetType()).IsEqualTo(value.GetType());
        var sent = JsonNode.Parse(json)!.AsObject();
        var received = JsonSerializer.SerializeToNode(restored!, info)!.AsObject();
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
            .AddFeature(feature =>
                feature
                    .WithJson(LookupJsonContext.Default)
                    .WithRpcHandler<CountHandler>("count")
                    .WithRpcResultCase<LookupResult, LookupResult.Found>("found")
                    .WithRpcHandler<LookupHandler>("lookup")
                    .WithRpcResultCase<LookupResult, LookupResult.Missing>("missing")
            );
        await using var provider = services.BuildServiceProvider();
        provider.ValidateMessageGraph();
        var options = provider.GetRequiredService<JsonSerializerOptions>();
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
            .AddFeature(feature =>
                feature
                    .WithJson(IncompleteLookupContext.Default)
                    .WithRpcHandler<LookupHandler>("lookup")
                    .WithRpcResultCase<LookupResult, LookupResult.Found>("found")
                    .WithRpcResultCase<LookupResult, LookupResult.Missing>("missing")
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
            .AddFeature(feature =>
                feature
                    .WithJson(IncompleteEchoContext.Default)
                    .WithRelayCommandHandler<EchoCommandHandler>()
                    .WithRelayCommandResultHandler<EchoCommandResultHandler>()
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
            .AddFeature(feature =>
                feature
                    .WithJson(LookupJsonContext.Default)
                    .WithRpcHandler<CountHandler>("same")
                    .WithRpcHandler<LookupHandler>("same")
                    .WithRpcResultCase<LookupResult, LookupResult.Missing>("missing")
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
            .AddFeature(feature =>
                feature
                    .WithJson(LookupJsonContext.Default)
                    .WithRpcHandler<CountHandler>("count")
                    .WithRpcHandler<OtherCountHandler>("other")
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

using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Reach.Module.Example.Echo.Features.Echo;
using Reach.Module.SoapSearch.Features.SoapSearchStart;
using Reach.Relay;

namespace Reach.Module.Tests;

internal sealed class WireRegistrationTests
{
    [Test]
    [Arguments(ModuleHost.LocalServer, 0)]
    [Arguments(ModuleHost.RemoteAgent, 0)]
    [Arguments(ModuleHost.LocalCli, 0)]
    [Arguments(ModuleHost.LocalServer, 2)]
    public async Task StartupRequiresExactlyOneResultHandler(ModuleHost host, int count)
    {
        var services = new ServiceCollection();
        services.AddWireJson();
        services.AddModules(host, module =>
            module.AddFeature(feature =>
            {
                feature
                    .WithJson(SoapSearchStartJsonContext.Default)
                    .WithRelayCommandHandler<SoapSearchCommandHandler>();
                for (var i = 0; i < count; i++)
                {
                    feature.WithRelayCommandResultHandler<SoapSearchCommandResultHandler>();
                }
            })
        );

        await using var provider = services.BuildServiceProvider();
        var error = await Assert
            .That(() => provider.ValidateMessageGraph())
            .Throws<InvalidOperationException>();
        await Assert
            .That(error?.Message)
            .Contains(count == 0 ? "No result handler" : "Multiple handlers");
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

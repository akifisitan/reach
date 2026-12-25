using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Reach.Module.SoapSearch;
using Reach.Module.SoapSearch.Features.SoapSearchStart;
using Reach.Relay;

namespace Reach.Module.Tests.SoapSearch;

internal sealed class SoapSearchWireTests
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
    public async Task RoundTripsCommandsAndEnvelopeResultsThroughWireRegistration()
    {
        var services = new ServiceCollection();
        services
            .AddWireJson()
            .AddModules(ModuleHost.LocalServer, module => module.AddSoapSearchModule());
        await using var provider = services.BuildServiceProvider();
        provider.ValidateMessageGraph();
        var options = provider.GetRequiredService<JsonSerializerOptions>();
        var command = new SoapSearchCommand(
            "job-id",
            new(
                "siid",
                "app",
                ["server"],
                DateTimeOffset.UtcNow.AddHours(-1),
                DateTimeOffset.UtcNow,
                SoapSearchStrategy.Both
            )
        );
        var commandInfo = (JsonTypeInfo<RelayCommand>)options.GetTypeInfo(typeof(RelayCommand));
        var serialized = JsonSerializer.Serialize(command, commandInfo);
        var deserialized = (SoapSearchCommand)JsonSerializer.Deserialize(serialized, commandInfo)!;
        await Assert.That(deserialized.Request.Siid).IsEqualTo("siid");
        await Assert.That(deserialized.Id).IsEqualTo("job-id");

        var envelope = "<a xmlns='urn:example'>\n  &amp;&#x41;\n</a>";
        var result = new CommandStatus<SoapSearchResult>.Success(
            new(envelope, null, SoapSearchOutcome.Partial, [new("file.log", "Missing response")])
        );
        var relayInfo =
            (JsonTypeInfo<RelayCommandResult>)options.GetTypeInfo(typeof(RelayCommandResult));
        var success = new RelayCommandResult<SoapSearchResult>(
            command.Id,
            new CommandOutcome<SoapSearchResult>.Success(result.Value)
        );
        var successJson = JsonSerializer.Serialize(success, relayInfo);
        using var document = JsonDocument.Parse(successJson);
        await Assert
            .That(document.RootElement.GetProperty("Kind").GetString())
            .IsEqualTo(SoapSearchCommand.Kind + ".result");
        var completed =
            (RelayCommandResult<SoapSearchResult>)
                JsonSerializer.Deserialize(successJson, relayInfo)!;
        await Assert
            .That(((CommandOutcome<SoapSearchResult>.Success)completed.Outcome).Value.Request)
            .IsEqualTo(envelope);
        await Assert.That(completed.CommandId).IsEqualTo(command.Id);

        var error = new RelayCommandResult<SoapSearchResult>(
            command.Id,
            new CommandOutcome<SoapSearchResult>.Error("Invalid settings")
        );
        var errorJson = JsonSerializer.Serialize(error, relayInfo);
        var failed =
            (RelayCommandResult<SoapSearchResult>)JsonSerializer.Deserialize(errorJson, relayInfo)!;
        await Assert
            .That(((CommandOutcome<SoapSearchResult>.Error)failed.Outcome).Message)
            .IsEqualTo("Invalid settings");
        await Assert.That(failed.CommandId).IsEqualTo(command.Id);

        var resultInfo = (JsonTypeInfo<RpcResult>)options.GetTypeInfo(typeof(RpcResult));
        var json = JsonSerializer.Serialize(result, resultInfo);
        var restored = (CommandStatus<SoapSearchResult>.Success)
            JsonSerializer.Deserialize(json, resultInfo)!;
        await Assert.That(restored.Value.Request).IsEqualTo(envelope);
        await Assert.That(restored.Value.Response).IsNull();
        await Assert.That(restored.Value.Errors.Count).IsEqualTo(1);
    }
}

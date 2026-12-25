using Reach.Relay;

namespace Reach.Module.Example.Echo.Features.Echo;

internal sealed partial class EchoJsonRegistration : IWireJsonRegistration
{
    public IJsonTypeInfoResolver Resolver => EchoJsonSerializerContext.Default;

    public void Configure(JsonTypeInfo jsonTypeInfo)
    {
        jsonTypeInfo.RegisterDerivedType<RpcPayload, EchoPayload>("example.echo.start");
        jsonTypeInfo.RegisterRelayCommand<EchoCommand, EchoResult>();
    }

    [JsonSerializable(typeof(EchoPayload))]
    [JsonSerializable(typeof(EchoCommand))]
    [JsonSerializable(typeof(RelayCommandResult<EchoResult>))]
    [JsonSerializable(typeof(CommandOutcome<EchoResult>.Success))]
    [JsonSerializable(typeof(CommandOutcome<EchoResult>.Error))]
    private sealed partial class EchoJsonSerializerContext : JsonSerializerContext;
}

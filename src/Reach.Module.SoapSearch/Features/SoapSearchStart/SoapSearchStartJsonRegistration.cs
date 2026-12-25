using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Reach.Relay;

namespace Reach.Module.SoapSearch.Features.SoapSearchStart;

internal sealed partial class SoapSearchStartJsonRegistration : IWireJsonRegistration
{
    public IJsonTypeInfoResolver Resolver =>
        SoapSearchStartJsonContext.Default.WithAddedModifier(ConfigureOutcome);

    public void Configure(JsonTypeInfo jsonTypeInfo)
    {
        jsonTypeInfo.RegisterDerivedType<RpcPayload, SoapSearchStartPayload>("soapSearch.start");
        jsonTypeInfo.RegisterWireRecord<RelayCommand, SoapSearchCommand>();
        jsonTypeInfo.RegisterWireRecord<RelayCommandResult, SoapSearchCommandResult>();
    }

    private static void ConfigureOutcome(JsonTypeInfo jsonTypeInfo)
    {
        jsonTypeInfo.RegisterDerivedType<
            SoapSearchCommandOutcome,
            SoapSearchCommandOutcome.Success
        >("success");
        jsonTypeInfo.RegisterDerivedType<SoapSearchCommandOutcome, SoapSearchCommandOutcome.Error>(
            "error"
        );
    }

    [JsonSerializable(typeof(SoapSearchStartPayload))]
    [JsonSerializable(typeof(SoapSearchCommand))]
    [JsonSerializable(typeof(SoapSearchCommandResult))]
    [JsonSerializable(typeof(SoapSearchCommandOutcome))]
    [JsonSerializable(typeof(SoapSearchCommandOutcome.Success))]
    [JsonSerializable(typeof(SoapSearchCommandOutcome.Error))]
    private sealed partial class SoapSearchStartJsonContext : JsonSerializerContext;
}

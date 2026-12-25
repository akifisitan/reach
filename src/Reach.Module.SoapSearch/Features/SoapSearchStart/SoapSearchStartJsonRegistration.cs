using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Reach.Relay;

namespace Reach.Module.SoapSearch.Features.SoapSearchStart;

internal sealed partial class SoapSearchStartJsonRegistration : IWireJsonRegistration
{
    public IJsonTypeInfoResolver Resolver => SoapSearchStartJsonContext.Default;

    public void Configure(JsonTypeInfo jsonTypeInfo)
    {
        jsonTypeInfo.RegisterDerivedType<RpcPayload, SoapSearchStartPayload>("soapSearch.start");
        jsonTypeInfo.RegisterRelayCommand<SoapSearchCommand, SoapSearchResult>();
    }

    [JsonSerializable(typeof(SoapSearchStartPayload))]
    [JsonSerializable(typeof(SoapSearchCommand))]
    [JsonSerializable(typeof(RelayCommandResult<SoapSearchResult>))]
    [JsonSerializable(typeof(CommandOutcome<SoapSearchResult>.Success))]
    [JsonSerializable(typeof(CommandOutcome<SoapSearchResult>.Error))]
    private sealed partial class SoapSearchStartJsonContext : JsonSerializerContext;
}

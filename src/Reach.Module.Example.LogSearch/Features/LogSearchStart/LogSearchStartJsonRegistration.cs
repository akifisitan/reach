using Reach.Relay;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStart;

internal sealed partial class LogSearchStartJsonRegistration : IWireJsonRegistration
{
    public IJsonTypeInfoResolver Resolver => LogSearchStartJsonSerializerContext.Default;

    public void Configure(JsonTypeInfo jsonTypeInfo)
    {
        jsonTypeInfo.RegisterDerivedType<RpcPayload, LogSearchStartPayload>(
            "example.logSearch.start"
        );
        jsonTypeInfo.RegisterRelayCommand<SearchFileCommand, SearchFileResult>();
    }

    [JsonSerializable(typeof(LogSearchStartPayload))]
    [JsonSerializable(typeof(SearchFileCommand))]
    [JsonSerializable(typeof(RelayCommandResult<SearchFileResult>))]
    [JsonSerializable(typeof(CommandOutcome<SearchFileResult>.Success))]
    [JsonSerializable(typeof(CommandOutcome<SearchFileResult>.Error))]
    private sealed partial class LogSearchStartJsonSerializerContext : JsonSerializerContext;
}

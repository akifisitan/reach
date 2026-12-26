using Reach.Relay;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStart;

internal sealed record LogSearchStartCliCommandPayload(string Query) : CliCommandPayload;

internal sealed record LogSearchStartCliCommandResult(int StatusCode)
    : CliCommandResult(StatusCode);

internal sealed record LogSearchStartPayload(string Query) : RpcPayload;

internal sealed record SearchFileCommand(string Id, string Query) : RelayCommand(Id), IWireRecord
{
    public static string Kind => "searchFile";
}

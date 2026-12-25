using System.CommandLine;

namespace Reach.Module.SoapSearch.Features.SoapSearchStatus;

internal sealed class SoapSearchStatusCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var status = new Command("status", "Get SOAP search results");
        var id = new Option<string>("--correlation-id") { Required = true };
        status.Add(id);
        status.SetPayloadAction(
            parse => new SoapSearchStatusCliPayload(parse.GetRequiredValue(id)),
            executor
        );
        command.Subcommands.Add(status);
    }
}

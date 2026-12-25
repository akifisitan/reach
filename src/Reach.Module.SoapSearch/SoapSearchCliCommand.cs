using System.CommandLine;
using Reach.Module.SoapSearch.Features.SoapSearchStart;
using Reach.Module.SoapSearch.Features.SoapSearchStatus;

namespace Reach.Module.SoapSearch;

internal sealed class SoapSearchCliCommand : IRootCliCommand
{
    private readonly SoapSearchStartCliCommand _start;
    private readonly SoapSearchStatusCliCommand _status;

    public SoapSearchCliCommand(SoapSearchStartCliCommand start, SoapSearchStatusCliCommand status)
    {
        _start = start;
        _status = status;
    }

    public Command CreateCommand(ICliCommandExecutor executor)
    {
        var command = new Command(
            "soap-search",
            "Find SOAP request and response envelopes by SIID"
        );
        _start.AddTo(command, executor);
        _status.AddTo(command, executor);
        return command;
    }
}

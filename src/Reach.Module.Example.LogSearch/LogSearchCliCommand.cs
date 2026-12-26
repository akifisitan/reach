using System.CommandLine;
using Reach.Module.Example.LogSearch.Features.LogSearchStart;
using Reach.Module.Example.LogSearch.Features.LogSearchStatus;

namespace Reach.Module.Example.LogSearch;

internal sealed class LogSearchCliCommand : IRootCliCommand
{
    private readonly LogSearchStartCliCommand _searchStart;
    private readonly LogSearchStatusCliCommand _searchStatus;

    public LogSearchCliCommand(
        LogSearchStartCliCommand searchStartCliCommand,
        LogSearchStatusCliCommand searchStatusCliCommand
    )
    {
        _searchStart = searchStartCliCommand;
        _searchStatus = searchStatusCliCommand;
    }

    public Command CreateCommand(ICliCommandExecutor executor)
    {
        var command = new Command("logsearch", "Search files and check search job status");
        _searchStart.AddTo(command, executor);
        _searchStatus.AddTo(command, executor);
        return command;
    }
}

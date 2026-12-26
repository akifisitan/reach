using System.CommandLine;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStart;

internal sealed class LogSearchStartCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var searchStartCommand = new Command("start", "Search in log");

        command.Subcommands.Add(searchStartCommand);

        var queryOption = new Option<string>("--query", "-q")
        {
            Description = "Query to search for",
            Required = true,
        };

        searchStartCommand.Add(queryOption);
        searchStartCommand.SetPayloadAction(
            parseResult => new LogSearchStartCliCommandPayload(
                parseResult.GetRequiredValue(queryOption)
            ),
            executor
        );
    }
}

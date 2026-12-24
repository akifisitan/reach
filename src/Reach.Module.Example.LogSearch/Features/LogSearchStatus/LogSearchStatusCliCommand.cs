using System.CommandLine;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

internal sealed class LogSearchStatusCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var searchStatusCommand = new Command("status", "Search status");

        command.Subcommands.Add(searchStatusCommand);

        var correlationIdOption = new Option<string>("--correlation-id")
        {
            Description = "Correlation Id",
            Required = true,
        };

        searchStatusCommand.Add(correlationIdOption);

        searchStatusCommand.SetPayloadAction(
            parseResult => new LogSearchStatusCliCommandPayload(
                parseResult.GetRequiredValue(correlationIdOption)
            ),
            executor
        );
    }
}

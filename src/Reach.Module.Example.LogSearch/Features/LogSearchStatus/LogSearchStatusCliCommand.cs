using System.CommandLine;

namespace Reach.Module.Example.LogSearch.Features.LogSearchStatus;

internal sealed class LogSearchStatusCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        foreach (var showResults in new[] { false, true })
        {
            var searchStatusCommand = showResults
                ? new Command("results", "Show matching lines")
                : new Command("status", "Show search summary");

            command.Subcommands.Add(searchStatusCommand);

            var correlationIdOption = new Option<string>("--correlation-id")
            {
                Description = "Correlation Id",
                Required = true,
            };

            searchStatusCommand.Add(correlationIdOption);

            searchStatusCommand.SetPayloadAction(
                parseResult => new LogSearchStatusCliCommandPayload(
                    parseResult.GetRequiredValue(correlationIdOption),
                    showResults
                ),
                executor
            );
        }
    }
}

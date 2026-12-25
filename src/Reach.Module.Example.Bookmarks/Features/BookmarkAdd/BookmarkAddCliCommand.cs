using System.CommandLine;

namespace Reach.Module.Example.Bookmarks.Features.BookmarkAdd;

internal sealed class BookmarkAddCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var addCommand = new Command("add", "Add a new bookmark");

        var nameOption = new Option<string>("--name", "-n")
        {
            Description = "Unique bookmark name (case-insensitive)",
            Required = true,
        };

        var urlOption = new Option<string>("--url", "-u")
        {
            Description = "Absolute HTTP or HTTPS URL",
            Required = true,
        };

        addCommand.Add(nameOption);
        addCommand.Add(urlOption);

        addCommand.SetPayloadAction(
            parseResult => new BookmarkAddCliCommandPayload(
                parseResult.GetRequiredValue(nameOption),
                parseResult.GetRequiredValue(urlOption)
            ),
            executor
        );

        command.Subcommands.Add(addCommand);
    }
}

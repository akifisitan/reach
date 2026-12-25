using System.CommandLine;

namespace Reach.Module.Example.Bookmarks.Features.BookmarkGet;

internal sealed class BookmarkGetCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var getCommand = new Command("get", "Get a bookmark by name");

        var nameOption = new Option<string>("--name", "-n")
        {
            Description = "Bookmark name (case-insensitive)",
            Required = true,
        };

        getCommand.Add(nameOption);

        getCommand.SetPayloadAction(
            parseResult => new BookmarkGetCliCommandPayload(
                parseResult.GetRequiredValue(nameOption)
            ),
            executor
        );

        command.Subcommands.Add(getCommand);
    }
}

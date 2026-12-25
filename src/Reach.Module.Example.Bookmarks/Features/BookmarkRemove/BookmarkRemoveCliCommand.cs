using System.CommandLine;

namespace Reach.Module.Example.Bookmarks.Features.BookmarkRemove;

internal sealed class BookmarkRemoveCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var removeCommand = new Command("remove", "Remove a bookmark by name");

        var nameOption = new Option<string>("--name", "-n")
        {
            Description = "Bookmark name (case-insensitive)",
            Required = true,
        };

        removeCommand.Add(nameOption);

        removeCommand.SetPayloadAction(
            parseResult => new BookmarkRemoveCliCommandPayload(
                parseResult.GetRequiredValue(nameOption)
            ),
            executor
        );

        command.Subcommands.Add(removeCommand);
    }
}

using System.CommandLine;

namespace Reach.Module.Example.Bookmarks.Features.BookmarkList;

internal sealed class BookmarkListCliCommand : IChildCliCommand
{
    public void AddTo(Command command, ICliCommandExecutor executor)
    {
        var listCommand = new Command("list", "List all saved bookmarks alphabetically");

        listCommand.SetPayloadAction(static _ => new BookmarkListCliCommandPayload(), executor);

        command.Subcommands.Add(listCommand);
    }
}

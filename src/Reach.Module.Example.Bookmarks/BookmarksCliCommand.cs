using System.CommandLine;
using Reach.Module.Example.Bookmarks.Features.BookmarkAdd;
using Reach.Module.Example.Bookmarks.Features.BookmarkGet;
using Reach.Module.Example.Bookmarks.Features.BookmarkList;
using Reach.Module.Example.Bookmarks.Features.BookmarkRemove;

namespace Reach.Module.Example.Bookmarks;

internal sealed class BookmarksCliCommand : IRootCliCommand
{
    private readonly BookmarkAddCliCommand _addCommand;
    private readonly BookmarkGetCliCommand _getCommand;
    private readonly BookmarkListCliCommand _listCommand;
    private readonly BookmarkRemoveCliCommand _removeCommand;

    public BookmarksCliCommand(
        BookmarkAddCliCommand addCommand,
        BookmarkGetCliCommand getCommand,
        BookmarkListCliCommand listCommand,
        BookmarkRemoveCliCommand removeCommand
    )
    {
        _addCommand = addCommand;
        _getCommand = getCommand;
        _listCommand = listCommand;
        _removeCommand = removeCommand;
    }

    public Command CreateCommand(ICliCommandExecutor executor)
    {
        var command = new Command("bookmarks", "Manage local URL bookmarks");
        _addCommand.AddTo(command, executor);
        _getCommand.AddTo(command, executor);
        _listCommand.AddTo(command, executor);
        _removeCommand.AddTo(command, executor);
        return command;
    }
}

namespace Reach.Module.Example.Bookmarks.Features.BookmarkList;

internal sealed record BookmarkListCliCommandPayload : CliCommandPayload;

internal sealed record BookmarkListCliCommandResult(int StatusCode) : CliCommandResult(StatusCode);

internal sealed record BookmarkListPayload : RpcPayload;

internal sealed record BookmarkListResult(IReadOnlyList<Bookmark> Bookmarks) : RpcResult;

namespace Reach.Module.Example.Bookmarks.Features.BookmarkRemove;

internal sealed record BookmarkRemoveCliCommandPayload(string Name) : CliCommandPayload;

internal sealed record BookmarkRemoveCliCommandResult(int StatusCode)
    : CliCommandResult(StatusCode);

internal sealed record BookmarkRemovePayload(string Name) : RpcPayload;

internal abstract record BookmarkRemoveResult : RpcResult
{
    private BookmarkRemoveResult() { }

    internal sealed record Removed(string Name) : BookmarkRemoveResult;

    internal sealed record NotFound(string Name) : BookmarkRemoveResult;
}

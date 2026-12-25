namespace Reach.Module.Example.Bookmarks.Features.BookmarkGet;

internal sealed record BookmarkGetCliCommandPayload(string Name) : CliCommandPayload;

internal sealed record BookmarkGetCliCommandResult(int StatusCode) : CliCommandResult(StatusCode);

internal sealed record BookmarkGetPayload(string Name) : RpcPayload;

internal abstract record BookmarkGetResult : RpcResult
{
    private BookmarkGetResult() { }

    internal sealed record Found(Bookmark Bookmark) : BookmarkGetResult;

    internal sealed record NotFound(string Name) : BookmarkGetResult;
}

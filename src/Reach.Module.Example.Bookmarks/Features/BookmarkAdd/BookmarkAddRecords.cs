namespace Reach.Module.Example.Bookmarks.Features.BookmarkAdd;

internal sealed record BookmarkAddCliCommandPayload(string Name, string Url) : CliCommandPayload;

internal sealed record BookmarkAddCliCommandResult(int StatusCode) : CliCommandResult(StatusCode);

internal sealed record BookmarkAddPayload(string Name, string Url) : RpcPayload;

internal abstract record BookmarkAddResult : RpcResult
{
    private BookmarkAddResult() { }

    internal sealed record Success(Bookmark Bookmark) : BookmarkAddResult;

    internal sealed record AlreadyExists(string Name) : BookmarkAddResult;

    internal sealed record InvalidInput(string Message) : BookmarkAddResult;
}

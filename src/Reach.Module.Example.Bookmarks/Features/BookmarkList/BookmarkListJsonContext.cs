namespace Reach.Module.Example.Bookmarks.Features.BookmarkList;

[JsonSerializable(typeof(BookmarkListPayload))]
[JsonSerializable(typeof(BookmarkListResult))]
internal sealed partial class BookmarkListJsonContext : JsonSerializerContext;

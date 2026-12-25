namespace Reach.Module.Example.Bookmarks.Features.BookmarkRemove;

[JsonSerializable(typeof(BookmarkRemovePayload))]
[JsonSerializable(typeof(BookmarkRemoveResult))]
[JsonSerializable(typeof(BookmarkRemoveResult.Removed))]
[JsonSerializable(typeof(BookmarkRemoveResult.NotFound))]
internal sealed partial class BookmarkRemoveJsonContext : JsonSerializerContext;

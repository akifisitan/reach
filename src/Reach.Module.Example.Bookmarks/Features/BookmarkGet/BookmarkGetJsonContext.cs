namespace Reach.Module.Example.Bookmarks.Features.BookmarkGet;

[JsonSerializable(typeof(BookmarkGetPayload))]
[JsonSerializable(typeof(BookmarkGetResult))]
[JsonSerializable(typeof(BookmarkGetResult.Found))]
[JsonSerializable(typeof(BookmarkGetResult.NotFound))]
internal sealed partial class BookmarkGetJsonContext : JsonSerializerContext;

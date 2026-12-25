namespace Reach.Module.Example.Bookmarks.Features.BookmarkAdd;

[JsonSerializable(typeof(BookmarkAddPayload))]
[JsonSerializable(typeof(BookmarkAddResult))]
[JsonSerializable(typeof(BookmarkAddResult.Success))]
[JsonSerializable(typeof(BookmarkAddResult.AlreadyExists))]
[JsonSerializable(typeof(BookmarkAddResult.InvalidInput))]
internal sealed partial class BookmarkAddJsonContext : JsonSerializerContext;

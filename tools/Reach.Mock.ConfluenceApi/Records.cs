using System.Text.Json.Serialization;

namespace Reach.Mock.ConfluenceApi;

internal sealed record MockUser(string Type, string Username, string UserKey, string DisplayName);

internal sealed record Content(string Id, string Type, string Status, string Title);

internal sealed record CreateComment(string? Type, CommentContainer? Container, StorageBody? Body);

internal sealed record CommentContainer(long Id, string? Type);

internal sealed record StorageBody(StorageValue? Storage);

internal sealed record StorageValue(string? Value, string? Representation);

internal sealed record Comment(string Id, CommentBody Body, CommentHistory History);

internal sealed record CommentBody(CommentView View);

internal sealed record CommentView(string Value, string Representation);

internal sealed record CommentHistory(bool Latest, MockUser CreatedBy, DateTimeOffset CreatedDate);

internal sealed record CommentBatch(List<Comment> Comments, bool HasMore);

internal sealed record CommentPage(
    List<Comment> Results,
    int Start,
    int Limit,
    int Size,
    [property: JsonPropertyName("_links")] CommentLinks Links
);

internal sealed record CommentLinks(string Self, string Base, string Context, string? Next);

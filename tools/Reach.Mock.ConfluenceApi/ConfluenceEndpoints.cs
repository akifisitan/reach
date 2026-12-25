namespace Reach.Mock.ConfluenceApi;

internal static class ConfluenceEndpoints
{
    private static readonly MockUser CurrentUser = new(
        "known",
        "reach-mock",
        "reach-mock",
        "Reach Mock"
    );

    public static void MapConfluenceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/confluence/rest/api");
        api.MapGet("/user/current", () => CurrentUser);
        api.MapGet("/content/{pageId}", GetPage);
        api.MapPost("/content", AddComment);
        api.MapGet("/content/{pageId}/child/comment", ListComments);
    }

    private static IResult GetPage(long pageId, MockPages pages) =>
        pages.HasPage(pageId)
            ? Results.Ok(new Content(pageId.ToString(), "page", "current", $"Relay page {pageId}"))
            : Results.NotFound();

    private static IResult AddComment(CreateComment request, MockPages pages)
    {
        if (
            request
            is not {
                Type: "comment",
                Container: { Type: "page", Id: > 0 },
                Body.Storage: { Representation: "storage", Value: { } value },
            }
        )
        {
            return Results.BadRequest();
        }

        var comment = pages.Append(request.Container.Id, value, CurrentUser);
        return comment is null
            ? Results.NotFound()
            : Results.Ok(new Content(comment.Id, "comment", "current", "Comment"));
    }

    private static IResult ListComments(
        long pageId,
        int? start,
        int? limit,
        MockPages pages,
        HttpRequest request
    )
    {
        var offset = start ?? 0;
        var pageSize = limit ?? 100;
        if (offset < 0 || pageSize <= 0)
        {
            return Results.BadRequest();
        }

        var batch = pages.Read(pageId, offset, pageSize);
        if (batch is null)
        {
            return Results.NotFound();
        }

        var next = batch.HasMore ? NextPage(request, offset + batch.Comments.Count) : null;
        var links = new CommentLinks(
            request.Path.ToString() + request.QueryString,
            $"{request.Scheme}://{request.Host}",
            "/confluence",
            next
        );
        return Results.Ok(
            new CommentPage(batch.Comments, offset, pageSize, batch.Comments.Count, links)
        );
    }

    private static string NextPage(HttpRequest request, int start)
    {
        var query = request.Query.ToDictionary(
            pair => pair.Key,
            pair => pair.Value,
            StringComparer.OrdinalIgnoreCase
        );
        query["start"] = start.ToString();
        return request.Path.ToString() + QueryString.Create(query);
    }
}

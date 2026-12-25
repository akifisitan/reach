using System.Globalization;
using System.Net;

namespace Reach.Mock.ConfluenceApi;

internal sealed class MockPages
{
    private readonly Lock _gate = new();
    private readonly Dictionary<long, List<Comment>> _comments = new() { [1] = [], [2] = [] };
    private long _lastContentId = 2;

    public bool HasPage(long pageId) => _comments.ContainsKey(pageId);

    public Comment? Append(long pageId, string value, MockUser author)
    {
        if (!_comments.TryGetValue(pageId, out var comments))
        {
            return null;
        }

        lock (_gate)
        {
            var comment = new Comment(
                (++_lastContentId).ToString(CultureInfo.InvariantCulture),
                new CommentBody(new CommentView($"<p>{WebUtility.HtmlEncode(value)}</p>", "view")),
                new CommentHistory(true, author, DateTimeOffset.UtcNow)
            );
            comments.Add(comment);
            return comment;
        }
    }

    public CommentBatch? Read(long pageId, int start, int limit)
    {
        if (!_comments.TryGetValue(pageId, out var comments))
        {
            return null;
        }

        lock (_gate)
        {
            var count = Math.Min(limit, Math.Max(0, comments.Count - start));
            var results = count == 0 ? [] : comments.GetRange(start, count);
            return new CommentBatch(results, start + count < comments.Count);
        }
    }
}

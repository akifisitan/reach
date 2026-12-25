namespace Reach.Module.Example.Bookmarks;

internal interface IBookmarkValidator
{
    bool TryValidate(
        string name,
        string url,
        out string normalizedName,
        out string normalizedUrl,
        out string? error
    );
}

internal sealed class BookmarkValidator : IBookmarkValidator
{
    public bool TryValidate(
        string name,
        string url,
        out string normalizedName,
        out string normalizedUrl,
        out string? error
    )
    {
        normalizedName = (name ?? string.Empty).Trim();
        normalizedUrl = (url ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            error = "Bookmark name cannot be empty.";
            return false;
        }

        if (
            !Uri.TryCreate(normalizedUrl, UriKind.Absolute, out var parsed)
            || (
                !string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(
                    parsed.Scheme,
                    Uri.UriSchemeHttps,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            || string.IsNullOrWhiteSpace(parsed.Host)
        )
        {
            error = "Bookmark URL must be an absolute HTTP or HTTPS URL.";
            return false;
        }

        error = null;
        return true;
    }
}

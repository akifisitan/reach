using System.Net;

namespace Reach.Relay.Confluence;

/// <summary>
/// Verifies the Confluence relay configuration against the live API at startup.
/// Configuration errors (unknown pages, bad credentials) trigger a setup re-run;
/// transient connectivity problems only log a warning since the relay retries
/// in the background.
/// </summary>
internal sealed class ConfluenceStartupCheck
{
    private readonly IConfluenceHttpClientFactory _httpClientFactory;
    private readonly ConfluenceOptions _options;
    private readonly ILogger<ConfluenceStartupCheck> _logger;

    public ConfluenceStartupCheck(
        IConfluenceHttpClientFactory httpClientFactory,
        IOptions<ConfluenceOptions> options,
        ILogger<ConfluenceStartupCheck> logger
    )
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Check(cancellationToken).ConfigureAwait(false);

            _logger.ZLogInformation($"Confluence relay configuration verified");
        }
        catch (HttpRequestException ex) when (IsConfigurationError(ex))
        {
            throw new RelaySetupRequiredException(
                $"Confluence relay is misconfigured ({(int)ex.StatusCode!} {ex.StatusCode}).",
                ex
            );
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.ZLogWarning(
                ex,
                $"Confluence is unreachable at startup. The relay will keep retrying in the background."
            );
        }
    }

    private async Task Check(CancellationToken cancellationToken)
    {
        using var httpClient = _httpClientFactory.CreateClient();

        httpClient.Timeout = TimeSpan.FromSeconds(5);

        using var currentUserResponse = await httpClient
            .GetAsync("confluence/rest/api/user/current", cancellationToken)
            .ConfigureAwait(false);

        currentUserResponse.EnsureSuccessStatusCode();

        await EnsurePageExists(httpClient, _options.LocalToRemotePageId, cancellationToken)
            .ConfigureAwait(false);
        await EnsurePageExists(httpClient, _options.RemoteToLocalPageId, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task EnsurePageExists(
        HttpClient httpClient,
        long pageId,
        CancellationToken cancellationToken
    )
    {
        using var response = await httpClient
            .GetAsync($"confluence/rest/api/content/{pageId}", cancellationToken)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();
    }

    private static bool IsConfigurationError(HttpRequestException ex)
    {
        return ex.StatusCode
            is HttpStatusCode.Unauthorized
                or HttpStatusCode.Forbidden
                or HttpStatusCode.NotFound;
    }
}

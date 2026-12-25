using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Web;

namespace Reach.Relay.Confluence;

// Assumptions
// 1. Confluence appends new comments to the end of the comment list.
// 2. Existing comment positions do not change. Comments are not deleted and edits are not reprocessed.
public sealed class ConfluenceCommentRelay : ILocalRelay, IRemoteRelay
{
    private const string LocalToRemoteCursorName = "confluence.local_to_remote";
    private const string RemoteToLocalCursorName = "confluence.remote_to_local";

    private static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(5);

    private readonly IConfluenceHttpClientFactory _confluenceHttpClientFactory;
    private readonly ILogger<ConfluenceCommentRelay> _logger;
    private readonly IRelayPayloadSerializer _payloadSerializer;
    private readonly IRelayTextEncoding _textEncoding;
    private readonly ConfluenceConfigurationStore _store;
    private readonly ConfluenceCursorRepository _cursorRepository;

    private ConfluenceOptions Options => _store.Current;

    public ConfluenceCommentRelay(
        IConfluenceHttpClientFactory confluenceHttpClientFactory,
        ILogger<ConfluenceCommentRelay> logger,
        IRelayPayloadSerializer payloadSerializer,
        IRelayTextEncoding textEncoding,
        ConfluenceConfigurationStore configurationStore,
        ConfluenceCursorRepository cursorRepository
    )
    {
        _confluenceHttpClientFactory = confluenceHttpClientFactory;
        _logger = logger;
        _payloadSerializer = payloadSerializer;
        _textEncoding = textEncoding;
        _store = configurationStore;
        _cursorRepository = cursorRepository;
    }

    public async Task<PostToRemoteResult> PostToRemote(
        RelayCommand value,
        CancellationToken cancellationToken
    )
    {
        var payload = _textEncoding.Encode(_payloadSerializer.Serialize(value));

        _logger.ZLogTrace($"Sending command {value.Id} to remote");

        await CreateComment(payload, Options.LocalToRemotePageId, cancellationToken)
            .ConfigureAwait(false);

        return new(new(value.Id));
    }

    public async Task<PostToLocalResult> PostToLocal(
        RelayCommandResult value,
        CancellationToken cancellationToken
    )
    {
        var payload = _textEncoding.Encode(_payloadSerializer.Serialize(value));

        _logger.ZLogTrace($"Sending result {value.CommandId} to local");

        await CreateComment(payload, Options.RemoteToLocalPageId, cancellationToken)
            .ConfigureAwait(false);

        return new();
    }

    public IAsyncEnumerable<RelayDelivery<RelayCommand>> PollFromLocal(
        RelayPollingOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        return InnerPoll<RelayCommand>(
            Options.LocalToRemotePageId,
            GetCursorName(LocalToRemoteCursorName, Options.LocalToRemotePageId),
            cancellationToken
        );
    }

    public IAsyncEnumerable<RelayDelivery<RelayCommandResult>> PollFromRemote(
        RelayPollingOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        return InnerPoll<RelayCommandResult>(
            Options.RemoteToLocalPageId,
            GetCursorName(RemoteToLocalCursorName, Options.RemoteToLocalPageId),
            cancellationToken
        );
    }

    private static string GetCursorName(string direction, long pageId) => $"{direction}.{pageId}";

    private async IAsyncEnumerable<RelayDelivery<TOut>> InnerPoll<TOut>(
        long pageId,
        string cursorName,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        var previousCursor = await _cursorRepository
            .Retrieve(cursorName, cancellationToken)
            .ConfigureAwait(false);

        var nextPosition = previousCursor?.NextPosition ?? 0;

        var pollDelayMs = Options.PollDelayMs;

        var consecutiveFailures = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();

            GetCommentsResponse response;

            try
            {
                response = await ReadCommentsPage(pageId, nextPosition, cancellationToken)
                    .ConfigureAwait(false);

                consecutiveFailures = 0;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                consecutiveFailures++;

                if (ex.IsAuthError())
                {
                    _logger.ZLogError(
                        $"Confluence authentication or authorization failed. Restart the application to reconfigure the credential ({ex.GetType().Name})"
                    );
                }
                else
                {
                    _logger.ZLogError(
                        $"An error occurred while polling Confluence comments ({ex.GetType().Name})"
                    );
                }

                var backoff =
                    TimeSpan.FromMilliseconds(pollDelayMs)
                    * Math.Pow(2, Math.Min(consecutiveFailures - 1, 10));

                if (backoff > MaxBackoff)
                {
                    backoff = MaxBackoff;
                }

                await Task.Delay(backoff, cancellationToken).ConfigureAwait(false);

                continue;
            }

            if (response.Results.Count == 0)
            {
                await Task.Delay(pollDelayMs, cancellationToken).ConfigureAwait(false);

                continue;
            }

            var batchStart = (long)response.Start;

            for (var i = 0; i < response.Results.Count; i++)
            {
                var resultContent = response.Results[i];
                var positionAfterComment = batchStart + i + 1;
                var cursorAfterComment = new ConfluenceCursor(positionAfterComment);

                TOut command;

                try
                {
                    var text = resultContent.Body.View.Value.GetHtmlInnerText();

                    var payload = _textEncoding.Decode(text);

                    command = _payloadSerializer.Deserialize<TOut>(payload);

                    ArgumentNullException.ThrowIfNull(command);
                }
                catch (Exception ex)
                {
                    _logger.ZLogError(
                        $"Value cannot be deserialized, skipping value ({ex.GetType().Name})"
                    );

                    await _cursorRepository
                        .Store(cursorName, cursorAfterComment, cancellationToken)
                        .ConfigureAwait(false);

                    nextPosition = positionAfterComment;

                    continue;
                }

                _logger.ZLogTrace(
                    $"Received {command.GetType().Name} on page {pageId} at position {batchStart + i}"
                );

                yield return new(command, async ct =>
                {
                    await _cursorRepository
                        .Store(cursorName, cursorAfterComment, ct)
                        .ConfigureAwait(false);

                    nextPosition = positionAfterComment;

                    _logger.ZLogTrace($"Set next comment position to {nextPosition}");
                });

                if (nextPosition != positionAfterComment)
                {
                    break;
                }
            }

            if (
                nextPosition != batchStart + response.Results.Count
                || string.IsNullOrEmpty(response.Links.Next)
            )
            {
                await Task.Delay(pollDelayMs, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task<CreateContentResponse?> CreateComment(
        string text,
        long pageId,
        CancellationToken cancellationToken
    )
    {
        var request = new CreateContentRequest(
            Type: "comment",
            Container: new CreateContentRequestContainer(Id: pageId, Type: "page"),
            Body: new CreateContentRequestBody(
                Storage: new CreateContentRequestBodyStorage(Value: text, Representation: "storage")
            )
        );

        using var httpClient = _confluenceHttpClientFactory.CreateClient();

        using var response = await httpClient
            .PostAsJsonAsync(
                "/confluence/rest/api/content",
                request,
                ConfluenceApiJsonSerializerContext.Default.CreateContentRequest,
                cancellationToken
            )
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        return await response
            .Content.ReadFromJsonAsync(
                ConfluenceApiJsonSerializerContext.Default.CreateContentResponse,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    private async Task<GetCommentsResponse> ReadCommentsPage(
        long pageId,
        long start,
        CancellationToken cancellationToken
    )
    {
        using var httpClient = _confluenceHttpClientFactory.CreateClient();

        var query = HttpUtility.ParseQueryString(string.Empty);

        query.Add("start", start.ToString());
        query.Add("limit", Options.BatchLimit.ToString());
        query.Add("location", "footer");
        query.Add("expand", "history,body.view");

        var uri = $"/confluence/rest/api/content/{pageId}/child/comment?{query}";

        var response = await httpClient
            .GetFromJsonAsync(
                uri,
                ConfluenceApiJsonSerializerContext.Default.GetCommentsResponse,
                cancellationToken
            )
            .ConfigureAwait(false);

        ArgumentNullException.ThrowIfNull(response);

        if (response.Start != start)
        {
            throw new InvalidOperationException(
                $"Confluence returned comment offset {response.Start} instead of requested offset {start}."
            );
        }

        return response;
    }
}

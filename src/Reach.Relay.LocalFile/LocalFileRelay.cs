using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Reach.Relay.LocalFile;

public sealed class LocalFileRelay : ILocalRelay, IRemoteRelay
{
    private const string LocalToRemoteCursorName = "localfile.local_to_remote";
    private const string RemoteToLocalCursorName = "localfile.remote_to_local";

    private readonly LocalFileConfigurationStore _store;
    private readonly IRelayPayloadSerializer _payloadSerializer;
    private readonly IRelayTextEncoding _textEncoding;
    private readonly ILogger<LocalFileRelay> _logger;
    private readonly LocalFileCursorRepository _cursorRepository;

    private LocalFileRelayOptions Options => _store.Current;

    public LocalFileRelay(
        LocalFileConfigurationStore configurationStore,
        IRelayPayloadSerializer payloadSerializer,
        IRelayTextEncoding textEncoding,
        ILogger<LocalFileRelay> logger,
        LocalFileCursorRepository cursorRepository
    )
    {
        _store = configurationStore;
        _payloadSerializer = payloadSerializer;
        _textEncoding = textEncoding;
        _logger = logger;
        _cursorRepository = cursorRepository;
    }

    public async Task<PostToRemoteResult> PostToRemote(
        RelayCommand value,
        CancellationToken cancellationToken
    )
    {
        var payload = _textEncoding.Encode(_payloadSerializer.Serialize(value));

        await CreateLogEntry(payload, Options.LocalToRemoteFilePath, cancellationToken)
            .ConfigureAwait(false);

        return new(new(value.Id));
    }

    public async Task<PostToLocalResult> PostToLocal(
        RelayCommandResult value,
        CancellationToken cancellationToken
    )
    {
        var payload = _textEncoding.Encode(_payloadSerializer.Serialize(value));

        await CreateLogEntry(payload, Options.RemoteToLocalFilePath, cancellationToken)
            .ConfigureAwait(false);

        return new();
    }

    public IAsyncEnumerable<RelayDelivery<RelayCommand>> PollFromLocal(
        RelayPollingOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        return InnerPoll<RelayCommand>(
            Options.LocalToRemoteFilePath,
            LocalToRemoteCursorName,
            options,
            cancellationToken
        );
    }

    public IAsyncEnumerable<RelayDelivery<RelayCommandResult>> PollFromRemote(
        RelayPollingOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        return InnerPoll<RelayCommandResult>(
            Options.RemoteToLocalFilePath,
            RemoteToLocalCursorName,
            options,
            cancellationToken
        );
    }

    private async IAsyncEnumerable<RelayDelivery<TOut>> InnerPoll<TOut>(
        string filePath,
        string cursorName,
        RelayPollingOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default
    )
    {
        var defaultCursor = new LocalFileCursor(
            0,
            DateTimeOffset.Now.Subtract(TimeSpan.FromDays(1))
        );
        var cursor = await _cursorRepository
            .Retrieve(cursorName, cancellationToken)
            .ConfigureAwait(false)
            ?? defaultCursor;

        HashSet<string> processedEntries = [];

        var pollDelayMs = Options.PollDelayMs;

        while (!cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();

            List<Storage> response;

            try
            {
                response = await ReadLogEntries(filePath, cursor, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (InvalidOperationException ex)
            {
                _logger.ZLogError(
                    $"Relay file position is invalid ({ex.GetType().Name}). Resetting cursor"
                );

                await _cursorRepository
                    .Store(cursorName, defaultCursor, cancellationToken)
                    .ConfigureAwait(false);

                cursor = defaultCursor;

                continue;
            }
            catch (Exception ex)
            {
                _logger.ZLogError($"An error occurred ({ex.GetType().Name})");

                await Task.Delay(pollDelayMs, cancellationToken).ConfigureAwait(false);

                continue;
            }

            if (response.Count == 0)
            {
                _logger.ZLogTrace($"No new lines found");

                await Task.Delay(pollDelayMs, cancellationToken).ConfigureAwait(false);

                continue;
            }

            var baseIndex = cursor.CurrentIndex;

            for (var i = 0; i < response.Count; i++)
            {
                var resultContent = response[i];
                var commentId = resultContent.Id;

                if (processedEntries.Contains(commentId))
                {
                    _logger.ZLogDebug($"Skipping already processed entry: {commentId}");

                    continue;
                }

                if (cursor.CreationTime > resultContent.CreatedDate)
                {
                    _logger.ZLogDebug($"Skipping line created before cursor: {commentId}");

                    continue;
                }

                TOut command;

                try
                {
                    var payload = _textEncoding.Decode(resultContent.Payload);

                    command = _payloadSerializer.Deserialize<TOut>(payload);
                }
                catch (Exception ex)
                {
                    _logger.ZLogError(
                        $"Could not decode relay entry {commentId} ({ex.GetType().Name})"
                    );

                    var skippedCursor = new LocalFileCursor(
                        baseIndex + i + 1,
                        resultContent.CreatedDate >= cursor.CreationTime
                            ? resultContent.CreatedDate
                            : cursor.CreationTime
                    );

                    await _cursorRepository
                        .Store(cursorName, skippedCursor, cancellationToken)
                        .ConfigureAwait(false);

                    cursor = skippedCursor;

                    continue;
                }

                await Task.Delay(pollDelayMs, cancellationToken).ConfigureAwait(false);

                processedEntries.Add(commentId);

                var nextCursor = new LocalFileCursor(
                    baseIndex + i + 1,
                    resultContent.CreatedDate >= cursor.CreationTime
                        ? resultContent.CreatedDate
                        : cursor.CreationTime
                );

                yield return new(command, async ct =>
                {
                    await _cursorRepository.Store(cursorName, nextCursor, ct).ConfigureAwait(false);
                    cursor = nextCursor;
                });
            }

            await Task.Delay(pollDelayMs, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<List<Storage>> ReadLogEntries(
        string filePath,
        LocalFileCursor cursor,
        CancellationToken cancellationToken
    )
    {
        var lines = await File.ReadAllLinesAsync(filePath, cancellationToken).ConfigureAwait(false);

        if (cursor.CurrentIndex > lines.Length)
        {
            throw new InvalidOperationException(
                $"Current index: {cursor.CurrentIndex} is larger than file length: {lines.Length}"
            );
        }

        List<Storage> result = [];

        for (var i = cursor.CurrentIndex; i < lines.Length; i++)
        {
            var line = lines[i];

            var value = JsonSerializer.Deserialize(
                line,
                LocalFileJsonSerializerContext.Default.Storage
            );

            ArgumentNullException.ThrowIfNull(value);

            result.Add(value);
        }

        return result;
    }

    private static Task CreateLogEntry(
        string text,
        string filePath,
        CancellationToken cancellationToken
    )
    {
        return File.AppendAllLinesAsync(
            filePath,
            [
                JsonSerializer.Serialize(
                    new Storage(Guid.CreateVersion7().ToString("N"), text, DateTimeOffset.Now),
                    LocalFileJsonSerializerContext.Default.Storage
                ),
            ],
            cancellationToken
        );
    }
}
